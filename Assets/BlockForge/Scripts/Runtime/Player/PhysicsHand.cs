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
        /// <summary>Main ouverte (doigts tendus) : une frappe devient une claque.</summary>
        public bool OpenHand => _curl < 0.4f && Held == null;
        public bool Busy => Held != null || Climbing || DrawingBow != null;
        public Bow DrawingBow { get; private set; }
        public void StartDrawing(Bow b) => DrawingBow = b;
        public void StopDrawing() => DrawingBow = null;
        public Transform Palm => transform;
        /// <summary>Bout de l'index (pour appuyer sur les menus avec le doigt).</summary>
        public Vector3 IndexTip => _fingerTips != null && _fingerTips[0] != null ? _fingerTips[0].TransformPoint(new Vector3(0, 0, 0.03f)) : transform.position;

        VRRig _rig;
        FixedJoint _joint;
        readonly List<Collider> _ignored = new List<Collider>();
        Collider[] _myColliders;
        Vector3 _climbAnchor;
        int _heldIters;
        Vector3 _heldInertia;
        Transform _fingers;
        float _curl, _indexCurl, _thumbCurl;
        Transform[] _fingerRoots, _fingerTips;
        Transform _thumbRoot, _thumbTip;
        Vector3 _physTarget;
        static readonly Collider[] Overlaps = new Collider[32];

        public Vector3 TargetPosition => _rig.TrackingToWorld(Ctrl.Position);
        public Quaternion TargetRotation => _rig.TrackingToWorld(Ctrl.Rotation);
        float _swing; int _swingFrame;
        /// <summary>Vitesse du dernier geste (m/s), gardée un court instant : un coup porté un rien trop tôt compte encore.</summary>
        public float Swing { get { if (_swingFrame != Time.frameCount) { _swing = Mathf.Max(WorldVelocity.magnitude, _swing - (Time.frameCount - _swingFrame > 30 ? 99f : Time.deltaTime * 12f)); _swingFrame = Time.frameCount; } return _swing; } }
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

            // Main en cubes, modélisée dans le repère réel de la poignée Touch (OpenXR « grip ») :
            // l'axe +Z de la manette traverse le poing (petit doigt → pouce) et pointe vers le haut-avant ;
            // la main elle-même (poignet → jointures) pointe vers l'avant, pouce en haut, dos de la main vers l'extérieur.
            var skin = new Color(0.86f, 0.66f, 0.52f);
            var sleeve = left ? new Color(0.2f, 0.45f, 0.7f) : new Color(0.7f, 0.25f, 0.2f);
            Settings.Changed += h.ApplyStyle;
            var model = new GameObject("HandModel").transform;
            model.SetParent(go.transform, false);
            model.localRotation = ModelRot;
            h._model = model;
            float side = left ? -1f : 1f; // côté du dos de la main
            Box(model, "Sleeve", new Vector3(0, 0, -0.115f), new Vector3(0.07f, 0.07f, 0.11f), sleeve, false);
            // Paume, quatre doigts articulés (deux phalanges chacun) et pouce
            var palm = Box(model, "Palm", new Vector3(side * 0.011f, -0.002f, -0.012f), new Vector3(0.028f, 0.084f, 0.088f), skin, false);
            Box(model, "Wrist", new Vector3(side * 0.006f, -0.002f, -0.064f), new Vector3(0.034f, 0.058f, 0.03f), skin * 0.97f, false);
            var skinParts = new System.Collections.Generic.List<Renderer> { palm.GetComponent<Renderer>(), model.Find("Wrist").GetComponent<Renderer>() };
            float[] fy = { 0.031f, 0.0105f, -0.0105f, -0.03f };          // index, majeur, annulaire, auriculaire
            float[] fl = { 0.044f, 0.048f, 0.045f, 0.036f };              // longueur de la première phalange
            h._fingerRoots = new Transform[4]; h._fingerTips = new Transform[4];
            for (int k = 0; k < 4; k++)
            {
                var root1 = new GameObject("Doigt" + k).transform;
                root1.SetParent(model, false);
                root1.localPosition = new Vector3(side * 0.006f, fy[k], 0.03f);
                var p1 = Box(root1, "P1", new Vector3(0, 0, fl[k] * 0.5f), new Vector3(0.019f, 0.0185f, fl[k]), skin * 0.98f, false);
                var root2 = new GameObject("Bout").transform;
                root2.SetParent(root1, false);
                root2.localPosition = new Vector3(0, 0, fl[k]);
                var p2 = Box(root2, "P2", new Vector3(0, 0, fl[k] * 0.36f), new Vector3(0.017f, 0.0165f, fl[k] * 0.72f), skin * 0.95f, false);
                Box(root2, "Ongle", new Vector3(side * 0.0088f, 0, fl[k] * 0.5f), new Vector3(0.002f, 0.012f, fl[k] * 0.32f), new Color(0.95f, 0.8f, 0.75f), false);
                h._fingerRoots[k] = root1; h._fingerTips[k] = root2;
                skinParts.Add(p1.GetComponent<Renderer>()); skinParts.Add(p2.GetComponent<Renderer>());
            }
            h._fingers = model; // compatibilité
            h._side = side;
            var thumbRoot = new GameObject("Pouce").transform;
            thumbRoot.SetParent(model, false);
            thumbRoot.localPosition = new Vector3(-side * 0.004f, 0.04f, -0.03f);
            thumbRoot.localRotation = Quaternion.Euler(-35f, -side * 25f, 0f);
            var t1 = Box(thumbRoot, "T1", new Vector3(0, 0, 0.022f), new Vector3(0.022f, 0.022f, 0.044f), skin * 0.95f, false);
            var thumbTip = new GameObject("PouceBout").transform;
            thumbTip.SetParent(thumbRoot, false);
            thumbTip.localPosition = new Vector3(0, 0, 0.044f);
            var t2 = Box(thumbTip, "T2", new Vector3(0, 0, 0.016f), new Vector3(0.019f, 0.019f, 0.032f), skin * 0.93f, false);
            h._thumbRoot = thumbRoot; h._thumbTip = thumbTip;
            skinParts.Add(t1.GetComponent<Renderer>()); skinParts.Add(t2.GetComponent<Renderer>());
            var thumb = t1;
            // Collision : un bloc qui englobe le poing
            var colGo = new GameObject("HandCollider");
            colGo.layer = Layers.Hands;
            colGo.transform.SetParent(model, false);
            colGo.transform.localPosition = new Vector3(0f, 0f, 0.005f);
            var bc = colGo.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.06f, 0.09f, 0.11f);
            var pm = new PhysicsMaterial("Hand") { dynamicFriction = 0.9f, staticFriction = 1f, bounciness = 0f, frictionCombine = PhysicsMaterialCombine.Maximum };
            bc.sharedMaterial = pm;
            h._myColliders = new Collider[] { bc };
            h._skinParts = skinParts.ToArray();
            Application.onBeforeRender += h.SmoothVisual;
            h._sleeve = model.Find("Sleeve").GetComponent<Renderer>();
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
        Transform _model;
        /// <summary>Modèle visuel de la main (lissé à l'affichage) : la montre s'y accroche.</summary>
        public Transform Model => _model;
        float _side = 1f;

        /// <summary>Rotation du modèle de main par rapport à la poignée : avant = jointures, haut = pouce.</summary>
        public static readonly Quaternion ModelRot = Quaternion.Euler(55f, 0f, 0f);
        /// <summary>Point du poignet (là où s'attache l'avant-bras du corps).</summary>
        public Vector3 WristPosition => _model != null ? _model.TransformPoint(new Vector3(0f, 0f, -0.07f)) : transform.TransformPoint(ModelRot * new Vector3(0f, 0f, -0.07f));
        /// <summary>Orientation affichée de la main (pour l'avant-bras).</summary>
        public Quaternion VisualRotation => _model != null ? _model.rotation : transform.rotation * ModelRot;
        /// <summary>Direction « vers l'avant » de la main (jointures).</summary>
        public Vector3 HandForward => transform.rotation * (ModelRot * Vector3.forward);
        /// <summary>Le manchon n'est affiché que si le corps complet est masqué.</summary>
        public void ShowSleeve(bool on) { if (_sleeve != null && _sleeve.enabled != on) _sleeve.enabled = on; }
        /// <summary>Couleur de peau du style de mains actuel (pour les avant-bras du corps).</summary>
        /// <summary>Couleur imposée par le personnage joué (null = style de mains du menu).</summary>
        public static Color? SkinOverride;

        public static Color SkinColor(out float smooth, out float metal)
        {
            smooth = 0.2f; metal = 0f;
            if (SkinOverride.HasValue) return SkinOverride.Value;
            switch (Settings.HandStyle)
            {
                case 1: return new Color(0.12f, 0.12f, 0.13f);
                case 2: smooth = 0.7f; metal = 0.8f; return new Color(0.7f, 0.74f, 0.8f);
                case 3: smooth = 0.8f; metal = 1f; return new Color(1f, 0.8f, 0.3f);
                default: return new Color(0.86f, 0.66f, 0.52f);
            }
        }
        int _style = -1;

        void OnDestroy() { Settings.Changed -= ApplyStyle; Application.onBeforeRender -= SmoothVisual; }

        /// <summary>Style des mains choisi dans le menu (peau, gants, robot, or).</summary>
        /// <summary>
        /// Juste avant l'affichage : si la main n'est bloquée par rien, le modèle de main est placé exactement
        /// sur la manette (aucun tremblement en marchant ou en courant). Bloquée par un mur ou un objet,
        /// elle reste là où la physique l'arrête.
        /// </summary>
        void SmoothVisual()
        {
            if (_model == null || this == null) return;
            if (Held != null || Climbing || _rig == null)
            {
                _model.localPosition = Vector3.zero; _model.localRotation = ModelRot;
                return;
            }
            var dev = Body.position - _physTarget;
            float k = Mathf.Clamp01((dev.magnitude - 0.03f) / 0.05f); // 0 = libre, 1 = bloquée
            var free = TargetPosition;
            var freeRot = TargetRotation * ModelRot;
            _model.SetPositionAndRotation(Vector3.Lerp(free, transform.position, k), Quaternion.Slerp(freeRot, transform.rotation * ModelRot, k));
        }


        public void ApplyStyle()
        {
            int key = Settings.HandStyle * 1000 + (SkinOverride.HasValue ? 1 + Mathf.RoundToInt(SkinOverride.Value.r * 99f) : 0);
            if (_skinParts == null || _style == key) return;
            _style = key;
            Color skin, sleeve; float smooth = 0.2f, metal = 0f;
            switch (Settings.HandStyle)
            {
                case 1: skin = new Color(0.12f, 0.12f, 0.13f); sleeve = new Color(0.25f, 0.25f, 0.28f); break;
                case 2: skin = new Color(0.7f, 0.74f, 0.8f); sleeve = new Color(0.2f, 0.6f, 0.95f); smooth = 0.7f; metal = 0.8f; break;
                case 3: skin = new Color(1f, 0.8f, 0.3f); sleeve = new Color(0.85f, 0.65f, 0.2f); smooth = 0.8f; metal = 1f; break;
                default: skin = new Color(0.86f, 0.66f, 0.52f); sleeve = IsLeft ? new Color(0.2f, 0.45f, 0.7f) : new Color(0.7f, 0.25f, 0.2f); break;
            }
            if (SkinOverride.HasValue) { skin = SkinOverride.Value; smooth = 0.3f; metal = 0f; }
            // Personnage réaliste : phalanges et paume arrondies (plus de cubes), pas de manche cubique
            bool round = SkinOverride.HasValue;
            var mesh = round ? RoundedUnit : CubeMesh;
            foreach (var r in _skinParts)
                if (r != null) { r.sharedMaterial = Mats.Lit(skin, smooth, metal); var mf = r.GetComponent<MeshFilter>(); if (mf != null && mesh != null) mf.sharedMesh = mesh; }
            if (_sleeve != null) { _sleeve.sharedMaterial = Mats.Lit(sleeve, smooth, metal); _sleeve.enabled = !round; }
        }

        static Mesh _cube, _rounded;
        static Mesh CubeMesh
        {
            get
            {
                if (_cube == null) { var g = GameObject.CreatePrimitive(PrimitiveType.Cube); _cube = g.GetComponent<MeshFilter>().sharedMesh; Destroy(g); }
                return _cube;
            }
        }

        /// <summary>Cube unité aux arêtes très arrondies (doigts et paume « en chair »).</summary>
        static Mesh RoundedUnit
        {
            get
            {
                if (_rounded != null) return _rounded;
                const int n = 6; const float r = 0.3f;
                var v = new System.Collections.Generic.List<Vector3>(); var t = new System.Collections.Generic.List<int>(); var nl = new System.Collections.Generic.List<Vector3>();
                Vector3[] nrm = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
                foreach (var f in nrm)
                {
                    var a = new Vector3(f.y, f.z, f.x); var b = Vector3.Cross(f, a);
                    int o = v.Count;
                    for (int i = 0; i <= n; i++)
                        for (int j = 0; j <= n; j++)
                        {
                            var p = f * 0.5f + a * (i / (float)n - 0.5f) + b * (j / (float)n - 0.5f);
                            var c = new Vector3(Mathf.Clamp(p.x, -0.5f + r, 0.5f - r), Mathf.Clamp(p.y, -0.5f + r, 0.5f - r), Mathf.Clamp(p.z, -0.5f + r, 0.5f - r));
                            var d = p - c; var dn = d.sqrMagnitude > 1e-8f ? d.normalized : f; v.Add(c + dn * r); nl.Add(dn);
                        }
                    for (int i = 0; i < n; i++)
                        for (int j = 0; j < n; j++)
                        {
                            int k = o + i * (n + 1) + j;
                            int k1 = k + n + 1;
                            var nn = Vector3.Cross(v[k1] - v[k], v[k + 1] - v[k]);
                            if (Vector3.Dot(nn, f) >= 0f) { t.Add(k); t.Add(k1); t.Add(k + 1); t.Add(k + 1); t.Add(k1); t.Add(k1 + 1); }
                            else { t.Add(k); t.Add(k + 1); t.Add(k1); t.Add(k + 1); t.Add(k1 + 1); t.Add(k1); }
                        }
                }
                _rounded = new Mesh { name = "Phalange arrondie" };
                _rounded.SetVertices(v); _rounded.SetTriangles(t, 0); _rounded.SetNormals(nl); _rounded.RecalculateBounds();
                return _rounded;
            }
        }

        /// <summary>Le joueur va très vite : la main et l'objet tenu avancent exactement avec lui (la physique se fait dans son repère).</summary>
        public void Carry(Vector3 d)
        {
            if (Climbing) return;
            transform.position += d; Body.position = transform.position;
            if (Held != null) { Held.transform.position += d; Held.position = Held.transform.position; }
        }
        public void ShiftVelocity(Vector3 v) { if (!Body.isKinematic) Body.linearVelocity += v; if (Held != null && !Held.isKinematic) Held.linearVelocity += v; }

        public void Teleport()
        {
            if (Climbing) return;
            var p0 = transform.position; var r0 = transform.rotation;
            Body.position = TargetPosition;
            Body.rotation = TargetRotation;
            transform.SetPositionAndRotation(TargetPosition, TargetRotation);
            if (Held != null && !Held.isKinematic)
            {   // l'objet tenu suit exactement la main (rotation par crans, téléportation, changement de planète)
                var dr = TargetRotation * Quaternion.Inverse(r0); var ht = Held.transform; ht.SetPositionAndRotation(TargetPosition + dr * (ht.position - p0), dr * ht.rotation);
                Held.position = ht.position; Held.rotation = ht.rotation; Held.linearVelocity = Vector3.zero; Held.angularVelocity = Vector3.zero;
            }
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
            // Doigts : l'index suit la gâchette, les autres doigts la poignée, le pouce se replie sur le poing
            bool fist = Held != null || Climbing;
            _indexCurl = Mathf.Lerp(_indexCurl, fist ? 1f : Mathf.Max(c.Trigger * 0.9f, c.Grip * 0.35f), Time.deltaTime * 18f);
            _thumbCurl = Mathf.Lerp(_thumbCurl, fist ? 1f : Mathf.Max(c.Grip, c.Trigger) * 0.6f, Time.deltaTime * 14f);
            if (_fingerRoots != null)
                for (int k = 0; k < 4; k++)
                {
                    float cu = k == 0 ? _indexCurl : _curl * (1f + k * 0.03f);
                    float spread = (1.5f - k) * 3f * (1f - cu);              // doigts légèrement écartés main ouverte
                    _fingerRoots[k].localRotation = Quaternion.Euler(spread, -_side * (cu * 78f + 4f), 0f);
                    _fingerTips[k].localRotation = Quaternion.Euler(0f, -_side * (cu * 95f + 6f), 0f);
                }
            if (_thumbRoot != null)
            {
                _thumbRoot.localRotation = Quaternion.Euler(-35f + _thumbCurl * 30f, -_side * (25f + _thumbCurl * 30f), 0f);
                _thumbTip.localRotation = Quaternion.Euler(0f, -_side * (10f + _thumbCurl * 45f), 0f);
            }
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
            // Le corps du joueur se déplace entre deux pas physiques : on vise là où sera la manette
            var tp = TargetPosition + (_rig.Carrying ? Vector3.zero : _rig.Velocity * dt); var tr = TargetRotation;
            _physTarget = tp;
            var toTarget = tp - Body.position;
            if (toTarget.magnitude > 0.7f)
            {
                // Coincée trop loin (derrière un mur) : on la ramène (en lâchant ce qu'elle tient)
                if (Held != null && toTarget.magnitude > 1.2f) ReleaseAll();
                if (Held == null) { Teleport(); return; }
            }
            float heldMass = Held != null ? Mathf.Min(Held.mass, 20f) * (Settings.HeavyFeel ? 0.12f : 0.02f) : 0f;
            float accel = 1200f * Settings.HandStrength / (1f + heldMass * 0.3f);
            var desired = Vector3.ClampMagnitude(toTarget / dt, 25f);
            Body.linearVelocity = Vector3.MoveTowards(Body.linearVelocity, desired, accel * dt);

            var q = tr * Quaternion.Inverse(Body.rotation);
            q.ToAngleAxis(out float ang, out Vector3 axis);
            if (ang > 180f) ang -= 360f;
            if (Mathf.Abs(ang) > 0.01f && !float.IsNaN(axis.x) && !float.IsInfinity(axis.x))
            {
                var wDesired = Vector3.ClampMagnitude(axis * (ang * Mathf.Deg2Rad / dt), 50f);
                float angAccel = 6000f * Settings.HandStrength / (1f + heldMass * 0.4f);
                Body.angularVelocity = Vector3.MoveTowards(Body.angularVelocity, wDesired, angAccel * dt);
            }
            else Body.angularVelocity = Vector3.zero;
        }

        static readonly Collider[] ClimbHits = new Collider[8];

        /// <summary>Y a-t-il une prise à cet endroit ? (pas les surfaces trop lisses, comme le mur de la tour d'escalade)</summary>
        static bool CanClimbAt(Vector3 palm)
        {
            int n = Physics.OverlapSphereNonAlloc(palm, Mathf.Max(0.07f, Settings.GrabRadius * 0.8f), ClimbHits, Layers.WorldMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (ClimbHits[i].GetComponent<NoClimb>() == null || Powers.Has(Powers.SpiderClimb)) return true;
            return false;
        }

        // ───────────────────────── Saisie ─────────────────────────
        void TryGrab()
        {
            if (Busy) return;
            if (Bow.TryDraw(this)) return;
            var palm = transform.position;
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
            if ((Settings.Climbing || Powers.Has(Powers.SpiderClimb)) && CanClimbAt(palm))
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
                // Saisie par la poignée : l'objet se place correctement dans la main.
                // Manche long : on le prend là où la main se trouve ; outil réversible : dans le sens où on le saisit.
                var gripRot = g.GripRotation;
                var gripPos = g.GripPosition;
                if (g.Reversible && Vector3.Dot(rb.rotation * Vector3.forward, transform.rotation * (Quaternion.Inverse(gripRot) * Vector3.forward)) < -0.2f)
                    gripRot = Quaternion.Euler(0f, 180f, 0f) * gripRot;
                if (g.ShaftMax > g.ShaftMin)
                {
                    var lp = Quaternion.Inverse(rb.rotation) * (transform.position - rb.position);
                    gripPos.z = Mathf.Clamp(lp.z, g.ShaftMin, g.ShaftMax);
                }
                var rot = transform.rotation * Quaternion.Inverse(gripRot);
                var pos = transform.position - rot * gripPos;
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
            // La main « domine » l'objet tenu : moins de mollesse et de traînée, surtout avec les objets lourds ou longs
            _joint.connectedMassScale = Mathf.Clamp(Body.mass / Mathf.Max(0.1f, rb.mass * 3f), 0.02f, 1f);
            _heldIters = rb.solverIterations;
            // Plus maniable : inertie de rotation réduite tant qu'on tient l'objet
            _heldInertia = rb.inertiaTensor;
            rb.inertiaTensor = rb.inertiaTensor * 0.35f;
            rb.solverIterations = Mathf.Max(rb.solverIterations, 20);
            rb.solverVelocityIterations = Mathf.Max(rb.solverVelocityIterations, 8);
            Held = rb;
            if (g != null) g.OnGrab(this);
            Ctrl.Haptic(0.35f, 0.05f);
            Sfx.Play("combat/punch", transform.position, 0.12f, 1.5f); // la main se referme sur l'objet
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
                if (_rig != null && _rig.Carrying && !rb.isKinematic) rb.linearVelocity += _rig.CarryVelocity;   // lâché en plein vol : il garde l'élan
                rb.solverIterations = _heldIters > 0 ? _heldIters : 6;
                if (_heldInertia.sqrMagnitude > 0f) rb.inertiaTensor = _heldInertia;
                // Lancer : les objets légers prennent la vitesse de la manette (plus naturel)
                var g = rb.GetComponent<Grabbable>();
                if (g != null) g.OnRelease(this);
                // Rangé dans un étui ? (sinon on le lance)
                if (Holsters.Instance == null || !Holsters.Instance.TryHolster(rb, transform.position))
                {
                    var v = WorldVelocity;
                    if (rb.mass < 5f && v.sqrMagnitude > 1f)
                        rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, v * Settings.ThrowPower * Powers.StrengthMult, Mathf.InverseLerp(5f * Powers.StrengthMult, 0.5f, rb.mass));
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
