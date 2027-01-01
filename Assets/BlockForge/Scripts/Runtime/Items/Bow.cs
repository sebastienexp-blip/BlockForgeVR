using System.Collections.Generic;
using BlockForge.Enemies;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Items
{
    /// <summary>
    /// Arc : tenu dans une main, on attrape la corde avec l'autre main (grip près de la corde), on tire en arrière
    /// et on lâche le grip pour décocher. Plus on tend, plus la flèche part vite.
    /// </summary>
    public sealed class Bow : MonoBehaviour
    {
        static readonly List<Bow> All = new List<Bow>();
        static readonly Vector3 Top = new Vector3(0, 0.52f, -0.13f), Bottom = new Vector3(0, -0.52f, -0.13f), Rest = new Vector3(0, 0, -0.13f);

        LineRenderer _string;
        PhysicsHand _drawer;
        Rigidbody _rb;
        GameObject _nockedArrow;
        float _pull, _lastHapticPull;

        void Awake()
        {
            All.Add(this);
            _rb = GetComponent<Rigidbody>();
            var s = new GameObject("Corde");
            s.transform.SetParent(transform, false);
            _string = s.AddComponent<LineRenderer>();
            _string.positionCount = 3;
            _string.useWorldSpace = false;
            _string.startWidth = _string.endWidth = 0.004f;
            _string.sharedMaterial = Mats.Unlit(new Color(0.92f, 0.9f, 0.82f));
            _string.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _nockedArrow = Arrow.BuildVisual(transform, false);
            _nockedArrow.SetActive(false);
        }

        void OnDestroy()
        {
            All.Remove(this);
            if (_drawer != null) _drawer.StopDrawing();
        }

        PhysicsHand Holder()
        {
            var rig = VRRig.Instance;
            if (rig == null) return null;
            if (rig.LeftHand.Held == _rb) return rig.LeftHand;
            if (rig.RightHand.Held == _rb) return rig.RightHand;
            return null;
        }

        /// <summary>Une main vide qui fait « grip » près de la corde d'un arc tenu commence à tirer.</summary>
        public static bool TryDraw(PhysicsHand hand)
        {
            foreach (var b in All)
            {
                if (b == null || b._drawer != null) continue;
                var holder = b.Holder();
                if (holder == null || holder == hand) continue;
                if (Vector3.Distance(hand.transform.position, b.transform.TransformPoint(Rest)) > 0.22f) continue;
                b._drawer = hand;
                hand.StartDrawing(b);
                b._nockedArrow.SetActive(true);
                Sfx.Play("combat/bow_draw", hand.transform.position, 0.6f, 1f);
                return true;
            }
            return false;
        }

        void LateUpdate()
        {
            var nock = Rest;
            if (_drawer != null)
            {
                if (Holder() == null) { Cancel(); }
                else
                {
                    var local = transform.InverseTransformPoint(_drawer.TargetPosition);
                    float z = Mathf.Clamp(local.z, -0.78f, Rest.z);
                    nock = new Vector3(0, 0, z);
                    _pull = Mathf.InverseLerp(Rest.z, -0.78f, z);
                    if (Mathf.Abs(_pull - _lastHapticPull) > 0.05f)
                    {
                        _lastHapticPull = _pull;
                        _drawer.Ctrl.Haptic(0.1f + _pull * 0.3f, 0.02f);
                        Holder()?.Ctrl.Haptic(0.05f + _pull * 0.2f, 0.02f);
                    }
                    _nockedArrow.transform.localPosition = nock + new Vector3(0, 0, 0.62f);
                }
            }
            _string.SetPosition(0, Top);
            _string.SetPosition(1, nock);
            _string.SetPosition(2, Bottom);
        }

        /// <summary>Le grip de la main qui tire est relâché : on décoche.</summary>
        public void Loose(PhysicsHand hand)
        {
            if (_drawer != hand) return;
            _drawer = null;
            _nockedArrow.SetActive(false);
            if (_pull < 0.08f) return;
            var pos = transform.TransformPoint(new Vector3(0, 0, Mathf.Lerp(Rest.z, -0.78f, _pull) + 0.62f));
            float speed = 8f + 55f * Mathf.Pow(_pull, 1.2f);
            Arrow.Shoot(pos, transform.rotation, transform.forward * speed + _rb.linearVelocity);
            Sfx.Play("combat/arrow_fly", pos, 0.6f, 1f);
            Sfx.Play("combat/bow_release", pos, 0.8f, 1f);
            hand.Ctrl.Haptic(0.7f, 0.06f);
            Holder()?.Ctrl.Haptic(0.5f, 0.08f);
            _pull = 0f;
        }

        void Cancel()
        {
            if (_drawer != null) _drawer.StopDrawing();
            _drawer = null;
            _pull = 0f;
            _nockedArrow.SetActive(false);
        }
    }

    /// <summary>Flèche : s'oriente dans le sens du vol, se plante dans les blocs et les ennemis.</summary>
    public sealed class Arrow : MonoBehaviour
    {
        Rigidbody _rb;
        bool _stuck;

        public static GameObject BuildVisual(Transform parent, bool colliders)
        {
            var root = new GameObject("Flèche");
            root.transform.SetParent(parent, false);
            Part(root.transform, new Vector3(0, 0, -0.3f), new Vector3(0.012f, 0.012f, 0.72f), new Color(0.6f, 0.45f, 0.25f), colliders);
            Part(root.transform, new Vector3(0, 0, 0.08f), new Vector3(0.03f, 0.012f, 0.06f), new Color(0.75f, 0.77f, 0.8f), colliders);
            Part(root.transform, new Vector3(0, 0, -0.62f), new Vector3(0.05f, 0.003f, 0.08f), new Color(0.95f, 0.95f, 0.95f), false);
            Part(root.transform, new Vector3(0, 0, -0.62f), new Vector3(0.003f, 0.05f, 0.08f), new Color(0.85f, 0.2f, 0.15f), false);
            return root;
        }

        static void Part(Transform parent, Vector3 pos, Vector3 size, Color c, bool collider)
        {
            var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (!collider) DestroyImmediate(p.GetComponent<Collider>());
            p.transform.SetParent(parent, false);
            p.transform.localPosition = pos;
            p.transform.localScale = size;
            p.GetComponent<Renderer>().sharedMaterial = Mats.Lit(c, 0.3f);
            p.layer = parent.gameObject.layer;
        }

        bool _hostile;
        float _damage = -1f;
        bool _hitPlayer;

        /// <summary>Flèche tirée par un personnage : ignore son tireur, blesse le joueur si elle est hostile.</summary>
        public static void Shoot(Vector3 pos, Quaternion rot, Vector3 velocity, bool hostile, float damage, List<RagdollPart> shooter)
        {
            var go = Shoot(pos, rot, velocity);
            var a = go.GetComponent<Arrow>();
            a._hostile = hostile;
            a._damage = damage;
            if (shooter != null)
                foreach (var c in go.GetComponentsInChildren<Collider>())
                    foreach (var p in shooter)
                        if (p != null) foreach (var pc in p.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(c, pc);
        }

        /// <summary>La flèche touche la tête du joueur.</summary>
        public void HitPlayer()
        {
            if (!_hostile || _stuck || _hitPlayer || _rb == null || _rb.linearVelocity.magnitude < 6f) return;
            _hitPlayer = true;
            VRRig.Instance?.Damage((_damage > 0 ? _damage : 12f) * Settings.EnemyDamageMult);
            Sfx.Play(Sfx.Slash, transform.position, 0.8f, 1.2f);
            Destroy(gameObject);
        }

        public static GameObject Shoot(Vector3 pos, Quaternion rot, Vector3 velocity)
        {
            var go = new GameObject("Flèche tirée");
            go.layer = Layers.Props;
            go.transform.SetPositionAndRotation(pos, rot);
            var vis = BuildVisual(go.transform, true);
            Layers.SetRecursive(vis, Layers.Props);
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.08f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.linearVelocity = velocity;
            go.AddComponent<Grabbable>().DisplayName = "Flèche";
            go.AddComponent<Arrow>()._rb = rb;
            go.AddComponent<AutoDestroy>().Init(40f);
            var rig = VRRig.Instance;
            if (rig != null) foreach (var c in go.GetComponentsInChildren<Collider>()) { foreach (var hc in rig.LeftHand.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(c, hc); foreach (var hc in rig.RightHand.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(c, hc); }
            Sandbox.Register(go);
            return go;
        }

        void FixedUpdate()
        {
            if (_stuck || _rb == null || _rb.isKinematic) return;
            var v = _rb.linearVelocity;
            if (v.sqrMagnitude > 4f) _rb.MoveRotation(Quaternion.Slerp(_rb.rotation, Quaternion.LookRotation(v), 0.5f));
        }

        void OnCollisionEnter(Collision c)
        {
            if (_stuck) return;
            float speed = c.relativeVelocity.magnitude;
            var contact = c.GetContact(0);
            if (speed < 9f) { Sfx.Impact(contact.point, speed, false); return; }
            var part = c.collider.GetComponent<RagdollPart>();
            if (part != null && part.Owner != null)
            {
                if (_hostile && part.Owner.IsHostile) { Destroy(gameObject); return; } // pas de tir ami
                if (!_hostile) Achievements.Add("arrow");
                float adm = (_damage > 0 ? _damage * speed / 30f : speed * 1.6f) * Settings.WeaponDamage;
                part.Owner.TakeHit(part, adm, false, Vector3.zero, contact.point);
                part.Owner.GoreHit(part, contact.point, -c.relativeVelocity, adm, true, false, true);
                Stick(part.Body, contact.point);
                Sfx.Play(Sfx.Slash, contact.point, 0.8f, 1.3f);
                return;
            }
            var tnt = c.collider.GetComponentInParent<TntItem>();
            if (tnt != null) { tnt.Prime(0.3f); return; }
            if (c.collider.GetComponent<Chunk>() != null)
            {
                var w = VoxelWorld.Instance;
                var p = VoxelWorld.ToBlock(contact.point - contact.normal * 0.1f);
                if (w != null && w.Get(p) == Block.Tnt) w.Damage(p, 1f);
                Stick(null, contact.point);
                Sfx.Play("combat/arrow_hit", contact.point, 0.8f, 1f);
            }
        }

        void Stick(Rigidbody target, Vector3 point)
        {
            _stuck = true;
            transform.position += transform.forward * 0.12f;
            if (target == null) { _rb.isKinematic = true; return; }
            var j = gameObject.AddComponent<FixedJoint>();
            j.connectedBody = target;
            _rb.mass = 0.02f;
        }
    }

    /// <summary>Torche : éclaire autour d'elle (8 lumières au maximum pour rester fluide sur le casque).</summary>
    public sealed class TorchLight : MonoBehaviour
    {
        static readonly List<TorchLight> Active = new List<TorchLight>();
        const int MaxLights = 8;
        Light _light;
        float _seed;

        public static void Attach(GameObject torch, Vector3 localPos)
        {
            var lg = new GameObject("Lumière");
            lg.transform.SetParent(torch.transform, false);
            lg.transform.localPosition = localPos;
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 9f;
            l.intensity = 2.4f;
            l.color = new Color(1f, 0.72f, 0.38f);
            l.shadows = LightShadows.None;
            var t = torch.AddComponent<TorchLight>();
            t._light = l;
            t._seed = Random.value * 100f;
            Active.Add(t);
            while (Active.Count > MaxLights) { var old = Active[0]; Active.RemoveAt(0); if (old != null && old._light != null) old._light.enabled = false; }
        }

        void OnDestroy() => Active.Remove(this);

        void Update()
        {
            if (_light == null || !_light.enabled) return;
            _light.intensity = 2.1f + Mathf.PerlinNoise(_seed, Time.time * 6f) * 0.8f;
            if (Random.value < 0.02f) FX.Sparks(_light.transform.position, 1);
            var w = VoxelWorld.Instance;
            if (w != null && w.IsWater(_light.transform.position)) { _light.enabled = false; FX.Poof(_light.transform.position, Color.gray, 6); }
        }
    }
}
