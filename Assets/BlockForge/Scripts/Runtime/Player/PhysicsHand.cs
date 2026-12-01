using System.Collections.Generic;
using BlockForge.Items;
using UnityEngine;

namespace BlockForge.Player
{
    /// <summary>
    /// Main physique (style Bonelab / Blade &amp; Sorcery) : un corps rigide qui suit la manette par la vitesse,
    /// bloqué par le décor, capable d'attraper n'importe quel objet physique (poids ressenti), de frapper et de grimper.
    /// Grip = attraper / grimper. Gâchette en tenant un objet = l'utiliser (allumer une TNT…).
    /// </summary>
    public sealed class PhysicsHand : MonoBehaviour
    {
        public bool IsLeft { get; private set; }
        public XRController Ctrl => XRInput.Get(IsLeft);
        public Rigidbody Body { get; private set; }
        public Rigidbody Held { get; private set; }
        public bool Climbing { get; private set; }
        public bool Busy => Held != null || Climbing || DrawingBow != null;
        public Bow DrawingBow { get; private set; }
        public void StartDrawing(Bow b) => DrawingBow = b;
        public void StopDrawing() => DrawingBow = null;
        public Transform Palm => transform;

        VRRig _rig;
        FixedJoint _joint;
        readonly List<Collider> _ignored = new List<Collider>();
        Collider[] _myColliders;
        Vector3 _climbAnchor;
        Transform _fingers;
        float _curl;
        static readonly Collider[] Overlaps = new Collider[32];

        public Vector3 TargetPosition => _rig.TrackingToWorld(Ctrl.Position);
        public Quaternion TargetRotation => _rig.TrackingToWorld(Ctrl.Rotation);
        public Vector3 WorldVelocity => _rig.transform.TransformVector(Ctrl.Velocity);

        public static PhysicsHand Create(VRRig rig, bool left)
        {
            var go = new GameObject(left ? "LeftHand" : "RightHand");
            go.layer = Layers.Hands;
            var h = go.AddComponent<PhysicsHand>();
            h._rig = rig;
            h.IsLeft = left;
            go.transform.position = rig.Head.position + rig.transform.right * (left ? -0.25f : 0.25f) - Vector3.up * 0.4f;

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 1.6f;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.maxAngularVelocity = 60f;
            rb.linearDamping = 0f;
            rb.angularDamping = 0.05f;
            h.Body = rb;

            // Main en cubes (style Minecraft) : manche, paume, doigts, pouce
            var skin = new Color(0.86f, 0.66f, 0.52f);
            var sleeve = left ? new Color(0.2f, 0.45f, 0.7f) : new Color(0.7f, 0.25f, 0.2f);
            Settings.Changed += h.ApplyStyle;
            Box(go.transform, "Sleeve", new Vector3(0, 0, -0.1f), new Vector3(0.075f, 0.075f, 0.11f), sleeve, false);
            var palm = Box(go.transform, "Palm", new Vector3(0, 0, 0f), new Vector3(0.085f, 0.04f, 0.09f), skin, true);
            var fingers = new GameObject("Fingers").transform;
            fingers.SetParent(go.transform, false);
            fingers.localPosition = new Vector3(0, 0.0f, 0.045f);
            Box(fingers, "F", new Vector3(0, 0, 0.035f), new Vector3(0.08f, 0.03f, 0.07f), skin * 0.95f, false);
            h._fingers = fingers;
            Box(go.transform, "Thumb", new Vector3(left ? 0.05f : -0.05f, 0.012f, 0.015f), new Vector3(0.025f, 0.025f, 0.06f), skin * 0.92f, false);
            var pm = new PhysicsMaterial("Hand") { dynamicFriction = 0.9f, staticFriction = 1f, bounciness = 0f, frictionCombine = PhysicsMaterialCombine.Maximum };
            palm.GetComponent<Collider>().sharedMaterial = pm;
            h._myColliders = new[] { palm.GetComponent<Collider>() };
            h._skinParts = new[] { palm.GetComponent<Renderer>(), fingers.GetComponentInChildren<Renderer>(), go.transform.Find("Thumb").GetComponent<Renderer>() };
            h._sleeve = go.transform.Find("Sleeve").GetComponent<Renderer>();
            h.ApplyStyle();

            var dealer = go.AddComponent<ImpactDealer>();
            dealer.DamagePerSpeed = 3.5f;
            dealer.MiningPerSpeed = 1.1f;
            dealer.MinSpeed = 1.6f;
            dealer.Hand = h;
            go.AddComponent<BuildTool>().Init(h);
            return h;
        }

        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Color c, bool collider)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            g.layer = Layers.Hands;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = Mats.Lit(c, 0.2f);
            g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (!collider) DestroyImmediate(g.GetComponent<Collider>());
            return g;
        }

        Renderer[] _skinParts;
        Renderer _sleeve;
        int _style = -1;

        void OnDestroy() => Settings.Changed -= ApplyStyle;

        /// <summary>Style des mains choisi dans le menu (peau, gants, robot, or).</summary>
        public void ApplyStyle()
        {
            if (_skinParts == null || _style == Settings.HandStyle) return;
            _style = Settings.HandStyle;
            Color skin, sleeve; float smooth = 0.2f, metal = 0f;
            switch (_style)
            {
                case 1: skin = new Color(0.12f, 0.12f, 0.13f); sleeve = new Color(0.25f, 0.25f, 0.28f); break;
                case 2: skin = new Color(0.7f, 0.74f, 0.8f); sleeve = new Color(0.2f, 0.6f, 0.95f); smooth = 0.7f; metal = 0.8f; break;
                case 3: skin = new Color(1f, 0.8f, 0.3f); sleeve = new Color(0.85f, 0.65f, 0.2f); smooth = 0.8f; metal = 1f; break;
                default: skin = new Color(0.86f, 0.66f, 0.52f); sleeve = IsLeft ? new Color(0.2f, 0.45f, 0.7f) : new Color(0.7f, 0.25f, 0.2f); break;
            }
            foreach (var r in _skinParts) if (r != null) r.sharedMaterial = Mats.Lit(skin, smooth, metal);
            if (_sleeve != null) _sleeve.sharedMaterial = Mats.Lit(sleeve, smooth, metal);
        }

        public void Teleport()
        {
            if (Climbing) return;
            Body.position = TargetPosition;
            Body.rotation = TargetRotation;
            transform.SetPositionAndRotation(TargetPosition, TargetRotation);
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
        }

        void Update()
        {
            var c = Ctrl;
            if (c.GripDown) TryGrab();
            if (c.GripUp)
            {
                if (DrawingBow != null) { var b = DrawingBow; DrawingBow = null; b.Loose(this); }
                ReleaseAll();
            }
            if (Held == null && _joint != null) ReleaseAll(); // l'objet a été détruit (TNT explosée…)
            if (Held != null && c.TriggerDown)
            {
                var use = Held.GetComponentInParent<IUsable>();
                use?.Use(this);
            }
            // Doigts qui se referment avec le grip
            _curl = Mathf.Lerp(_curl, Mathf.Max(c.Grip, Held != null || Climbing ? 1f : 0f), Time.deltaTime * 18f);
            if (_fingers != null) _fingers.localRotation = Quaternion.Euler(_curl * 75f, 0, 0);
        }

        void FixedUpdate()
        {
            if (Climbing)
            {
                Body.isKinematic = true;
                Body.MovePosition(_climbAnchor);
                return;
            }
            float dt = Time.fixedDeltaTime;
            var tp = TargetPosition; var tr = TargetRotation;
            var toTarget = tp - Body.position;
            if (toTarget.magnitude > 0.7f)
            {
                // Coincée trop loin (derrière un mur) : on la ramène (en lâchant ce qu'elle tient)
                if (Held != null && toTarget.magnitude > 1.2f) ReleaseAll();
                if (Held == null) { Teleport(); return; }
            }
            float heldMass = Held != null ? Held.mass * (Settings.HeavyFeel ? 1f : 0.12f) : 0f;
            float accel = 900f * Settings.HandStrength / (1f + heldMass * 0.35f);
            var desired = Vector3.ClampMagnitude(toTarget / dt, 25f);
            Body.linearVelocity = Vector3.MoveTowards(Body.linearVelocity, desired, accel * dt);

            var q = tr * Quaternion.Inverse(Body.rotation);
            q.ToAngleAxis(out float ang, out Vector3 axis);
            if (ang > 180f) ang -= 360f;
            if (Mathf.Abs(ang) > 0.01f && !float.IsNaN(axis.x) && !float.IsInfinity(axis.x))
            {
                var wDesired = Vector3.ClampMagnitude(axis * (ang * Mathf.Deg2Rad / dt), 50f);
                float angAccel = 4000f * Settings.HandStrength / (1f + heldMass * 0.6f);
                Body.angularVelocity = Vector3.MoveTowards(Body.angularVelocity, wDesired, angAccel * dt);
            }
            else Body.angularVelocity = Vector3.zero;
        }

        // ───────────────────────── Saisie ─────────────────────────
        void TryGrab()
        {
            if (Busy) return;
            if (Bow.TryDraw(this)) return;
            var palm = transform.position + transform.forward * 0.03f;
            int n = Physics.OverlapSphereNonAlloc(palm, Settings.GrabRadius, Overlaps, Layers.GrabMask, QueryTriggerInteraction.Ignore);
            Rigidbody best = null; float bestD = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var rb = Overlaps[i].attachedRigidbody;
                if (rb == null || rb == Body) continue;
                float d = (Overlaps[i].ClosestPoint(palm) - palm).sqrMagnitude;
                var g = rb.GetComponent<Grabbable>();
                if (g != null && g.HasGrip) d -= 0.002f; // on préfère les poignées
                if (d < bestD) { bestD = d; best = rb; }
            }
            if (best != null) { Grab(best); return; }

            // Rien à attraper : si la main touche le décor, on s'y agrippe (escalade)
            if (Settings.Climbing && Physics.CheckSphere(palm, Mathf.Max(0.07f, Settings.GrabRadius * 0.8f), Layers.WorldMask, QueryTriggerInteraction.Ignore))
            {
                Climbing = true;
                _climbAnchor = Body.position;
                Body.linearVelocity = Vector3.zero;
                Body.angularVelocity = Vector3.zero;
                Body.isKinematic = true;
                Ctrl.Haptic(0.4f, 0.06f);
            }
        }

        void Grab(Rigidbody rb)
        {
            if (Holsters.Instance != null && Holsters.Instance.IsHolstered(rb)) Holsters.Instance.Release(rb);
            var g = rb.GetComponent<Grabbable>();
            bool otherHandHolds = g != null && g.Holders > 0;
            if (g != null && g.HasGrip && !otherHandHolds)
            {
                // Saisie par la poignée : l'objet se place correctement dans la main
                var rot = transform.rotation * Quaternion.Inverse(g.GripRotation);
                var pos = transform.position - rot * g.GripPosition;
                rb.position = pos; rb.rotation = rot;
                rb.transform.SetPositionAndRotation(pos, rot);
                rb.linearVelocity = Body.linearVelocity;
                rb.angularVelocity = Vector3.zero;
            }
            _ignored.Clear();
            foreach (var col in rb.GetComponentsInChildren<Collider>())
            {
                if (col.attachedRigidbody != rb) continue;
                foreach (var mine in _myColliders) if (mine != null) Physics.IgnoreCollision(mine, col, true);
                _ignored.Add(col);
            }
            _joint = rb.gameObject.AddComponent<FixedJoint>();
            _joint.connectedBody = Body;
            _joint.enablePreprocessing = false;
            Held = rb;
            if (g != null) g.OnGrab(this);
            Ctrl.Haptic(0.35f, 0.05f);
            Sfx.Play(Sfx.Pop, transform.position, 0.25f, 1.6f);
        }

        /// <summary>Met directement un objet dans la main (captures d'écran, démos).</summary>
        public void ForceGrab(Rigidbody rb) { if (!Busy && rb != null) Grab(rb); }

        public void ReleaseAll()
        {
            if (Climbing)
            {
                Climbing = false;
                Body.isKinematic = false;
                Teleport();
            }
            if (_joint != null) Destroy(_joint);
            _joint = null;
            if (Held != null)
            {
                var rb = Held;
                Held = null;
                // Lancer : les objets légers prennent la vitesse de la manette (plus naturel)
                var g = rb.GetComponent<Grabbable>();
                if (g != null) g.OnRelease(this);
                // Rangé dans un étui ? (sinon on le lance)
                if (Holsters.Instance == null || !Holsters.Instance.TryHolster(rb, transform.position))
                {
                    var v = WorldVelocity;
                    if (rb.mass < 5f && v.sqrMagnitude > 1f)
                        rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, v * Settings.ThrowPower, Mathf.InverseLerp(5f, 0.5f, rb.mass));
                    else if (Settings.ThrowPower > 1.3f) rb.linearVelocity *= Mathf.Lerp(1f, Settings.ThrowPower / 1.25f, 0.5f);
                }
                else Ctrl.Haptic(0.5f, 0.06f);
            }
            foreach (var col in _ignored)
                if (col != null) foreach (var mine in _myColliders) if (mine != null) Physics.IgnoreCollision(mine, col, false);
            _ignored.Clear();
        }

        /// <summary>Déplacement à appliquer au corps pour que la main reste accrochée à la paroi.</summary>
        public Vector3 ConsumeClimbDelta() => _climbAnchor - TargetPosition;
    }
}
