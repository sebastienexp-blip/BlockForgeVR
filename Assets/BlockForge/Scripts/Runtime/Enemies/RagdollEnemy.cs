using System.Collections.Generic;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Enemies
{
    public enum EnemyKind { Zombie, Golem, Dummy, Human }

    /// <summary>
    /// Ennemi « ragdoll actif » en cubes : un vrai corps physique (10 morceaux articulés) maintenu debout par des forces,
    /// qui marche vers le joueur et frappe. On peut le frapper, l'attraper, le lancer, lui trancher un membre (pas de sang :
    /// des nuages de poussière). Mort = il devient tout mou.
    /// </summary>
    public sealed partial class RagdollEnemy : MonoBehaviour
    {
        public static readonly List<RagdollEnemy> All = new List<RagdollEnemy>();
        public EnemyKind Kind;
        public float Health { get; private set; }
        public bool Alive => Health > 0f;

        RagdollPart _pelvis, _chest, _head, _uArmL, _lArmL, _uArmR, _lArmR, _uLegL, _lLegL, _uLegR, _lLegR;
        readonly List<RagdollPart> _parts = new List<RagdollPart>();
        float _scale, _speed, _hitDamage, _totalMass;
        float _stunUntil, _nextAttack, _attackT = -1f, _walkPhase, _deadTime, _nextGroan;
        float _spring = 900f, _damper = 45f;
        bool _attackHitDone;
        Color _poofColor;

        void Awake() => All.Add(this);
        void OnDestroy() => All.Remove(this);

        /// <summary>Élimine l'ennemi (menu).</summary>
        public void Kill() { if (Kind == EnemyKind.Dummy) { FX.Poof(_chest.transform.position, _poofColor, 30); Destroy(gameObject); return; } Die(); }

        // ───────────────────────── Création ─────────────────────────
        public static RagdollEnemy Spawn(EnemyKind kind, Vector3 feet, float yaw)
        {
            var root = new GameObject(kind.ToString());
            var e = root.AddComponent<RagdollEnemy>();
            e.Kind = kind;
            float s;
            Color skin, shirt, pants, arm;
            switch (kind)
            {
                case EnemyKind.Golem:
                    s = 1.4f; e.Health = 320f; e._speed = 0.9f; e._hitDamage = 22f;
                    skin = new Color(0.78f, 0.76f, 0.72f); shirt = skin * 0.95f; pants = skin * 0.9f; arm = skin;
                    e._poofColor = new Color(0.7f, 0.7f, 0.7f);
                    break;
                case EnemyKind.Dummy:
                    s = 1f; e.Health = 99999f; e._speed = 0f; e._hitDamage = 0f;
                    skin = new Color(0.82f, 0.68f, 0.45f); shirt = new Color(0.75f, 0.6f, 0.38f); pants = shirt * 0.9f; arm = skin;
                    e._poofColor = new Color(0.9f, 0.8f, 0.55f);
                    break;
                default:
                    s = 1f; e.Health = 100f; e._speed = 1.5f; e._hitDamage = 12f;
                    skin = new Color(0.55f, 0.6f, 0.5f); shirt = new Color(0.45f, 0.18f, 0.16f); pants = new Color(0.3f, 0.24f, 0.18f); arm = skin;
                    e._poofColor = new Color(0.5f, 0.55f, 0.45f);
                    break;
            }
            e._scale = s;
            if (kind != EnemyKind.Dummy) { e.Health *= Settings.EnemyHealthMult; e._speed *= Settings.EnemySpeedMult; }
            var rot = Quaternion.Euler(0, yaw, 0);
            e.BuildBody(root, feet, rot, skin, shirt, pants, arm, pants * 0.85f);
            foreach (var p in new[] { e._head, e._uArmL, e._uArmR, e._uLegL, e._uLegR, e._lArmL, e._lArmR, e._lLegL, e._lLegR }) p.CanSever = kind != EnemyKind.Golem || p == e._head;
            e.AddEyes(kind == EnemyKind.Dummy ? new Color(0.08f, 0.08f, 0.08f) : new Color(0.9f, 0.15f, 0.1f));
            if (kind == EnemyKind.Dummy) { e._spring = 1500f; e._damper = 60f; }
            e.FinishBody();
            Sandbox.Register(root);
            return e;
        }

        /// <summary>Squelette physique commun (10 morceaux articulés) aux monstres et aux personnages.</summary>
        void BuildBody(GameObject root, Vector3 feet, Quaternion rot, Color skin, Color shirt, Color pants, Color arm, Color shoes)
        {
            var e = this;
            e._pelvis = e.Part("Pelvis", root, feet, rot, new Vector3(0, 0.92f, 0), new Vector3(0.36f, 0.2f, 0.2f), 8f, pants, null, Vector3.zero, 0, 0, 0, 0);
            e._chest = e.Part("Chest", root, feet, rot, new Vector3(0, 1.28f, 0), new Vector3(0.42f, 0.52f, 0.24f), 10f, shirt, e._pelvis, new Vector3(0, 1.03f, 0), -45, 30, 25, 20);
            e._head = e.Part("Head", root, feet, rot, new Vector3(0, 1.72f, 0), new Vector3(0.34f, 0.34f, 0.34f), 4f, skin, e._chest, new Vector3(0, 1.55f, 0), -40, 40, 50, 25);
            e._uArmL = e.Part("UpperArmL", root, feet, rot, new Vector3(-0.29f, 1.36f, 0), new Vector3(0.13f, 0.34f, 0.13f), 2.5f, arm, e._chest, new Vector3(-0.29f, 1.51f, 0), -50, 160, 60, 70);
            e._lArmL = e.Part("LowerArmL", root, feet, rot, new Vector3(-0.29f, 1.03f, 0), new Vector3(0.12f, 0.32f, 0.12f), 2f, arm, e._uArmL, new Vector3(-0.29f, 1.19f, 0), -5, 140, 10, 10);
            e._uArmR = e.Part("UpperArmR", root, feet, rot, new Vector3(0.29f, 1.36f, 0), new Vector3(0.13f, 0.34f, 0.13f), 2.5f, arm, e._chest, new Vector3(0.29f, 1.51f, 0), -50, 160, 60, 70);
            e._lArmR = e.Part("LowerArmR", root, feet, rot, new Vector3(0.29f, 1.03f, 0), new Vector3(0.12f, 0.32f, 0.12f), 2f, arm, e._uArmR, new Vector3(0.29f, 1.19f, 0), -5, 140, 10, 10);
            e._uLegL = e.Part("UpperLegL", root, feet, rot, new Vector3(-0.1f, 0.62f, 0), new Vector3(0.16f, 0.4f, 0.16f), 5f, pants, e._pelvis, new Vector3(-0.1f, 0.82f, 0), -40, 90, 15, 30);
            e._lLegL = e.Part("LowerLegL", root, feet, rot, new Vector3(-0.1f, 0.21f, 0), new Vector3(0.15f, 0.42f, 0.15f), 4f, shoes, e._uLegL, new Vector3(-0.1f, 0.42f, 0), -130, 5, 10, 10);
            e._uLegR = e.Part("UpperLegR", root, feet, rot, new Vector3(0.1f, 0.62f, 0), new Vector3(0.16f, 0.4f, 0.16f), 5f, pants, e._pelvis, new Vector3(0.1f, 0.82f, 0), -40, 90, 15, 30);
            e._lLegR = e.Part("LowerLegR", root, feet, rot, new Vector3(0.1f, 0.21f, 0), new Vector3(0.15f, 0.42f, 0.15f), 4f, shoes, e._uLegR, new Vector3(0.1f, 0.42f, 0), -130, 5, 10, 10);
            e._head.IsHead = true;
            e._lArmL.IsHand = e._lArmR.IsHand = true;
        }

        void AddEyes(Color eyeC)
        {
            float s = _scale;
            foreach (var x in new[] { -0.075f, 0.075f })
            {
                var eye = GameObject.CreatePrimitive(PrimitiveType.Cube);
                DestroyImmediate(eye.GetComponent<Collider>());
                eye.transform.SetParent(_head.transform, false);
                eye.transform.localPosition = new Vector3(x, 0.03f, 0.171f) * s;
                eye.transform.localScale = new Vector3(0.06f, 0.05f, 0.01f) * s;
                eye.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(eyeC);
            }
        }

        void FinishBody()
        {
            _totalMass = 0f;
            foreach (var p in _parts) _totalMass += p.Body.mass;
            // Pas de collisions entre morceaux (stabilité), y compris les armes tenues
            var cols = new List<Collider>();
            foreach (var p in _parts) cols.AddRange(p.GetComponentsInChildren<Collider>());
            for (int i = 0; i < cols.Count; i++)
                for (int j = i + 1; j < cols.Count; j++)
                    Physics.IgnoreCollision(cols[i], cols[j], true);
            SetDrives(_spring, _damper);
        }

        RagdollPart Part(string name, GameObject root, Vector3 feet, Quaternion rot, Vector3 center, Vector3 size, float mass, Color color,
                         RagdollPart parent, Vector3 anchor, float lowX, float highX, float yLim, float zLim)
        {
            float s = _scale;
            var go = new GameObject(name);
            go.layer = Layers.Enemy;
            go.transform.SetParent(root.transform, false);
            go.transform.SetPositionAndRotation(feet + rot * (center * s), rot);
            var col = go.AddComponent<BoxCollider>();
            col.size = size * s;
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = mass * s * s * s;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.solverIterations = 12;
            rb.solverVelocityIterations = 4;
            rb.angularDamping = 0.6f;
            rb.maxAngularVelocity = 25f;

            var vis = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(vis.GetComponent<Collider>());
            vis.name = "Visual";
            vis.layer = Layers.Enemy;
            vis.transform.SetParent(go.transform, false);
            vis.transform.localScale = size * s;
            color.a = 1f;
            vis.GetComponent<Renderer>().sharedMaterial = Mats.Lit(color, 0.15f);

            var part = go.AddComponent<RagdollPart>();
            part.Owner = this;
            part.Body = rb;
            part.Col = col;

            if (name.StartsWith("Lower") && name.Contains("Leg"))
                col.sharedMaterial = new PhysicsMaterial("Feet") { dynamicFriction = 0.15f, staticFriction = 0.2f, frictionCombine = PhysicsMaterialCombine.Minimum };

            if (parent != null)
            {
                var j = go.AddComponent<ConfigurableJoint>();
                j.connectedBody = parent.Body;
                j.autoConfigureConnectedAnchor = true;
                j.anchor = (anchor - center) * s;
                j.axis = Vector3.right;
                j.secondaryAxis = Vector3.up;
                j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Locked;
                j.angularXMotion = j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Limited;
                j.lowAngularXLimit = new SoftJointLimit { limit = lowX };
                j.highAngularXLimit = new SoftJointLimit { limit = highX };
                j.angularYLimit = new SoftJointLimit { limit = yLim };
                j.angularZLimit = new SoftJointLimit { limit = zLim };
                j.rotationDriveMode = RotationDriveMode.Slerp;
                j.projectionMode = JointProjectionMode.PositionAndRotation;
                j.enablePreprocessing = false;
                // Arracher un membre en tirant très fort dessus (style Blade & Sorcery)
                float s3 = s * s * s;
                if (Settings.Dismember) { j.breakForce = (name == "Head" ? 7000f : name.StartsWith("Lower") ? 5000f : 6500f) * s3; j.breakTorque = 4000f * s3; }
                part.Joint = j;
            }
            _parts.Add(part);
            return part;
        }

        void SetDrives(float spring, float damper)
        {
            float s3 = _scale * _scale * _scale;
            foreach (var p in _parts)
            {
                if (p.Joint == null) continue;
                p.Joint.slerpDrive = new JointDrive { positionSpring = spring * s3, positionDamper = damper * s3, maximumForce = float.MaxValue };
            }
        }

        /// <summary>Pose voulue d'un membre (rotation locale par rapport à son parent, en degrés autour de X).</summary>
        static void Pose(RagdollPart p, float x, float y = 0f, float z = 0f)
        {
            if (p == null || p.Joint == null || p.Detached) return;
            p.Joint.targetRotation = Quaternion.Inverse(Quaternion.Euler(x, y, z));
        }

        // ───────────────────────── Comportement ─────────────────────────
        void FixedUpdate()
        {
            if (_pelvis == null || _chest == null) return;
            if (!Alive)
            {
                if (Time.time - _deadTime > 35f) { FX.Poof(_chest.transform.position, _poofColor, 30); Destroy(gameObject); }
                return;
            }
            bool stunned = Time.time < _stunUntil;
            bool legsOk = _lLegL.Joint != null && _lLegR.Joint != null && _uLegL.Joint != null && _uLegR.Joint != null;
            if (!legsOk) { Die(); return; }

            var rig = VRRig.Instance;
            ChooseGoal(rig, out Vector3 target, out float stopDist, out float speedMul, out bool aggressive);
            var toT = target - _pelvis.transform.position; toT.y = 0f;
            float dist = toT.magnitude;
            var dir = dist > 0.01f ? toT / dist : _chest.transform.forward;
            if (!aggressive && dist <= stopDist && Spec != null && rig != null && Vector3.Distance(rig.Head.position, _head.transform.position) < 4f)
            {
                // Se tourner vers le joueur pour lui parler
                var tp = rig.Head.position - _pelvis.transform.position; tp.y = 0f;
                if (tp.sqrMagnitude > 0.01f) dir = tp.normalized;
            }

            float dt = Time.fixedDeltaTime;
            float s = _scale;
            bool grounded = Physics.Raycast(_pelvis.transform.position, Vector3.down, out var hit, 1.35f * s, Layers.WorldMask, QueryTriggerInteraction.Ignore);
            bool held = IsHeldByPlayer();

            if (!stunned && !held)
            {
                // Rester debout
                foreach (var p in new[] { _pelvis, _chest })
                {
                    var up = p.transform.up;
                    var torque = Vector3.Cross(up, Vector3.up) * 140f - p.Body.angularVelocity * 14f;
                    var fwd = p.transform.forward; fwd.y = 0f;
                    if (fwd.sqrMagnitude > 0.01f && _speed > 0f)
                    {
                        float yawErr = Vector3.SignedAngle(fwd.normalized, dir, Vector3.up) * Mathf.Deg2Rad;
                        torque.y = yawErr * 40f - p.Body.angularVelocity.y * 8f;
                    }
                    p.Body.AddTorque(torque, ForceMode.Acceleration);
                }
                if (grounded)
                {
                    float targetY = hit.point.y + 0.9f * s;
                    float err = targetY - _pelvis.transform.position.y;
                    float vy = _pelvis.Body.linearVelocity.y;
                    float up = Mathf.Max(0f, Physics.gravity.magnitude * 1.0f + 60f * err - 8f * vy);
                    _pelvis.Body.AddForce(Vector3.up * up * _totalMass * 0.85f, ForceMode.Force);

                    // Marcher vers le joueur (s'arrête à portée de coup)
                    float want = dist > stopDist * s ? _speed * speedMul : 0f;
                    var v = _pelvis.Body.linearVelocity; v.y = 0f;
                    var acc = (dir * want - v) * 5f;
                    _pelvis.Body.AddForce(acc * _totalMass * 0.6f, ForceMode.Force);
                    _chest.Body.AddForce(acc * _totalMass * 0.25f, ForceMode.Force);
                    _walkPhase += v.magnitude * dt * 5.5f / s;
                }
            }

            // Animation des membres
            float swing = Mathf.Sin(_walkPhase) * 32f;
            Pose(_uLegL, -swing); Pose(_uLegR, swing);
            Pose(_lLegL, Mathf.Max(0f, Mathf.Cos(_walkPhase)) * 45f);
            Pose(_lLegR, Mathf.Max(0f, -Mathf.Cos(_walkPhase)) * 45f);
            if (Kind == EnemyKind.Dummy)
            {
                Pose(_uArmL, 0, 0, -25); Pose(_uArmR, 0, 0, 25);
            }
            else if (Spec != null) AnimateCharacter(swing, dt, aggressive, dist);
            else if (_attackT >= 0f)
            {
                _attackT += dt;
                float k = Mathf.Clamp01(_attackT / 0.35f);
                float a = Mathf.Lerp(-160f, -50f, k);
                Pose(_uArmL, a); Pose(_uArmR, a);
                Pose(_lArmL, 0); Pose(_lArmR, 0);
                if (_attackT > 0.6f) _attackT = -1f;
            }
            else
            {
                // Bras tendus en avant (zombie) avec un léger balancement
                Pose(_uArmL, -85f + swing * 0.25f); Pose(_uArmR, -85f - swing * 0.25f);
                Pose(_lArmL, -10f); Pose(_lArmR, -10f);
            }
            Pose(_head, _attackT >= 0f ? 15f : Mathf.Sin(Time.time * 1.3f) * 6f);

            // Attaque à portée
            if (Spec != null) { if (!stunned) CharacterAttack(rig, target, dist, aggressive); }
            else if (!stunned && Settings.EnemiesAttack && _hitDamage > 0f && dist < 1.1f * s && Time.time > _nextAttack && Mathf.Abs(target.y - _head.transform.position.y) < 1.2f * s)
            {
                _nextAttack = Time.time + Random.Range(1.1f, 1.7f);
                _attackT = 0f;
                _attackHitDone = false;
            }
            if (Spec == null && _attackT > 0.25f && !_attackHitDone) { _attackHitDone = true; HitTargetNpc(); }
            if (Time.time > _nextGroan && Kind == EnemyKind.Zombie && dist < 10f)
            {
                _nextGroan = Time.time + Random.Range(3f, 7f);
                Sfx.Play(Sfx.Hurt, _head.transform.position, 0.35f, Random.Range(0.35f, 0.5f));
            }
        }

        bool IsHeldByPlayer()
        {
            var rig = VRRig.Instance;
            if (rig == null) return false;
            var a = rig.LeftHand.Held; var b = rig.RightHand.Held;
            if (a == null && b == null) return false;
            foreach (var p in _parts) if (p.Body == a || p.Body == b) return true;
            return false;
        }

        // ───────────────────────── Dégâts ─────────────────────────
        public void TakeHit(RagdollPart part, float damage, bool sever, Vector3 relVel, Vector3 point)
        {
            if (damage <= 0f) return;
            if (part.Detached) { FX.Poof(point, _poofColor, 4); return; }
            if (part.IsHead) damage *= 1.6f;
            FX.Hit(point, _poofColor, Mathf.Clamp((int)(damage / 4f), 3, 14));
            if (sever && part.CanSever && !part.Detached && damage > 9f) Sever(part);
            ApplyDamage(damage, damage > 16f ? Mathf.Clamp(damage / 40f, 0.4f, 1.6f) : 0f);
        }

        public void TakeDamage(float damage, RagdollPart part, bool explosive)
        {
            if (explosive) { foreach (var p in _parts) if (p.CanSever && !p.Detached && p != _head && Random.value < damage / 400f) Sever(p); }
            ApplyDamage(damage, explosive ? 2.5f : Mathf.Clamp(damage / 40f, 0f, 1.5f));
        }

        void ApplyDamage(float damage, float stun)
        {
            if (!Alive) return;
            if (Kind == EnemyKind.Dummy) { _stunUntil = Time.time + Mathf.Min(stun, 0.8f); return; }
            Health -= damage;
            if (stun > 0f)
            {
                _stunUntil = Mathf.Max(_stunUntil, Time.time + stun);
                SetDrives(_spring * 0.15f, _damper * 0.5f);
                CancelInvoke(nameof(RestoreDrives));
                Invoke(nameof(RestoreDrives), stun);
            }
            if (Health <= 0f) Die();
        }

        void RestoreDrives() { if (Alive) SetDrives(_spring, _damper); }

        /// <summary>Un membre a été arraché (articulation cassée par une traction trop forte).</summary>
        public void OnLimbRipped(RagdollPart p)
        {
            if (p.Detached) return;
            p.Joint = null;
            p.Detached = true;
            FX.Hit(p.transform.position, _poofColor, 26);
            Sfx.Play(Sfx.Break, p.transform.position, 1f, 0.6f);
            if (p.gameObject.GetComponent<Items.Grabbable>() == null) p.gameObject.AddComponent<Items.Grabbable>().DisplayName = "Morceau";
            if (Kind != EnemyKind.Dummy) ApplyDamage(p.IsHead ? 9999f : 35f, 1.5f);
            else if (p.IsHead) Health = 0f;
        }

        void Sever(RagdollPart p)
        {
            if (p.Joint == null) return;
            Destroy(p.Joint);
            p.Joint = null;
            p.Detached = true;
            FX.Hit(p.transform.position, _poofColor, 24);
            Sfx.Play(Sfx.Break, p.transform.position, 0.9f, 0.7f);
            p.gameObject.AddComponent<Items.Grabbable>().DisplayName = "Morceau";
            if (p.IsHead) Die();
        }

        void Die()
        {
            if (_deadTime > 0f) return;
            Health = 0f;
            _deadTime = Time.time;
            SetDrives(0f, 2f);
            FX.Poof(_chest.transform.position, _poofColor, 30);
            Sfx.Play(Sfx.Hurt, _chest.transform.position, 0.8f, 0.45f);
            if (IsHostile) { Sandbox.Instance?.OnEnemyKilled(); Stats.Kills++; }
        }

        /// <summary>Appelé quand un membre touche la tête du joueur.</summary>
        public void OnTouchPlayer(RagdollPart part)
        {
            if (!Alive || !part.IsHand || _attackT < 0f || Time.time < _stunUntil || part.Detached) return;
            if (!IsHostile) return;
            var rig = VRRig.Instance;
            if (rig == null) return;
            if (part.LastPlayerHit + 0.8f > Time.time) return;
            part.LastPlayerHit = Time.time;
            if (_targetChar != null || _targetAnimal != null) return; // il frappe quelqu'un d'autre
            rig.Damage(_hitDamage * Settings.EnemyDamageMult);
            var push = rig.Head.position - _chest.transform.position; push.y = 0f;
            rig.Knockback(push.normalized * 3.5f * _scale + Vector3.up * 2f);
            Sfx.Play(Sfx.Hit, rig.Head.position, 1f, 0.8f);
        }
    }

    /// <summary>Morceau de ragdoll (tête, bras…). Se blesse aussi s'il percute violemment le décor.</summary>
    public sealed class RagdollPart : MonoBehaviour
    {
        public RagdollEnemy Owner;
        public Rigidbody Body;
        public BoxCollider Col;
        public ConfigurableJoint Joint;
        public bool IsHead, IsHand, CanSever, Detached;
        public float LastPlayerHit = -10f;
        float _nextSelfHit;

        void OnJointBreak(float force)
        {
            if (Owner != null) Owner.OnLimbRipped(this);
        }

        void OnCollisionEnter(Collision c)
        {
            if (Owner == null || !Owner.Alive) return;
            float speed = c.relativeVelocity.magnitude;
            if (speed < 7f || Time.time < _nextSelfHit) return;
            // Les impacts avec une arme sont gérés par l'arme (ImpactDealer)
            if (c.collider.GetComponentInParent<Items.ImpactDealer>() != null) return;
            _nextSelfHit = Time.time + 0.3f;
            Owner.TakeDamage((speed - 7f) * 7f, this, false);
            Sfx.Impact(c.GetContact(0).point, speed, false);
            if (c.collider.GetComponent<Chunk>() != null && speed > 12f && VoxelWorld.Instance != null)
            {
                var p = VoxelWorld.ToBlock(c.GetContact(0).point - c.GetContact(0).normal * 0.1f);
                VoxelWorld.Instance.Damage(p, (speed - 10f) * 0.6f);
            }
        }
    }
}
