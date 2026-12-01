using System.Collections.Generic;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Enemies
{
    public enum AnimalKind { Sheep, Pig, Chicken }

    /// <summary>Animal paisible en cubes : se promène, broute, fuit quand on le frappe. On peut l'attraper et le porter.</summary>
    public sealed class Animal : MonoBehaviour
    {
        public static readonly List<Animal> All = new List<Animal>();
        public static readonly string[] Names = { "Mouton", "Cochon", "Poule" };

        AnimalKind _kind;
        Rigidbody _rb;
        Transform[] _legs;
        Transform _head;
        float _health, _speed, _size;
        Vector3 _dir;
        float _nextDecision, _fleeUntil, _phase, _nextSound, _lastHit;
        bool _dead;
        Color _poof;

        public static Animal Spawn(AnimalKind kind, Vector3 feet)
        {
            var go = new GameObject(Names[(int)kind]);
            go.layer = Layers.Props;
            go.transform.SetPositionAndRotation(feet, Quaternion.Euler(0, Random.Range(0f, 360f), 0));
            var a = go.AddComponent<Animal>();
            a._kind = kind;
            Color body, head, leg;
            Vector3 bodySize, headSize; float legH, mass;
            switch (kind)
            {
                case AnimalKind.Pig:
                    body = new Color(0.93f, 0.62f, 0.62f); head = body; leg = body * 0.92f;
                    bodySize = new Vector3(0.5f, 0.42f, 0.8f); headSize = new Vector3(0.4f, 0.38f, 0.34f); legH = 0.24f; mass = 30f;
                    a._health = 30f; a._speed = 1.1f; a._poof = new Color(0.95f, 0.75f, 0.75f);
                    break;
                case AnimalKind.Chicken:
                    body = new Color(0.97f, 0.97f, 0.95f); head = body; leg = new Color(0.95f, 0.65f, 0.15f);
                    bodySize = new Vector3(0.26f, 0.26f, 0.32f); headSize = new Vector3(0.16f, 0.22f, 0.14f); legH = 0.16f; mass = 3f;
                    a._health = 10f; a._speed = 1.3f; a._poof = Color.white;
                    break;
                default:
                    body = new Color(0.92f, 0.92f, 0.88f); head = new Color(0.35f, 0.3f, 0.28f); leg = head;
                    bodySize = new Vector3(0.58f, 0.52f, 0.85f); headSize = new Vector3(0.32f, 0.34f, 0.32f); legH = 0.34f; mass = 35f;
                    a._health = 30f; a._speed = 1f; a._poof = Color.white;
                    break;
            }
            a._size = bodySize.y;
            float by = legH + bodySize.y / 2f;
            var b = Box(go.transform, new Vector3(0, by, 0), bodySize, body, true);
            if (kind == AnimalKind.Sheep) b.GetComponent<Renderer>().sharedMaterial = Mats.Lit(body, 0.05f);
            a._head = Box(go.transform, new Vector3(0, by + bodySize.y * 0.3f, bodySize.z / 2f + headSize.z / 2f - 0.02f), headSize, head, true).transform;
            // Yeux, museau / bec
            foreach (var x in new[] { -1f, 1f })
                Box(a._head, new Vector3(x * headSize.x * 0.28f, headSize.y * 0.12f, headSize.z / 2f + 0.003f), new Vector3(0.045f, 0.045f, 0.01f), new Color(0.08f, 0.08f, 0.08f), false, true);
            if (kind == AnimalKind.Pig) Box(a._head, new Vector3(0, -headSize.y * 0.12f, headSize.z / 2f + 0.03f), new Vector3(0.18f, 0.12f, 0.06f), new Color(0.85f, 0.5f, 0.5f), false, true);
            if (kind == AnimalKind.Chicken)
            {
                Box(a._head, new Vector3(0, 0, headSize.z / 2f + 0.04f), new Vector3(0.07f, 0.05f, 0.08f), new Color(0.95f, 0.65f, 0.15f), false, true);
                Box(a._head, new Vector3(0, -0.07f, headSize.z / 2f + 0.01f), new Vector3(0.05f, 0.06f, 0.03f), new Color(0.85f, 0.15f, 0.15f), false, true);
            }
            a._legs = new Transform[4];
            int i = 0;
            float lx = bodySize.x * 0.3f, lz = bodySize.z * 0.32f, lw = Mathf.Min(0.14f, bodySize.x * 0.28f);
            if (kind == AnimalKind.Chicken) { lz = 0f; }
            foreach (var sx in new[] { -1f, 1f })
                foreach (var sz in new[] { -1f, 1f })
                {
                    var pivot = new GameObject("Patte").transform;
                    pivot.SetParent(go.transform, false);
                    pivot.localPosition = new Vector3(sx * lx, legH, sz * lz);
                    Box(pivot, new Vector3(0, -legH / 2f, 0), new Vector3(kind == AnimalKind.Chicken ? 0.03f : lw, legH, kind == AnimalKind.Chicken ? 0.03f : lw), leg, false);
                    a._legs[i++] = pivot;
                }
            // Pattes : une boîte de contact sous le corps (glisse peu, ne s'accroche pas)
            var feetCol = go.AddComponent<BoxCollider>();
            feetCol.center = new Vector3(0, legH / 2f + 0.01f, 0);
            feetCol.size = new Vector3(bodySize.x * 0.8f, legH, bodySize.z * 0.7f);
            feetCol.sharedMaterial = new PhysicsMaterial("Sabots") { dynamicFriction = 0.6f, staticFriction = 0.6f };

            a._rb = go.AddComponent<Rigidbody>();
            a._rb.mass = mass;
            a._rb.interpolation = RigidbodyInterpolation.Interpolate;
            a._rb.angularDamping = 2f;
            go.AddComponent<Items.Grabbable>().DisplayName = Names[(int)kind];
            Sandbox.Register(go);
            return a;
        }

        static GameObject Box(Transform parent, Vector3 pos, Vector3 size, Color c, bool collider, bool unlit = false)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (!collider) DestroyImmediate(g.GetComponent<Collider>());
            g.layer = Layers.Props;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = size;
            c.a = 1f;
            g.GetComponent<Renderer>().sharedMaterial = unlit ? Mats.Unlit(c) : Mats.Lit(c, 0.15f);
            return g;
        }

        void Awake() => All.Add(this);
        void OnDestroy() => All.Remove(this);

        bool Held()
        {
            var rig = VRRig.Instance;
            return rig != null && (rig.LeftHand.Held == _rb || rig.RightHand.Held == _rb);
        }

        void FixedUpdate()
        {
            if (_dead || _rb == null) return;
            if (Held()) { _phase += Time.fixedDeltaTime * 14f; AnimateLegs(1f); return; } // il gigote
            float dt = Time.fixedDeltaTime;
            // Rester debout
            var torque = Vector3.Cross(transform.up, Vector3.up) * 60f - _rb.angularVelocity * 6f;
            bool grounded = Physics.Raycast(transform.position + Vector3.up * 0.2f, Vector3.down, 0.4f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
            bool fleeing = Time.time < _fleeUntil;
            if (Time.time > _nextDecision)
            {
                _nextDecision = Time.time + Random.Range(2f, 6f);
                _dir = Random.value < 0.4f ? Vector3.zero : Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward;
            }
            if (fleeing && VRRig.Instance != null)
            {
                var away = transform.position - VRRig.Instance.Head.position; away.y = 0f;
                if (away.sqrMagnitude > 0.01f) _dir = away.normalized;
            }
            float speed = _speed * (fleeing ? 2.6f : 1f);
            if (_dir.sqrMagnitude > 0.01f)
            {
                var fwd = transform.forward; fwd.y = 0f;
                float yaw = Vector3.SignedAngle(fwd, _dir, Vector3.up) * Mathf.Deg2Rad;
                torque.y = yaw * 5f - _rb.angularVelocity.y * 2f;
                // Éviter de tomber dans un trou de plus d'un bloc ou de foncer dans un mur : changer de direction
                var w = VoxelWorld.Instance;
                var ahead = VoxelWorld.ToBlock(transform.position + _dir * 0.8f + Vector3.up * 0.5f);
                if (w != null && w.IsSolid(ahead) && w.IsSolid(ahead + Vector3Int.up) && !fleeing) _dir = -_dir;
            }
            _rb.AddTorque(torque, ForceMode.Acceleration);
            if (grounded)
            {
                var v = _rb.linearVelocity; v.y = 0f;
                var want = transform.forward * (_dir.sqrMagnitude > 0.01f ? speed : 0f);
                want.y = 0f;
                _rb.AddForce((want - v) * 4f, ForceMode.Acceleration);
                // Petit saut pour monter un bloc
                var w = VoxelWorld.Instance;
                if (w != null && _dir.sqrMagnitude > 0.01f)
                {
                    var front = VoxelWorld.ToBlock(transform.position + transform.forward * 0.6f + Vector3.up * 0.3f);
                    if (w.IsSolid(front) && !w.IsSolid(front + Vector3Int.up) && _rb.linearVelocity.y < 0.5f) _rb.AddForce(Vector3.up * 5.5f, ForceMode.VelocityChange);
                }
                _phase += v.magnitude * dt * 9f;
            }
            AnimateLegs(Mathf.Clamp01(_rb.linearVelocity.magnitude));
            // Brouter
            float graze = _dir.sqrMagnitude < 0.01f ? Mathf.Clamp01(Mathf.Sin(Time.time * 0.7f + GetInstanceID()) * 2f) : 0f;
            if (_head != null) _head.localRotation = Quaternion.Euler(graze * 40f, 0, 0);
            if (Time.time > _nextSound && VRRig.Instance != null && Vector3.Distance(transform.position, VRRig.Instance.Head.position) < 12f)
            {
                _nextSound = Time.time + Random.Range(6f, 16f);
                float pitch = _kind == AnimalKind.Chicken ? 2.4f : _kind == AnimalKind.Pig ? 0.9f : 1.3f;
                Sfx.Play(Sfx.Hurt, transform.position, 0.25f, pitch);
            }
        }

        void AnimateLegs(float amount)
        {
            float s = Mathf.Sin(_phase) * 35f * amount;
            for (int i = 0; i < _legs.Length; i++) _legs[i].localRotation = Quaternion.Euler((i == 0 || i == 3) ? s : -s, 0, 0);
        }

        void OnCollisionEnter(Collision c)
        {
            if (_dead) return;
            float speed = c.relativeVelocity.magnitude;
            if (speed < 3.5f || Time.time - _lastHit < 0.25f) return;
            _lastHit = Time.time;
            float dmg = (speed - 3f) * 4f;
            var dealer = c.collider.GetComponentInParent<Items.ImpactDealer>();
            if (dealer != null) dmg = (speed - 1f) * dealer.DamagePerSpeed * Settings.WeaponDamage;
            Hurt(dmg, c.GetContact(0).point);
        }

        public void Hurt(float dmg, Vector3 point)
        {
            if (_dead || dmg <= 0f) return;
            _health -= dmg;
            _fleeUntil = Time.time + 6f;
            FX.Poof(point, _poof, 6);
            float pitch = _kind == AnimalKind.Chicken ? 2.6f : _kind == AnimalKind.Pig ? 1f : 1.5f;
            Sfx.Play(Sfx.Hurt, transform.position, 0.6f, pitch);
            if (_health <= 0f)
            {
                _dead = true;
                FX.Poof(transform.position + Vector3.up * _size, _poof, 30);
                Destroy(gameObject, 0.05f);
            }
        }
    }
}
