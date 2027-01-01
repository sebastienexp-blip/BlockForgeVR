using System.Collections.Generic;
using BlockForge.Enemies;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Items
{
    /// <summary>Petite aide commune aux gadgets : qui tient l'objet, et corde dessinée.</summary>
    static class GadgetUtil
    {
        public static PhysicsHand Holder(Rigidbody rb)
        {
            var rig = VRRig.Instance;
            if (rig == null || rb == null) return null;
            if (rig.RightHand != null && rig.RightHand.Held == rb) return rig.RightHand;
            if (rig.LeftHand != null && rig.LeftHand.Held == rb) return rig.LeftHand;
            return null;
        }

        public static LineRenderer Rope(Transform parent, Color c, float width)
        {
            var go = new GameObject("Corde");
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.widthMultiplier = width;
            lr.numCapVertices = 2;
            lr.sharedMaterial = Mats.Unlit(c);
            lr.positionCount = 2;
            lr.enabled = false;
            return lr;
        }

        public static int HitMask => ~((1 << Layers.Player) | (1 << Layers.Hands) | (1 << Layers.Held) | (1 << Layers.UI) | (1 << Layers.Debris));
    }

    /// <summary>
    /// Grappin : gâchette = tire un crochet (45 m). S'il s'accroche à un bloc, le joueur est tiré vers lui tant que
    /// la gâchette reste appuyée (on se balance en lâchant). S'il touche un PNJ, un animal ou un objet, c'est lui qui vient à nous.
    /// </summary>
    public sealed class GrapplingHook : MonoBehaviour, IUsable
    {
        const float Range = 45f, PullSpeed = 17f;
        Rigidbody _rb;
        LineRenderer _rope;
        bool _hooked;
        Vector3 _anchor;
        Rigidbody _pulled;
        Transform _hookVisual;
        float _shotAt;

        static GrapplingHook _active;
        static bool _registered;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rope = GadgetUtil.Rope(transform, new Color(0.25f, 0.22f, 0.2f), 0.012f);
            _hookVisual = transform.Find("Crochet");
            if (!_registered) { _registered = true; VRRig.ExternalMove += Move; }
        }

        Vector3 Muzzle => transform.TransformPoint(new Vector3(0, 0.03f, 0.3f));

        /// <summary>Essais automatiques : tire comme si la gâchette restait appuyée.</summary>
        public bool DebugPull; string _dbg = "";
        public string Debug() => "tenu=" + (GadgetUtil.Holder(_rb) != null) + " accroché=" + _hooked + " tir=" + _dbg;
        public void FireAt(PhysicsHand hand, Vector3 dir) => Fire(hand, dir);
        public void Use(PhysicsHand hand) => Fire(hand, transform.forward);

        void Fire(PhysicsHand hand, Vector3 dir)
        {
            Release();
            if (Physics.Raycast(Muzzle, dir, out var hit, Range, GadgetUtil.HitMask, QueryTriggerInteraction.Ignore))
            {
                _dbg = hit.collider.name + " à " + hit.distance.ToString("0.0") + " m"; _shotAt = Time.time;
                if (hit.rigidbody != null && !hit.rigidbody.isKinematic)
                {
                    _pulled = hit.rigidbody; _anchor = hit.point;
                    var rd = hit.collider.GetComponentInParent<RagdollEnemy>();
                    if (rd != null) rd.Stun(1.5f);
                }
                else { _hooked = true; _anchor = hit.point; _active = this; Achievements.Add("grapple"); }
                Sfx.Play("combat/arrow_hit", hit.point, 0.8f, 0.8f);
                FX.Sparks(hit.point, 6);
                hand.Ctrl.Haptic(0.7f, 0.08f);
            }
            else { _dbg = "rien touché"; Sfx.Play("combat/swish_light", Muzzle, 0.6f, 0.7f); hand.Ctrl.Haptic(0.2f, 0.04f); }
            Sfx.Play("combat/bow_release", Muzzle, 0.7f, 0.6f);
            _rb.AddForce(-dir * 1.2f, ForceMode.Impulse);
        }

        void Release()
        {
            _hooked = false; _pulled = null;
            if (_active == this) _active = null;
        }

        void Update()
        {
            var hand = GadgetUtil.Holder(_rb);
            bool held = hand != null && (hand.Ctrl.TriggerHeld || DebugPull);
            if ((_hooked || _pulled != null) && (!held && Time.time > _shotAt + 0.15f)) Release();
            if (hand == null) Release();
            if (_pulled != null)
            {
                var to = Muzzle - _pulled.worldCenterOfMass;
                if (to.magnitude < 1.2f) Release();
                else
                {
                    _pulled.linearVelocity = Vector3.Lerp(_pulled.linearVelocity, to.normalized * 12f + Vector3.up * 1.5f, 0.25f);
                    _anchor = _pulled.worldCenterOfMass;
                }
            }
            bool show = _hooked || _pulled != null;
            _rope.enabled = show;
            if (show) { _rope.SetPosition(0, Muzzle); _rope.SetPosition(1, _anchor); }
            if (_hookVisual != null) _hookVisual.gameObject.SetActive(!show);
            if (_hooked && hand != null && Time.frameCount % 10 == 0) hand.Ctrl.Haptic(0.15f, 0.03f);
        }

        void OnDestroy() { if (_active == this) _active = null; }

        /// <summary>Déplacement du joueur quand le crochet est planté (appelé par VRRig).</summary>
        static bool Move(VRRig rig, float dt, out Vector3 vel)
        {
            vel = Vector3.zero;
            var g = _active;
            if (g == null || !g._hooked) return false;
            var head = rig.Head.position;
            var to = g._anchor - head;
            if (to.magnitude < 1.6f) { vel = Vector3.zero; return true; }   // arrivé : on reste accroché
            vel = to.normalized * PullSpeed;
            return true;
        }
    }

    /// <summary>
    /// Canne à pêche : gâchette = lancer le bouchon (en suivant le geste). Quand il flotte, un poisson finit par mordre :
    /// le bouchon plonge et la manette vibre. Gâchette à ce moment-là = ferrer → un vrai poisson sort de l'eau.
    /// </summary>
    public sealed class FishingRod : MonoBehaviour, IUsable
    {
        Rigidbody _rb;
        LineRenderer _line;
        Rigidbody _bob;
        float _biteAt = -1f, _biteEnd = -1f, _nextHaptic;
        bool _inWater;

        public bool InWater => _inWater;
        public string Debug() => _bob == null ? "pas de bouchon" : "bouchon " + _bob.position.ToString("0.0");
        /// <summary>Un poisson mord tout de suite (essais).</summary>
        public void ForceBite() { _biteAt = Time.time; _biteEnd = Time.time + 1.4f; }

        static readonly ItemKind[] Catch = { ItemKind.Cod, ItemKind.Cod, ItemKind.Salmon, ItemKind.Salmon, ItemKind.TropicalFish, ItemKind.Pufferfish };

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _line = GadgetUtil.Rope(transform, new Color(0.9f, 0.9f, 0.9f), 0.004f);
        }

        Vector3 Tip => transform.TransformPoint(new Vector3(0, 0, 1.55f));

        public void Use(PhysicsHand hand)
        {
            if (_bob == null) { Cast(hand); return; }
            // Ferrer
            bool biting = _biteAt > 0f && Time.time >= _biteAt && Time.time <= _biteEnd;
            if (biting) Land(hand);
            else Sfx.Play("world/splash", _bob.position, 0.3f, 1.6f);
            Reel();
        }

        void Cast(PhysicsHand hand)
        {
            var go = new GameObject("Bouchon");
            go.layer = Layers.Props;
            go.transform.position = Tip;
            var top = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            top.transform.SetParent(go.transform, false); top.transform.localScale = Vector3.one * 0.07f;
            top.GetComponent<Renderer>().sharedMaterial = Mats.Lit(new Color(0.9f, 0.1f, 0.1f), 0.6f);
            var bottom = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bottom.transform.SetParent(go.transform, false); bottom.transform.localPosition = new Vector3(0, -0.025f, 0); bottom.transform.localScale = Vector3.one * 0.066f;
            bottom.GetComponent<Renderer>().sharedMaterial = Mats.Lit(Color.white, 0.6f);
            Object.Destroy(bottom.GetComponent<Collider>());
            top.layer = Layers.Debris;
            _bob = go.AddComponent<Rigidbody>();
            _bob.mass = 0.05f;
            _bob.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var v = _rb.linearVelocity;
            var dir = (transform.forward + Vector3.up * 0.6f).normalized;
            _bob.linearVelocity = dir * Mathf.Clamp(6f + v.magnitude * 1.6f, 6f, 20f);
            _inWater = false; _biteAt = -1f;
            Sfx.Play("combat/swish_light", Tip, 0.6f, 1.2f);
            hand.Ctrl.Haptic(0.3f, 0.05f);
        }

        void Reel()
        {
            if (_bob != null) Destroy(_bob.gameObject);
            _bob = null; _biteAt = -1f; _inWater = false;
        }

        void Land(PhysicsHand hand)
        {
            var kind = Catch[Random.Range(0, Catch.Length)];
            var fish = ItemFactory.Spawn(kind, _bob.position + Vector3.up * 0.2f, Quaternion.Euler(0, Random.Range(0, 360f), 0));
            var frb = fish.GetComponent<Rigidbody>();
            var to = hand.transform.position - _bob.position;
            var flat = new Vector3(to.x, 0, to.z);
            float t = Mathf.Clamp(flat.magnitude / 9f, 0.6f, 1.4f);
            frb.linearVelocity = flat / t + Vector3.up * (to.y / t + 0.5f * 9.81f * t);
            FX.Splash(_bob.position);
            Sfx.Play("world/splash", _bob.position, 0.9f, 1.1f);
            hand.Ctrl.Haptic(1f, 0.2f);
            Achievements.Add("peche");
        }

        void Update()
        {
            var hand = GadgetUtil.Holder(_rb);
            if (_bob == null) { _line.enabled = false; return; }
            if (hand == null && Vector3.Distance(_bob.position, Tip) > 3f) { Reel(); _line.enabled = false; return; }
            _line.enabled = true;
            _line.SetPosition(0, Tip); _line.SetPosition(1, _bob.position);
            if ((_bob.position - Tip).magnitude > 40f) { Reel(); return; }

            var w = VoxelWorld.Instance;
            bool water = w != null && w.IsWater(_bob.position + Vector3.down * 0.02f);
            if (water)
            {
                if (!_inWater)
                {
                    _inWater = true;
                    FX.Splash(_bob.position); Sfx.Play("world/splash", _bob.position, 0.4f, 1.5f);
                    _biteAt = Time.time + Random.Range(3f, 11f);
                }
                // flotte à la surface
                float surface = Mathf.Floor(_bob.position.y) + 0.88f;
                while (w.IsWater(new Vector3(_bob.position.x, surface + 0.2f, _bob.position.z))) surface += 1f;
                bool biting = _biteAt > 0f && Time.time >= _biteAt;
                if (biting && _biteEnd < _biteAt) _biteEnd = Time.time + 1.4f;
                float target = surface - (biting && Time.time <= _biteEnd ? 0.12f + Mathf.Sin(Time.time * 30f) * 0.03f : 0f);
                var v = _bob.linearVelocity;
                v.y = (target - _bob.position.y) * 8f;
                v.x *= 0.9f; v.z *= 0.9f;
                _bob.linearVelocity = v;
                if (biting && Time.time <= _biteEnd && hand != null && Time.time > _nextHaptic) { _nextHaptic = Time.time + 0.12f; hand.Ctrl.Haptic(0.6f, 0.06f); if (Random.value < 0.3f) FX.Splash(_bob.position); }
                if (biting && Time.time > _biteEnd) { _biteAt = Time.time + Random.Range(4f, 10f); }   // raté : un autre poisson viendra
            }
            else _inWater = false;
        }

        void OnDestroy() { if (_bob != null) Destroy(_bob.gameObject); }
    }

    /// <summary>Poisson pêché : il se débat par terre pendant un moment (il se mange comme le reste).</summary>
    public sealed class FishFlop : MonoBehaviour
    {
        float _until, _next;
        Rigidbody _rb;
        void Start() { _rb = GetComponent<Rigidbody>(); _until = Time.time + 25f; }
        void FixedUpdate()
        {
            if (Time.time > _until || Time.time < _next || _rb == null) return;
            if (GadgetUtil.Holder(_rb) != null) { _next = Time.time + 0.3f; return; }
            if (_rb.linearVelocity.sqrMagnitude > 0.3f) return;
            _next = Time.time + Random.Range(0.4f, 1.4f);
            _rb.AddForce(Vector3.up * Random.Range(0.6f, 1.2f) * _rb.mass * 4f + Random.insideUnitSphere * _rb.mass * 1.5f, ForceMode.Impulse);
            _rb.AddTorque(Random.insideUnitSphere * 9f, ForceMode.VelocityChange);
            if (Random.value < 0.5f) Sfx.Play("combat/gore_squelch", transform.position, 0.15f, 2f);
        }
    }

    /// <summary>Boomerang : il tourne, fait demi-tour et revient vers le joueur (si on l'a bien lancé).</summary>
    public sealed class Boomerang : MonoBehaviour
    {
        Rigidbody _rb;
        bool _flying;
        float _thrownAt;
        Vector3 _origin;
        int _heldFrames;

        void Awake() { _rb = GetComponent<Rigidbody>(); }

        void FixedUpdate()
        {
            var hand = GadgetUtil.Holder(_rb);
            if (hand != null) { if (_flying && Time.time - _thrownAt > 0.5f) { Achievements.Add("boomerang"); hand.Ctrl.Haptic(0.5f, 0.08f); } _heldFrames++; _flying = false; _rb.useGravity = true; return; }
            if (_heldFrames > 0 && !_flying && _rb.linearVelocity.magnitude > 6f)
            {
                _flying = true; _thrownAt = Time.time; _origin = VRRig.Instance != null ? VRRig.Instance.Head.position : transform.position;
                _rb.angularVelocity = Vector3.up * 30f;
                _rb.useGravity = false;
            }
            _heldFrames = 0;
            if (!_flying) return;
            float t = Time.time - _thrownAt;
            var rig = VRRig.Instance;
            // il revient vers une main libre (ouverte), sinon vers la poitrine
            var home = rig != null ? rig.Head.position - Vector3.up * 0.35f : _origin;
            PhysicsHand catcher = null; float bestD = 1.4f;
            if (rig != null)
                for (int i = 0; i < 2; i++)
                {
                    var h = i == 0 ? rig.RightHand : rig.LeftHand;
                    if (h == null || h.Busy) continue;
                    float hd = (h.transform.position - _rb.position).magnitude;
                    if (i == 0 || hd < bestD) { if (catcher == null || hd < bestD) { catcher = h; bestD = hd; } }
                }
            if (catcher != null) home = catcher.transform.position;
            var v = _rb.linearVelocity;
            var back = home - _rb.position; float dist = back.magnitude;
            float ret = Mathf.Clamp01((t - 0.35f) / 1.1f);                       // part droit, puis tourne et revient
            var side = Vector3.Cross(Vector3.up, v).normalized;
            var want = back.normalized * Mathf.Lerp(4.5f, 17f, Mathf.Clamp01(dist / 7f));
            v = Vector3.Lerp(v, want, ret * ret * 5f * Time.fixedDeltaTime) + side * (5f * Mathf.Clamp01(1.3f - t)) * Time.fixedDeltaTime;
            _rb.linearVelocity = Vector3.ClampMagnitude(v, 24f);
            // il vole à plat, légèrement incliné dans le virage
            var flat = Quaternion.FromToRotation(transform.up, (Vector3.up + side * 0.35f * (1f - ret)).normalized) * _rb.rotation;
            _rb.MoveRotation(Quaternion.Slerp(_rb.rotation, flat, 0.25f) );
            _rb.angularVelocity = Vector3.up * 30f;
            if (Time.time > _nextWhoosh) { _nextWhoosh = Time.time + 0.16f; Sfx.Play("combat/swish_light", transform.position, 0.3f, 1.4f); }
            // rattrapé : il suffit de tendre la main en serrant le poing
            if (catcher != null && t > 0.5f && dist < 0.28f && catcher.Ctrl.GripHeld) { catcher.ForceGrab(_rb); return; }
            if (t > 7f || (t > 1f && dist < 0.16f)) Land();
        }
        float _nextWhoosh;
        public void DebugThrow(Vector3 v) { _rb.linearVelocity = v; _heldFrames = 5; }

        void OnCollisionEnter(Collision c)
        {
            if (!_flying) return;
            if (c.collider.gameObject.layer == Layers.World && Time.time - _thrownAt > 0.2f) Land();
        }

        void Land() { _flying = false; _rb.useGravity = true; _rb.angularVelocity *= 0.3f; }
    }

    /// <summary>Lance-fusées de feu d'artifice : gâchette = une fusée qui monte en sifflant et explose en couleurs.</summary>
    public sealed class FireworkLauncher : MonoBehaviour, IUsable
    {
        float _next;
        public void Use(PhysicsHand hand)
        {
            if (Time.time < _next) return;
            _next = Time.time + 0.6f;
            var muzzle = transform.TransformPoint(new Vector3(0, 0, 0.35f));
            Rocket.Launch(muzzle, transform.forward, Color.HSVToRGB(Random.value, 0.85f, 1f));
            GetComponent<Rigidbody>().AddForceAtPosition(-transform.forward * 2f, muzzle, ForceMode.Impulse);
            hand.Ctrl.Haptic(0.8f, 0.1f);
            Achievements.Add("firework");
        }
    }

    /// <summary>Fusée de feu d'artifice (aussi utilisée par le live et la fête).</summary>
    public sealed class Rocket : MonoBehaviour
    {
        Vector3 _vel;
        float _fuse;
        Color _c;
        ParticleSystem _trail;

        public static void Launch(Vector3 pos, Vector3 dir, Color c)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Fusée";
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.position = pos;
            go.transform.localScale = new Vector3(0.05f, 0.05f, 0.18f);
            go.transform.rotation = Quaternion.LookRotation(dir);
            go.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(c);
            var r = go.AddComponent<Rocket>();
            r._vel = dir.normalized * 28f; r._fuse = Random.Range(1.1f, 1.6f); r._c = c;
            Sfx.Play("power/whoosh", pos, 0.7f, 1.6f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _vel += Vector3.down * 6f * dt;
            var next = transform.position + _vel * dt;
            if (Physics.Linecast(transform.position, next, out var hit, GadgetUtil.HitMask, QueryTriggerInteraction.Ignore)) { next = hit.point; _fuse = 0f; }
            transform.position = next;
            if (_vel.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(_vel);
            if (Time.frameCount % 2 == 0) FX.Sparks(transform.position, 1);
            _fuse -= dt;
            if (_fuse <= 0f) Burst();
        }

        void Burst()
        {
            var p = transform.position;
            FX.Firework(p, _c, 1f);
            Sfx.Play("combat/explosion", p, 0.45f, Random.Range(1.5f, 1.9f));
            // petit souffle pour les ennemis tout proches
            foreach (var e in RagdollEnemy.All)
                if (e != null && e.Alive && (e.HeadPosition - p).sqrMagnitude < 4f) e.TakeDamage(15f, null, true);
            Destroy(gameObject);
        }
    }
}
