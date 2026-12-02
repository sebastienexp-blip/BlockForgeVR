using System.Collections.Generic;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Mode ultra gore : sang qui gicle (jets artériels, gouttes, flaques au sol), plaies et hématomes sur les corps,
    /// tranches anatomiques (peau, graisse, muscle, os, organes, cerveau), os qui dépassent des moignons, organes et
    /// intestins physiques qu'on peut attraper, arracher et découper. Tout est généré par le code (aucune image).
    /// </summary>
    public sealed class Gore : MonoBehaviour
    {
        static Gore _i;
        ParticleSystem _ps;
        Material _splatMat, _poolMat, _gashMat, _bruiseMat;
        static Mesh _quad, _boneMesh, _segMesh;

        // Gouttes « lourdes » suivies pour savoir où elles tombent (taches au sol)
        struct Drop { public Vector3 P, V; public float Size; }
        readonly List<Drop> _drops = new List<Drop>(256);
        // Taches au sol (réutilisées en boucle)
        const int MaxSplats = 180;
        readonly Transform[] _splats = new Transform[MaxSplats];
        int _nextSplat;
        float _nextSplatSound, _nextLight;

        public static readonly Color BloodColor = new Color(0.42f, 0.015f, 0.02f);

        static Gore I
        {
            get
            {
                if (_i == null)
                {
                    var go = new GameObject("Gore");
                    _i = go.AddComponent<Gore>();
                    _i.Init();
                }
                return _i;
            }
        }

        void Init()
        {
            _quad = Quad();
            // Particules de sang : traînées étirées par la vitesse, qui retombent avec la gravité
            var g = new GameObject("Sang");
            g.transform.SetParent(transform, false);
            _ps = g.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _ps.main;
            main.loop = false; main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 1f;
            main.maxParticles = 2500;
            main.startSpeed = 0f;
            var em = _ps.emission; em.enabled = false;
            var sh = _ps.shape; sh.enabled = false;
            var col = _ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.7f, 0.7f, 0.7f), 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = new Material(Mats.Particle()) { name = "Sang" };
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.022f;
            r.lengthScale = 1.3f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _ps.Play();

            _splatMat = DecalMat(GoreTex.Splat, BloodColor);
            _poolMat = DecalMat(GoreTex.Pool, BloodColor * 0.85f);
            _gashMat = DecalMat(GoreTex.Gash, Color.white);
            _bruiseMat = DecalMat(GoreTex.Bruise, Color.white);
        }

        static Material DecalMat(Texture2D tex, Color c)
        {
            var m = Mats.Transparent(c);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            m.renderQueue = 3001;
            return m;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            // Gouttes : chute libre jusqu'au sol ou à un bloc, où elles laissent une tache
            for (int k = _drops.Count - 1; k >= 0; k--)
            {
                var d = _drops[k];
                var nv = d.V + Physics.gravity * dt;
                var np = d.P + (d.V + nv) * 0.5f * dt;
                var seg = np - d.P;
                if (Physics.Raycast(d.P, seg.normalized, out var hit, seg.magnitude + 0.01f, Layers.WorldMask, QueryTriggerInteraction.Ignore))
                {
                    PlaceSplat(hit.point, hit.normal, d.Size);
                    _drops.RemoveAt(k);
                    continue;
                }
                d.P = np; d.V = nv;
                if (d.P.y < -20f) { _drops.RemoveAt(k); continue; }
                _drops[k] = d;
            }
            // Les taches suivent la lumière (elles sont non éclairées : on les assombrit la nuit)
            if (Time.time > _nextLight)
            {
                _nextLight = Time.time + 0.5f;
                float l = Mathf.Clamp(RenderSettings.ambientSkyColor.grayscale * 1.6f + 0.15f, 0.22f, 1f);
                SetC(_splatMat, BloodColor * l); SetC(_poolMat, BloodColor * 0.85f * l);
                SetC(_gashMat, Color.white * l); SetC(_bruiseMat, Color.white * l);
            }
        }

        static void SetC(Material m, Color c)
        {
            c.a = 1f;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        void PlaceSplat(Vector3 p, Vector3 n, float size)
        {
            var t = _splats[_nextSplat];
            if (t == null)
            {
                var go = new GameObject("TacheDeSang");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = _quad;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _splatMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                _splats[_nextSplat] = t = go.transform;
            }
            _nextSplat = (_nextSplat + 1) % MaxSplats;
            var fwd = Vector3.ProjectOnPlane(Random.onUnitSphere, n);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(Vector3.forward, n);
            t.SetPositionAndRotation(p + n * (0.004f + Random.value * 0.003f), Quaternion.LookRotation(fwd, n));
            float s = size * Random.Range(0.8f, 1.3f);
            t.localScale = new Vector3(s, 1f, s * Random.Range(0.85f, 1.6f));
            if (Time.time > _nextSplatSound && size > 0.08f)
            {
                _nextSplatSound = Time.time + 0.25f;
                Sfx.Play("combat/gore_splat", p, 0.35f, Random.Range(0.9f, 1.15f));
            }
        }

        // ───────────────────────── API ─────────────────────────

        /// <summary>Giclée de sang dans une direction. amount ~1 = gros jet ; speed en m/s.</summary>
        public static void Spray(Vector3 pos, Vector3 dir, float amount, float speed, bool force = false)
        {
            if (!(Settings.Gore || (force && Settings.BloodOn)) || amount <= 0.01f) return;
            var g = I;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.up;
            int n = Mathf.Clamp((int)(amount * 34f), 3, 90);
            for (int k = 0; k < n; k++)
            {
                var v = (dir + Random.insideUnitSphere * 0.35f).normalized * speed * Random.Range(0.45f, 1.15f);
                var e = new ParticleSystem.EmitParams
                {
                    position = pos + Random.insideUnitSphere * 0.015f,
                    velocity = v,
                    startColor = new Color(Random.Range(0.4f, 0.62f), Random.Range(0.0f, 0.03f), Random.Range(0.01f, 0.04f)),
                    startSize = Random.Range(0.012f, 0.03f) * Mathf.Lerp(0.8f, 1.4f, Mathf.Clamp01(amount)),
                    startLifetime = Random.Range(0.6f, 1.4f),
                    applyShapeToPosition = false
                };
                g._ps.Emit(e, 1);
                // Une goutte sur trois est suivie jusqu'au sol pour y laisser une tache
                if (k % 3 == 0 && g._drops.Count < 600)
                    g._drops.Add(new Drop { P = e.position, V = v, Size = Random.Range(0.05f, 0.14f) * Mathf.Lerp(0.7f, 1.6f, Mathf.Clamp01(amount)) });
            }
            // Fine brume rouge pour les gros jets
            if (amount > 0.6f)
                for (int k = 0; k < 10; k++)
                {
                    var e = new ParticleSystem.EmitParams
                    {
                        position = pos, velocity = (dir + Random.insideUnitSphere * 0.8f) * speed * 0.3f,
                        startColor = new Color(0.5f, 0.02f, 0.03f, 0.5f), startSize = Random.Range(0.05f, 0.11f),
                        startLifetime = Random.Range(0.25f, 0.5f), applyShapeToPosition = false
                    };
                    g._ps.Emit(e, 1);
                }
        }

        /// <summary>Quelques gouttes qui tombent (saignement lent).</summary>
        public static void Drip(Vector3 pos, float amount, bool force = false)
        {
            if (!(Settings.Gore || (force && Settings.BloodOn))) return;
            var g = I;
            var v = new Vector3(Random.Range(-0.1f, 0.1f), -0.3f, Random.Range(-0.1f, 0.1f));
            g._ps.Emit(new ParticleSystem.EmitParams
            {
                position = pos, velocity = v, startColor = new Color(0.45f, 0.01f, 0.02f),
                startSize = Random.Range(0.012f, 0.022f), startLifetime = 1.2f, applyShapeToPosition = false
            }, 1);
            if (g._drops.Count < 600) g._drops.Add(new Drop { P = pos, V = v, Size = Random.Range(0.03f, 0.07f) * Mathf.Clamp(amount, 0.5f, 1.5f) });
        }

        /// <summary>Flaque qui s'étend sous un corps (s'agrandit d'elle-même).</summary>
        public static Transform Pool(Vector3 p, Vector3 n)
        {
            var g = I;
            var go = new GameObject("FlaqueDeSang");
            go.AddComponent<MeshFilter>().sharedMesh = _quad;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = g._poolMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.transform.SetPositionAndRotation(p + n * 0.006f, Quaternion.LookRotation(Vector3.ProjectOnPlane(Random.onUnitSphere, n).normalized + n * 0.001f, n));
            go.transform.localScale = new Vector3(0.05f, 1f, 0.05f);
            go.AddComponent<AutoDestroy>().Init(150f);
            Sandbox.Register(go);
            return go.transform;
        }

        /// <summary>
        /// Plaie sur un corps (collée au membre, elle suit ses mouvements). cut = entaille de lame (rouge vif,
        /// allongée dans le sens du coup) ; sinon hématome / chair éclatée (coup de poing, masse).
        /// </summary>
        public static Transform Wound(Transform part, Vector3 point, Vector3 normal, Vector3 along, float size, bool cut, bool always = false)
        {
            if ((!Settings.Gore && !always) || part == null) return null;
            if (cut && !Settings.BloodOn) cut = false;
            var g = I;
            if (part.childCount > 70) return null;
            var go = new GameObject(cut ? "Entaille" : "Hematome");
            go.AddComponent<GoreAttach>();
            go.AddComponent<MeshFilter>().sharedMesh = _quad;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = cut ? g._gashMat : g._bruiseMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var fwd = Vector3.ProjectOnPlane(along, normal);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(Random.onUnitSphere, normal);
            go.transform.SetPositionAndRotation(point + normal * 0.003f, Quaternion.LookRotation(fwd.normalized, normal));
            go.transform.SetParent(part, true);
            float w = cut ? size * 0.28f : size, l = size;
            SetWorldScale(go.transform, new Vector3(w, 1f, l));
            return go.transform;
        }

        static void SetWorldScale(Transform t, Vector3 world)
        {
            var p = t.parent != null ? t.parent.lossyScale : Vector3.one;
            // Approximation suffisante (les membres sont à échelle quasi uniforme)
            float s = Mathf.Max(0.01f, (Mathf.Abs(p.x) + Mathf.Abs(p.y) + Mathf.Abs(p.z)) / 3f);
            t.localScale = world / s;
        }

        /// <summary>
        /// Moignon : point de saignement collé à un morceau (jets artériels pulsés puis écoulement et flaque),
        /// avec un os qui dépasse si boneRadius > 0. outward = direction vers laquelle la tranche regarde.
        /// </summary>
        public static Bleeder Stump(Transform piece, Vector3 pos, Vector3 outward, float strength, float boneRadius, float duration = 9f, bool always = false)
        {
            if (!(Settings.Gore || (always && Settings.BloodOn)) || piece == null) return null;
            var go = new GameObject("Moignon");
            go.AddComponent<GoreAttach>();
            go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(outward.sqrMagnitude > 1e-4f ? outward.normalized : Vector3.up));
            go.transform.SetParent(piece, true);
            var b = go.AddComponent<Bleeder>();
            b.Strength = strength; b.Duration = duration; b.Always = always;
            if (boneRadius > 0.004f) Bone(go.transform, boneRadius);
            return b;
        }

        /// <summary>Tranche de chair plaquée au bout d'un membre arraché (peau, graisse, muscle, os en section).</summary>
        public static void Disc(Transform piece, Vector3 pos, Vector3 outward, float size, Material m)
        {
            if (!Settings.Gore || piece == null) return;
            var go = new GameObject("Tranche");
            go.AddComponent<GoreAttach>();
            var n = outward.sqrMagnitude > 1e-4f ? outward.normalized : Vector3.up;
            var f = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right);
            go.transform.SetPositionAndRotation(pos + n * 0.004f, Quaternion.LookRotation(f, n));
            go.transform.SetParent(piece, true);
            SetWorldScale(go.transform, new Vector3(size, 1f, size));
            go.AddComponent<MeshFilter>().sharedMesh = _quad != null ? _quad : (_quad = Quad());
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Os qui dépasse d'une coupe (diaphyse ivoire avec la moelle rouge au bout).</summary>
        public static void Bone(Transform stump, float radius)
        {
            if (_boneMesh == null) _boneMesh = BoneMesh();
            var go = new GameObject("Os");
            go.transform.SetParent(stump, false);
            float len = radius * Random.Range(2.2f, 4.2f);
            go.transform.localPosition = Vector3.forward * (len * 0.5f - radius * 0.6f);
            go.transform.localRotation = Quaternion.Euler(Random.Range(-12f, 12f), Random.Range(-12f, 12f), 0f);
            SetWorldScale(go.transform, new Vector3(radius * 2f, radius * 2f, len));
            go.AddComponent<MeshFilter>().sharedMesh = _boneMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { Mats.Lit(new Color(0.9f, 0.86f, 0.76f), 0.45f), Mats.Lit(new Color(0.45f, 0.06f, 0.05f), 0.7f) };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ───────────────────────── Organes ─────────────────────────
        public enum Organ { Heart, Lung, Liver, Stomach, Kidney, Brain }
        static int _organs;

        /// <summary>Organe physique : on peut l'attraper, le lancer, le couper.</summary>
        public static GameObject SpawnOrgan(Organ o, Vector3 pos, Vector3 vel, float scale)
        {
            if (!Settings.Gore || _organs > 70) return null;
            Vector3 dims; Color c; float mass;
            switch (o)
            {
                case Organ.Heart: dims = new Vector3(0.085f, 0.11f, 0.075f); c = new Color(0.5f, 0.06f, 0.07f); mass = 0.3f; break;
                case Organ.Lung: dims = new Vector3(0.1f, 0.19f, 0.085f); c = new Color(0.86f, 0.45f, 0.5f); mass = 0.55f; break;
                case Organ.Liver: dims = new Vector3(0.2f, 0.075f, 0.12f); c = new Color(0.34f, 0.07f, 0.06f); mass = 1.4f; break;
                case Organ.Stomach: dims = new Vector3(0.13f, 0.09f, 0.09f); c = new Color(0.82f, 0.56f, 0.52f); mass = 0.4f; break;
                case Organ.Kidney: dims = new Vector3(0.055f, 0.1f, 0.04f); c = new Color(0.45f, 0.1f, 0.09f); mass = 0.15f; break;
                default: dims = new Vector3(0.13f, 0.1f, 0.16f); c = new Color(0.86f, 0.68f, 0.68f); mass = 1.2f; break;
            }
            var go = new GameObject(OrganName(o));
            go.layer = Layers.Debris;
            go.transform.SetPositionAndRotation(pos, Random.rotation);
            go.transform.localScale = dims * scale;
            var mesh = OrganMesh(o);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mats.Lit(c, 0.78f);
            var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = mesh; mc.convex = true;
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = mass * scale * scale * scale;
            rb.linearDamping = 0.6f; rb.angularDamping = 1.2f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.linearVelocity = vel;
            var sl = go.AddComponent<Sliceable>();
            sl.Inside = c * 0.75f; sl.Bleeds = true; sl.MinVolume = 0.00004f; sl.BleedStrength = 0.25f;
            go.AddComponent<Items.Grabbable>().DisplayName = OrganName(o);
            go.AddComponent<OrganCounter>();
            go.AddComponent<AutoDestroy>().Init(100f);
            go.AddComponent<Bleeder>().Init(0.25f, 4f);
            Sandbox.Register(go);
            return go;
        }

        static string OrganName(Organ o) => o switch
        {
            Organ.Heart => "Cœur", Organ.Lung => "Poumon", Organ.Liver => "Foie", Organ.Stomach => "Estomac",
            Organ.Kidney => "Rein", _ => "Cerveau"
        };

        sealed class OrganCounter : MonoBehaviour { void OnEnable() => _organs++; void OnDisable() => _organs--; }

        /// <summary>Organes qui s'échappent d'un torse ouvert. chest = cage thoracique (cœur, poumons), sinon ventre.</summary>
        public static void SpillOrgans(Vector3 pos, Vector3 outward, Vector3 baseVel, float scale, bool chest, Rigidbody attach, IList<Collider> ignore)
        {
            if (!Settings.Gore) return;
            outward = outward.sqrMagnitude > 1e-4f ? outward.normalized : Vector3.up;
            Vector3 V() => baseVel + (outward + Random.insideUnitSphere * 0.6f) * Random.Range(0.6f, 1.8f);
            Vector3 P() => pos + Random.insideUnitSphere * 0.05f * scale;
            if (chest)
            {
                SpawnOrgan(Organ.Heart, P(), V(), scale);
                SpawnOrgan(Organ.Lung, P(), V(), scale);
                if (Random.value < 0.7f) SpawnOrgan(Organ.Lung, P(), V(), scale);
            }
            else
            {
                SpawnOrgan(Organ.Liver, P(), V(), scale);
                SpawnOrgan(Organ.Stomach, P(), V(), scale);
                if (Random.value < 0.6f) SpawnOrgan(Organ.Kidney, P(), V(), scale);
                Intestines(attach, pos, outward, scale, Random.Range(12, 18), ignore);
            }
            Sfx.Play("combat/gore_guts", pos, 0.9f, Random.Range(0.9f, 1.1f));
            Spray(pos, outward, 1.2f, 2.2f);
        }

        /// <summary>
        /// Intestins : chaîne de segments souples. S'ils sont rattachés au corps (attach), ils pendent hors de la plaie ;
        /// en tirant dessus à la main, on les arrache.
        /// </summary>
        public static void Intestines(Rigidbody attach, Vector3 pos, Vector3 dir, float scale, int segs, IList<Collider> ignore)
        {
            if (!Settings.Gore || _organs > 70) return;
            if (_segMesh == null) _segMesh = OrganMesh(Organ.Stomach, true);
            float r = 0.026f * scale, len = 0.075f * scale;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.down;
            var mat = Mats.Lit(new Color(0.84f, 0.58f, 0.54f), 0.8f);
            var mat2 = Mats.Lit(new Color(0.76f, 0.46f, 0.45f), 0.8f);
            Rigidbody prev = attach;
            var cols = new List<Collider>();
            var p = pos;
            var d = dir;
            for (int k = 0; k < segs; k++)
            {
                // Les anses de l'intestin : la chaîne serpente et retombe
                d = (d + Random.insideUnitSphere * 0.7f + Vector3.down * 0.35f).normalized;
                var go = new GameObject("Intestin");
                go.layer = Layers.Debris;
                var center = p + d * len * 0.5f;
                go.transform.SetPositionAndRotation(center, Quaternion.LookRotation(d));
                go.transform.localScale = new Vector3(r * 2f, r * 2f, len * 1.15f);
                go.AddComponent<MeshFilter>().sharedMesh = _segMesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = k % 2 == 0 ? mat : mat2;
                var cc = go.AddComponent<CapsuleCollider>();
                cc.direction = 2; cc.radius = 0.5f; cc.height = 1f / 1.15f * 1.0f;
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = 0.06f * scale;
                rb.linearDamping = 1.2f; rb.angularDamping = 2.5f;
                rb.solverIterations = 14;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                if (attach != null) rb.linearVelocity = attach.linearVelocity;
                if (prev != null)
                {
                    var j = go.AddComponent<ConfigurableJoint>();
                    j.connectedBody = prev;
                    j.autoConfigureConnectedAnchor = false;
                    j.anchor = new Vector3(0f, 0f, -0.5f / 1.15f);
                    j.connectedAnchor = prev.transform.InverseTransformPoint(p);
                    j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Locked;
                    j.angularXMotion = j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Limited;
                    j.lowAngularXLimit = new SoftJointLimit { limit = -70f };
                    j.highAngularXLimit = new SoftJointLimit { limit = 70f };
                    j.angularYLimit = new SoftJointLimit { limit = 70f };
                    j.angularZLimit = new SoftJointLimit { limit = 30f };
                    j.massScale = 3f;
                    j.projectionMode = JointProjectionMode.PositionAndRotation;
                    j.projectionDistance = 0.02f;
                    // Attaché au corps : on peut l'arracher en tirant fort
                    if (prev == attach) { j.breakForce = 140f; j.connectedMassScale = 0.05f; }
                    else j.breakForce = 900f;
                }
                foreach (var c in cols) Physics.IgnoreCollision(cc, c, true);
                if (ignore != null) foreach (var c in ignore) if (c != null) Physics.IgnoreCollision(cc, c, true);
                cols.Add(cc);
                go.AddComponent<Items.Grabbable>().DisplayName = "Intestins";
                go.AddComponent<OrganCounter>();
                go.AddComponent<AutoDestroy>().Init(100f);
                Sandbox.Register(go);
                if (k == 0) go.AddComponent<Bleeder>().Init(0.35f, 8f);
                prev = rb;
                p += d * len;
            }
        }

        // ───────────────────────── Maillages ─────────────────────────
        static Mesh Quad()
        {
            var m = new Mesh { name = "Decal" };
            m.vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(0.5f, 0, -0.5f) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Os : cylindre (axe Z, longueur 1, diamètre 1) légèrement irrégulier, bout en sous-maillage 1 (moelle).</summary>
        static Mesh BoneMesh()
        {
            const int S = 10;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var side = new List<int>(); var cap = new List<int>();
            for (int k = 0; k <= S; k++)
            {
                float a = k * Mathf.PI * 2f / S;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                float wob = 0.5f * (1f + 0.08f * Mathf.Sin(a * 3f));
                v.Add(dir * wob + Vector3.back * 0.5f); n.Add(dir);
                v.Add(dir * wob * 0.95f + Vector3.forward * 0.5f); n.Add(dir);
            }
            for (int k = 0; k < S; k++)
            {
                int a = k * 2;
                side.Add(a); side.Add(a + 2); side.Add(a + 1);
                side.Add(a + 1); side.Add(a + 2); side.Add(a + 3);
            }
            // Bout cassé : couronne d'os (ivoire) et moelle au centre
            int c0 = v.Count;
            v.Add(Vector3.forward * 0.48f); n.Add(Vector3.forward);
            for (int k = 0; k <= S; k++)
            {
                float a = k * Mathf.PI * 2f / S;
                v.Add(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.3f + Vector3.forward * (0.5f + Random.Range(-0.05f, 0.05f))); n.Add(Vector3.forward);
            }
            for (int k = 0; k < S; k++) { cap.Add(c0); cap.Add(c0 + 1 + k); cap.Add(c0 + 2 + k); }
            // Couronne entre la moelle et le bord
            int r0 = v.Count;
            for (int k = 0; k <= S; k++)
            {
                float a = k * Mathf.PI * 2f / S;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                v.Add(dir * 0.3f + Vector3.forward * 0.5f); n.Add(Vector3.forward);
                v.Add(dir * 0.475f + Vector3.forward * (0.5f + Random.Range(-0.08f, 0.08f))); n.Add(Vector3.forward);
            }
            for (int k = 0; k < S; k++)
            {
                int a = r0 + k * 2;
                side.Add(a); side.Add(a + 1); side.Add(a + 2);
                side.Add(a + 1); side.Add(a + 3); side.Add(a + 2);
            }
            var m = new Mesh { name = "Os" };
            m.SetVertices(v); m.SetNormals(n);
            m.subMeshCount = 2; m.SetTriangles(side, 0); m.SetTriangles(cap, 1);
            m.RecalculateBounds();
            return m;
        }

        static readonly Dictionary<int, Mesh> OrganMeshes = new Dictionary<int, Mesh>();

        /// <summary>Organe : sphère bosselée (diamètre 1) déformée selon l'organe (cœur pointu, foie en coin, rein en haricot…).</summary>
        static Mesh OrganMesh(Organ o, bool tube = false)
        {
            int key = tube ? 100 : (int)o;
            if (OrganMeshes.TryGetValue(key, out var cached)) return cached;
            int seg = 18, rings = 12;
            var v = new List<Vector3>(); var t = new List<int>();
            int seed = key * 31 + 7;
            for (int r = 0; r <= rings; r++)
            {
                float lat = Mathf.PI * (r / (float)rings - 0.5f);
                for (int s = 0; s <= seg; s++)
                {
                    float lon = 2f * Mathf.PI * (s % seg) / seg;
                    var d = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                    float bump = 1f + 0.06f * Mathf.Sin(d.x * 7f + seed) * Mathf.Sin(d.y * 6f + seed * 0.3f) * Mathf.Sin(d.z * 5f + 1.7f);
                    var p = d * 0.5f * bump;
                    if (tube) { p = new Vector3(d.x * 0.5f, d.y * 0.5f, d.z * 0.5f); p.z *= 1.0f; }
                    else switch (o)
                    {
                        case Organ.Heart: if (p.y < 0f) { float k = 1f + p.y * 1.3f; p.x *= k; p.z *= k; } p.x += 0.05f * Mathf.Max(0f, p.y); break;
                        case Organ.Liver: p.y *= 1f + p.x * 0.9f; p.z *= 1f - 0.2f * p.x; break;
                        case Organ.Kidney: p.x -= 0.18f * Mathf.Cos(p.y * 3f) * (p.x > 0f ? 1f : 0.3f); break;
                        case Organ.Lung: if (p.y > 0f) { float k = 1f - p.y * 0.8f; p.x *= k; p.z *= k; } p.x -= 0.1f * (p.x > 0f ? Mathf.Cos(p.y * 3f) : 0f); break;
                        case Organ.Stomach: p.y += 0.12f * Mathf.Sin(p.x * 5f); break;
                        case Organ.Brain: p *= 1f + 0.035f * Mathf.Sin(d.x * 30f) * Mathf.Sin(d.y * 26f + d.z * 18f); if (Mathf.Abs(d.x) < 0.06f && d.y > 0f) p *= 0.94f; break;
                    }
                    v.Add(p);
                }
            }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < seg; s++)
                {
                    int a = r * (seg + 1) + s, b = a + seg + 1;
                    t.Add(a); t.Add(b); t.Add(a + 1);
                    t.Add(a + 1); t.Add(b); t.Add(b + 1);
                }
            var m = new Mesh { name = "Organe" };
            m.SetVertices(v); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            OrganMeshes[key] = m;
            return m;
        }

        // ───────────────────────── Tranches anatomiques ─────────────────────────
        public enum Section { Limb, Torso, Head, Animal }
        static readonly Dictionary<string, Material> CapMats = new Dictionary<string, Material>();

        /// <summary>Matériau de tranche : texture anatomique (UV radiales du découpage), teinte (zombie plus sombre…).</summary>
        public static Material CapMaterial(Section s, Color tint)
        {
            string key = s + ColorUtility.ToHtmlStringRGB(tint);
            if (CapMats.TryGetValue(key, out var m) && m != null) return m;
            var tex = s == Section.Torso ? GoreTex.Torso : s == Section.Head ? GoreTex.Head : s == Section.Animal ? GoreTex.AnimalBody : GoreTex.Limb;
            m = new Material(Mats.Lit(Color.white, 0.6f)) { name = "Tranche" + s };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            CapMats[key] = m;
            return m;
        }
    }

    /// <summary>Marque les plaies, os et moignons collés à un corps (ignorés par la découpe).</summary>
    public sealed class GoreAttach : MonoBehaviour { }

    /// <summary>
    /// Saignement d'un moignon ou d'une plaie : jets pulsés au rythme du cœur (de plus en plus faibles), puis gouttes
    /// et flaque qui s'étend sous le corps immobile.
    /// </summary>
    public sealed class Bleeder : MonoBehaviour
    {
        public float Strength = 1f, Duration = 8f;
        public bool Always;
        float _t, _nextPulse, _nextDrip;
        Transform _pool;
        float _poolSize, _poolMax;
        Rigidbody _rb;
        static readonly List<Bleeder> Active = new List<Bleeder>();
        const int MaxActive = 20;

        public void Init(float strength, float duration) { Strength = strength; Duration = duration; }

        void OnEnable()
        {
            Active.Add(this);
            if (Active.Count > MaxActive && Active[0] != this) { var old = Active[0]; Active.RemoveAt(0); if (old != null) Destroy(old); }
        }
        void OnDisable() => Active.Remove(this);

        void Start()
        {
            _rb = GetComponentInParent<Rigidbody>();
            _nextPulse = Time.time + Random.Range(0f, 0.15f);
            _poolMax = Mathf.Clamp(Strength * 0.55f, 0.15f, 0.85f);
        }

        void Update()
        {
            if (!(Settings.Gore || (Always && Settings.BloodOn))) { Destroy(this); return; }
            _t += Time.deltaTime;
            float life = Mathf.Clamp01(1f - _t / Duration);
            float k = Strength * life * life;
            var pos = transform.position;
            // Jets artériels : une giclée par battement de cœur (le cœur ralentit et faiblit)
            if (Time.time >= _nextPulse && k > 0.12f)
            {
                _nextPulse = Time.time + Mathf.Lerp(1.1f, 0.62f, life);
                var dir = transform.forward + Random.insideUnitSphere * 0.15f;
                Gore.Spray(pos, dir, k * 0.9f, 1.2f + k * 2.6f, Always);
                if (k > 0.45f) Sfx.Play("combat/gore_spurt", pos, Mathf.Clamp01(k * 0.6f), Random.Range(0.9f, 1.1f));
            }
            // Écoulement continu
            if (Time.time >= _nextDrip && life > 0f)
            {
                _nextDrip = Time.time + Mathf.Lerp(0.5f, 0.07f, Mathf.Clamp01(k));
                Gore.Drip(pos + Random.insideUnitSphere * 0.01f, Mathf.Max(0.5f, k), Always);
            }
            // Flaque : quand le morceau est posé et immobile, le sang s'étale dessous
            bool still = _rb == null || _rb.linearVelocity.sqrMagnitude < 0.09f;
            if (still && _t > 0.8f && Strength > 0.3f)
            {
                if (_pool == null && Physics.Raycast(pos + Vector3.up * 0.2f, Vector3.down, out var hit, 1.6f, Layers.WorldMask, QueryTriggerInteraction.Ignore))
                { _pool = Gore.Pool(hit.point, hit.normal); _poolSize = 0.05f; }
                if (_pool != null && _poolSize < _poolMax)
                {
                    _poolSize = Mathf.Min(_poolMax, _poolSize + Time.deltaTime * 0.06f * (0.3f + life));
                    _pool.localScale = new Vector3(_poolSize, 1f, _poolSize * 1.15f);
                }
            }
            if (_t > Duration + 6f) Destroy(this);
        }
    }
}
