using System.Collections.Generic;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Enemies
{
    public enum EnemyKind { Zombie, Golem, Dummy, Human }

    /// <summary>
    /// Ennemi « ragdoll actif » en cubes : un vrai corps physique (10 morceaux articulés) qui suit une animation parfaite avec ses muscles,
    /// qui marche vers le joueur et frappe. On peut le frapper, l'attraper, le lancer, lui trancher un membre (pas de sang :
    /// des nuages de poussière). Mort = il devient tout mou.
    /// </summary>
    public sealed partial class RagdollEnemy : MonoBehaviour
    {
        public static readonly List<RagdollEnemy> All = new List<RagdollEnemy>();
        public EnemyKind Kind;
        /// <summary>Visage animé (personnages et zombies).</summary>
        public FaceBase Face;
        public float Health { get; private set; }
        public bool Alive => Health > 0f;

        RagdollPart _pelvis, _chest, _head, _uArmL, _lArmL, _uArmR, _lArmR, _uLegL, _lLegL, _uLegR, _lLegR;
        readonly List<RagdollPart> _parts = new List<RagdollPart>();
        float _scale, _speed, _hitDamage, _totalMass;
        float _stunUntil, _nextAttack, _attackT = -1f, _walkPhase, _deadTime, _nextGroan;
        float _spring = 900f, _damper = 45f, _stunFloor = 0.05f;
        bool _attackHitDone;
        Color _poofColor;

        public float SpawnTime { get; private set; }
        void Awake() { All.Add(this); SpawnTime = Time.time; }
        void OnDestroy() => All.Remove(this);

        /// <summary>Élimine l'ennemi (menu).</summary>
        /// <summary>Mannequin d'entraînement : cible peinte sur le torse, sangles et cordes.</summary>
        void DressDummy(float yaw)
        {
            void Add(PrimitiveType t, Transform part, Vector3 pos, Quaternion rot, Vector3 size, Color c) { var g = GameObject.CreatePrimitive(t); var k = g.GetComponent<Collider>(); k.enabled = false; Destroy(k); g.name = "Déco"; g.transform.SetPositionAndRotation(pos, rot); g.transform.localScale = size; g.transform.SetParent(part, true); g.GetComponent<Renderer>().sharedMaterial = Mats.Lit(c, 0.25f); }
            if (_chest == null) return; var ct = _chest.transform; var cb = _chest.GetComponentInChildren<Renderer>(); var f = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward; var b = cb != null ? cb.bounds : new Bounds(ct.position, new Vector3(0.5f, 0.6f, 0.3f)); float ez = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(f.x), 0, Mathf.Abs(f.z)))); var face = b.center + f * (ez + 0.004f); var q = Quaternion.LookRotation(f) * Quaternion.Euler(90f, 0, 0);
            var cols = new[] { new Color(0.92f, 0.90f, 0.84f), new Color(0.72f, 0.10f, 0.08f), new Color(0.92f, 0.90f, 0.84f), new Color(0.72f, 0.10f, 0.08f) }; for (int i = 0; i < 4; i++) { float r = (0.34f - i * 0.085f) * _scale; Add(PrimitiveType.Cylinder, ct, face + f * (0.002f * i), q, new Vector3(r, 0.004f, r), cols[i]); }
            var rope = new Color(0.52f, 0.40f, 0.22f); foreach (float y in new[] { -0.92f, 0.94f }) Add(PrimitiveType.Cube, ct, b.center + Vector3.up * b.extents.y * y, Quaternion.LookRotation(f), new Vector3((Mathf.Abs(Vector3.Dot(b.size, Vector3.Cross(Vector3.up, f)))) + 0.03f, 0.045f, ez * 2f + 0.03f), rope);
        }

        public void Kill() { if (Kind == EnemyKind.Dummy) { FX.Poof(_chest.transform.position, _poofColor, 30); Destroy(gameObject); return; } Die(); }

        // ───────────────────────── Création ─────────────────────────
        static bool _guardian;
        /// <summary>Gardien des temples : golem colossal en pierre sombre.</summary>
        public static RagdollEnemy SpawnGuardian(Vector3 feet, float yaw) { _guardian = true; try { return Spawn(EnemyKind.Golem, feet, yaw); } finally { _guardian = false; } }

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
                    if (_guardian) { s = 1.95f; e._speed = 1.05f; e._hitDamage = 24f; skin = new Color(0.34f, 0.33f, 0.37f); shirt = skin * 0.92f; pants = skin * 0.85f; arm = skin; }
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
            if (kind == EnemyKind.Zombie) e.Face = Enemies.Face.Build(e._head.transform, s, skin, new Color(0.8f, 0.12f, 0.06f), skin * 0.45f, true);
            else e.AddEyes(kind == EnemyKind.Dummy ? new Color(0.08f, 0.08f, 0.08f) : new Color(0.9f, 0.15f, 0.1f));
            if (kind == EnemyKind.Dummy) { e._spring = 1500f; e._damper = 60f; e.DressDummy(yaw); }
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
            if (Bleeds) Anatomy.Build(_parts, Female);
            BodyProxy.Attach(gameObject, 9f, _chest.transform);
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
            rb.maxAngularVelocity = 50f;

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
            part.Parent = parent;
            part.BindCenter = center * s;
            part.BindPivot = (parent != null ? anchor : center) * s;
            part.Muscle = name.Contains("Arm") ? 0.8f : name == "Head" ? 0.9f : 1f;
            part.Thick = Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * s;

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
                // Les articulations ne cèdent que si le joueur tire dessus (pas en tombant ni en se cognant)
                part.TearForce = (name == "Head" ? 7000f : name.StartsWith("Lower") ? 5000f : 6500f) * s3;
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
                float q = p.Fracture > 0 ? 0.02f : p.Parent != null && p.Parent.Fracture > 0 ? 0.08f : 1f;   // os brisé : plus rien ne tient le membre
                p.Joint.slerpDrive = new JointDrive { positionSpring = spring * s3 * q, positionDamper = damper * s3 * Mathf.Max(0.04f, q), maximumForce = float.MaxValue };
            }
        }

        /// <summary>Pose voulue d'un membre (rotation locale par rapport à son parent, en degrés).</summary>
        // ── Démarche réaliste des personnages importés ──
        Vector3 _sway;
        /// <summary>Phase de marche (radians), lacet du corps, vitesse et poids de l'animation (0 = ragdoll) : lus par ModelAnim.</summary>
        public float WalkPhase => _walkPhase;
        public float RootYaw => _rootYaw;
        public float MoveSpeed => _moveSpeed;
        public float AnimWeight { get; private set; }
        public bool Female => Spec != null && (Spec.LongHair || (Spec.Model != null && Spec.Model.ToLowerInvariant().Contains("girl")));

        /// <summary>
        /// Démarche humaine : cuisse plus ample vers l'avant, genou qui amortit l'appui puis se plie au passage,
        /// bassin qui tourne, bascule (hanche qui descend côté jambe libre) et se déporte sur la jambe d'appui,
        /// épaules en contre-rotation, bras qui balancent avec le coude qui se plie vers l'avant.
        /// À l'arrêt : transfert de poids lent d'une jambe à l'autre, respiration, bras détendus.
        /// </summary>
        void ModelGait(float spd, float amp, float lean, bool aggressive, float dist)
        {
            float phi = _walkPhase, sp = Mathf.Sin(phi), cp = Mathf.Cos(phi);
            float w = Mathf.Clamp01(spd / 1.2f);
            bool fem = Female;
            float t = Time.time + GetInstanceID() * 0.13f;
            // Jambes
            float FwdBias(float v) => v > 0f ? v : v * 0.62f;
            float thL = -amp * FwdBias(sp), thR = -amp * FwdBias(-sp);
            float swingK = 14f + amp * 1.45f;
            float StanceBump(float ph) { float u = Mathf.Repeat(ph, Mathf.PI * 2f); return u > Mathf.PI * 0.5f && u < Mathf.PI ? Mathf.Sin((u - Mathf.PI * 0.5f) * 2f) : 0f; }
            float knL = Mathf.Max(0f, cp) * swingK + StanceBump(phi) * 11f * w + 4f;
            float knR = Mathf.Max(0f, -cp) * swingK + StanceBump(phi + Mathf.PI) * 11f * w + 4f;
            // Pieds rapprochés de l'axe (démarche féminine : un pied devant l'autre)
            float add = fem ? 3.5f : 1.5f;
            // Bassin : rotation, bascule et déport latéral
            float sway = (fem ? 7f : 4f) * w;
            float idleShift = (1f - w) * Mathf.Sin(t * 0.45f);
            float pelRoll = sway * cp + idleShift * 3f;
            float pelYaw = -amp * (fem ? 0.26f : 0.2f) * sp;
            _pelvis.TargetLocal = Quaternion.Euler(0f, pelYaw, pelRoll);
            _sway = new Vector3((fem ? 0.035f : 0.022f) * cp * w + idleShift * 0.02f, 0f, 0f) * _scale;
            Pose(_uLegL, thL, 0f, add - pelRoll * 0.6f); Pose(_uLegR, thR, 0f, -add - pelRoll * 0.6f);
            // L'appui à l'arrêt : la jambe qui porte est tendue, l'autre fléchit un peu
            Pose(_lLegL, knL + Mathf.Max(0f, idleShift) * 7f);
            Pose(_lLegR, knR + Mathf.Max(0f, -idleShift) * 7f);
            // Buste : contre-rotation des épaules, garde les épaules horizontales, respiration
            float breathe = Mathf.Sin(t * 1.6f);
            Pose(_chest, lean + breathe * 1.5f - amp * 0.05f * Mathf.Abs(cp), -pelYaw * 1.6f, -pelRoll * 0.85f);
            // Bras (sauf attaque, visée, salut)
            bool busyArms = _attackT >= 0f || Time.time < _bubbleUntil || (aggressive && Spec != null && (Spec.Ranged || Spec.Mage) && dist < 26f);
            if (!busyArms)
            {
                float swing = amp * 0.6f * sp;           // bras gauche en avant quand la jambe droite avance
                float aL = -swing, aR = swing;
                float elbowL = -8f - 22f * Mathf.Max(0f, -aL / Mathf.Max(1f, amp * 0.6f)) * w - 4f * (1f - w);
                float elbowR = -8f - 22f * Mathf.Max(0f, -aR / Mathf.Max(1f, amp * 0.6f)) * w - 4f * (1f - w);
                float drift = (1f - w) * Mathf.Sin(t * 0.7f) * 2f;
                float guard = aggressive && Spec != null && !Spec.Ranged && !Spec.Mage ? -35f : 0f;
                Pose(_uArmL, aL + drift + breathe * 0.8f, 0f, -1f - (fem ? 1f : 2.5f) - pelRoll * 0.4f);
                Pose(_uArmR, aR + guard - drift + breathe * 0.8f, 0f, 1f + (fem ? 1f : 2.5f) - pelRoll * 0.4f);
                Pose(_lArmL, elbowL);
                Pose(_lArmR, guard < 0f ? -60f : elbowR);
            }
        }

        static void Pose(RagdollPart p, float x, float y = 0f, float z = 0f)
        {
            if (p == null || p.Detached) return;
            var q = Quaternion.Euler(x, y, z);
            p.TargetLocal = q;
            if (p.Joint != null) p.Joint.targetRotation = Quaternion.Inverse(q);
        }

        // ───────────────────────── Moteur « marionnette + muscles » ─────────────────────────
        // Une animation parfaite (marche, course, respiration, regard) est calculée à chaque pas physique ;
        // chaque morceau du corps physique la suit avec la force de ses muscles (_strength). Un coup affaiblit
        // les muscles : il chancelle, ou s'effondre en ragdoll puis se relève.
        Vector3 _rootPos, _lastPelvisTarget;
        float _rootYaw, _rootVy, _moveSpeed, _strength = 1f, _rise = 1f, _riseFrom, _headYaw, _headPitch;
        bool _rootInit, _wasResync;

        void InitRoot()
        {
            _rootInit = true;
            var f = _pelvis.transform.forward; f.y = 0f;
            _rootYaw = f.sqrMagnitude > 0.01f ? Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg : 0f;
            var pp = _pelvis.Body.position;
            _rootPos = new Vector3(pp.x, GroundBelow(pp), pp.z);
            _lastPelvisTarget = pp;
        }

        void ResyncRoot()
        {
            var pp = _pelvis.Body.position;
            var f = _pelvis.transform.forward; f.y = 0f;
            if (f.sqrMagnitude > 0.09f) _rootYaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            float gy = GroundBelow(pp);
            _rootPos = new Vector3(pp.x, Mathf.Max(gy, pp.y - 0.92f * _scale), pp.z);
            _rootVy = Mathf.Min(0f, _pelvis.Body.linearVelocity.y);
            _moveSpeed = 0f;
            _lastPelvisTarget = pp;
        }

        /// <summary>Hauteur du sol sous un point (blocs voxel, sinon rayon physique).</summary>
        float GroundBelow(Vector3 p)
        {
            var w = VoxelWorld.Instance;
            if (w == null)
                return Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out var h, 60f, Layers.WorldMask, QueryTriggerInteraction.Ignore) ? h.point.y : p.y - 1f;
            int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
            int y = Mathf.FloorToInt(p.y + 0.5f);
            for (int i = 0; i < 80 && y >= 0; i++, y--)
                if (w.IsSolid(new Vector3Int(x, y, z))) return y + 1f;
            return 0f;
        }

        /// <summary>Peut-il poser les pieds en p en partant de la hauteur curY ? (marche ≤ 1 bloc, place pour la tête, pas d'eau profonde)</summary>
        bool CanStand(Vector3 p, float curY, out float gy)
        {
            float s = _scale;
            gy = curY;
            var w = VoxelWorld.Instance;
            if (w == null)
            {
                if (!Physics.Raycast(p + Vector3.up * (1.1f * s), Vector3.down, out var h, 4f * s, Layers.WorldMask, QueryTriggerInteraction.Ignore)) return false;
                gy = h.point.y;
                return gy - curY <= 1.05f * s;
            }
            int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
            int top = Mathf.FloorToInt(curY + 1.05f * s);
            if (w.IsSolid(new Vector3Int(x, top, z))) return false;
            int y = top - 1, found = int.MinValue;
            for (int i = 0; i < 40 && y >= 0; i++, y--)
                if (w.IsSolid(new Vector3Int(x, y, z))) { found = y; break; }
            gy = found == int.MinValue ? curY - 40f : found + 1f;
            int head = Mathf.CeilToInt(1.85f * s);
            for (int k = 0; k < head; k++)
                if (w.IsSolid(new Vector3Int(x, Mathf.FloorToInt(gy) + k, z))) return false;
            if (w.IsWater(new Vector3(p.x, gy + 1.1f * s, p.z))) return false;
            return true;
        }

        void MoveRoot(Vector3 dir, float dist, float stopDist, float speedMul, bool stunned, bool turn, float dt)
        {
            float s = _scale;
            var fwd = Quaternion.Euler(0, _rootYaw, 0) * Vector3.forward;
            float wantSpeed = (!stunned && _speed > 0f && dist > stopDist * s && _rise >= 1f) ? _speed * speedMul : 0f;
            if (Crawling) wantSpeed = _crawlArms ? Mathf.Min(wantSpeed, 0.32f * s) * (0.35f + 0.65f * Mathf.Max(0f, -Mathf.Sin(_walkPhase))) : 0f;
            if (turn && Kind != EnemyKind.Dummy && dir.sqrMagnitude > 0.01f)
            {
                float targetYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                _rootYaw = Mathf.MoveTowardsAngle(_rootYaw, targetYaw, (220f + 120f * _moveSpeed) * dt * (stunned ? 0.3f : 1f));
                fwd = Quaternion.Euler(0, _rootYaw, 0) * Vector3.forward;
                wantSpeed *= Mathf.Lerp(0.2f, 1f, Mathf.Clamp01(Vector3.Dot(fwd, dir)));
            }
            // Recul, pas de côté, esquive : il se déplace sans se retourner
            _gaitSign = 1f;
            if (!turn && dir.sqrMagnitude > 0.01f && wantSpeed > 0f) { if (Vector3.Dot(fwd, dir) < -0.2f) _gaitSign = -1f; fwd = dir; }
            _moveSpeed = Mathf.MoveTowards(_moveSpeed, wantSpeed, dt * (Time.time < _dodgeUntil ? 14f : wantSpeed > _moveSpeed ? 2.6f : 4.5f) * s);

            float gy;
            bool onGround = _rootVy == 0f && !_airborne;
            if (_leapUntil > Time.time)
            {
                // Saut par-dessus un trou : élan vers l'avant jusqu'à l'atterrissage
                var next = _rootPos + _leapDir * (_leapSpeed * dt);
                if (CanStand(next, _rootPos.y, out _)) { _rootPos.x = next.x; _rootPos.z = next.z; }
            }
            else if (_moveSpeed > 0.01f)
            {
                // Avance ; s'il y a un mur, essaie de le contourner en biais ; ne descend jamais une falaise
                bool moved = false;
                foreach (float a in new[] { 0f, 45f, -45f, 80f, -80f })
                {
                    var d = Quaternion.Euler(0, a, 0) * fwd;
                    var next = _rootPos + d * (_moveSpeed * dt * (a == 0f ? 1f : 0.7f));
                    // Marche à monter (plus d'un demi-bloc) : il saute d'abord
                    if (a == 0f && onGround && !Crawling && CanStand(_rootPos + d * (0.55f * s), _rootPos.y, out float ga) && ga - _rootPos.y > 0.45f * s && ga - _rootPos.y <= 1.1f * s)
                    {
                        Jump(ga - _rootPos.y + 0.3f * s);
                        moved = true;
                        break;
                    }
                    if (CanWalk(_rootPos + d * (0.32f * s), _rootPos.y, out _) && CanWalk(next, _rootPos.y, out gy))
                    {
                        // Pas encore assez haut pour poser le pied sur la marche : on attend d'être en l'air
                        if (gy - _rootPos.y > 0.45f * s && !_airborne) { if (onGround && !Crawling) Jump(gy - _rootPos.y + 0.3f * s); moved = true; break; }
                        _rootPos.x = next.x; _rootPos.z = next.z;
                        if (a != 0f) _rootYaw = Mathf.MoveTowardsAngle(_rootYaw, _rootYaw + a, 90f * dt);
                        moved = true;
                        break;
                    }
                    // Trou devant : il saute par-dessus s'il voit où atterrir (jusqu'à 3 blocs plus loin)
                    if (a == 0f && onGround && !Crawling && !CanWalk(_rootPos + d * (0.6f * s), _rootPos.y, out _))
                    {
                        for (float jd = 1.6f; jd <= 3.4f; jd += 0.45f)
                        {
                            var land = _rootPos + d * (jd * s);
                            if (CanWalk(land, _rootPos.y + 0.6f * s, out float gl) && Mathf.Abs(gl - _rootPos.y) <= 1.05f * s
                                && CanStand(_rootPos + d * (jd * 0.5f * s), _rootPos.y + 1f * s, out _))
                            {
                                float up = Mathf.Max(0f, gl - _rootPos.y) + 0.7f * s;
                                float vy = Jump(up);
                                float air = vy / 9.81f + Mathf.Sqrt(2f * Mathf.Max(0.1f, up - (gl - _rootPos.y)) / 9.81f);
                                _leapDir = d; _leapSpeed = (jd * s) / Mathf.Max(0.25f, air); _leapUntil = Time.time + air;
                                moved = true;
                                break;
                            }
                        }
                        if (moved) break;
                    }
                }
                if (!moved) _moveSpeed = Mathf.MoveTowards(_moveSpeed, 0f, dt * 8f);
            }
            // Hauteur : petites marches en douceur, sauts et chutes avec la gravité
            if (!CanStand(_rootPos, _rootPos.y, out gy)) gy = GroundBelow(_rootPos + Vector3.up * 0.9f * s);
            if (_rootVy > 0f || gy < _rootPos.y - 0.001f)
            {
                _rootVy -= 9.81f * dt;
                _rootPos.y += _rootVy * dt;
                if (_rootVy <= 0f && _rootPos.y <= gy) { _rootPos.y = gy; _rootVy = 0f; _airborne = false; _leapUntil = 0f; }
                else _airborne = true;
            }
            else { _rootPos.y = Mathf.MoveTowards(_rootPos.y, gy, dt * 5f * s); _rootVy = 0f; _airborne = false; }
        }

        bool _tearArmed;

        /// <summary>Arrachage possible uniquement pendant que le joueur tient le corps.</summary>
        void SetTearable(bool on)
        {
            _tearArmed = on;
            float s3 = _scale * _scale * _scale;
            foreach (var p in _parts)
            {
                if (p.Joint == null || p.Detached) continue;
                bool ok = on && Settings.Dismember && !NoGore;
                p.Joint.breakForce = ok ? p.TearForce : float.PositiveInfinity;
                p.Joint.breakTorque = ok ? 4000f * s3 : float.PositiveInfinity;
            }
        }

        /// <summary>Dernier contact avec un autre PNJ vivant (pour ne pas chanceler à cause de lui).</summary>
        [System.NonSerialized] public float NpcContactUntil;
        public Vector3 RootPos => _rootPos;
        /// <summary>Corps inerte (lancé, assommé) : ses impacts comptent.</summary>
        public bool Thrown => _strength < 0.35f || IsHeldByPlayer();
        public float BodyRadius => 0.34f * _scale;

        /// <summary>Évitement : les PNJ s'écartent les uns des autres et contournent celui qui est devant.</summary>
        void Separate(ref Vector3 dir, ref float speedMul, float dt)
        {
            if (!_rootInit) return;
            Vector3 push = Vector3.zero, side = Vector3.zero;
            float slow = 1f;
            var fwd = dir;
            for (int i = 0; i < All.Count; i++)
            {
                var o = All[i];
                if (o == null || o == this || !o.Alive || !o._rootInit) continue;
                var d = _rootPos - o._rootPos;
                if (Mathf.Abs(d.y) > 1.6f * _scale) continue;
                d.y = 0f;
                float r = BodyRadius + o.BodyRadius;
                float range = r + 1.1f * _scale;
                float m2 = d.sqrMagnitude;
                if (m2 > range * range) continue;
                float m = Mathf.Sqrt(m2);
                var n = m > 0.001f ? d / m : Quaternion.Euler(0, GetInstanceID() % 360, 0) * Vector3.forward;
                // Chevauchement : on se décale directement (sans passer par la physique)
                if (m < r)
                {
                    var step = n * Mathf.Min(r - m, 1.5f * dt * _scale);
                    if (CanStand(_rootPos + step, _rootPos.y, out _)) _rootPos += step;
                }
                float w = 1f - Mathf.Clamp01((m - r) / (range - r));
                push += n * w;
                // Quelqu'un juste devant : on ralentit et on le contourne par le côté
                float ahead = Vector3.Dot(-n, fwd);
                if (ahead > 0.55f && m < r + 0.8f * _scale)
                {
                    slow = Mathf.Min(slow, Mathf.Lerp(0.25f, 1f, (m - r) / (0.8f * _scale)));
                    var right = Vector3.Cross(Vector3.up, fwd);
                    float sgn = Vector3.Dot(right, -n) > 0f ? -1f : 1f; // passe du côté opposé
                    if (Mathf.Abs(Vector3.Dot(right, -n)) < 0.08f) sgn = (GetInstanceID() & 1) == 0 ? 1f : -1f;
                    side += right * sgn * w;
                }
            }
            if (push == Vector3.zero && side == Vector3.zero) return;
            var nd = fwd + push * 0.9f + side * 1.2f;
            nd.y = 0f;
            if (nd.sqrMagnitude > 0.0001f) dir = nd.normalized;
            speedMul *= slow;
        }

        bool _airborne;
        float _leapUntil, _leapSpeed;
        Vector3 _leapDir;

        /// <summary>Saute pour monter de « height » mètres ; renvoie la vitesse verticale donnée.</summary>
        float Jump(float height)
        {
            float vy = Mathf.Sqrt(2f * 9.81f * Mathf.Max(0.2f, height));
            _rootVy = vy;
            _airborne = true;
            return vy;
        }

        /// <summary>Comme CanStand, mais refuse de descendre plus de 3 blocs (il ne se jette pas d'une falaise).</summary>
        bool CanWalk(Vector3 p, float curY, out float gy) => CanStand(p, curY, out gy) && curY - gy <= 3.2f * _scale;

        // ───────────────────────── Comportement ─────────────────────────
        void FixedUpdate()
        {
            if (_pelvis == null || _chest == null) return;
            if (!Alive)
            {
                DeathStep(Time.fixedDeltaTime);
                if (Time.time - _deadTime > 35f) { FX.Poof(_chest.transform.position, _poofColor, 30); Destroy(gameObject); }
                return;
            }
            float dt = Time.fixedDeltaTime;
            if (FarStep()) { if ((_farTick++ & 3) != 0) return; dt *= 4f; }
            bool stunned = Time.time < _stunUntil;
            bool legsOk = _lLegL.Joint != null && _lLegR.Joint != null && _uLegL.Joint != null && _uLegR.Joint != null
                          && !_lLegL.Stumped && !_lLegR.Stumped && !_uLegL.Stumped && !_uLegR.Stumped;
            if (!legsOk && !GoreSurvive) { Die(); return; }
            // Hémorragie : vidé de son sang, il meurt ; affaibli, il ne tient plus debout
            if (GoreSurvive)
            {
                if (_dying) Bleed(1.8f * Time.fixedDeltaTime);
                if (Blood <= 0f) { BleedOut(); return; }
                _pain = Mathf.MoveTowards(_pain, 0f, Time.fixedDeltaTime * 0.08f);
            }
            Crawling = !legsOk || CantStand || (GoreSurvive && (Blood < 24f || _dying));
            _crawlArms = ArmOk(false) || ArmOk(true);
            _tone = _strength; InjuryStep(Time.fixedDeltaTime);
            if (!Alive) return;
            if (Crawling && Alive && Time.time > _nextMoan && Settings.Gore) { _nextMoan = Time.time + Random.Range(2.5f, 5.5f); Moan(); }
            if (!_rootInit) InitRoot();

            float s = _scale;
            var rig = VRRig.Instance;
            ChooseGoal(rig, out Vector3 target, out float stopDist, out float speedMul, out bool aggressive);
            DuelGoal(rig, ref target, ref stopDist, ref speedMul, aggressive);
            ReactGoal(ref target, ref stopDist, ref speedMul, ref aggressive);
            var toT = target - _rootPos; toT.y = 0f;
            float dist = toT.magnitude;
            var dir = dist > 0.01f ? toT / dist : Quaternion.Euler(0, _rootYaw, 0) * Vector3.forward;
            bool turn = dist > stopDist * s * 0.7f || aggressive;
            bool talking = !aggressive && dist <= stopDist * s && Spec != null && rig != null && Vector3.Distance(rig.Head.position, _head.transform.position) < 4f;
            if (talking)
            {
                // Se tourner vers le joueur pour lui parler
                var tp = rig.Head.position - _rootPos; tp.y = 0f;
                if (tp.sqrMagnitude > 0.01f) { dir = tp.normalized; turn = true; }
            }
            bool held = IsHeldByPlayer();
            if (held != _tearArmed) SetTearable(held);
            if (!held) Separate(ref dir, ref speedMul, dt);
            ReactSteer(ref dir, ref speedMul, ref turn);

            // Force des muscles
            float want = held ? 0.3f : stunned ? _stunFloor : Swimming ? 0.22f : 1f;
            _strength = _strength < want ? Mathf.MoveTowards(_strength, want, dt * 0.85f) : Mathf.MoveTowards(_strength, want, dt * 6f);
            bool resync = held || _strength < 0.35f;
            if (resync) { ResyncRoot(); _rise = 0f; }
            else
            {
                if (_wasResync) { _riseFrom = Mathf.Min(0f, _pelvis.Body.position.y - _rootPos.y - 0.92f * s); if (_riseFrom > -0.12f * s) { _riseFrom = 0f; _rise = 1f; } }
                _rise = Mathf.MoveTowards(_rise, 1f, dt / 0.9f);
                // Poussé (par le joueur, un autre personnage…) : il recule d'un pas, et chancelle si c'est fort
                var shove = _pelvis.Body.position - _lastPelvisTarget; shove.y = 0f;
                float sm = shove.magnitude;
                if (sm > 0.06f * s && CanStand(_rootPos + shove, _rootPos.y, out _))
                {
                    _rootPos += shove * Mathf.Min(1f, 3f * dt);
                    // Un simple frôlement avec un autre PNJ ne le fait pas tomber
                    if (sm > 0.4f * s && Time.time > NpcContactUntil) _strength -= (sm - 0.4f * s) * 3f * dt;
                    if (sm > 0.22f * s && Time.time > NpcContactUntil && Time.time > _staggerUntil) Stagger(shove, sm / s);
                }
                MoveRoot(dir, dist, stopDist, speedMul, stunned, turn, dt);
            }
            _wasResync = resync;
            ReactPhysics(resync, dt);
            if (Crawling) { CrawlAnimate(resync, held, dt, rig, aggressive, dist); return; }

            // ── Animation procédurale ──
            float spd = _moveSpeed / s;
            float amp = Mathf.Clamp(spd * 21f, 0f, 42f);
            if (amp > 1f)
            {
                float stepLen = 2f * 0.82f * s * Mathf.Sin(amp * Mathf.Deg2Rad);
                _walkPhase += _gaitSign * _moveSpeed * dt / (2f * stepLen) * Mathf.PI * 2f;
            }
            float sp = Mathf.Sin(_walkPhase), cp = Mathf.Cos(_walkPhase);
            float rise = Mathf.SmoothStep(0f, 1f, _rise);
            float offsetY = _riseFrom * (1f - rise);
            float crouch = Mathf.Clamp01(-offsetY / (0.36f * s));
            float kneeAmp = 12f + amp * 1.35f;
            if (_airborne) crouch = Mathf.Max(crouch, _rootVy > 0f ? 0.55f : 0.3f); // jambes repliées en l'air
            Pose(_uLegL, -amp * sp - 72f * crouch); Pose(_uLegR, amp * sp - 72f * crouch);
            Pose(_lLegL, Mathf.Max(0f, cp) * kneeAmp + 3f + 110f * crouch);
            Pose(_lLegR, Mathf.Max(0f, -cp) * kneeAmp + 3f + 110f * crouch);
            float bob = -0.82f * s * (1f - Mathf.Cos(amp * Mathf.Abs(sp) * Mathf.Deg2Rad)) - 0.012f * s * Mathf.Abs(cp) * (amp / 42f);
            float breathe = Mathf.Sin(Time.time * 1.7f + GetInstanceID() * 0.37f);
            float lean = Mathf.Clamp(spd - 1.2f, 0f, 2f) * 6f + breathe * 1.2f + 28f * crouch;
            _pelvis.TargetLocal = Quaternion.Euler(0f, -amp * 0.2f * sp, 0f);
            if (Time.time < _doubleOverUntil) lean += 45f * Mathf.Clamp01((_doubleOverUntil - Time.time) * 2f);
            if (_pain > 0.3f) lean += 6f * _pain;
            Pose(_chest, lean, amp * 0.32f * sp, 0f);

            float armSwing = -amp * sp; // bras gauche en avant quand la jambe droite avance
            if (crouch > 0.05f)
            {
                Pose(_uArmL, -45f * crouch, 0, -10f); Pose(_uArmR, -45f * crouch, 0, 10f);
                Pose(_lArmL, -30f * crouch); Pose(_lArmR, -30f * crouch);
            }
            else if (Kind == EnemyKind.Dummy) { Pose(_uArmL, 0, 0, -25); Pose(_uArmR, 0, 0, 25); }
            else if (Spec != null) AnimateCharacter(armSwing, dt, aggressive, dist);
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
                Pose(_uArmL, -85f + armSwing * 0.2f + breathe * 2f); Pose(_uArmR, -85f - armSwing * 0.2f - breathe * 2f);
                Pose(_lArmL, -10f); Pose(_lArmR, -10f);
            }

            // Personnages importés (modèles réalistes) : démarche humaine complète (voir ModelGait)
            _sway = Vector3.zero;
            if (Spec != null && Spec.Model != null && crouch < 0.05f && !_airborne) ModelGait(spd, amp, lean, aggressive, dist);

            // Regard : la tête suit le joueur (ou sa cible) dans des limites naturelles
            float wantYaw = 0f, wantPitch = Mathf.Sin(Time.time * 0.6f + GetInstanceID()) * 3f;
            Vector3? look = null;
            if (rig != null && (talking || Vector3.Distance(rig.Head.position, _head.transform.position) < 7f)) look = rig.Head.position;
            else if (aggressive && dist < 12f) look = target + Vector3.up * 1.4f;
            if (look.HasValue && _chest.TargetRotKnown)
            {
                var ld = Quaternion.Inverse(_chest.TargetRot) * (look.Value - _head.transform.position);
                if (ld.z > 0.05f)
                {
                    wantYaw = Mathf.Clamp(Mathf.Atan2(ld.x, ld.z) * Mathf.Rad2Deg, -60f, 60f);
                    wantPitch = Mathf.Clamp(-Mathf.Atan2(ld.y, new Vector2(ld.x, ld.z).magnitude) * Mathf.Rad2Deg, -35f, 40f);
                }
            }
            if (_attackT >= 0f && Spec == null) wantPitch = 15f;
            _headYaw = Mathf.Lerp(_headYaw, wantYaw, dt * 6f);
            _headPitch = Mathf.Lerp(_headPitch, wantPitch - lean * 0.5f, dt * 6f);
            Pose(_head, _headPitch, _headYaw, 0f);

            ReactPose(rig, stunned, dt);
            if (_gaveUp) SurrenderStep(rig, dt); else { if (_maxLife < Health) _maxLife = Health; _kneel = Mathf.MoveTowards(_kneel, 0f, dt * 1.8f); }
            TrackPose(resync, bob + offsetY - 0.40f * Mathf.SmoothStep(0f, 1f, _kneel) * _scale, held, dt);
            ClutchStep(dt);

            // Attaque à portée
            if (Spec != null) { if (!stunned && !resync) CharacterAttack(rig, target, dist, aggressive); }
            else if (!stunned && !resync && Settings.EnemiesAttack && !Powers.Invisible && _hitDamage > 0f && dist < 1.1f * s && Time.time > _nextAttack && Mathf.Abs(target.y - _head.transform.position.y) < 1.2f * s)
            {
                _nextAttack = Time.time + Random.Range(1.1f, 1.7f);
                _attackT = 0f;
                _attackHitDone = false;
            }
            if (Spec == null && _attackT > 0.25f && !_attackHitDone) { _attackHitDone = true; HitTargetNpc(); }
            if (Time.time > _nextGroan && (Kind == EnemyKind.Zombie || Kind == EnemyKind.Golem || (Spec != null && Spec.Skeleton)) && dist < 14f)
            {
                _nextGroan = Time.time + Random.Range(4f, 9f);
                Sfx.Play(Kind == EnemyKind.Golem ? "creatures/golem" : Spec != null ? "creatures/skeleton" : "creatures/zombie", _head.transform.position, 0.55f, _scale > 1.2f ? 0.85f : Random.Range(0.92f, 1.08f));
            }
        }

        /// <summary>Calcule la pose cible de chaque morceau (de la racine vers les extrémités) et fait suivre le corps physique.</summary>
        void TrackPose(bool resync, float yOffset, bool held, float dt)
        {
            AnimWeight = resync || !Alive ? 0f : Mathf.Clamp01((_strength - 0.35f) / 0.4f);
            var R = Quaternion.Euler(0f, _rootYaw, 0f);
            var rig = VRRig.Instance;
            Rigidbody ha = rig != null ? rig.LeftHand.Held : null, hb = rig != null ? rig.RightHand.Held : null;
            foreach (var p in _parts)
            {
                p.ChainOk = !p.Detached && (p.Parent == null || p.Parent.ChainOk);
                p.TargetRotKnown = false;
                if (!p.ChainOk) continue;
                bool drive = true;
                if (p.Parent == null)
                {
                    if (resync) { p.TargetPos = p.Body.position; p.TargetRot = p.Body.rotation; drive = false; }
                    else
                    {
                        p.TargetRot = R * p.TargetLocal;
                        p.TargetPos = _rootPos + R * (p.BindCenter + _sway) + Vector3.up * (yOffset + 0.01f * _scale);
                        _lastPelvisTarget = p.TargetPos;
                    }
                }
                else
                {
                    var par = p.Parent;
                    p.TargetRot = par.TargetRot * p.TargetLocal;
                    var pivot = par.TargetPos + par.TargetRot * (p.BindPivot - par.BindCenter);
                    p.TargetPos = pivot + p.TargetRot * (p.BindCenter - p.BindPivot);
                }
                p.TargetRotKnown = true;
                if (_far && !resync) { p.Body.MovePosition(p.TargetPos); p.Body.MoveRotation(p.TargetRot); p.Flinch = 0f; continue; }
                if (!drive) continue;
                p.Flinch = Mathf.MoveTowards(p.Flinch, 0f, dt * 2.2f);
                if (p.Fracture > 0 || (p.Parent != null && p.Parent.Fracture > 0 && !p.IsHead)) continue;   // os brisé : le membre pend
                float k = _strength * p.Muscle * (1f - p.Flinch * 0.92f);
                if (held && (p.Body == ha || p.Body == hb)) k *= 0.3f;
                if (Crawling && (p == _uLegL || p == _uLegR || p == _lLegL || p == _lLegR)) k *= 0.2f;
                if (_clutchArm != null && Time.time < _clutchUntil && (p == _clutchArm || p.Parent == _clutchArm)) k *= 0.15f;
                if (k <= 0.002f) continue;
                float kk = Mathf.Clamp01(k) * 0.8f;
                var rb = p.Body;
                var wantV = (p.TargetPos - rb.position) * (0.5f / dt);
                if (wantV.sqrMagnitude > 400f) wantV = wantV.normalized * 20f;
                rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, wantV, kk);
                var dq = p.TargetRot * Quaternion.Inverse(rb.rotation);
                dq.ToAngleAxis(out float ang, out Vector3 axis);
                if (ang > 180f) ang -= 360f;
                var wantW = (Mathf.Abs(ang) < 0.01f || float.IsNaN(axis.x) || float.IsInfinity(axis.x)) ? Vector3.zero : axis * (ang * Mathf.Deg2Rad * 0.5f / dt);
                if (wantW.sqrMagnitude > 2500f) wantW = wantW.normalized * 50f;
                rb.angularVelocity = Vector3.Lerp(rb.angularVelocity, wantW, kk);
            }
        }

        /// <summary>Voix selon la créature : zombie, golem, squelette, homme ou femme.</summary>
        string VoiceKey(bool death)
        {
            if (Kind == EnemyKind.Dummy) return "blocks/hit_wood";
            if (Kind == EnemyKind.Golem) return "creatures/golem";
            if (Spec == null) return "creatures/zombie_hurt";
            if (Spec.Skeleton) return "creatures/skeleton";
            bool f = Spec.LongHair;
            return death ? (f ? "voices/female_death" : "voices/male_death") : (f ? "voices/female_hurt" : "voices/male_hurt");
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
        /// <summary>
        /// Coup reçu. momentum = vitesse du point d'impact × masse de l'arme : il pousse le membre touché (qui « lâche »
        /// un instant, comme un vrai coup encaissé), fait reculer le corps, et un gros coup le met à terre.
        /// </summary>
        public void TakeHit(RagdollPart part, float damage, bool sever, Vector3 momentum, Vector3 point)
        {
            if (damage <= 0f) return;
            WakeFar();
            if (part.Detached) { FX.Poof(point, _poofColor, 4); return; }
            if (part.IsHead) damage *= 1.6f;
            if (Exposed) damage *= 1.5f;      // garde ouverte après une parade
            if (NoGore) FX.Poof(point, _poofColor, 4); else if (!GoreOn) FX.Hit(point, _poofColor, Mathf.Clamp((int)(damage / 3f), 4, 22));
            if (part.IsHead) FaceHit(point, momentum, damage);
            float s3 = _scale * _scale * _scale;
            // Le membre touché perd ses muscles un court instant (la tête part en arrière, le bras est rejeté…)
            part.Flinch = Mathf.Clamp01(part.Flinch + damage / 22f);
            if (part.Parent != null) part.Parent.Flinch = Mathf.Clamp01(part.Parent.Flinch + damage / 45f);
            if (part.IsHead) _chest.Flinch = Mathf.Clamp01(_chest.Flinch + damage / 40f);
            // Poussée physique (en plus du choc des collisions) : la masse et la vitesse de l'arme comptent
            var push = Vector3.ClampMagnitude(momentum * 0.45f, 45f * s3);
            if (push.sqrMagnitude < 0.01f) push = (part.transform.position - point).normalized * damage * 0.2f;
            part.Body.AddForceAtPosition(push, point, ForceMode.Impulse);
            var flat = new Vector3(push.x, 0f, push.z);
            _chest.Body.AddForce(flat * 0.35f, ForceMode.Impulse);
            _pelvis.Body.AddForce(flat * 0.2f, ForceMode.Impulse);
            // Recul : le personnage est repoussé d'un pas dans la direction du coup
            if (Kind != EnemyKind.Dummy) _rootPos += Vector3.ClampMagnitude(flat / Mathf.Max(1f, _totalMass) * 0.6f, 0.45f * _scale);
            if (sever && part.CanSever && !part.Detached && damage > 9f) Sever(part);
            float knock = push.magnitude / Mathf.Max(1f, _totalMass) * 10f; // ~vitesse donnée au corps
            _lastKnock = knock; _lastKnockT = Time.time; _lastPush = flat;
            float stun = damage > 16f ? Mathf.Clamp(damage / 40f, 0.4f, 1.6f) : 0f;
            if (knock > 2.8f || (part.IsHead && damage > 28f)) stun = Mathf.Max(stun, 1.1f); // mis à terre
            // K.-O. : gros coup à la tête, il s'écroule inconscient quelques secondes
            if (part.IsHead && damage > 34f && Kind != EnemyKind.Dummy) { stun = Mathf.Max(stun, Random.Range(3f, 5.5f)); Face?.Show(Expression.Dead, stun); }
            _pain = Mathf.Clamp01(_pain + damage / 60f);
            ApplyDamage(damage, stun, !GoreSurvive || part.IsHead);
            if (Alive && Kind != EnemyKind.Dummy) React(part, point, damage);
            if (Alive && Kind != EnemyKind.Dummy) HurtLeg(part, damage);
            if (Alive && Kind != EnemyKind.Dummy && stun < 0.9f && knock > 0.6f) Stagger(flat, knock);
            if (Alive && !IsHostile && VRRig.Instance != null) Scare(VRRig.Instance.Head.position, Random.Range(6f, 10f));
            if (Alive && damage > 8f && Time.time > _nextGroan - 3f) { Sfx.Play(VoiceKey(false), _head.transform.position, Mathf.Clamp(damage / 35f, 0.35f, 1f), 1f); _nextGroan = Time.time + 2f; }
        }

        public void TakeDamage(float damage, RagdollPart part, bool explosive)
        {
            WakeFar();
            if (explosive) { foreach (var p in _parts) if (p.CanSever && !p.Detached && p != _head && Random.value < damage / 400f) Sever(p); foreach (var p in _parts) if (p != null && !p.Detached && Random.value < 0.5f) BoneHit(p, p.transform.position + Random.insideUnitSphere * 0.05f, Random.onUnitSphere * 6f, damage * Random.Range(0.2f, 0.9f), false); }
            ApplyDamage(damage, explosive ? 2.5f : Mathf.Clamp(damage / 40f, 0f, 1.5f));
        }

        void ApplyDamage(float damage, float stun, bool lethal = true)
        {
            if (!Alive) return;
            if (!lethal && Kind != EnemyKind.Dummy)
            {
                // Blessure grave mais pas mortelle sur le coup : il reste en vie (et finit par se vider de son sang)
                if (Health - damage <= 1f && !_dying) { _dying = true; Moan(); }
                damage = Mathf.Max(0f, Mathf.Min(damage, Health - 1f));
            }
            // Chaque coup fait vaciller : les muscles se relâchent un instant
            _strength = Mathf.Max(Mathf.Min(_strength, 0.4f), _strength - damage * 0.018f);
            if (Kind == EnemyKind.Dummy) { if (stun > 0f) { _stunUntil = Time.time + Mathf.Min(stun, 0.8f); _stunFloor = 0.45f; } return; }
            Health -= damage;
            if (stun > 0f)
            {
                _stunUntil = Mathf.Max(_stunUntil, Time.time + stun);
                // Gros coup : il s'effondre (ragdoll) puis se relève ; petit coup : il chancelle
                _stunFloor = stun >= 0.9f ? 0.05f : 0.45f;
                _strength = Mathf.Min(_strength, _stunFloor);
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
            FreezeSkin(p);
            GoreDetach(p);
            p.Joint = null;
            p.Detached = true;
            if (!GoreOn) FX.Hit(p.transform.position, _poofColor, 26);
            Sfx.Play("combat/dismember", p.transform.position, 1f, 1f);
            if (GoreOn && Sfx.Has("combat/flesh_tear")) Sfx.Play("combat/flesh_tear", p.transform.position, 1f, Random.Range(0.9f, 1.1f));
            if (p.gameObject.GetComponent<Items.Grabbable>() == null) p.gameObject.AddComponent<Items.Grabbable>().DisplayName = "Morceau";
            if (Kind != EnemyKind.Dummy) { ApplyDamage(p.IsHead ? 9999f : 35f, 1.5f, p.IsHead || !GoreSurvive); if (!p.IsHead) Scream(); }
            else if (p.IsHead) Health = 0f;
        }

        /// <summary>Couleur de l'intérieur du corps (chair, os du squelette, pierre du golem, paille du mannequin).</summary>
        Color InsideColor => Kind == EnemyKind.Golem ? new Color(0.45f, 0.45f, 0.47f) : Kind == EnemyKind.Dummy ? new Color(0.85f, 0.75f, 0.4f)
                           : Spec != null && Spec.Skeleton ? new Color(0.92f, 0.9f, 0.82f) : Kind == EnemyKind.Zombie ? new Color(0.4f, 0.12f, 0.08f) : MeshSlicer.Flesh;

        /// <summary>
        /// Coupe réelle d'un morceau du corps le long du plan de la lame : la partie côté articulation reste
        /// attachée, l'autre tombe (avec les membres qui en dépendent). Peut couper un bras en deux, trancher la tête
        /// en biais, couper le torse en diagonale…
        /// </summary>
        public bool SlicePart(RagdollPart part, Plane world, Vector3 point, Vector3 push)
        {
            if (part == null || part.Detached || Time.time < part.NextCut || NoGore) return false;
            WakeFar();
            part.NextCut = Time.time + 0.15f;
            FreezeSkin(part);
            // Côté gardé : celui de l'articulation avec le parent (pour le bassin : celui du torse)
            Vector3 anchor = part.Joint != null ? part.transform.TransformPoint(part.Joint.anchor)
                           : (_chest != null && _chest.Joint != null ? _chest.transform.TransformPoint(_chest.Joint.anchor) : part.transform.position);
            bool keepAbove = world.GetDistanceToPoint(anchor) >= 0f;
            var freeGo = new GameObject(part.name + " (morceau)");
            freeGo.layer = Layers.Debris;
            freeGo.transform.SetPositionAndRotation(part.transform.position, part.transform.rotation);
            var kept = new List<MeshFilter>(); var free = new List<MeshFilter>();
            if (GoreOn) Anatomy.Expose(part.transform);
            MeshSlicer.SplitRenderers(part.transform, world, keepAbove, freeGo.transform, GoreOn ? Gore.Cap(SectionOf(part), GoreTint) : CapStyle.Solid(MeshSlicer.CapMaterial(InsideColor)), out float kv, out float fv, kept, free);
            float s3 = _scale * _scale * _scale;
            if (fv < 0.0004f * s3 || kv < 0.0004f * s3 || free.Count == 0)
            {
                foreach (var mf in free) if (mf != null) mf.transform.SetParent(part.transform, true);
                Destroy(freeGo);
                return false;
            }
            float frac = fv / (kv + fv);
            // Jambe tranchée (une bonne partie est tombée) : il ne tient plus debout
            if (frac > 0.2f && (part == _uLegL || part == _uLegR || part == _lLegL || part == _lLegR)) part.Stumped = true;
            var rb2 = freeGo.AddComponent<Rigidbody>();
            rb2.mass = Mathf.Max(0.2f, part.Body.mass * frac);
            part.Body.mass = Mathf.Max(0.2f, part.Body.mass * (1f - frac));
            rb2.interpolation = RigidbodyInterpolation.Interpolate;
            rb2.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb2.linearVelocity = part.Body.linearVelocity + push;
            rb2.angularVelocity = part.Body.angularVelocity;
            // Collisions : la boîte d'origine est remplacée par la forme exacte du morceau restant
            if (part.Col != null && part.Col is BoxCollider) Destroy(part.Col);
            MeshSlicer.AddColliders(kept, Layers.Enemy);
            MeshSlicer.AddColliders(free, Layers.Debris);
            part.Col = part.GetComponentInChildren<MeshCollider>();
            var myCols = new List<Collider>();
            foreach (var p in _parts) if (p != null) foreach (var c in p.GetComponentsInChildren<Collider>()) if (c != null && !(c is BoxCollider && c == p.Col)) myCols.Add(c);
            foreach (var mc in part.GetComponentsInChildren<MeshCollider>())
                foreach (var c in myCols) if (c != mc) Physics.IgnoreCollision(mc, c, true);
            // Les membres accrochés de l'autre côté de la coupe partent avec le morceau
            bool lostHead = part.IsHead, lostLeg = part == _uLegL || part == _uLegR || part == _lLegL || part == _lLegR;
            foreach (var child in _parts)
            {
                if (child == null) continue;
                if (child.Parent != part || child.Joint == null || child.Detached) continue;
                var ca = child.transform.TransformPoint(child.Joint.anchor);
                if ((world.GetDistanceToPoint(ca) >= 0f) == keepAbove) continue;
                child.Joint.connectedBody = rb2;
                child.Joint.breakForce = child.Joint.breakTorque = float.PositiveInfinity;
                foreach (var d in _parts)
                    if (d != null && (d == child || IsDescendant(d, child)))
                    {
                        d.Detached = true;
                        if (d.IsHead) lostHead = true;
                        if (d == _uLegL || d == _uLegR || d == _lLegL || d == _lLegR) lostLeg = true;
                        foreach (var c in d.GetComponentsInChildren<Collider>()) foreach (var fc in freeGo.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(c, fc, true);
                    }
            }
            var sl = freeGo.AddComponent<Sliceable>();
            sl.Inside = InsideColor; sl.Bleeds = Bleeds;
            if (GoreOn) { sl.CapMat = Gore.Cap(SectionOf(part), GoreTint); sl.BleedStrength = 0.45f; }
            freeGo.AddComponent<Items.Grabbable>().DisplayName = "Morceau";
            Sandbox.Register(freeGo);
            if (Settings.BloodOn && sl.Bleeds && !GoreOn) { FX.Hit(point, InsideColor, 30); FX.Hit(point, InsideColor, 18); }
            Sfx.Play("combat/dismember", point, 1f, 1f);
            if (part.IsHead) Face?.Kill();
            if (GoreOn) GoreSlice(part, world, keepAbove, freeGo, point, push, frac);
            // Conséquences : tête tranchée ou corps coupé en deux = mort ; jambe coupée = il s'effondre
            bool torso = part == _chest || part == _pelvis;
            if (torso && frac > 0.3f) _limpDeath = true;
            if (lostHead || (torso && frac > 0.45f)) Die();
            else if (lostLeg) { ApplyDamage(40f, 2f, !GoreSurvive); if (!GoreSurvive) Die(); else Scream(); }
            else { ApplyDamage(part.IsHand || part.name.Contains("Arm") ? 25f : 35f, 1f, !GoreSurvive); if (GoreSurvive && frac > 0.15f) Scream(); }
            return true;
        }

        // ── Nourrir à la main ──
        float _nextEat;
        public Vector3 MouthPosition => _head != null ? _head.transform.position + _head.transform.forward * 0.17f * _scale - Vector3.up * 0.06f * _scale : transform.position;

        /// <summary>Les villageois et les alliés acceptent à manger (pas les monstres, ni les squelettes).</summary>
        public bool WillEat(Items.Food f) => Alive && Spec != null && !Spec.Skeleton && !IsHostile && Time.time >= _nextEat && _head != null && !_head.Detached;

        public bool Eat(Items.Food f)
        {
            if (!WillEat(f)) return false;
            _nextEat = Time.time + 1.2f;
            Health = Mathf.Min(Health + f.Nutrition * 2f, (Spec.Health > 0 ? Spec.Health : 100f) * 1.2f);
            string[] thanks = f.Kind == Items.FoodKind.Meat
                ? new[] { "Hmm… cru ? Bon, merci.", "Il faudrait la faire cuire !", "Merci… je crois." }
                : new[] { "Miam ! Merci !", "Délicieux !", "C'est gentil, merci !", "J'avais faim !", "Hmm, un régal." };
            Say(thanks[Random.Range(0, thanks.Length)]);
            Face?.Chew(1.6f); Face?.Show(Expression.Happy, 2.5f);
            FX.Poof(MouthPosition + Vector3.up * 0.3f, new Color(1f, 0.4f, 0.6f), 8);
            return true;
        }

        bool IsDescendant(RagdollPart d, RagdollPart ancestor)
        {
            for (var p = d.Parent; p != null; p = p.Parent) if (p == ancestor) return true;
            return false;
        }

        void Sever(RagdollPart p)
        {
            if (p.Joint == null) return;
            FreezeSkin(p);
            GoreDetach(p);
            Destroy(p.Joint);
            p.Joint = null;
            p.Detached = true;
            if (!GoreOn) FX.Hit(p.transform.position, _poofColor, 24);
            Sfx.Play("combat/dismember", p.transform.position, 0.9f, 1.05f);
            p.gameObject.AddComponent<Items.Grabbable>().DisplayName = "Morceau";
            if (Bleeds && !p.IsHead) p.gameObject.AddComponent<Twitch>();
            if (p.IsHead) Die();
            else if (Alive && GoreSurvive) Scream();
        }

        /// <summary>
        /// Démembrement selon la PUISSANCE du coup (vitesse × poids de l'arme), quelle que soit la vie restante :
        /// un gros coup contondant arrache le membre, un coup énorme à la tête la fait éclater.
        /// </summary>
        public bool PowerDismember(RagdollPart part, Vector3 point, Vector3 vel, float power)
        {
            if (part == null || part.Detached || NoGore || !Settings.Dismember || Kind == EnemyKind.Golem) return false;
            bool torso = part == _chest || part == _pelvis;
            if (part.Fracture > 0 || part.Cracked) power *= 1.35f;   // l'os est déjà cassé ou fêlé
            if (part.IsHead && power > 55f && Settings.Gore && Bleeds) { CrushHead(point, vel); return true; }
            if (!torso && part.CanSever && power > (part.IsHead ? 70f : 38f))
            {
                Sever(part);
                part.Body.AddForceAtPosition(Vector3.ClampMagnitude(vel, 25f) * part.Body.mass * 0.8f, point, ForceMode.Impulse);
                if (Settings.Gore && Bleeds) Sfx.Play("combat/gore_bone", point, 1f, Random.Range(0.9f, 1.1f));
                if (Alive) ApplyDamage(part.IsHead ? 9999f : 35f, 1.5f, part.IsHead || !GoreSurvive);
                return true;
            }
            return false;
        }

        // ───────────────────────── Pouvoirs du joueur ─────────────────────────
        public Rigidbody ChestBody => _chest != null ? _chest.Body : null;
        public bool Attacking => _attackT >= 0f;
        public void HealBy(float hp) { if (Alive) Health = Mathf.Min(Health + hp, (Spec != null && Spec.Health > 0 ? Spec.Health : 100f) * 1.2f); }
        public Vector3 Center => _chest != null ? _chest.transform.position : transform.position;

        /// <summary>Étourdi : muscles relâchés quelques secondes (il s'effondre puis se relève).</summary>
        public void Stun(float seconds) { if (!Alive) return; WakeFar(); ApplyDamage(0.01f, seconds); _stunUntil = Mathf.Max(_stunUntil, Time.time + seconds); _strength = Mathf.Min(_strength, 0.05f); }

        /// <summary>Gelé / figé : le corps devient une statue pendant quelques secondes.</summary>
        public void Freeze(float seconds)
        {
            WakeFar();
            if (_frozenUntil > Time.time) { _frozenUntil = Time.time + seconds; return; }
            _frozenUntil = Time.time + seconds;
            foreach (var p in _parts) if (p != null && p.Body != null && !p.Detached) { p.Body.linearVelocity = Vector3.zero; p.Body.angularVelocity = Vector3.zero; p.Body.isKinematic = true; }
            CancelInvoke(nameof(Unfreeze)); Invoke(nameof(Unfreeze), seconds);
        }
        float _frozenUntil;
        void Unfreeze() { foreach (var p in _parts) if (p != null && p.Body != null) p.Body.isKinematic = false; _frozenUntil = 0f; }
        public bool Frozen => _frozenUntil > Time.time;

        /// <summary>Contrôle mental : il change de camp.</summary>
        public void Convert(Faction f) { Faction = f; _targetChar = null; _targetAnimal = null; }

        /// <summary>Pousse tout le corps (souffle, onde de choc…).</summary>
        public void Push(Vector3 impulse)
        {
            WakeFar();
            foreach (var p in _parts) if (p != null && p.Body != null && !p.Body.isKinematic) p.Body.AddForce(impulse * p.Body.mass / Mathf.Max(1f, _totalMass) * 3f, ForceMode.Impulse);
            _rootPos += new Vector3(impulse.x, 0f, impulse.z).normalized * Mathf.Min(0.6f, impulse.magnitude * 0.02f);
        }

        // ───────────────────────── Survie, hémorragie, reptation ─────────────────────────
        /// <summary>Sang restant (100 = plein). À 0, il meurt vidé de son sang.</summary>
        public float Blood { get; private set; } = 100f;
        /// <summary>Pression artérielle (1 = normale) : les jets faiblissent quand il se vide.</summary>
        public float BloodPressure => Mathf.Clamp01(Blood / 65f);
        /// <summary>Battements par minute : le cœur s'emballe avec la douleur et la perte de sang.</summary>
        public float HeartRate => Alive ? Mathf.Min(170f, 72f + (100f - Blood) * 1.1f + _pain * 35f) : 0f;
        /// <summary>Il rampe (jambe perdue ou trop affaibli pour tenir debout).</summary>
        public bool Crawling { get; private set; }
        /// <summary>Mode gore : on ne meurt que tête coupée ou écrasée, torse tranché ou vidé de son sang.</summary>
        bool GoreSurvive => Settings.Gore && Bleeds && Kind != EnemyKind.Dummy;
        bool _dying, _crawlArms;
        float _pain, _nextMoan, _nextScream;

        public void Bleed(float amount)
        {
            if (!Alive || !GoreSurvive || amount <= 0f) return;
            Blood = Mathf.Max(0f, Blood - amount);
        }

        /// <summary>Sang perdu par seconde selon le morceau tranché (artère fémorale, humérale…).</summary>
        float LossOf(RagdollPart p, float frac)
        {
            if (p == _uLegL || p == _uLegR) return 2.4f;
            if (p == _lLegL || p == _lLegR) return 1.3f;
            if (p == _uArmL || p == _uArmR) return 1.6f;
            if (p == _lArmL || p == _lArmR) return 0.9f;
            if (p == _chest || p == _pelvis) return Mathf.Lerp(0.8f, 3f, Mathf.Clamp01(frac * 3f));
            return 1f;
        }

        void BleedOut()
        {
            if (!Alive) return;
            var hp = _head != null && !_head.Detached ? _head.transform.position : _chest.transform.position;
            if (Sfx.Has("voices/gurgle")) Sfx.Play("voices/gurgle", hp, 0.9f, Random.Range(0.95f, 1.05f));
            Die();
        }

        bool Fem => Female;

        void Moan()
        {
            if (!Alive || _head == null || _head.Detached || Spec == null && Kind != EnemyKind.Human) { if (Kind == EnemyKind.Zombie && _head != null && !_head.Detached) Sfx.Play("creatures/zombie_hurt", _head.transform.position, 0.6f, 0.85f); return; }
            string k = Fem ? "voices/female_moan" : "voices/male_moan";
            if (!Sfx.Has(k)) k = VoiceKey(false);
            Sfx.Play(k, _head.transform.position, Mathf.Lerp(0.45f, 0.85f, BloodPressure), Random.Range(0.94f, 1.06f));
            Face?.Show(Expression.Pain, 2.5f);
        }

        void Scream()
        {
            if (!Alive || _head == null || _head.Detached || Time.time < _nextScream) return;
            _nextScream = Time.time + 2.5f;
            _pain = 1f;
            if (Kind == EnemyKind.Zombie || Spec == null) { Sfx.Play("creatures/zombie_hurt", _head.transform.position, 1f, 0.8f); return; }
            string k = Fem ? "voices/female_scream" : "voices/male_scream";
            if (!Sfx.Has(k)) k = VoiceKey(false);
            Sfx.Play(k, _head.transform.position, 1f, Random.Range(0.95f, 1.05f));
            Face?.Show(Expression.Pain, 3f);
            _nextGroan = Time.time + 3f;
        }

        // ── Réactions aux coups ──
        RagdollPart _clutchArm, _clutchPart;
        Vector3 _clutchLocal;
        float _clutchUntil, _doubleOverUntil;

        /// <summary>
        /// Réaction réaliste : il porte la main à la blessure (ventre, poitrine, bras, visage), se plie en deux
        /// après un gros coup au ventre.
        /// </summary>
        void React(RagdollPart part, Vector3 point, float damage)
        {
            if (damage < 10f || part.Detached) return;
            bool belly = part == _pelvis || (part == _chest && point.y < _chest.transform.position.y);
            if (belly && damage > 18f) _doubleOverUntil = Time.time + Mathf.Clamp(damage / 25f, 0.8f, 2.2f);
            // Main la plus proche (mais pas celle du bras touché)
            RagdollPart arm = null;
            var cands = new List<RagdollPart>();
            if (_uArmL.Joint != null && _lArmL.Joint != null && part != _uArmL && part != _lArmL) cands.Add(_lArmL);
            if (_uArmR.Joint != null && _lArmR.Joint != null && part != _uArmR && part != _lArmR) cands.Add(_lArmR);
            float best = float.MaxValue;
            foreach (var c in cands) { float d = (c.transform.position - point).sqrMagnitude; if (d < best) { best = d; arm = c; } }
            if (arm == null || _attackT >= 0f) return;
            _clutchArm = arm == _lArmL ? _uArmL : _uArmR;
            _clutchPart = part;
            _clutchLocal = part.transform.InverseTransformPoint(point);
            _clutchUntil = Time.time + Mathf.Clamp(1.2f + damage / 20f, 1.5f, 4f);
        }

        /// <summary>La main va se plaquer sur la blessure (force physique, le bras est relâché).</summary>
        void ClutchStep(float dt)
        {
            if (_clutchArm == null || Time.time > _clutchUntil || _clutchPart == null || _clutchPart.Detached || _clutchArm.Joint == null) return;
            var hand = _clutchArm == _uArmL ? _lArmL : _lArmR;
            if (hand.Joint == null) return;
            var target = _clutchPart.transform.TransformPoint(_clutchLocal) + (_clutchPart.transform.position - _clutchPart.transform.TransformPoint(_clutchLocal)).normalized * -0.02f;
            var tip = hand.transform.position - hand.transform.up * 0.13f * _scale;
            var want = (target - tip) * (0.35f / dt);
            if (want.sqrMagnitude > 36f) want = want.normalized * 6f;
            hand.Body.linearVelocity = Vector3.Lerp(hand.Body.linearVelocity, want + _clutchPart.Body.linearVelocity, 0.35f * _strength);
        }

        /// <summary>
        /// Reptation : à plat ventre, il tire son corps avec les bras (un bras après l'autre), la tête relevée,
        /// les jambes (ou ce qu'il en reste) qui traînent.
        /// </summary>
        void CrawlAnimate(bool resync, bool held, float dt, VRRig rig, bool aggressive, float dist)
        {
            float s = _scale;
            float rate = _moveSpeed > 0.03f * s ? 0.8f : 0.22f;
            _walkPhase += dt * Mathf.PI * 2f * rate * Mathf.Lerp(0.5f, 1f, BloodPressure);
            float ph = _walkPhase;
            float t = Time.time + GetInstanceID() * 0.21f;
            _sway = Vector3.zero;
            _pelvis.TargetLocal = Quaternion.Euler(84f, 6f * Mathf.Sin(ph), 4f * Mathf.Sin(ph));
            Pose(_chest, -14f + 5f * Mathf.Sin(ph * 2f), 10f * Mathf.Sin(ph), 0f);
            float headUp = Mathf.Lerp(-20f, -55f, BloodPressure);
            Pose(_head, headUp + 4f * Mathf.Sin(t * 1.3f), 15f * Mathf.Sin(t * 0.4f), 0f);
            void Arm(RagdollPart up, RagdollPart lo, float phase, float side)
            {
                float c = Mathf.Cos(phase), sn = Mathf.Sin(phase);
                Pose(up, -128f - 38f * c, side * 10f * sn, side * (22f + 8f * sn));
                Pose(lo, -12f - 55f * Mathf.Max(0f, sn));
            }
            Arm(_uArmL, _lArmL, ph, -1f);
            Arm(_uArmR, _lArmR, ph + Mathf.PI, 1f);
            Pose(_uLegL, 4f + 5f * Mathf.Sin(ph + 0.5f), 0f, -6f); Pose(_uLegR, 4f + 5f * Mathf.Sin(ph + 2.5f), 0f, 6f);
            Pose(_lLegL, 12f); Pose(_lLegR, 12f);
            // Corps posé au sol : bassin à ~13 cm du sol
            TrackPose(resync, -(0.92f - 0.13f) * s, held, dt);
            ClutchStep(dt);
            if (_crawlArms && _moveSpeed > 0.03f * s && Random.value < dt * 1.2f && Sfx.Has("world/body_drag"))
                Sfx.Play("world/body_drag", _chest.transform.position, 0.45f, Random.Range(0.9f, 1.1f));
            // Il peut encore attraper ce qui passe à portée et frapper (zombie qui rampe)
            if (Spec == null && Kind == EnemyKind.Zombie && !resync && Settings.EnemiesAttack && dist < 0.9f * s && Time.time > _nextAttack && rig != null)
            {
                _nextAttack = Time.time + Random.Range(1.4f, 2.2f);
                if (Vector3.Distance(rig.Head.position, _head.transform.position) < 1.1f * s) rig.Damage(_hitDamage * 0.5f * Settings.EnemyDamageMult);
            }
        }

        // ───────────────────────── Mode ultra gore ─────────────────────────
        bool Bleeds => Kind != EnemyKind.Golem && Kind != EnemyKind.Dummy && !(Spec != null && (Spec.Skeleton || Spec.NoGore));
        bool NoGore => Spec != null && Spec.NoGore;
        public bool BleedsRed => Bleeds;
        bool GoreOn => Settings.Gore && Bleeds;
        Color GoreTint => Kind == EnemyKind.Zombie ? new Color(0.62f, 0.56f, 0.46f) : Color.white;
        Gore.Section SectionOf(RagdollPart p) => p.IsHead ? Gore.Section.Head : (p == _chest || p == _pelvis) ? Gore.Section.Torso : Gore.Section.Limb;
        bool _eviscerated, _noseBleed;

        List<Collider> MyColliders()
        {
            var l = new List<Collider>();
            foreach (var p in _parts) if (p != null) l.AddRange(p.GetComponentsInChildren<Collider>());
            return l;
        }

        /// <summary>Après une vraie coupe : moignons qui giclent, os qui dépassent, organes qui s'échappent d'un torse tranché.</summary>
        void GoreSlice(RagdollPart part, Plane world, bool keepAbove, GameObject freeGo, Vector3 point, Vector3 push, float frac)
        {
            var n = world.normal;
            var outK = keepAbove ? -n : n; // la tranche du morceau gardé regarde vers le morceau libre
            bool torso = part == _chest || part == _pelvis;
            var cc = world.ClosestPointOnPlane(torso ? Vector3.Lerp(part.transform.position, point, 0.35f) : part.transform.position);
            float bone = torso || part.IsHead ? 0f : part.Thick * 0.2f;
            float str = part.IsHead ? 1.7f : torso ? 1.4f : part.name.StartsWith("Upper") ? 1.1f : 0.8f;
            if (!Alive) str *= 0.6f;
            Gore.Stump(part.transform, cc, outK, str, 0f, part.IsHead ? 11f : 9f, false, this, LossOf(part, frac));
            Gore.Stump(freeGo.transform, cc, -outK, str * 0.7f, 0f, 7f);
            Gore.Spray(cc, outK + Vector3.up * 0.3f, str, 3.2f);
            Gore.Spray(cc, -outK + Vector3.up * 0.2f, str * 0.6f, 2.4f);
            Sfx.Play("combat/gore_squelch", point, 1f, Random.Range(0.9f, 1.1f));
            if (bone > 0f || part.IsHead) Sfx.Play("combat/gore_bone", point, 0.9f, Random.Range(0.9f, 1.1f));
            if (torso)
            {
                bool chest = part == _chest && cc.y > _chest.transform.position.y - 0.08f * _scale;
                if (frac > 0.2f && !chest) Gore.SpillOrgans(cc, push.sqrMagnitude > 0.01f ? push : outK, part.Body.linearVelocity, _scale, chest, part.Body, MyColliders());
                else if (!_eviscerated && !chest) Eviscerate(part, point, outK);
            }
        }

        /// <summary>Membre arraché ou détaché : moignon qui saigne des deux côtés, os qui dépasse, tranche de chair visible.</summary>
        void GoreDetach(RagdollPart p)
        {
            if (!GoreOn || p == null) return;
            var anchor = p.Joint != null ? p.transform.TransformPoint(p.Joint.anchor) : p.transform.position;
            var dir = anchor - p.transform.position;
            if (dir.sqrMagnitude < 1e-4f) dir = p.transform.up;
            dir.Normalize();
            // Point exact au bout du membre (face de la boîte)
            var face = anchor;
            if (p.Col != null && p.Col.Raycast(new Ray(anchor + dir * 0.4f, -dir), out var h, 0.8f)) face = h.point;
            float bone = p.IsHead ? p.Thick * 0.16f : p.Thick * 0.2f;
            var sec = p.IsHead ? Gore.Section.Limb : SectionOf(p);
            Anatomy.Expose(p.transform);
            Gore.Torn(p.transform, face, dir, p.Thick * 1.02f, Gore.Cap(sec, GoreTint));
            Gore.Stump(p.transform, face, dir, p.IsHead ? 1.1f : 0.8f, bone, 7f);
            if (p.Parent != null)
            {
                var pf = anchor;
                if (p.Parent.Col != null && p.Parent.Col.Raycast(new Ray(anchor - dir * 0.4f, dir), out var h2, 0.8f)) pf = h2.point;
                Gore.Torn(p.Parent.transform, pf, -dir, p.Thick * 1.02f, Gore.Cap(Gore.Section.Limb, GoreTint));
                Gore.Stump(p.Parent.transform, pf, -dir, p.IsHead ? 1.8f : 1.2f, p.IsHead ? 0f : bone * 0.8f, p.IsHead ? 11f : 9f, false, this, LossOf(p, 1f));
            }
            Gore.Spray(anchor, -dir + Vector3.up * 0.4f, 1.3f, 3f);
            Sfx.Play("combat/gore_bone", anchor, 1f, Random.Range(0.9f, 1.1f));
            Sfx.Play("combat/gore_squelch", anchor, 0.9f, Random.Range(0.85f, 1f));
        }

        /// <summary>
        /// Plaies du mode gore (appelé par l'arme après le coup) : entaille et saignement pour une lame, hématome,
        /// os brisé, nez en sang ou crâne écrasé pour les coups contondants, éviscération d'un coup de lame au ventre.
        /// </summary>
        public void GoreHit(RagdollPart part, Vector3 point, Vector3 vel, float dmg, bool sharp, bool sliced, bool pierce = false)
        {
            if (!Settings.Gore || part == null) return;
            if (!Bleeds)
            {
                if (dmg > 20f && Spec != null && Spec.Skeleton) Sfx.Play("combat/gore_bone", point, 0.8f, Random.Range(1f, 1.2f));
                return;
            }
            if (sliced || part.Detached) return;
            var c = part.Body.worldCenterOfMass;
            var normal = (point - c).normalized;
            var vd = vel.sqrMagnitude > 0.01f ? vel.normalized : -normal;
            if (part.Col != null && part.Col.Raycast(new Ray(point - vd * 0.35f, vd), out var h, 0.7f)) { point = h.point; normal = h.normal; }
            float amount = Mathf.Clamp01(dmg / 40f);
            if (sharp)
            {
                if (dmg > 4f)
                {
                    if (pierce) Gore.Hole(part.transform, point, normal, Mathf.Clamp(0.004f + dmg * 0.0002f, 0.0045f, 0.01f));
                    else
                    {
                        // Plus la lame est entrée loin, plus la plaie bâille ; au fond, l'os apparaît
                        float deep = part.CutDepth, wl = Mathf.Clamp(0.05f + dmg * 0.0035f + deep * 0.05f, 0.06f, 0.24f);
                        var wd = Gore.Wound(part.transform, point, normal, vel, wl, true, false, 1f + deep * 1.3f);
                        if (deep > 0.5f && part != _pelvis) Gore.BoneInWound(wd, wl, part.Thick * 0.16f);
                    }
                    Gore.Stump(part.transform, point + normal * 0.004f, normal, Mathf.Clamp(dmg / 45f, 0.15f, 0.9f), 0f, 8f, false, this, Mathf.Clamp(0.08f + dmg * 0.012f, 0.1f, 0.7f) * (part.IsHand ? 0.5f : 1f));
                    Gore.Spray(point, normal + vd * 0.6f, amount * 1.1f, 2f + amount * 2.2f);
                    // Balle : elle ressort de l'autre côté, la plaie de sortie est plus large et projette le sang derrière lui
                    if (pierce && vel.sqrMagnitude > 600f && part.Col != null && part.Col.Raycast(new Ray(point + vd * 0.8f, -vd), out var ex, 0.9f))
                    {
                        Gore.Hole(part.transform, ex.point, ex.normal, Mathf.Clamp(0.007f + dmg * 0.0003f, 0.008f, 0.02f));
                        Gore.Stump(part.transform, ex.point + ex.normal * 0.004f, ex.normal, Mathf.Clamp(dmg / 60f, 0.15f, 0.7f), 0f, 8f, false, this, 0.15f);
                        Gore.Spray(ex.point, vd + Vector3.up * 0.12f, 0.35f + amount * 1.1f, 3.5f + amount * 3.5f);
                    }
                    Sfx.Play("combat/gore_squelch", point, Mathf.Clamp(0.3f + amount, 0.3f, 0.9f), Random.Range(0.95f, 1.15f));
                }
                // Coup de lame au ventre : les intestins sortent
                bool belly = part == _pelvis || (part == _chest && point.y < _chest.transform.position.y);
                bool front = Vector3.Dot(point - part.transform.position, _pelvis.transform.forward) > 0f;
                if (!pierce && belly && front && dmg > 13f && !_eviscerated) Eviscerate(part, point, normal);
            }
            else
            {
                if (dmg > 6f) Gore.Hematoma(part.transform, point, normal, Mathf.Clamp(0.05f + dmg * 0.004f, 0.06f, 0.2f), Mathf.Clamp01(dmg / 40f));
                // Coup violent : la peau éclate sur l'os (arcade, pommette, crâne…)
                if (dmg > 22f && Settings.BloodOn && Random.value < (part.IsHead ? 0.7f : 0.35f)) { Gore.Wound(part.transform, point, normal, Random.onUnitSphere, Mathf.Clamp(0.03f + dmg * 0.0015f, 0.035f, 0.08f), true); Gore.Stump(part.transform, point, normal, 0.25f, 0f, 10f, false, this, 0.08f); }
                if (dmg > 16f) Gore.Spray(point, normal + Vector3.up * 0.2f, amount * 0.6f, 1.6f);
                if (part.IsHead)
                {
                    if (dmg > 75f) CrushHead(point, vel);
                }
            }
        }

        void Eviscerate(RagdollPart part, Vector3 point, Vector3 normal)
        {
            _eviscerated = true;
            Gore.Wound(part.transform, point, normal, Vector3.ProjectOnPlane(_pelvis.transform.right, normal), 0.22f * _scale, true);
            Gore.Intestines(part.Body, point - normal * 0.02f, normal + Vector3.down * 0.5f, _scale, Random.Range(9, 14), MyColliders());
            Gore.Stump(part.transform, point, normal, 0.8f, 0f, 12f);
            Gore.Spray(point, normal, 1f, 2f);
            Sfx.Play("combat/gore_guts", point, 1f, Random.Range(0.9f, 1.05f));
            ApplyDamage(30f, 1.6f, !GoreSurvive);
            if (GoreSurvive) { Gore.Stump(part.transform, point, normal, 0.5f, 0f, 12f, false, this, 1.1f); Scream(); }
        }

        /// <summary>Crâne écrasé par un énorme coup (masse, marteau) : la tête éclate en morceaux.</summary>
        void CrushHead(Vector3 point, Vector3 vel)
        {
            if (_head == null || _head.Detached) return;
            var c = _head.transform.position;
            var vd = vel.sqrMagnitude > 0.01f ? vel.normalized : Vector3.forward;
            for (int k = 0; k < 2 && !_head.Detached; k++)
            {
                _head.NextCut = 0f;
                var n = (Random.onUnitSphere + vd * 0.5f).normalized;
                SlicePart(_head, new Plane(n, c + Random.insideUnitSphere * 0.03f * _scale), c, vd * 1.8f + Random.insideUnitSphere);
            }
            Gore.SpawnOrgan(Gore.Organ.Brain, c + vd * 0.05f, vd * 2.5f + Vector3.up, _scale * 0.55f);
            Gore.Spray(c, vd + Vector3.up * 0.5f, 1.6f, 4f);
            Gore.Spray(c, -vd + Vector3.up, 0.8f, 2.5f);
            Sfx.Play("combat/gore_crush", c, 1f, Random.Range(0.9f, 1.05f));
            Die();
        }

        /// <summary>
        /// Coup au visage : grimace, marque exactement à l'endroit touché (hématome, plaie), œil au beurre noir,
        /// saignement de nez si le nez est touché, lèvre fendue si la bouche est touchée.
        /// </summary>
        void FaceHit(Vector3 point, Vector3 momentum, float dmg)
        {
            if (_head == null || _head.Detached) return;
            Face?.Hit(point, dmg);
            if (!Bleeds) return;
            if (dmg < 5f) return;
            var vd = momentum.sqrMagnitude > 0.01f ? momentum.normalized : (_head.transform.position - point).normalized;
            var normal = (point - _head.transform.position).normalized;
            if (_head.Col != null && _head.Col.Raycast(new Ray(point - vd * 0.3f, vd), out var h, 0.6f)) { point = h.point; normal = h.normal; }
            // Hématome (toujours visible, même sans le sang) ; le mode gore ajoute les plaies dans GoreHit
            if (!Settings.Gore) Gore.Hematoma(_head.transform, point, normal, Mathf.Clamp(0.04f + dmg * 0.0025f, 0.045f, 0.12f), Mathf.Clamp01(dmg / 40f));
            Face?.Injure(point, dmg);
            if (Face != null && Face.IsNose(point) && dmg > 15f && Sfx.Has("combat/nose_break")) Sfx.Play("combat/nose_break", point, 0.9f, Random.Range(0.95f, 1.05f));
            if (Face == null || !Settings.BloodOn) return;
            if (Face.IsNose(point) && dmg > 8f && !_noseBleed)
            {
                _noseBleed = true;
                Gore.Stump(_head.transform, Face.NosePoint, Face.Forward - _head.transform.up * 1.2f, Mathf.Clamp(dmg / 50f, 0.2f, 0.5f), 0f, 16f, true);
                Gore.Spray(Face.NosePoint, Face.Forward + vd, 0.35f, 1.5f, true);
                Sfx.Play("combat/gore_squelch", point, 0.4f, 1.3f);
            }
            else if (Face.IsMouth(point) && dmg > 10f && !_mouthBleed)
            {
                _mouthBleed = true;
                Gore.Wound(_head.transform, Face.MouthPoint, Face.Forward, _head.transform.right, 0.035f, true, true);
                Gore.Stump(_head.transform, Face.MouthPoint, Face.Forward - _head.transform.up * 2f, 0.2f, 0f, 14f, true);
            }
        }
        bool _mouthBleed;

        /// <summary>Corps d'un modèle importé (maillage skinné) : figé en morceaux rigides pour pouvoir être découpé.</summary>
        static void FreezeSkin(RagdollPart part)
        {
            var rig = part != null && part.Owner != null ? part.Owner.GetComponent<ModelRig>() : null;
            if (rig != null) rig.Freeze();
        }

        void Die()
        {
            DropHeld();
            if (_deadTime > 0f) return;
            WakeFar(); BeginDeath();
            Face?.Kill();
            Health = 0f;
            _deadTime = Time.time;
            CancelInvoke(nameof(RestoreDrives));
            if (_limpDone) { _strength = 0f; SetDrives(0f, 2f); }
            if (!Bleeds || !Settings.BloodOn) FX.Poof(_chest.transform.position, _poofColor, 30);
            Sfx.Play(VoiceKey(true), _head != null ? _head.transform.position : _chest.transform.position, 0.9f, Kind == EnemyKind.Zombie ? 0.8f : 1f);
            if (IsHostile) { Sandbox.Instance?.OnEnemyKilled(); Stats.Kills++; SurvivalMode.OnKill(); Sfx.Cheer(); }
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
            if (Guarded(rig)) return;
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
        public Collider Col;
        public ConfigurableJoint Joint;
        public bool IsHead, IsHand, CanSever, Detached, Stumped;
        // Moteur d'animation : pose de liaison, pose cible et force du muscle
        public RagdollPart Parent;
        public Vector3 BindCenter, BindPivot, TargetPos;
        public Quaternion TargetLocal = Quaternion.identity, TargetRot = Quaternion.identity;
        public float Muscle = 1f, Flinch, TearForce = float.PositiveInfinity;
        public bool ChainOk, TargetRotKnown;
        public float LastPlayerHit = -10f, NextCut, Thick = 0.1f;
        /// <summary>Os : chocs accumulés, fêlure, fracture (1 fermée, 2 ouverte). Chair : profondeur de l'entaille (0 à 1).</summary>
        public float BoneHurt, CutDepth; public bool Cracked; public int Fracture;
        float _nextSelfHit, _nextStay;

        void OnCollisionStay(Collision c)
        {
            if (Owner == null || !Owner.Alive || Time.time < _nextStay) return;
            _nextStay = Time.time + 0.12f;
            var op = c.collider.GetComponentInParent<RagdollPart>();
            if (op != null && op.Owner != null && op.Owner != Owner && op.Owner.Alive) Owner.NpcContactUntil = Time.time + 0.4f;
        }

        void OnJointBreak(float force)
        {
            if (Owner != null) Owner.OnLimbRipped(this);
        }

        void OnCollisionEnter(Collision c)
        {
            if (Owner == null) return;
            float speed = c.relativeVelocity.magnitude;
            if (speed > 1.7f && ((1 << c.collider.gameObject.layer) & Layers.WorldMask) != 0) Owner.Thud(this, c.GetContact(0).point, speed);
            if (!Owner.Alive) return;
            if (speed < 11f || Time.time < _nextSelfHit) return; // une chute d'un ou deux blocs ne blesse pas
            if (Time.time - Owner.SpawnTime < 3f) return; // pas de dégâts à l'apparition
            // Les impacts avec une arme sont gérés par l'arme (ImpactDealer)
            if (c.collider.GetComponentInParent<Items.ImpactDealer>() != null) return;
            // Deux PNJ vivants qui se cognent : pas de dégâts (un corps lancé, lui, fait mal)
            var op = c.collider.GetComponentInParent<RagdollPart>();
            if (op != null && op.Owner != null && op.Owner != Owner && op.Owner.Alive && !op.Owner.Thrown) return;
            _nextSelfHit = Time.time + 0.3f;
            Owner.TakeDamage((speed - 11f) * 4f, this, false);
            if (Owner != null) Owner.BoneHit(this, c.GetContact(0).point, -c.relativeVelocity, 12f + (speed - 11f) * 9f, false);   // mauvaise chute : les os cassent
            Sfx.Impact(c.GetContact(0).point, speed, false);
            if (c.collider.GetComponent<Chunk>() != null && speed > 12f && VoxelWorld.Instance != null)
            {
                var p = VoxelWorld.ToBlock(c.GetContact(0).point - c.GetContact(0).normal * 0.1f);
                VoxelWorld.Instance.Damage(p, (speed - 10f) * 0.6f);
            }
        }
    }
}

namespace BlockForge.Enemies
{
    /// <summary>Membre tranché : les muscles se contractent encore quelques secondes.</summary>
    public sealed class Twitch : MonoBehaviour
    {
        float _end, _next; Rigidbody _rb;
        void Start() { _end = Time.time + Random.Range(2f, 3.5f); _rb = GetComponent<Rigidbody>(); _next = Time.time + 0.5f; }
        void FixedUpdate()
        {
            if (_rb == null || Time.time > _end) { Destroy(this); return; }
            if (Time.time < _next) return;
            float k = Mathf.Clamp01((_end - Time.time) / 3f); _next = Time.time + Random.Range(0.06f, 0.3f) / Mathf.Max(0.3f, k);
            _rb.AddTorque(Random.onUnitSphere * (3f + 6f * k), ForceMode.VelocityChange);
        }
    }
}
