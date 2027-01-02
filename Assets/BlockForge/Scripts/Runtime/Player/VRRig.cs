using System.Collections.Generic;
using BlockForge.UI;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Player
{
    /// <summary>
    /// Corps du joueur en VR : casque suivi à l'échelle de la pièce, déplacement au joystick (gauche), rotation par crans (droit),
    /// saut (A), saut automatique sur une marche d'un bloc, escalade avec les mains, santé / dégâts / réapparition.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class VRRig : MonoBehaviour
    {
        public static VRRig Instance { get; private set; }

        public Transform Head { get; private set; }
        public Camera Cam { get; private set; }
        public PhysicsHand LeftHand, RightHand;
        public float Health { get; private set; } = 100f;
        /// <summary>Vie maximale : 100, plus 10 par cœur ancien trouvé dans les temples.</summary>
        public static float MaxHealth => 100f + Cosmos.AncientTemple.Hearts * 10f;
        public bool Grounded => _cc.isGrounded;
        /// <summary>Vitesse de déplacement du joueur (marche, course, saut).</summary>
        public Vector3 Velocity => _cc != null && Time.frameCount - _tpFrame > 1 ? _cc.velocity : Vector3.zero;   // (un déplacement instantané n'est pas une vitesse)
        int _tpFrame = -9;
        public bool InWater { get; private set; }
        float _swimTimer;
        Vector3 _swimVel;          // élan donné par les brasses (bras)
        float _strokeL, _strokeR;  // anti-répétition des sons de brasse
        public Vector3 SwimVelocity => _swimVel;
        public bool HeadUnderwater { get; private set; }
        Material _waterMat;

        const float Gravity = 22f, JumpSpeed = 7.4f;

        CharacterController _cc;
        float _vy, _airTime, _landSpeed;
        int _airJumps;
        Vector3 _overrideVel;
        bool _wasOverride;
        public float VerticalSpeed => _vy;
        public CharacterController Controller => _cc;
        /// <summary>Élan donné au joueur (pouvoirs, explosions…).</summary>
        public delegate bool MoveOverride(VRRig rig, float dt, out Vector3 vel);
        /// <summary>Déplacements imposés par un objet (grappin…).</summary>
        public static event MoveOverride ExternalMove;
        /// <summary>Ce qui a déplacé le joueur à la dernière image (diagnostic des vérifications automatiques).</summary>
        public static string Branch = "";
        public void Launch(Vector3 v) { _vy = v.y; _knock = new Vector3(v.x, 0f, v.z); }
        Vector3 _knock;
        /// <summary>Rotation fluide imposée (pilotage du vaisseau).</summary>
        public static bool NoSnap;
        bool _snapReady = true;
        bool _sprint;
        float _lastHurt = -10f;
        float _stepTimer;
        Material _flashMat;
        float _flash;
        readonly List<PhysicsHand> _climbers = new List<PhysicsHand>();
        Vector3 _climbVelocity;

        public static VRRig Create(Vector3 spawn)
        {
            var go = new GameObject("XR Rig");
            go.layer = Layers.Player;
            go.transform.position = spawn;
            var cc = go.AddComponent<CharacterController>();
            cc.radius = 0.22f;
            cc.height = 1.7f;
            cc.center = new Vector3(0, 0.85f, 0);
            cc.stepOffset = 0.45f;
            cc.slopeLimit = 50f;
            cc.skinWidth = 0.03f;
            cc.minMoveDistance = 0f;
            var rig = go.AddComponent<VRRig>();
            rig._cc = cc;
            Instance = rig;

            var head = new GameObject("Head");
            head.tag = "MainCamera";
            head.transform.SetParent(go.transform, false);
            head.transform.localPosition = new Vector3(0, 1.65f, 0);
            var cam = head.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 180f;
            cam.clearFlags = CameraClearFlags.Skybox;
            head.AddComponent<AudioListener>();
            rig.Head = head.transform;
            rig.Cam = cam;

            // Zone de la tête : reçoit les coups des ennemis (déclencheur)
            var hb = new GameObject("HeadHitbox");
            hb.layer = Layers.Player;
            hb.transform.SetParent(head.transform, false);
            var sc = hb.AddComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = 0.28f;
            sc.center = new Vector3(0, -0.15f, 0);
            var hrb = hb.AddComponent<Rigidbody>();
            hrb.isKinematic = true;
            hb.AddComponent<HeadHitbox>();

            // Voile rouge quand on prend un coup
            var flash = GameObject.CreatePrimitive(PrimitiveType.Quad);
            DestroyImmediate(flash.GetComponent<Collider>());
            flash.name = "HurtFlash";
            flash.transform.SetParent(head.transform, false);
            flash.transform.localPosition = new Vector3(0, 0, 0.08f);
            flash.transform.localScale = new Vector3(0.6f, 0.6f, 1f);
            rig._flashMat = Mats.Transparent(new Color(0.8f, 0f, 0f, 0f));
            var fr = flash.GetComponent<Renderer>();
            fr.sharedMaterial = rig._flashMat;
            fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Teinte bleue sous l'eau
            var uw = GameObject.CreatePrimitive(PrimitiveType.Quad);
            DestroyImmediate(uw.GetComponent<Collider>());
            uw.name = "Underwater";
            uw.transform.SetParent(head.transform, false);
            uw.transform.localPosition = new Vector3(0, 0, 0.07f);
            uw.transform.localScale = new Vector3(0.6f, 0.6f, 1f);
            rig._waterMat = Mats.Transparent(new Color(0.1f, 0.3f, 0.6f, 0f));
            var ur = uw.GetComponent<Renderer>();
            ur.sharedMaterial = rig._waterMat;
            ur.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            rig.LeftHand = PhysicsHand.Create(rig, true);
            rig.RightHand = PhysicsHand.Create(rig, false);
            Application.onBeforeRender += rig.OnBeforeRender;
            return rig;
        }

        void OnDestroy() => Application.onBeforeRender -= OnBeforeRender;

        /// <summary>Position d'une pose de l'espace de suivi (casque/manettes) dans le monde.</summary>
        public Vector3 TrackingToWorld(Vector3 local) => transform.TransformPoint(local + Vector3.up * TotalYOffset);
        float TotalYOffset => _yOffset + Settings.HeightOffset + (Settings.Seated ? 0.5f : 0f);
        public Quaternion TrackingToWorld(Quaternion local) => transform.rotation * local;

        // Si le casque ne donne pas l'origine « sol » (tête près de 0 m), on ajoute une hauteur debout par défaut.
        float _yOffset;
        float _lowHeadTime;

        void OnBeforeRender()
        {
            XRInput.PollHead();
            ApplyHead();
        }

        /// <summary>Une invite « A : … » est affichée tout près : A sert à cette action, pas à sauter.</summary>
        public static bool ActionNear => Time.frameCount - _actionFrame <= 2;
        static int _actionFrame = -10;
        public static void OfferAction() => _actionFrame = Time.frameCount;

        /// <summary>Dans l'eau ou non, à chaque image (en nageant, en volant, en grimpant).</summary>
        void UpdateWater()
        {
            var world = VoxelWorld.Instance;
            bool wasIn = InWater;
            var feet = new Vector3(Head.position.x, transform.position.y + 0.5f, Head.position.z);
            InWater = world != null && world.IsWater(feet);
            HeadUnderwater = world != null && world.IsWater(Head.position + Vector3.up * 0.05f);
            _waterMat.SetColor("_BaseColor", new Color(0.05f, 0.26f, 0.3f, HeadUnderwater ? 0.3f : 0f));
            if (InWater != wasIn && (_wasOverride || Mathf.Abs(_vy) > 1f)) { Sfx.Play(Sfx.Splash, feet, 0.8f, Random.Range(0.8f, 1.1f)); FX.Splash(feet); }
        }

        void ApplyHead()
        {
            if (!XRInput.HeadTracked) return;
            Head.localPosition = XRInput.HeadPosition + Vector3.up * TotalYOffset;
            Head.localRotation = XRInput.HeadRotation;
        }

        void CheckFloorOrigin()
        {
            if (!XRInput.HeadTracked) return;
            if (XRInput.HeadPosition.y < 0.45f) _lowHeadTime += Time.deltaTime; else { _lowHeadTime = 0f; if (XRInput.HeadPosition.y > 1f) _yOffset = 0f; }
            if (_lowHeadTime > 2f) _yOffset = 1.6f;
        }

        void Update()
        {
            XRInput.Poll();
            CheckFloorOrigin();
            ApplyHead();
            float dt = Time.deltaTime;
            var L = XRInput.Left; var R = XRInput.Right;

            // Capsule qui suit la tête (taille et position dans la pièce)
            var hl = Head.localPosition;
            float h = Mathf.Clamp(hl.y + 0.1f, 0.7f, 2.2f);
            _cc.height = h;
            _cc.center = new Vector3(hl.x, h * 0.5f + _cc.skinWidth, hl.z);

            // Rotation par crans (joystick droit)
            float sx = R.Stick.x;
            _turning = 0f;
            if (Settings.SmoothTurn || NoSnap)
            {
                if (Mathf.Abs(sx) > 0.2f)
                {
                    float a = sx * Settings.TurnSpeed * Time.unscaledDeltaTime;
                    RotateAroundHead(a);
                    _turning = Mathf.Abs(sx);
                }
            }
            else if (_snapReady && Mathf.Abs(sx) > 0.7f)
            {
                _snapReady = false;
                RotateAroundHead(Mathf.Sign(sx) * Settings.SnapAngle);
                LeftHand.Teleport(); RightHand.Teleport();
            }
            else if (Mathf.Abs(sx) < 0.35f) _snapReady = true;

            UpdateWater();

            // Escalade
            _climbers.Clear();
            if (LeftHand.Climbing) _climbers.Add(LeftHand);
            if (RightHand.Climbing) _climbers.Add(RightHand);
            Vector3 move;
            if (_climbers.Count > 0)
            {
                var delta = Vector3.zero;
                foreach (var c in _climbers) delta += c.ConsumeClimbDelta();
                delta /= _climbers.Count;
                // Saut depuis la paroi (A), avec une ou deux mains agrippées : on lâche et on bondit
                // vers le haut en s'écartant de la prise, plus l'élan du dernier mouvement de bras.
                if (R.PrimaryDown && !GameMenu.AnyOpen)
                {
                    var anchor = Vector3.zero;
                    foreach (var c in _climbers) anchor += c.transform.position;
                    anchor /= _climbers.Count;
                    var away = Head.position - anchor; away.y = 0f;
                    away = away.sqrMagnitude > 1e-4f ? away.normalized : -Head.forward;
                    var arm = Vector3.ClampMagnitude(_climbVelocity, 6f);
                    foreach (var c in _climbers) c.ReleaseAll();
                    _climbers.Clear();
                    float jump = JumpSpeed * Mathf.Sqrt(Mathf.Max(0.05f, Settings.JumpPower * Settings.Gravity)) * Powers.JumpMult;
                    _vy = Mathf.Max(jump * 1.15f, arm.y + jump * 0.8f);
                    _knock = away * 3.2f + new Vector3(arm.x, 0f, arm.z) * 0.6f;
                    _climbVelocity = Vector3.zero;
                    _airTime = 0.3f;
                    Sfx.Play("world/land", transform.position, 0.35f, 1.3f);
                    _cc.Move((_knock + Vector3.up * _vy) * dt);
                    AfterMove();
                    return;
                }
                Branch = "escalade"; _vy = 0f; _knock = Vector3.zero;
                _climbVelocity = Vector3.Lerp(_climbVelocity, delta / Mathf.Max(dt, 1e-4f), 0.5f);
                _cc.Move(delta);
                AfterMove();
                return;
            }
            // Gadgets (grappin…) qui tirent le joueur
            if (ExternalMove != null)
                foreach (MoveOverride f in ExternalMove.GetInvocationList())
                    if (f(this, dt, out var gv))
                    {
                        Branch = f.Method.DeclaringType.Name; _vy = 0f; _knock = Vector3.zero; _overrideVel = gv; _wasOverride = true;
                        _cc.Move(gv * dt);
                        AfterMove();
                        return;
                    }
            // Pouvoirs : vol, balancement à la toile… (le pouvoir gère tout le déplacement)
            if (PowerSystem.Instance != null && PowerSystem.Instance.MovementOverride(this, L.Stick, dt, out var pv))
            {
                Branch = "vol"; _vy = 0f; _knock = Vector3.zero; _overrideVel = pv; _wasOverride = true;
                _cc.Move(pv * dt);
                AfterMove();
                return;
            }
            Branch = "marche"; if (_wasOverride) { _wasOverride = false; _vy = _overrideVel.y; _knock = new Vector3(_overrideVel.x, 0f, _overrideVel.z); }
            if (_climbVelocity.sqrMagnitude > 0.01f)
            {
                // On lâche la paroi : on garde l'élan (se propulser vers le haut, sauter de paroi en paroi)
                var v = Vector3.ClampMagnitude(_climbVelocity, 9f);
                _vy = Mathf.Max(_vy, v.y);
                _knock += new Vector3(v.x, 0, v.z);
                _climbVelocity = Vector3.zero;
            }

            // Déplacement (joystick gauche, direction du regard)
            var stick = L.Stick;
            if (L.StickClickDown) _sprint = !_sprint;
            if (stick.sqrMagnitude < 0.02f) _sprint = false;
            var fwd = Settings.HeadRelativeMove ? Head.forward : TrackingToWorld(L.Rotation) * Vector3.forward;
            fwd.y = 0; fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : transform.forward;
            var right = Vector3.Cross(Vector3.up, fwd);
            move = (fwd * stick.y + right * stick.x) * Settings.MoveSpeed * (_sprint ? Settings.SprintMult : 1f) * Powers.SpeedMult;
            if (GameMenu.AnyOpen) move = Vector3.zero;
            MoveAmount = move.magnitude / Mathf.Max(0.1f, Settings.MoveSpeed);

            // Eau : nage (A = remonter), chute très lente, déplacements ralentis
            var world = VoxelWorld.Instance;
            if (InWater && Powers.Has(Powers.WaterWalk))
            {
                // Marche sur l'eau : la surface porte comme un sol
                InWater = false;
                if (_vy < 0f) _vy = 0f;
                if (world != null && world.IsWater(transform.position + Vector3.up * 0.05f)) _cc.Move(Vector3.up * 4f * dt);
                if (R.PrimaryDown && !GameMenu.AnyOpen && !ActionNear) _vy = JumpSpeed * Powers.JumpMult;
            }
            if (InWater)
            {
                move *= Powers.Has(Powers.AquaticId) ? 1.6f : 0.6f;
                if (Powers.Has(Powers.AquaticId)) { var swim = Head.forward * L.Stick.y * 5f; _cc.Move(new Vector3(0f, swim.y, 0f) * dt); }
                // Nage avec les bras : chaque main qui pousse l'eau propulse le corps dans le sens opposé (brasse, crawl, plongée)
                ArmStroke(L, ref _strokeL, dt);
                ArmStroke(R, ref _strokeR, dt);
                _swimVel *= Mathf.Exp(-1.7f * dt);                          // résistance de l'eau
                if (_swimVel.magnitude > 3.2f) _swimVel = _swimVel.normalized * 3.2f;
                // Flottaison : le corps remonte doucement jusqu'à avoir la tête hors de l'eau, sinon coule lentement
                bool chestIn = world.IsWater(Head.position + Vector3.down * 0.35f);
                float target = chestIn ? (HeadUnderwater ? 0.35f : 0.15f) : -0.6f;
                if (Mathf.Abs(_swimVel.y) > 0.4f) target = 0f;               // on contrôle soi-même la profondeur
                _vy = Mathf.MoveTowards(_vy, target, Gravity * 0.2f * dt);
                if (R.Primary && !GameMenu.AnyOpen) _vy = Mathf.MoveTowards(_vy, 3.2f, 14f * dt);
                move += _swimVel;
                _swimTimer -= dt * (move.sqrMagnitude > 0.3f || R.Primary ? 1f : 0f);
                if (_swimTimer <= 0f) { _swimTimer = 0.9f; Sfx.Play("world/swim", transform.position + Vector3.up * 0.8f, 0.45f, Random.Range(0.9f, 1.1f)); }
                // Sortir de l'eau en nageant contre un bord
                if (R.Primary && (_cc.collisionFlags & CollisionFlags.Sides) != 0) _vy = 5f;
                _knock = Vector3.MoveTowards(_knock, Vector3.zero, 6f * dt);
                _cc.Move((move + _knock + Vector3.up * _vy) * dt);
                AfterMove();
                return;
            }

            if (_swimVel.sqrMagnitude > 0.01f) { _vy = Mathf.Max(_vy, _swimVel.y * 0.8f); _swimVel = Vector3.zero; }   // élan conservé en sortant de l'eau

            // Saut (A) et saut automatique sur une marche
            if (_cc.isGrounded)
            {
                if (_vy < 0f) _vy = -2f;
                // Sol spécial : plateforme mobile (elle nous emporte), trampoline, verre fragile
                if (Physics.Raycast(transform.position + Vector3.up * 0.2f, Vector3.down, out var gh, 0.45f, Layers.WorldMask, QueryTriggerInteraction.Ignore))
                {
                    var mp = gh.collider.GetComponentInParent<MovingPlatform>();
                    if (mp != null) { _cc.Move(mp.Carry(transform.position, dt)); if (mp.YawRate != 0f) RotateAroundHead(mp.YawRate * dt); }
                    var pad = gh.collider.GetComponent<JumpPad>();
                    if (pad != null) { _vy = Mathf.Sqrt(2f * Gravity * Settings.Gravity * pad.Height); pad.Bounce(); }
                    var frag = gh.collider.GetComponent<FragileBlock>();
                    if (frag != null) frag.Touch();
                }
                float jump = JumpSpeed * Mathf.Sqrt(Mathf.Max(0.05f, Settings.JumpPower * Settings.Gravity)) * Powers.JumpMult;
                if (_airTime > 0.25f) PowerSystem.Instance?.OnLand(this, _landSpeed);
                if (_airTime > 0.45f && _landSpeed > 5f) Sfx.Play("world/land", transform.position, Mathf.Clamp01(_landSpeed / 14f), Random.Range(0.9f, 1.1f));
                _airTime = 0f; _airJumps = 0;
                if (R.PrimaryDown && !GameMenu.AnyOpen && !ActionNear) _vy = jump;
                else if (Settings.AutoJump && move.sqrMagnitude > 0.5f && StepAhead(move)) _vy = Mathf.Max(jump * 0.82f, JumpSpeed * 0.82f * Mathf.Sqrt(Settings.Gravity));
                if (move.sqrMagnitude > 0.5f)
                {
                    _stepTimer -= dt * (_sprint ? 1.6f : 1f);
                    if (_stepTimer <= 0f) { _stepTimer = 0.42f; if (Settings.Footsteps) { var wv = VoxelWorld.Instance; var under = wv != null ? wv.Get(VoxelWorld.ToBlock(transform.position + Vector3.down * 0.3f)) : Block.Grass; Sfx.Footstep(under, InWater, transform.position, _sprint ? 0.5f : 0.35f); } }
                }
            }
            else
            {
                // En l'air : double saut, planeur
                _airTime += dt; _landSpeed = Mathf.Max(_landSpeed * 0.98f, -_vy);
                if (R.PrimaryDown && !GameMenu.AnyOpen && !ActionNear && _airJumps < Powers.AirJumps) { _airJumps++; _vy = JumpSpeed * Powers.JumpMult; FX.Poof(transform.position, new Color(0.8f, 0.9f, 1f), 10); Sfx.Play("power/whoosh", transform.position, 0.5f, 1.3f); }
                if (Powers.Has(Powers.Glide) && R.Primary && _vy < -2.2f) _vy = Mathf.Lerp(_vy, -2.2f, 0.25f);
            }
            if (_cc.isGrounded) _landSpeed = 0f;
            _vy -= Gravity * Settings.Gravity * Powers.GravityMult * Cosmos.SpaceTravel.GravityFactor * dt;
            _knock = Vector3.MoveTowards(_knock, Vector3.zero, (_cc.isGrounded ? 18f : 3f) * dt);
            _cc.Move((move + _knock + Vector3.up * _vy) * dt);
            if ((_cc.collisionFlags & CollisionFlags.Above) != 0 && _vy > 0f) _vy = 0f;
            AfterMove();
        }

        float _nextBodyPush;

        /// <summary>
        /// Le corps du joueur pousse ce qu'il touche en marchant : objets libres, PNJ (qui chancellent et reculent),
        /// animaux (qui s'écartent). La poussée dépend de la vitesse du joueur.
        /// </summary>
        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var rb = hit.rigidbody;
            if (rb == null || rb.isKinematic) return;
            var v = _cc.velocity; v.y = 0f;
            float sp = v.magnitude;
            if (sp < 0.3f || Vector3.Dot(hit.moveDirection, v.normalized) < 0.2f) return;
            var dir = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z).normalized;
            var part = rb.GetComponent<Enemies.RagdollPart>();
            if (part != null && part.Owner != null)
            {
                if (Time.time < _nextBodyPush) return;
                _nextBodyPush = Time.time + 0.25f;
                part.Owner.Push(dir * (25f + sp * 30f));
                return;
            }
            float massK = Mathf.Clamp(80f / Mathf.Max(1f, rb.mass), 0.05f, 1f);
            rb.AddForceAtPosition(dir * sp * 2.2f * massK, hit.point, ForceMode.VelocityChange);
        }

        /// <summary>Brasse : une main rapide sous l'eau pousse l'eau vers l'arrière → le corps avance vers l'avant.</summary>
        void ArmStroke(XRController c, ref float cooldown, float dt)
        {
            cooldown -= dt;
            if (GameMenu.AnyOpen) return;
            var handWorld = transform.TransformPoint(c.Position);
            var w = VoxelWorld.Instance;
            if (w == null || !w.IsWater(handWorld)) return;                  // la main doit être dans l'eau
            var v = transform.TransformVector(c.Velocity);
            float sp = v.magnitude;
            if (sp < 0.55f) return;
            // main ouverte (pas de gâchette) = plus de surface → plus de poussée
            float palm = c.Grip > 0.6f ? 0.55f : 1f;
            _swimVel -= v * (2.4f * palm * Mathf.Clamp01((sp - 0.55f) / 1.2f) * dt * 2.6f);
            if (cooldown <= 0f && sp > 1.3f)
            {
                cooldown = 0.45f;
                c.Haptic(0.18f, 0.04f);
                Sfx.Play("world/swim", handWorld, Mathf.Clamp01(sp * 0.25f), Random.Range(0.9f, 1.15f));
                if (!HeadUnderwater && Random.value < 0.5f) FX.Splash(handWorld + Vector3.up * 0.1f);
            }
        }

        /// <summary>Déplacement très rapide (vol, chute, espace) : les mains et ce qu'elles tiennent sont emportés avec le corps.</summary>
        public bool Carrying { get; private set; }
        public Vector3 CarryVelocity { get; private set; }
        Vector3 _prevPos; bool _prevOk;
        void CarryHands(float dt)
        {
            var d = transform.position - _prevPos; _prevPos = transform.position; if (!_prevOk || dt < 1e-5f) { _prevOk = true; return; }
            var v = d / dt; bool fast = v.sqrMagnitude > (Carrying ? 64f : 169f) && _climbers.Count == 0;
            if (fast != Carrying) { LeftHand.ShiftVelocity(fast ? -v : CarryVelocity); RightHand.ShiftVelocity(fast ? -v : CarryVelocity); Carrying = fast; }
            CarryVelocity = v; if (fast) { LeftHand.Carry(d); RightHand.Carry(d); }
        }

        void AfterMove()
        {
            float dt = Time.deltaTime; CarryHands(dt);
            // Chute hors du monde
            if (transform.position.y < -12f && !Cosmos.SpaceTravel.Busy && (transform.position - VoxelWorld.PlanetCenter).magnitude < VoxelWorld.PlanetRadius - 20f) Respawn();

            // Régénération
            if (Time.time - _lastHurt > 4f && Health < _maxHp) Health = Mathf.Min(_maxHp, Health + 4f * dt);
            if (Time.time > _nextMax) { _nextMax = Time.time + 1f; _maxHp = MaxHealth; }
            if (_flash > 0f)
            {
                _flash = Mathf.Max(0f, _flash - dt * 1.5f);
                _flashMat.SetColor("_BaseColor", new Color(0.8f, 0f, 0f, _flash * 0.55f));
            }

        }

        /// <summary>0 = immobile, 1 = vitesse de marche (pour la vignette de confort).</summary>
        public float MoveAmount { get; private set; }
        public float TurnAmount => _turning;
        float _turning;

        float _maxHp = 100f, _nextMax;
        public void Heal() { _maxHp = MaxHealth; Health = _maxHp; _flash = 0f; }
        /// <summary>Rend un peu de vie (nourriture).</summary>
        public void HealBy(float amount) { Health = Mathf.Min(_maxHp, Health + Mathf.Max(0f, amount)); }

        bool StepAhead(Vector3 move)
        {
            var w = VoxelWorld.Instance;
            if (w == null) return false;
            var feet = Head.position; feet.y = transform.position.y + 0.1f;
            var ahead = feet + move.normalized * 0.55f;
            var b = VoxelWorld.ToBlock(ahead);
            if (!w.IsSolid(b)) return false;
            if (w.IsSolid(b + Vector3Int.up) || w.IsSolid(b + Vector3Int.up * 2)) return false;
            var headBlock = VoxelWorld.ToBlock(new Vector3(feet.x, transform.position.y + 2.2f, feet.z));
            return !w.IsSolid(headBlock);
        }

        public void Damage(float amount)
        {
            if (amount <= 0f || Settings.Invincible || Powers.Has(Powers.InvincibleId) || Powers.LiveInvincible) return;
            amount *= Inventory.DamageFactor * Powers.DamageTaken; // armure portée, peau d'acier
            Health -= amount;
            _lastHurt = Time.time;
            _flash = Mathf.Clamp01(_flash + amount / 30f);
            Sfx.Play(Sfx.Hurt, Head.position, 0.8f, Random.Range(0.9f, 1.1f));
            XRInput.Left.Haptic(0.8f, 0.15f); XRInput.Right.Haptic(0.8f, 0.15f);
            if (amount > 16f && Health > 0f) ArenaCrowd.Gasp();
            if (Health <= 0f) { Stats.Deaths++; ArenaCrowd.Boo(); Respawn(); }
        }

        public void Knockback(Vector3 v)
        {
            _knock += new Vector3(v.x, 0, v.z);
            _vy = Mathf.Max(_vy, v.y);
        }

        /// <summary>
        /// Déplace le corps d'un coup. Le CharacterController doit être coupé pendant le déplacement,
        /// sinon il remet le joueur à son ancienne position.
        /// </summary>
        public void TeleportTo(Vector3 position, Quaternion? rotation = null)
        {
            _cc.enabled = false;
            transform.position = position;
            if (rotation.HasValue) transform.rotation = rotation.Value;
            _cc.enabled = true;
            Physics.SyncTransforms();
            LeftHand.Teleport(); RightHand.Teleport(); _prevOk = false; Carrying = false; CarryVelocity = Vector3.zero; _tpFrame = Time.frameCount;
            _vy = 0f; _knock = Vector3.zero; _landSpeed = 0f; _airTime = 0f;   // une chute en cours s'arrête là : pas de dégâts à l'arrivée
        }

        /// <summary>Fait tourner le joueur sur lui-même (guidon de la moto volante).</summary>
        public void TurnBy(float angle) { if (Mathf.Abs(angle) > 1e-4f) RotateAroundHead(angle); }

        void RotateAroundHead(float angle)
        {
            var pivot = Head.position;
            _cc.enabled = false;
            transform.RotateAround(pivot, Vector3.up, angle);
            _cc.enabled = true;
            Physics.SyncTransforms();
        }

        public void Respawn()
        {
            Cosmos.Ship.Eject(); Cosmos.Speeder.Eject();
            _maxHp = MaxHealth; Health = _maxHp;
            _vy = 0f; _knock = Vector3.zero;
            LeftHand.ReleaseAll(); RightHand.ReleaseAll();
            var p = VoxelWorld.Instance.SpawnPoint();
            var hl = Head.localPosition; hl.y = 0;
            TeleportTo(p - transform.rotation * hl);
            _flash = 1f;
        }
    }

    /// <summary>Zone de la tête : les mains / armes des ennemis qui la touchent blessent le joueur.</summary>
    public sealed class HeadHitbox : MonoBehaviour
    {
        void OnTriggerEnter(Collider other)
        {
            var arrow = other.GetComponentInParent<Items.Arrow>();
            if (arrow != null) { arrow.HitPlayer(); return; }
            var orb = other.GetComponentInParent<Items.MagicOrb>();
            if (orb != null) { orb.HitPlayer(); return; }
            var part = other.GetComponentInParent<Enemies.RagdollPart>();
            if (part == null || part.Owner == null) return;
            part.Owner.OnTouchPlayer(part);
        }
    }
}
