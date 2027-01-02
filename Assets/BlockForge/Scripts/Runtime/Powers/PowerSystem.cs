using System.Collections.Generic;
using BlockForge.Enemies;
using BlockForge.Items;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Moteur des pouvoirs : vol (super-héros / guerrier à aura), toiles d'araignée, téléportation, rayons,
    /// boules d'énergie, éléments, contrôle du temps, invocations… Les passifs agissent en continu ; les pouvoirs
    /// de main partent de la gâchette en mode pouvoirs (B maintenu pour l'activer / le couper).
    /// </summary>
    public sealed class PowerSystem : MonoBehaviour
    {
        public static PowerSystem Instance { get; private set; }

        // Main : pouvoir choisi pour chaque main (indice dans la liste des pouvoirs de main actifs)
        readonly int[] _slot = new int[2];
        readonly float[] _charge = new float[2], _nextFire = new float[2];
        readonly LineRenderer[] _beam = new LineRenderer[2];
        readonly Transform[] _orb = new Transform[2];
        readonly Rigidbody[] _held = new Rigidbody[2];
        readonly float[] _heldDist = new float[2];
        TextMesh _label; float _labelUntil;
        float _bHeld, _lastA, _sense, _timeStopUntil, _shieldUntil;
        bool _flying, _saiyan;
        // Toile
        bool _swinging; int _swingHand; Vector3 _anchor; float _ropeLen; Vector3 _swingVel; float _lastHandDist;
        ParticleSystem _aura;
        Transform _shield;
        readonly List<Rigidbody> _stopped = new List<Rigidbody>();
        readonly List<Vector3> _stoppedVel = new List<Vector3>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            Powers.Load();
            var go = new GameObject("Pouvoirs");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<PowerSystem>();
        }

        void Awake()
        {
            for (int h = 0; h < 2; h++)
            {
                var lg = new GameObject("Rayon" + h);
                lg.transform.SetParent(transform, false);
                var lr = lg.AddComponent<LineRenderer>();
                lr.sharedMaterial = Mats.Beam();
                lr.positionCount = 2; lr.enabled = false; lr.numCapVertices = 4;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _beam[h] = lr;
                var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(orb.GetComponent<Collider>());
                orb.name = "Charge" + h;
                orb.transform.SetParent(transform, false);
                orb.SetActive(false);
                _orb[h] = orb.transform;
            }
            var tg = new GameObject("NomDuPouvoir");
            tg.transform.SetParent(transform, false);
            _label = tg.AddComponent<TextMesh>();
            _label.characterSize = 0.006f; _label.fontSize = 64; _label.anchor = TextAnchor.MiddleCenter; _label.color = new Color(1f, 0.95f, 0.6f);
            tg.SetActive(false);
            // Aura dorée du vol « guerrier »
            var ag = new GameObject("Aura");
            ag.transform.SetParent(transform, false);
            _aura = ag.AddComponent<ParticleSystem>();
            _aura.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _aura.main; main.loop = true; main.startLifetime = 0.6f; main.startSpeed = 1.2f; main.startSize = 0.18f; main.maxParticles = 300;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.startColor = new Color(1f, 0.85f, 0.25f, 0.7f); main.gravityModifier = -0.6f;
            var em = _aura.emission; em.rateOverTime = 120f;
            var sh = _aura.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.5f;
            ag.GetComponent<ParticleSystemRenderer>().sharedMaterial = Mats.Fx(true, Mats.GlowTex, false, false, false, 1.5f);
        }

        public void OnChanged()
        {
            var n = Powers.HandPowers().Count;
            for (int h = 0; h < 2; h++) if (n == 0) _slot[h] = 0; else _slot[h] = Mathf.Clamp(_slot[h], 0, n - 1);
            if (!CanFly) { _flying = false; _saiyan = false; }
            if (!Powers.Has(Powers.SlowMotion) && _timeStopUntil <= 0f) RestoreTime();
        }

        PowerDef HandPower(int h)
        {
            var l = Powers.HandPowers();
            if (l.Count == 0) return null;
            if (l.Count == 1) return l[0];
            // Par défaut la main gauche prend le 2e pouvoir de la liste
            int i = (_slot[h] + (h == 0 ? 1 : 0)) % l.Count;
            return l[i];
        }

        void ShowLabel(PhysicsHand hand, string text)
        {
            _label.gameObject.SetActive(true);
            _label.text = text;
            _labelUntil = Time.unscaledTime + 1.6f;
            var rig = VRRig.Instance;
            _label.transform.position = hand.transform.position + Vector3.up * 0.12f;
            _label.transform.rotation = Quaternion.LookRotation(_label.transform.position - rig.Head.position);
        }

        // ───────────────────────── Boucle ─────────────────────────
        void Update()
        {
            var rig = VRRig.Instance;
            if (rig == null) return;
            if (_label.gameObject.activeSelf && Time.unscaledTime > _labelUntil) _label.gameObject.SetActive(false);
            var L = XRInput.Left; var R = XRInput.Right;
            bool menu = UI.GameMenu.AnyOpen;

            // B maintenu : mode pouvoirs (les gâchettes lancent les pouvoirs)
            if (!menu && R.Secondary) { _bHeld += Time.unscaledDeltaTime; if (_bHeld > 0.7f && _bHeld < 10f) { _bHeld = 10f; Powers.PowerMode = !Powers.PowerMode; Powers.Save(); ShowLabel(rig.RightHand, Powers.PowerMode ? "Mode pouvoirs : ON" : "Mode pouvoirs : OFF"); R.Haptic(0.6f, 0.1f); } }
            else
            {
                // Appui court sur B / Y en mode pouvoirs : pouvoir suivant pour cette main
                if (_bHeld > 0f && _bHeld < 0.7f && Powers.PowerMode) CycleHand(rig, 1);
                _bHeld = 0f;
            }
            if (!menu && Powers.PowerMode && L.SecondaryDown) CycleHand(rig, 0);

            // Vol : double appui sur A
            bool canFly = CanFly && !Cosmos.Ship.Aboard && !Cosmos.Speeder.Riding;
            if (!menu && canFly && R.PrimaryDown && !VRRig.ActionNear)
            {
                // (avec le double saut mais sans pouvoir de vol, il faut trois appuis pour ne pas se gêner)
                int need = Powers.AirJumps > 0 && !FlyPower ? 3 : 2;
                _taps = Time.unscaledTime - _lastA < Mathf.Max(0.35f, Time.unscaledDeltaTime * 5f) ? _taps + 1 : 1; _lastA = Time.unscaledTime;
                if (_taps >= need) { _taps = 0; _lastA = 0f; ToggleFlight(rig, !_flying); }
            }
            if (!canFly) _flying = false;
            if (_flying && _saiyan) { if (!_aura.isPlaying) _aura.Play(); _aura.transform.position = rig.transform.position + Vector3.up * 0.9f; }
            else if (_aura.isPlaying) _aura.Stop();

            // Pouvoirs de main
            for (int h = 0; h < 2; h++) HandUpdate(rig, h, menu);

            Passives(rig);
            TimeUpdate(rig);
        }

        static bool FlyPower => Powers.Has(Powers.FlySuperman) || Powers.Has(Powers.FlySaiyan);
        /// <summary>Tout le monde peut voler (réglage « Vol libre »), avec ou sans pouvoir.</summary>
        public static bool CanFly => Settings.FreeFly || FlyPower;
        int _taps;

        void ToggleFlight(VRRig rig, bool on)
        {
            _flying = on; _saiyan = Powers.Has(Powers.FlySaiyan); _flyTime = 0f;
            Sfx.Play("power/whoosh", rig.Head.position, 0.8f, on ? 0.8f : 1.2f);
            XRInput.Left.Haptic(0.35f, 0.08f); XRInput.Right.Haptic(0.35f, 0.08f);
            if (!on) return;
            _flyVel = new Vector3(rig.Velocity.x, 5.5f, rig.Velocity.z);          // petite impulsion de décollage
            if (rig.InWater) { _flyVel.y = 9f; FX.Splash(rig.transform.position + Vector3.up * 1.2f); Sfx.Play(Sfx.Splash, rig.Head.position, 0.9f, 0.9f); }   // on jaillit hors de l'eau
            else FX.Dust(rig.transform.position, new Color(0.75f, 0.72f, 0.66f), 16);
            Achievements.Set("fly", 1);
            if (PlayerPrefs.GetInt("bf_flytip", 0) < 3)
            {
                PlayerPrefs.SetInt("bf_flytip", PlayerPrefs.GetInt("bf_flytip", 0) + 1);
                UI.Toast.Show("VOL LIBRE", "Monte jusqu'à l'espace", "Joystick gauche : avancer vers ton regard  ·  A : monter\nBras tendus devant : foncer  ·  X : turbo  ·  Double A : se poser", new Color(0.45f, 0.8f, 1f), 6.5f, "▲");
            }
        }
        /// <summary>Met le joueur en vol (ou l'arrête) sans passer par les boutons.</summary>
        public static void SetFlying(bool on) { var r = VRRig.Instance; if (Instance != null && r != null && Instance._flying != on && (!on || CanFly)) Instance.ToggleFlight(r, on); }

        void CycleHand(VRRig rig, int h)
        {
            var l = Powers.HandPowers();
            if (l.Count == 0) return;
            _slot[h] = (_slot[h] + 1) % l.Count;
            var hand = h == 0 ? rig.LeftHand : rig.RightHand;
            ShowLabel(hand, HandPower(h).Name);
            hand.Ctrl.Haptic(0.3f, 0.04f);
            Sfx.Play("ui/click", hand.transform.position, 0.4f, 1.3f);
        }

        // ───────────────────────── Déplacements (vol, toile) ─────────────────────────
        /// <summary>Appelé par le joueur : renvoie vrai si un pouvoir gère tout le déplacement ce tour-ci.</summary>
        public bool MovementOverride(VRRig rig, Vector2 stick, float dt, out Vector3 velocity)
        {
            velocity = Vector3.zero;
            if (_swinging)
            {
                // Pendule : la toile est une corde rigide (on peut la raccourcir en tirant la main vers soi)
                var hand = _swingHand == 0 ? rig.LeftHand : rig.RightHand;
                var body = rig.transform.position + Vector3.up * 1.1f;
                float handDist = (hand.transform.position - rig.Head.position).magnitude;
                if (_lastHandDist > 0f) _ropeLen = Mathf.Max(2f, _ropeLen - Mathf.Max(0f, _lastHandDist - handDist) * 6f);
                _lastHandDist = handDist;
                _ropeLen = Mathf.Max(2f, _ropeLen - Mathf.Max(0f, stick.y) * 6f * dt);
                _swingVel += Physics.gravity * dt;
                // Poussée du joystick : on « pompe » le balancement
                var f = rig.Head.forward; f.y = 0f;
                _swingVel += (f.normalized * stick.y + rig.Head.right * stick.x) * 6f * dt;
                var next = body + _swingVel * dt;
                var d = next - _anchor;
                if (d.magnitude > _ropeLen)
                {
                    next = _anchor + d.normalized * _ropeLen;
                    var radial = Vector3.Dot(_swingVel, d.normalized);
                    if (radial > 0f) _swingVel -= d.normalized * radial;
                }
                velocity = (next - body) / Mathf.Max(dt, 1e-4f);
                _swingVel = Vector3.ClampMagnitude(_swingVel, 45f);
                var lr = _beam[_swingHand];
                lr.enabled = true; lr.SetPosition(0, hand.transform.position); lr.SetPosition(1, _anchor);
                lr.startWidth = lr.endWidth = 0.015f; lr.startColor = lr.endColor = Color.white;
                return true;
            }
            if (!_flying && !Cosmos.SpaceTravel.FreeFlight) return false;
            var L = XRInput.Left; var R = XRInput.Right;
            var head = rig.Head;
            float speed = _saiyan ? 14f : 18f;
            if (L.Primary || XRInput.Left.Trigger > 0.8f && !Powers.PowerMode) speed *= 2.5f;
            var dir = head.forward * stick.y + head.right * stick.x;
            // Bras tendus devant (super-héros) : on fonce vers où pointent les mains
            var lh = rig.LeftHand.transform.position; var rh = rig.RightHand.transform.position;
            var reach = ((lh + rh) * 0.5f - head.position);
            bool superman = (lh - head.position).magnitude > 0.5f && (rh - head.position).magnitude > 0.5f && Vector3.Dot(reach.normalized, head.forward) > 0.5f;
            if (superman) { dir = reach.normalized; speed = Powers.Has(Powers.FlySuperman) ? 60f : 42f; }
            if (R.Primary && !superman) dir += Vector3.up;
            if (L.StickClick) dir += Vector3.down;
            velocity = Vector3.ClampMagnitude(dir, 1f) * speed * Cosmos.SpaceTravel.SpeedFactor(head.position);
            // en altitude, la vitesse monte et descend progressivement (inertie)
            float inert = Mathf.InverseLerp(60f, 400f, Voxel.PlanetView.TrueY(head.position));
            _flyVel = Vector3.Lerp(_flyVel, velocity, 1f - Mathf.Exp(-dt * Mathf.Lerp(6f, 2.2f, inert)));
            velocity = _flyVel;
            // Petit flottement en vol stationnaire
            if (dir.sqrMagnitude < 0.01f) velocity += Vector3.up * Mathf.Sin(Time.time * 2f) * 0.15f;
            _fastFly = superman && _flying;
            if (rig.Grounded && stick.sqrMagnitude < 0.01f && !R.Primary && Vector3.Dot(velocity, Vector3.up) <= 0.1f && _flyTime > 1f) { _flying = false; _flyTime = 0f; return false; }
            _flyTime += dt; if (_flying && velocity.sqrMagnitude > 9f) ThroughLeaves(rig, velocity);
            return true;
        }

        float _nextRustle;
        /// <summary>En vol, on traverse le feuillage des arbres au lieu de rester coincé dessous.</summary>
        void ThroughLeaves(VRRig rig, Vector3 v)
        {
            var w = VoxelWorld.Instance; if (w == null) return; var feet = rig.Head.position; feet.y = rig.transform.position.y; if (!VoxelWorld.InBounds(Mathf.FloorToInt(feet.x), Mathf.Clamp(Mathf.FloorToInt(feet.y), 0, VoxelWorld.Height - 1), Mathf.FloorToInt(feet.z)) || feet.y > VoxelWorld.Height) return;
            var d = Vector3.ClampMagnitude(v * 0.06f, 0.9f); var lo = Vector3.Min(feet, feet + d) + new Vector3(-0.34f, 0.05f, -0.34f); var hi = Vector3.Max(feet, feet + d) + new Vector3(0.34f, rig.Head.position.y - feet.y + 0.3f, 0.34f); var a = VoxelWorld.ToBlock(lo); var b = VoxelWorld.ToBlock(hi); int n = 0;
            for (int x = a.x; x <= b.x; x++) for (int y = a.y; y <= b.y; y++) for (int z = a.z; z <= b.z; z++) { var q = new Vector3Int(x, y, z); var k = w.Get(q); if (!Blocks.IsLeaves(k) || w.IsProtected(q)) continue; w.Set(q, Block.Air); if (n++ < 4) FX.BlockBurst(VoxelWorld.Center(q), Blocks.Get(k).Debris, 7); }
            if (n > 0 && Time.time > _nextRustle) { _nextRustle = Time.time + 0.12f; Sfx.Play("blocks/break_leaves", rig.Head.position, 0.5f, Random.Range(0.9f, 1.2f)); XRInput.Left.Haptic(0.25f, 0.05f); XRInput.Right.Haptic(0.25f, 0.05f); }
        }
        float _flyTime; bool _fastFly;
        Vector3 _flyVel;
        /// <summary>Le joueur vole avec un pouvoir.</summary>
        public static bool Flying => Instance != null && Instance._flying;

        /// <summary>Atterrissage après une chute : onde de choc du héros.</summary>
        public void OnLand(VRRig rig, float speed)
        {
            if (!Powers.Has(Powers.HeroLanding) || speed < 12f) return;
            var p = rig.transform.position;
            Shockwave(p, Mathf.Clamp(speed * 0.35f, 4f, 12f), speed * 1.2f, false);
            FX.Dust(p, new Color(0.6f, 0.55f, 0.45f), 60);
            Sfx.Play("power/slam", p, 1f, Random.Range(0.9f, 1.05f));
        }

        // ───────────────────────── Pouvoirs de main ─────────────────────────
        void HandUpdate(VRRig rig, int h, bool menu)
        {
            var hand = h == 0 ? rig.LeftHand : rig.RightHand;
            var c = hand.Ctrl;
            var p = HandPower(h);
            bool active = !menu && Powers.PowerMode && p != null && !hand.Busy;
            if (!active)
            {
                EndHold(rig, h, hand, false);
                return;
            }
            var origin = rig.TrackingToWorld(c.PointerPosition);
            var dir = rig.TrackingToWorld(c.PointerRotation) * Vector3.forward;
            int id = p.Id;
            bool down = c.TriggerDown, held = c.Trigger > 0.6f, up = c.TriggerUp;

            // Pouvoirs à maintenir
            if (id == Powers.Kamehameha || id == Powers.SpiritBomb)
            {
                if (held) Charge(h, hand, id == Powers.SpiritBomb ? Powers.All[id].Color : new Color(0.4f, 0.8f, 1f), id == Powers.SpiritBomb);
                if (up && _charge[h] > 0.15f) { if (id == Powers.Kamehameha) StartCoroutine(Beam(rig, h, _charge[h])); else SpiritBombRelease(hand, dir, _charge[h]); }
                if (!held) { _charge[h] = 0f; _orb[h].gameObject.SetActive(false); }
                return;
            }
            if (id == Powers.LaserEyes || id == Powers.Flamethrower || id == Powers.FrostBreath)
            {
                var lr = _beam[h];
                if (held)
                {
                    Vector3 o = id == Powers.LaserEyes ? rig.Head.position + rig.Head.forward * 0.1f - rig.Head.up * 0.02f : hand.transform.position;
                    Vector3 d = id == Powers.LaserEyes ? rig.Head.forward : dir;
                    Continuous(rig, h, id, o, d);
                    if (Time.time > _nextFire[h]) { _nextFire[h] = Time.time + 0.35f; Sfx.Play(id == Powers.LaserEyes ? "power/laser" : id == Powers.Flamethrower ? "power/flame" : "power/freeze", o, 0.45f, Random.Range(0.9f, 1.1f)); }
                    c.Haptic(0.25f, 0.02f);
                }
                else lr.enabled = false;
                return;
            }
            if (id == Powers.Telekinesis)
            {
                if (down) GrabAtDistance(rig, h, origin, dir);
                if (held && _held[h] != null)
                {
                    var target = hand.transform.position + dir * _heldDist[h];
                    var rb = _held[h];
                    var v = (target - rb.worldCenterOfMass) * 10f;
                    rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, Vector3.ClampMagnitude(v, 40f), 0.5f);
                    rb.angularVelocity *= 0.9f;
                    var lr = _beam[h]; lr.enabled = true; lr.SetPosition(0, hand.transform.position); lr.SetPosition(1, rb.worldCenterOfMass);
                    lr.startWidth = 0.02f; lr.endWidth = 0.05f; lr.startColor = lr.endColor = new Color(0.7f, 0.4f, 1f, 0.5f);
                }
                if (!held) EndHold(rig, h, hand, true);
                return;
            }
            if (id == Powers.WebSwing)
            {
                if (down && !_swinging && Physics.Raycast(origin, dir, out var wh, 160f, Layers.WorldMask, QueryTriggerInteraction.Ignore))
                {
                    _swinging = true; _swingHand = h; _anchor = wh.point;
                    var body = rig.transform.position + Vector3.up * 1.1f;
                    _ropeLen = Mathf.Max(2f, (body - _anchor).magnitude * 0.95f);
                    _swingVel = rig.Velocity + Vector3.up * 1.5f; _lastHandDist = 0f;
                    Sfx.Play("power/web", hand.transform.position, 0.7f, Random.Range(0.95f, 1.1f));
                    c.Haptic(0.6f, 0.06f);
                }
                if (_swinging && _swingHand == h && !held) { _swinging = false; _beam[h].enabled = false; }
                return;
            }

            // Pouvoirs instantanés (gâchette pressée)
            if (!down) return;
            if (Time.time < _nextFire[h]) return;
            _nextFire[h] = Time.time + 0.15f;
            Fire(rig, hand, h, id, origin, dir);
            c.Haptic(0.5f, 0.06f);
        }

        void EndHold(VRRig rig, int h, PhysicsHand hand, bool throwIt)
        {
            if (_held[h] != null)
            {
                if (throwIt) _held[h].linearVelocity += hand.Ctrl.Velocity * 6f * Powers.StrengthMult;
                _held[h] = null;
            }
            if (_beam[h] != null && !(_swinging && _swingHand == h)) _beam[h].enabled = false;
            if (_orb[h] != null && _orb[h].gameObject.activeSelf) _orb[h].gameObject.SetActive(false);
            _charge[h] = 0f;
            if (_swinging && _swingHand == h && !hand.Ctrl.TriggerHeld) _swinging = false;
        }

        // ───────────────────────── Lancers ─────────────────────────
        void Fire(VRRig rig, PhysicsHand hand, int h, int id, Vector3 origin, Vector3 dir)
        {
            var hp = hand.transform.position;
            var col = Powers.All[id].Color;
            if (id == Powers.WebZip)
            {
                if (Physics.Raycast(origin, dir, out var wh, 160f, Layers.WorldMask, QueryTriggerInteraction.Ignore))
                {
                    rig.Launch((wh.point - rig.transform.position).normalized * 30f + Vector3.up * 4f);
                    StartCoroutine(Flash(h, hp, wh.point, Color.white, 0.015f, 0.25f));
                    Sfx.Play("power/web", hp, 0.7f, 1.3f);
                }
            }
            else if (id == Powers.Teleport)
            {
                if (Physics.Raycast(origin, dir, out var th, 120f, Layers.WorldMask, QueryTriggerInteraction.Ignore))
                {
                    var to = th.point + th.normal * 0.4f;
                    if (th.normal.y < 0.5f) to += Vector3.down * 0.9f;
                    FX.Poof(rig.transform.position + Vector3.up, col, 30);
                    rig.TeleportTo(to, null);
                    FX.Poof(to + Vector3.up, col, 30);
                    Sfx.Play("power/teleport", to, 0.8f, 1f);
                }
            }
            else if (id == Powers.Dash)
            {
                var d = dir; d.y = Mathf.Max(d.y, 0.05f);
                rig.Launch(d.normalized * 38f);
                FX.Poof(rig.transform.position + Vector3.up, col, 20);
                Sfx.Play("power/whoosh", hp, 0.8f, 1.4f);
            }
            _shotSound = id == Powers.KiBlast ? "power/kiblast" : id == Powers.LightArrows ? "power/lightarrow" : id == Powers.IceBlast ? "power/freeze" : null;
            if (id == Powers.KiBlast) StartCoroutine(Burst(hand, dir, 5, 0.07f, () => Shoot(hand.transform.position, hand.Ctrl, 34f, 0.09f, col, 0f, (p, n, c) => Blast(p, 1.2f, 22f, 6f, col))));
            else if (id == Powers.Repulsor) { Shoot(hp, hand.Ctrl, 60f, 0.12f, Color.white, 0f, (p, n, c) => Blast(p, 2f, 30f, 22f, Color.white)); Sfx.Play("power/blast", hp, 0.8f, 1.3f); }
            else if (id == Powers.ForcePush) Cone(rig.Head.position, dir, 14f, 40f, 30f, 18f, false);
            else if (id == Powers.ForcePull) Cone(rig.Head.position, dir, 25f, 30f, -18f, 0f, false);
            else if (id == Powers.SonicScream) { Cone(rig.Head.position, rig.Head.forward, 16f, 35f, 15f, 12f, true); Sfx.Play("power/sonic", rig.Head.position, 1f, 1f); }
            else if (id == Powers.Boulder) ThrowBoulder(hand, dir);
            else if (id == Powers.LightArrows) StartCoroutine(Burst(hand, dir, 6, 0.05f, () => Shoot(hand.transform.position, hand.Ctrl, 70f, 0.05f, col, 0.2f, (p, n, c) => Blast(p, 0.8f, 26f, 4f, col), 1.8f)));
            else if (id == Powers.SummonBlade || id == Powers.SummonWeapons)
            {
                var kinds = new[] { ItemKind.Sword, ItemKind.Katana, ItemKind.Axe, ItemKind.BattleAxe, ItemKind.Mace, ItemKind.Halberd, ItemKind.Spear, ItemKind.Scythe, ItemKind.Dagger, ItemKind.Hammer };
                var k = id == Powers.SummonBlade ? ItemKind.Katana : kinds[Random.Range(0, kinds.Length)];
                var pos = id == Powers.SummonBlade ? hp + dir * 0.3f : rig.Head.position + rig.Head.forward * 0.8f;
                ItemFactory.Spawn(k, pos, Quaternion.LookRotation(dir));
                FX.Poof(pos, col, 20); Sfx.Play("power/summon", pos, 0.7f, 1.2f);
            }
            else if (id == Powers.Fireball) { Shoot(hp, hand.Ctrl, 32f, 0.18f, col, 0.15f, (p, n, c) => { Explosion.Detonate(p, 2.2f, 0.8f); }); Sfx.Play("power/flame", hp, 0.8f, 1f); }
            else if (id == Powers.Lightning) ChainLightning(hand, origin, dir);
            else if (id == Powers.ThunderStrike)
            {
                if (Aim(origin, dir, 150f, out var th)) StartCoroutine(Strike(th.point));
            }
            else if (id == Powers.IceBlast) StartCoroutine(Burst(hand, dir, 4, 0.06f, () => Shoot(hand.transform.position, hand.Ctrl, 40f, 0.08f, Powers.All[id].Color, 0.05f, (p, n, c) => { FreezeAt(p, 1.6f, 5f); FX.Hit(p, Powers.All[id].Color, 10); })));
            else if (id == Powers.MeteorRain) { if (Aim(origin, dir, 160f, out var mh)) StartCoroutine(Meteors(mh.point)); }
            else if (id == Powers.Tornado) StartCoroutine(TornadoRun(rig.transform.position + Flat(dir) * 4f, Flat(dir)));
            else if (id == Powers.Earthquake) { Shockwave(rig.transform.position, 12f, 25f, true); Sfx.Play("power/earthquake", rig.transform.position, 1f, 1f); }
            else if (id == Powers.TimeStop) StopTime(8f);
            else if (id == Powers.MindControl) { var e = EnemyAt(origin, dir); if (e != null && e.IsHostile) { e.Convert(Faction.Ally); FX.Poof(e.Center, Powers.All[id].Color, 30); Sfx.Play("power/mindcontrol", e.Center, 0.8f, 1f); } }
            else if (id == Powers.Fear)
            {
                foreach (var e in new List<RagdollEnemy>(RagdollEnemy.All))
                    if (e != null && e.IsHostile && e.Alive && (e.Center - rig.Head.position).magnitude < 14f) { e.Push((e.Center - rig.Head.position).normalized * 25f + Vector3.up * 5f); e.Stun(4f); }
                FX.Poof(rig.Head.position, Powers.All[id].Color, 50); Sfx.Play("power/fear", rig.Head.position, 1f, 1f);
            }
            else if (id == Powers.MassLevitation) StartCoroutine(Levitate(rig.transform.position, 14f, 5f));
            else if (id == Powers.BlackHole) { if (Aim(origin, dir, 60f, out var bh)) StartCoroutine(BlackHoleRun(bh.point + bh.normal * 2f)); else StartCoroutine(BlackHoleRun(origin + dir * 15f)); }
            else if (id == Powers.ShrinkRay || id == Powers.GrowRay) Resize(origin, dir, id == Powers.GrowRay ? 2f : 0.5f, h, hp);
            else if (id == Powers.Shield) { _shieldUntil = Time.time + 8f; Sfx.Play("power/shield", rig.Head.position, 0.8f, 1f); }
            else if (id == Powers.SummonAllies || id == Powers.Clone)
            {
                var spec = CharacterSpec.All.Find(s => s.Name == (id == Powers.Clone ? "Garde du village" : "Chevalier")) ?? CharacterSpec.All[0];
                int n = id == Powers.Clone ? 1 : 2;
                for (int k = 0; k < n; k++)
                {
                    var side = rig.Head.right * (k == 0 ? -1.2f : 1.2f);
                    var feet = VoxelWorld.Instance.FeetAt(rig.transform.position + Flat(rig.Head.forward) * 2f + side, rig.transform.position.y, 3);
                    var a = RagdollEnemy.SpawnCharacter(spec, feet, rig.Head.eulerAngles.y);
                    if (a != null) a.Convert(Faction.Ally);
                    FX.Poof(feet + Vector3.up, Powers.All[id].Color, 30);
                }
                Sfx.Play("power/summon", rig.transform.position, 0.9f, 0.9f);
            }
            else if (id == Powers.InstantWall) { if (Aim(origin, dir, 60f, out var wh2)) BuildWall(wh2.point, Flat(dir)); }
            else if (id == Powers.PillarRise) StartCoroutine(Pillar(rig));
            else if (id == Powers.TntRain) { if (Aim(origin, dir, 160f, out var th2)) StartCoroutine(TntRainRun(th2.point)); }
            else if (id == Powers.Bridge) StartCoroutine(BuildBridge(rig.transform.position + Vector3.down * 0.5f, Flat(dir)));
        }

        static Vector3 Flat(Vector3 d) { d.y = 0f; return d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward; }

        static int AimMask => ~((1 << Layers.Player) | (1 << Layers.Hands) | (1 << Layers.Held) | (1 << Layers.UI));
        static bool Aim(Vector3 o, Vector3 d, float range, out RaycastHit hit) => Physics.Raycast(o, d, out hit, range, AimMask, QueryTriggerInteraction.Ignore);

        static RagdollEnemy EnemyAt(Vector3 o, Vector3 d)
        {
            if (Physics.SphereCast(o, 0.35f, d, out var h, 80f, AimMask, QueryTriggerInteraction.Ignore))
            {
                var part = h.collider.GetComponent<RagdollPart>();
                if (part != null) return part.Owner;
            }
            return null;
        }

        // ───────────────────────── Effets ─────────────────────────
        /// <summary>Dégâts et souffle dans une sphère (ennemis, animaux, objets). Le joueur n'est jamais touché.</summary>
        public static void Blast(Vector3 p, float radius, float damage, float push, Color c, bool breakBlocks = false)
        {
            var hits = Physics.OverlapSphere(p, radius, ~((1 << Layers.Player) | (1 << Layers.Hands) | (1 << Layers.UI)), QueryTriggerInteraction.Ignore);
            var done = new HashSet<Object>();
            foreach (var col in hits)
            {
                var part = col.GetComponent<RagdollPart>();
                if (part != null && part.Owner != null)
                {
                    if (done.Add(part.Owner)) { part.Owner.TakeHit(part, damage * Powers.StrengthMult, false, (part.transform.position - p).normalized * push * 6f, col.ClosestPoint(p)); if (Powers.Has(Powers.Vampire)) VRRig.Instance?.HealBy(damage * 0.15f); }
                    continue;
                }
                var an = col.GetComponentInParent<Animal>();
                if (an != null) { if (done.Add(an)) an.Hurt(damage, p); continue; }
                var rb = col.attachedRigidbody;
                if (rb != null && !rb.isKinematic && done.Add(rb)) rb.AddExplosionForce(push * Mathf.Clamp(rb.mass, 0.3f, 8f), p, radius * 1.5f, 0.4f, ForceMode.Impulse);
            }
            if (breakBlocks && VoxelWorld.Instance != null) VoxelWorld.Instance.Blast(p, radius * 0.6f);
            else if (Voxel.CityBuilder.Active) Voxel.CityBuilder.Damage(p, radius * 0.6f); // à Manhattan, tous les pouvoirs abîment les immeubles
            FX.Hit(p, c, 8);
        }

        void Cone(Vector3 o, Vector3 d, float range, float angle, float push, float damage, bool breakBlocks)
        {
            var hits = Physics.OverlapSphere(o, range, ~((1 << Layers.Player) | (1 << Layers.Hands) | (1 << Layers.UI) | (1 << Layers.World)), QueryTriggerInteraction.Ignore);
            var done = new HashSet<Object>();
            foreach (var col in hits)
            {
                var to = col.bounds.center - o;
                if (Vector3.Angle(d, to) > angle) continue;
                float k = 1f - to.magnitude / range;
                var part = col.GetComponent<RagdollPart>();
                if (part != null && part.Owner != null)
                {
                    if (!done.Add(part.Owner)) continue;
                    part.Owner.Push(to.normalized * push * (0.5f + k) + Vector3.up * Mathf.Abs(push) * 0.25f);
                    if (damage > 0f) part.Owner.TakeHit(part, damage * k * Powers.StrengthMult, false, to.normalized * Mathf.Abs(push), col.bounds.center);
                    if (push > 0f) part.Owner.Stun(1.2f);
                    continue;
                }
                var rb = col.attachedRigidbody;
                if (rb != null && !rb.isKinematic && done.Add(rb)) rb.AddForce(to.normalized * push * (0.5f + k) * Mathf.Clamp(rb.mass, 0.5f, 6f) + Vector3.up * Mathf.Abs(push) * 0.2f, ForceMode.Impulse);
            }
            if (breakBlocks && VoxelWorld.Instance != null)
                for (int i = 2; i < (int)range; i += 2) VoxelWorld.Instance.Blast(o + d * i, 1.1f);
            FX.Dust(o + d * 2f, new Color(0.85f, 0.85f, 1f), 25);
            Sfx.Play(push >= 0f ? "power/forcepush" : "power/forcepull", o, 0.9f, Random.Range(0.92f, 1.08f));
        }

        void Shockwave(Vector3 p, float radius, float push, bool breakBlocks)
        {
            var hits = Physics.OverlapSphere(p, radius, ~((1 << Layers.Player) | (1 << Layers.Hands) | (1 << Layers.UI) | (1 << Layers.World)), QueryTriggerInteraction.Ignore);
            var done = new HashSet<Object>();
            foreach (var col in hits)
            {
                var to = col.bounds.center - p; to.y = Mathf.Max(0.3f, to.y);
                float k = 1f - Mathf.Clamp01(to.magnitude / radius);
                var part = col.GetComponent<RagdollPart>();
                if (part != null && part.Owner != null) { if (done.Add(part.Owner)) { part.Owner.Push((to.normalized + Vector3.up) * push * k); part.Owner.TakeDamage(push * k * 0.8f, part, false); part.Owner.Stun(1.5f); } continue; }
                var rb = col.attachedRigidbody;
                if (rb != null && !rb.isKinematic && done.Add(rb)) rb.AddForce((to.normalized + Vector3.up) * push * k * Mathf.Clamp(rb.mass, 0.5f, 6f) * 0.5f, ForceMode.Impulse);
            }
            if (breakBlocks && VoxelWorld.Instance != null)
                for (int a = 0; a < 10; a++) VoxelWorld.Instance.Blast(p + Quaternion.Euler(0, a * 36f, 0) * Vector3.forward * radius * 0.6f + Vector3.down * 0.5f, 1.3f);
            FX.Dust(p, new Color(0.6f, 0.55f, 0.45f), 50);
        }

        static void FreezeAt(Vector3 p, float radius, float seconds)
        {
            foreach (var col in Physics.OverlapSphere(p, radius, ~((1 << Layers.Player) | (1 << Layers.Hands)), QueryTriggerInteraction.Ignore))
            {
                var part = col.GetComponent<RagdollPart>();
                if (part != null && part.Owner != null) part.Owner.Freeze(seconds);
            }
            var w = VoxelWorld.Instance;
            if (w == null) return;
            var ice = Blocks.Find("Glace");
            var c = VoxelWorld.ToBlock(p);
            for (int x = -2; x <= 2; x++) for (int y = -2; y <= 1; y++) for (int z = -2; z <= 2; z++)
            { var b = new Vector3Int(c.x + x, c.y + y, c.z + z); if (w.Get(b) == Block.Water) w.Set(b, ice); }
        }

        /// <summary>Projectile lumineux (trajectoire balayée chaque image, effet à l'impact).</summary>
        string _shotSound;
        float _nextHealSfx;

        void Shoot(Vector3 from, XRController c, float speed, float size, Color col, float gravity, System.Action<Vector3, Vector3, Collider> onHit, float stretch = 1f)
        {
            var rig = VRRig.Instance;
            var dir = rig.TrackingToWorld(c.PointerRotation) * Vector3.forward;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.transform.position = from + dir * 0.15f;
            go.transform.localScale = new Vector3(size, size, size * stretch) * 2f;
            go.transform.rotation = Quaternion.LookRotation(dir);
            go.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(col);
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.25f; tr.startWidth = size * 1.6f; tr.endWidth = 0f;
            tr.sharedMaterial = Mats.Beam(); tr.startColor = col; tr.endColor = new Color(col.r, col.g, col.b, 0f);
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var pr = go.AddComponent<PowerProjectile>();
            pr.Velocity = dir * speed; pr.Gravity = gravity; pr.OnHit = onHit; pr.Radius = size;
            Sfx.Play(_shotSound ?? "power/blast", from, _shotSound != null ? 0.6f : 0.4f, _shotSound != null ? Random.Range(0.92f, 1.1f) : Random.Range(1.2f, 1.5f));
        }

        System.Collections.IEnumerator Burst(PhysicsHand hand, Vector3 dir, int count, float gap, System.Action shot)
        {
            for (int i = 0; i < count; i++) { shot(); yield return new WaitForSeconds(gap); }
        }

        void Charge(int h, PhysicsHand hand, Color col, bool big)
        {
            _charge[h] = Mathf.Min(_charge[h] + Time.deltaTime / (big ? 3f : 1.5f), 1f);
            var o = _orb[h];
            o.gameObject.SetActive(true);
            var rig = VRRig.Instance;
            // Les deux mains jointes : la boule se forme entre elles
            var other = h == 0 ? rig.RightHand : rig.LeftHand;
            var pos = (hand.transform.position - other.transform.position).magnitude < 0.3f ? (hand.transform.position + other.transform.position) * 0.5f : hand.transform.position + hand.transform.forward * 0.1f;
            if (big) pos = hand.transform.position + Vector3.up * (0.4f + _charge[h] * 1.2f);
            o.position = pos;
            float s = big ? 0.2f + _charge[h] * 2.2f : 0.06f + _charge[h] * 0.22f;
            o.localScale = Vector3.one * s * (1f + Mathf.Sin(Time.time * 30f) * 0.06f);
            o.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(Color.Lerp(col, Color.white, 0.3f + Mathf.Sin(Time.time * 18f) * 0.2f));
            hand.Ctrl.Haptic(0.15f + _charge[h] * 0.4f, 0.02f);
            if (Time.time > _nextFire[h]) { _nextFire[h] = Time.time + 0.5f; Sfx.Play("power/charge", pos, 0.4f + _charge[h] * 0.4f, 0.8f + _charge[h] * 0.6f); }
        }

        System.Collections.IEnumerator Beam(VRRig rig, int h, float power)
        {
            var hand = h == 0 ? rig.LeftHand : rig.RightHand;
            var lr = _beam[h];
            Sfx.Play("power/beam", hand.transform.position, 1f, 1f);
            float t = 0f, dur = 0.6f + power * 1.4f, width = 0.25f + power * 0.7f;
            float nextDmg = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                var o = hand.transform.position;
                var d = rig.TrackingToWorld(hand.Ctrl.PointerRotation) * Vector3.forward;
                float len = 120f;
                if (Physics.SphereCast(o, width * 0.3f, d, out var hit, len, AimMask, QueryTriggerInteraction.Ignore)) len = hit.distance;
                lr.enabled = true; lr.SetPosition(0, o); lr.SetPosition(1, o + d * len);
                float w = width * (1f + Mathf.Sin(t * 40f) * 0.08f) * Mathf.Clamp01((dur - t) * 3f);
                lr.startWidth = w * 0.7f; lr.endWidth = w; lr.startColor = new Color(0.6f, 0.9f, 1f); lr.endColor = new Color(0.4f, 0.75f, 1f);
                if (Time.time > nextDmg)
                {
                    nextDmg = Time.time + 0.1f;
                    for (float s = 2f; s < len; s += 3f) Blast(o + d * s, width * 1.5f, 18f * power, 30f * power, new Color(0.5f, 0.85f, 1f));
                    if (len < 120f) { Blast(o + d * len, width * 3f, 40f * power, 50f * power, Color.white, true); FX.Explosion(o + d * len, width * 2f); }
                }
                hand.Ctrl.Haptic(0.9f, 0.03f);
                yield return null;
            }
            lr.enabled = false;
        }

        void SpiritBombRelease(PhysicsHand hand, Vector3 dir, float power)
        {
            var o = _orb[hand.IsLeft ? 0 : 1];
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.transform.position = o.position; go.transform.localScale = o.localScale;
            go.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(new Color(0.75f, 0.95f, 1f));
            var pr = go.AddComponent<PowerProjectile>();
            pr.Velocity = dir * 14f; pr.Radius = o.localScale.x * 0.5f;
            pr.OnHit = (p, n, c) => { Explosion.Detonate(p, 3f + power * 6f, 1.5f + power * 2f); Blast(p, 4f + power * 8f, 120f * power, 80f, Color.white); };
            Sfx.Play("power/spiritbomb", o.position, 1f, 1f);
        }

        void Continuous(VRRig rig, int h, int id, Vector3 o, Vector3 d)
        {
            var lr = _beam[h];
            float range = id == Powers.LaserEyes ? 80f : 9f;
            float len = range;
            if (Physics.Raycast(o, d, out var hit, range, AimMask, QueryTriggerInteraction.Ignore)) len = hit.distance;
            lr.enabled = true;
            lr.SetPosition(0, o); lr.SetPosition(1, o + d * len);
            if (id == Powers.LaserEyes) { lr.startWidth = 0.02f; lr.endWidth = 0.04f; lr.startColor = lr.endColor = new Color(1f, 0.15f, 0.1f); }
            else if (id == Powers.Flamethrower) { lr.startWidth = 0.08f; lr.endWidth = 1.2f; var f = new Color(1f, 0.45f + Random.value * 0.2f, 0.1f, 0.8f); lr.startColor = f; lr.endColor = new Color(1f, 0.2f, 0.05f, 0.2f); FX.Hit(o + d * len * Random.value, f, 2); }
            else { lr.startWidth = 0.08f; lr.endWidth = 1.1f; lr.startColor = new Color(0.8f, 0.95f, 1f, 0.8f); lr.endColor = new Color(0.7f, 0.9f, 1f, 0.15f); }
            if (Time.time < _nextFire[h] - 0.25f) return;
            var end = o + d * len;
            if (id == Powers.LaserEyes) { Blast(end, 0.5f, 6f, 2f, Color.red, true); }
            else if (id == Powers.Flamethrower) { for (float s = 1f; s <= len; s += 2f) Blast(o + d * s, 0.6f + s * 0.12f, 3f, 1f, new Color(1f, 0.5f, 0.1f)); }
            else { for (float s = 1f; s <= len; s += 2f) FreezeAt(o + d * s, 0.6f + s * 0.12f, 4f); }
        }

        void GrabAtDistance(VRRig rig, int h, Vector3 o, Vector3 d)
        {
            if (!Physics.SphereCast(o, 0.25f, d, out var hit, 60f, AimMask & ~(1 << Layers.World), QueryTriggerInteraction.Ignore)) return;
            var rb = hit.rigidbody;
            var part = hit.collider.GetComponent<RagdollPart>();
            if (part != null && part.Owner != null) { rb = part.Owner.ChestBody; part.Owner.Stun(3f); }
            if (rb == null || rb.isKinematic) return;
            _held[h] = rb;
            _heldDist[h] = Mathf.Clamp(hit.distance, 2f, 20f);
            Sfx.Play("power/grab", rb.position, 0.7f, 1f);
        }

        void ThrowBoulder(PhysicsHand hand, Vector3 dir)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Rocher";
            go.layer = Layers.Props;
            go.transform.position = hand.transform.position + dir * 1.2f + Vector3.up * 0.3f;
            go.transform.localScale = Vector3.one * Random.Range(0.8f, 1.3f);
            go.GetComponent<Renderer>().sharedMaterial = Mats.Lit(new Color(0.45f, 0.42f, 0.38f), 0.1f);
            var rb = go.AddComponent<Rigidbody>(); rb.mass = 60f; rb.linearVelocity = dir * 24f * Mathf.Sqrt(Powers.StrengthMult); rb.angularVelocity = Random.insideUnitSphere * 5f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var imp = go.AddComponent<ImpactDealer>(); imp.MinSpeed = 3f; imp.DamagePerSpeed = 6f;
            go.AddComponent<Grabbable>().DisplayName = "Rocher";
            go.AddComponent<AutoDestroy>().Init(40f);
            Sandbox.Register(go);
            FX.Dust(go.transform.position, new Color(0.5f, 0.45f, 0.4f), 20);
            Sfx.Play("power/boulder", go.transform.position, 1f, 1f);
        }

        void ChainLightning(PhysicsHand hand, Vector3 o, Vector3 d)
        {
            var pts = new List<Vector3> { hand.transform.position };
            var first = EnemyAt(o, d);
            Vector3 end = Aim(o, d, 80f, out var hh) ? hh.point : o + d * 40f;
            var hitList = new HashSet<RagdollEnemy>();
            var cur = first;
            for (int k = 0; k < 6 && cur != null; k++)
            {
                hitList.Add(cur);
                pts.Add(cur.Center);
                cur.TakeDamage(35f * Powers.StrengthMult, null, false);
                cur.Stun(1.5f);
                RagdollEnemy next = null; float best = 9f;
                foreach (var e in RagdollEnemy.All) if (e != null && e.Alive && !hitList.Contains(e)) { float dd = (e.Center - cur.Center).magnitude; if (dd < best) { best = dd; next = e; } }
                cur = next;
            }
            if (pts.Count == 1) { pts.Add(end); Blast(end, 1.5f, 25f, 8f, Color.cyan); }
            StartCoroutine(Bolt(pts.ToArray(), new Color(0.6f, 0.85f, 1f), 0.25f));
            Sfx.Play("power/zap", hand.transform.position, 1f, 0.9f);
        }

        System.Collections.IEnumerator Bolt(Vector3[] pts, Color c, float dur)
        {
            var g = new GameObject("Eclair");
            var lr = g.AddComponent<LineRenderer>();
            lr.sharedMaterial = Mats.Beam(); lr.startColor = lr.endColor = c; lr.startWidth = lr.endWidth = 0.06f;
            float t = 0f;
            while (t < dur)
            {
                var jag = new List<Vector3>();
                for (int i = 0; i + 1 < pts.Length; i++)
                    for (int s = 0; s < 8; s++) jag.Add(Vector3.Lerp(pts[i], pts[i + 1], s / 8f) + (s > 0 ? Random.insideUnitSphere * 0.25f : Vector3.zero));
                jag.Add(pts[pts.Length - 1]);
                lr.positionCount = jag.Count; lr.SetPositions(jag.ToArray());
                t += Time.deltaTime;
                yield return null;
            }
            Destroy(g);
        }

        System.Collections.IEnumerator Flash(int h, Vector3 a, Vector3 b, Color c, float w, float dur)
        {
            var lr = _beam[h];
            float t = 0f;
            while (t < dur) { lr.enabled = true; lr.SetPosition(0, a); lr.SetPosition(1, b); lr.startWidth = lr.endWidth = w; lr.startColor = lr.endColor = c; t += Time.deltaTime; yield return null; }
            lr.enabled = false;
        }

        System.Collections.IEnumerator Strike(Vector3 p)
        {
            var top = p + Vector3.up * 60f + Random.insideUnitSphere * 4f;
            StartCoroutine(Bolt(new[] { top, (top + p) * 0.5f + Random.insideUnitSphere * 3f, p }, new Color(0.85f, 0.9f, 1f), 0.35f));
            Sfx.Play("power/thunder", p, 1f, Random.Range(0.85f, 1.05f));
            FX.Explosion(p, 1.5f);
            Blast(p, 4f, 90f, 30f, Color.white, true);
            yield return null;
        }

        System.Collections.IEnumerator Meteors(Vector3 c)
        {
            for (int i = 0; i < 14; i++)
            {
                var target = c + new Vector3(Random.Range(-10f, 10f), 0f, Random.Range(-10f, 10f));
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(go.GetComponent<Collider>());
                go.transform.position = target + new Vector3(Random.Range(-20f, 20f), 70f, Random.Range(-20f, 20f));
                go.transform.localScale = Vector3.one * Random.Range(0.6f, 1.4f);
                go.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(new Color(1f, 0.45f, 0.1f));
                var tr = go.AddComponent<TrailRenderer>(); tr.time = 0.6f; tr.startWidth = 1f; tr.endWidth = 0f; tr.sharedMaterial = Mats.Beam(); tr.startColor = new Color(1f, 0.5f, 0.1f); tr.endColor = new Color(0.3f, 0.3f, 0.3f, 0f);
                var pr = go.AddComponent<PowerProjectile>();
                pr.Velocity = (target - go.transform.position).normalized * 45f; pr.Radius = 0.6f;
                pr.OnHit = (p, n, col) => Explosion.Detonate(p, 2.5f, 1f);
                Sfx.Play("power/meteor", target + Vector3.up * 25f, 1f, Random.Range(0.85f, 1.15f));
                yield return new WaitForSeconds(Random.Range(0.1f, 0.3f));
            }
        }

        System.Collections.IEnumerator TornadoRun(Vector3 start, Vector3 dir)
        {
            var root = new GameObject("Tornade");
            var ps = root.AddComponent<ParticleSystem>();
            var main = ps.main; main.startLifetime = 1.2f; main.startSpeed = 0f; main.startSize = 0.6f; main.maxParticles = 600; main.simulationSpace = ParticleSystemSimulationSpace.Local; main.startColor = new Color(0.75f, 0.75f, 0.72f, 0.5f);
            var em = ps.emission; em.rateOverTime = 300f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 25f; sh.radius = 0.5f; sh.rotation = new Vector3(-90f, 0f, 0f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.orbitalY = 6f; vel.y = 8f;
            root.GetComponent<ParticleSystemRenderer>().sharedMaterial = Mats.Fx(false, Mats.GlowTex, true, false, true);
            float t = 0f; var pos = start;
            Sfx.Play("power/tornado", start, 1f, 1f);
            while (t < 8f)
            {
                t += Time.deltaTime;
                pos += (dir * 3f + new Vector3(Mathf.Sin(t * 1.3f), 0f, Mathf.Cos(t * 0.9f)) * 1.5f) * Time.deltaTime;
                root.transform.position = pos;
                foreach (var col in Physics.OverlapSphere(pos + Vector3.up * 3f, 6f, ~((1 << Layers.Player) | (1 << Layers.Hands) | (1 << Layers.World)), QueryTriggerInteraction.Ignore))
                {
                    var rb = col.attachedRigidbody;
                    if (rb == null || rb.isKinematic) continue;
                    var to = rb.position - pos; to.y = 0f;
                    var swirl = Vector3.Cross(Vector3.up, to.normalized) * 12f - to.normalized * 4f + Vector3.up * 9f;
                    rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, swirl, 0.1f);
                    var part = col.GetComponent<RagdollPart>();
                    if (part != null && part.Owner != null && Random.value < 0.02f) part.Owner.Stun(1f);
                }
                yield return null;
            }
            em.rateOverTime = 0f;
            Destroy(root, 2f);
        }

        System.Collections.IEnumerator Levitate(Vector3 c, float radius, float seconds)
        {
            var list = new List<Rigidbody>();
            foreach (var col in Physics.OverlapSphere(c, radius, ~((1 << Layers.Player) | (1 << Layers.Hands) | (1 << Layers.World)), QueryTriggerInteraction.Ignore))
                if (col.attachedRigidbody != null && !col.attachedRigidbody.isKinematic && !list.Contains(col.attachedRigidbody)) list.Add(col.attachedRigidbody);
            foreach (var e in RagdollEnemy.All) if (e != null && (e.Center - c).magnitude < radius) e.Stun(seconds + 1f);
            Sfx.Play("power/levitate", c, 0.9f, 1f);
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                foreach (var rb in list) if (rb != null) { rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, Vector3.up * (t < 1.2f ? 3f : 0.2f) + Random.insideUnitSphere * 0.3f, 0.15f); rb.angularVelocity = Vector3.Lerp(rb.angularVelocity, Random.insideUnitSphere, 0.05f); }
                yield return null;
            }
        }

        System.Collections.IEnumerator BlackHoleRun(Vector3 c)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.transform.position = c;
            go.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(new Color(0.02f, 0f, 0.04f));
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(go.transform, false); ring.transform.localScale = new Vector3(2.6f, 0.01f, 2.6f);
            ring.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(new Color(0.6f, 0.3f, 1f));
            Sfx.Play("power/blackhole", c, 1f, 1f);
            float t = 0f;
            while (t < 6f)
            {
                t += Time.deltaTime;
                go.transform.localScale = Vector3.one * Mathf.Min(1.5f, t) * (1f + Mathf.Sin(t * 20f) * 0.05f);
                ring.transform.Rotate(0f, 400f * Time.deltaTime, 0f);
                foreach (var col in Physics.OverlapSphere(c, 18f, ~((1 << Layers.Player) | (1 << Layers.Hands) | (1 << Layers.World)), QueryTriggerInteraction.Ignore))
                {
                    var rb = col.attachedRigidbody;
                    if (rb == null || rb.isKinematic) continue;
                    var to = c - rb.position;
                    rb.AddForce(to.normalized * 60f / Mathf.Max(1f, to.magnitude * 0.3f) * rb.mass * Time.deltaTime * 4f, ForceMode.Impulse);
                }
                if (Random.value < 0.3f && VoxelWorld.Instance != null) VoxelWorld.Instance.Blast(c + Random.insideUnitSphere * 3f, 0.8f);
                yield return null;
            }
            Destroy(go);
            Explosion.Detonate(c, 6f, 2.5f);
        }

        void Resize(Vector3 o, Vector3 d, float factor, int h, Vector3 hp)
        {
            if (!Physics.SphereCast(o, 0.2f, d, out var hit, 60f, AimMask & ~(1 << Layers.World), QueryTriggerInteraction.Ignore)) return;
            var rb = hit.rigidbody;
            if (rb == null || hit.collider.GetComponent<RagdollPart>() != null) return;
            var t = rb.transform;
            var s = t.localScale * factor;
            if (s.x < 0.05f || s.x > 12f) return;
            t.localScale = s;
            rb.mass *= factor * factor * factor;
            StartCoroutine(Flash(h, hp, hit.point, new Color(0.4f, 1f, 0.5f), 0.03f, 0.2f));
            Sfx.Play(factor > 1f ? "power/grow" : "power/shrink", hit.point, 0.8f, 1f);
        }

        void BuildWall(Vector3 p, Vector3 dir)
        {
            var w = VoxelWorld.Instance; if (w == null) return;
            var stone = Blocks.Find("Pierre sculptée");
            var right = Vector3.Cross(Vector3.up, dir);
            for (int x = -3; x <= 3; x++)
                for (int y = 0; y < 4; y++)
                    w.Set(VoxelWorld.ToBlock(p + right * x + Vector3.up * (y + 0.5f)), stone);
            FX.Dust(p + Vector3.up, new Color(0.6f, 0.6f, 0.6f), 40);
            Sfx.Play("power/wall", p, 1f, 1f);
        }

        System.Collections.IEnumerator Pillar(VRRig rig)
        {
            var w = VoxelWorld.Instance; if (w == null) yield break;
            var stone = Blocks.Find("Pierre sculptée");
            var b = VoxelWorld.ToBlock(rig.transform.position);
            Sfx.Play("power/pillar", rig.transform.position, 1f, 1f);
            for (int i = 0; i < 12; i++)
            {
                w.Set(new Vector3Int(b.x, b.y + i, b.z), stone);
                rig.TeleportTo(new Vector3(b.x + 0.5f, b.y + i + 1.02f, b.z + 0.5f), null);
                if (i % 4 == 0) Sfx.Play("blocks/place_stone", rig.transform.position, 0.3f, 0.8f + i * 0.03f);
                yield return new WaitForSeconds(0.08f);
            }
        }

        System.Collections.IEnumerator TntRainRun(Vector3 c)
        {
            for (int i = 0; i < 10; i++)
            {
                var go = ItemFactory.Spawn(ItemKind.Tnt, c + new Vector3(Random.Range(-7f, 7f), 25f + i, Random.Range(-7f, 7f)), Random.rotation);
                var tnt = go != null ? go.GetComponent<TntItem>() : null;
                if (tnt != null) tnt.Prime(3f + Random.value);
                yield return new WaitForSeconds(0.15f);
            }
        }

        System.Collections.IEnumerator BuildBridge(Vector3 start, Vector3 dir)
        {
            var w = VoxelWorld.Instance; if (w == null) yield break;
            var glass = Blocks.Find("Verre bleu clair");
            var right = Vector3.Cross(Vector3.up, dir);
            Sfx.Play("power/bridge", start + dir * 4f, 1f, 1f);
            for (int i = 1; i < 40; i++)
            {
                for (int x = -1; x <= 1; x++) w.Set(VoxelWorld.ToBlock(start + dir * i + right * x), glass);
                if (i % 6 == 0) Sfx.Play("blocks/place_glass", start + dir * i, 0.25f, 1.2f);
                yield return new WaitForSeconds(0.03f);
            }
        }

        // ───────────────────────── Temps ─────────────────────────
        void StopTime(float seconds)
        {
            if (_timeStopUntil > Time.unscaledTime) { _timeStopUntil = Time.unscaledTime + seconds; return; }
            _timeStopUntil = Time.unscaledTime + seconds;
            _stopped.Clear(); _stoppedVel.Clear();
            foreach (var rb in FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
            {
                if (rb.isKinematic || rb.gameObject.layer == Layers.Hands || rb.gameObject.layer == Layers.Held || rb.gameObject.layer == Layers.Player) continue;
                _stopped.Add(rb); _stoppedVel.Add(rb.linearVelocity);
                rb.isKinematic = true;
            }
            foreach (var e in RagdollEnemy.All) if (e != null) e.Stun(seconds + 0.5f);
            Sfx.Play2D("power/timestop", 1f, 1f);
        }

        void TimeUpdate(VRRig rig)
        {
            if (_timeStopUntil > 0f && Time.unscaledTime > _timeStopUntil)
            {
                _timeStopUntil = 0f;
                for (int i = 0; i < _stopped.Count; i++) if (_stopped[i] != null) { _stopped[i].isKinematic = false; _stopped[i].linearVelocity = _stoppedVel[i]; }
                _stopped.Clear();
                Sfx.Play2D("power/timestop", 0.8f, 1.4f);
            }
            // Ralenti permanent ou sens d'araignée
            float target = UI.GameMenu.IsOpen && Settings.PauseInMenu ? 0f : Settings.TimeScale;
            if (Powers.Has(Powers.SlowMotion)) target *= 0.35f;
            if (_sense > 0f) { _sense -= Time.unscaledDeltaTime; target = Mathf.Min(target, 0.3f); }
            if (Powers.Has(Powers.SlowMotion) || _sense > 0f || _slowed)
            {
                Time.timeScale = target;
                Time.fixedDeltaTime = Mathf.Max(0.002f, target) / Mathf.Max(30f, EnvironmentController.DisplayHz);
                _slowed = Powers.Has(Powers.SlowMotion) || _sense > 0f;
                if (!_slowed) RestoreTime();
            }
        }
        bool _slowed;

        void RestoreTime()
        {
            Time.timeScale = UI.GameMenu.IsOpen && Settings.PauseInMenu ? 0f : Settings.TimeScale;
            Time.fixedDeltaTime = 1f / Mathf.Max(30f, EnvironmentController.DisplayHz);
            _slowed = false;
        }

        // ───────────────────────── Passifs ─────────────────────────
        float _nextPassive, _nextTrail;
        void Passives(VRRig rig)
        {
            float dt = Time.deltaTime;
            if (Powers.Has(Powers.Regeneration)) rig.HealBy(12f * dt);
            if (Powers.Has(Powers.NightVision)) { RenderSettings.ambientSkyColor = Color.Lerp(RenderSettings.ambientSkyColor, new Color(0.55f, 0.65f, 0.55f), 0.5f); RenderSettings.ambientEquatorColor = Color.Lerp(RenderSettings.ambientEquatorColor, new Color(0.5f, 0.6f, 0.5f), 0.5f); }
            // Traînée de feu
            if (Powers.Has(Powers.FireTrail) && rig.MoveAmount > 0.5f && Time.time > _nextTrail)
            {
                _nextTrail = Time.time + 0.08f;
                var p = rig.transform.position - Flat(rig.Head.forward) * 0.6f;
                FX.Hit(p + Vector3.up * 0.2f, new Color(1f, 0.5f, 0.1f), 3);
                Blast(p, 0.8f, 2f, 0.5f, new Color(1f, 0.5f, 0.1f));
            }
            // Bulle de protection
            if (Time.time < _shieldUntil)
            {
                if (_shield == null)
                {
                    var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Destroy(s.GetComponent<Collider>());
                    s.GetComponent<Renderer>().sharedMaterial = Mats.Transparent(new Color(0.4f, 0.7f, 1f, 0.18f));
                    _shield = s.transform; _shield.localScale = Vector3.one * 3.2f;
                }
                _shield.gameObject.SetActive(true);
                _shield.position = rig.Head.position + Vector3.down * 0.6f;
                foreach (var e in RagdollEnemy.All)
                    if (e != null && e.IsHostile && e.Alive && (e.Center - _shield.position).magnitude < 2f) { e.Push((e.Center - _shield.position).normalized * 30f + Vector3.up * 5f); e.Stun(1f); }
            }
            else if (_shield != null) _shield.gameObject.SetActive(false);

            if (Time.time < _nextPassive) return;
            _nextPassive = Time.time + 0.25f;
            // Aura de soin
            if (Powers.Has(Powers.HealAura))
            {
                rig.HealBy(3f);
                if (Time.time > _nextHealSfx) { _nextHealSfx = Time.time + 4f; Sfx.Play2D("power/heal", 0.35f, 1f); }
                foreach (var e in RagdollEnemy.All) if (e != null && e.Alive && !e.IsHostile && (e.Center - rig.Head.position).magnitude < 8f) e.HealBy(4f);
            }
            // Sens d'araignée : un ennemi qui attaque tout près
            if (Powers.Has(Powers.SpiderSense) && _sense <= 0f)
                foreach (var e in RagdollEnemy.All)
                    if (e != null && e.IsHostile && e.Alive && (e.Center - rig.Head.position).magnitude < 2.2f && e.Attacking) { _sense = 1.6f; Sfx.Play2D("power/sense", 0.6f, 1f); break; }
            // Aimant à objets
            if (Powers.Has(Powers.Magnet))
                foreach (var col in Physics.OverlapSphere(rig.Head.position, 7f, 1 << Layers.Props, QueryTriggerInteraction.Ignore))
                {
                    var rb = col.attachedRigidbody;
                    if (rb == null || rb.isKinematic) continue;
                    var to = rig.Head.position + rig.Head.forward * 0.8f - rb.position;
                    if (to.magnitude > 1f) rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, to.normalized * 6f, 0.3f);
                }
        }

        /// <summary>Coup de poing porté par une main : effets des poings explosifs / électriques / force.</summary>
        public static void OnPunch(RagdollPart part, Vector3 point, float damage)
        {
            if (part == null || part.Owner == null) return;
            if (Powers.Has(Powers.Vampire)) VRRig.Instance?.HealBy(damage * 0.2f);
            if (Powers.Has(Powers.ThunderFist)) { part.Owner.Stun(1.5f); FX.Sparks(point, 20); Sfx.Play("power/zap", point, 0.6f, 1.2f); }
            if (Powers.Has(Powers.ExplosivePunch) && damage > 12f) Explosion.Detonate(point, 1.6f, 0.6f);
        }
    }

    /// <summary>Projectile de pouvoir : avance en balayant sa trajectoire, déclenche son effet au premier obstacle.</summary>
    public sealed class PowerProjectile : MonoBehaviour
    {
        public Vector3 Velocity; public float Gravity, Radius = 0.1f, Life = 6f;
        public System.Action<Vector3, Vector3, Collider> OnHit;
        static int Mask => ~((1 << Layers.Player) | (1 << Layers.Hands) | (1 << Layers.Held) | (1 << Layers.UI));

        void Update()
        {
            float dt = Time.deltaTime;
            Life -= dt;
            Velocity += Physics.gravity * Gravity * dt;
            var step = Velocity * dt;
            if (Physics.SphereCast(transform.position, Radius, step.normalized, out var hit, step.magnitude, Mask, QueryTriggerInteraction.Ignore))
            {
                OnHit?.Invoke(hit.point, hit.normal, hit.collider);
                Destroy(gameObject);
                return;
            }
            transform.position += step;
            if (step.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(step);
            if (Life <= 0f) { OnHit?.Invoke(transform.position, -step.normalized, null); Destroy(gameObject); }
        }
    }
}
