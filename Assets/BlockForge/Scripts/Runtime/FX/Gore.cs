using System.Collections.Generic;
using BlockForge.Enemies;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Mode ultra gore, entièrement en géométrie (aucune image) : gouttes de sang 3D brillantes qui gicleront et
    /// s'écrasent en taches au relief humide, flaques qui s'étalent, entailles aux lèvres gonflées avec la chair à vif
    /// et un filet de sang qui coule, trous de balle ou de lame, hématomes qui gonflent et virent au violet,
    /// moignons arrachés (peau, graisse, muscle en couches, lambeaux, tendons, os brisé), organes physiques.
    /// </summary>
    public sealed class Gore : MonoBehaviour
    {
        static Gore _i;
        ParticleSystem _ps;
        static Material _splatNew, _splatMid, _splatOld, _bloodMat, _bloodDark, _poolMat, _lipMat, _rawMat, _deepMat, _boneMat, _marrowMat, _tendonMat;
        static Material[] _bruiseMats;
        static Mesh _drop, _boneMesh, _segMesh;
        static readonly List<Mesh> _blobs = new List<Mesh>();

        struct Drop { public Vector3 P, V; public float Size; }
        readonly List<Drop> _drops = new List<Drop>(256);
        const int MaxSplats = 220;
        readonly Transform[] _splats = new Transform[MaxSplats];
        readonly float[] _splatT = new float[MaxSplats]; readonly byte[] _splatAge = new byte[MaxSplats]; int _dry;
        int _nextSplat;
        float _nextSplatSound;

        public static readonly Color BloodColor = new Color(0.36f, 0.01f, 0.02f);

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

        static void InitMats()
        {
            if (_bloodMat != null) return;
            // Sang : matériau liquide à part (reflets nets, pas de plages grises) ; il fonce, brunit et devient mat en séchant
            Material Liquid(Color c, float wet, float flat, float smooth)
            {
                var m = Mats.Own("BF_Blood"); if (m == null) return Mats.Lit(c, smooth);
                m.SetColor("_BaseColor", c); m.SetFloat("_Wet", wet); m.SetFloat("_Flat", flat); m.enableInstancing = true; return m;
            }
            _bloodMat = Liquid(new Color(0.50f, 0.016f, 0.022f), 1f, 0f, 0.74f); _bloodDark = Liquid(new Color(0.30f, 0.022f, 0.020f), 0.35f, 0f, 0.62f);
            _splatNew = Liquid(new Color(0.47f, 0.012f, 0.018f), 1f, 1f, 0.74f); _splatMid = Liquid(new Color(0.36f, 0.014f, 0.016f), 0.55f, 1f, 0.62f); _splatOld = Liquid(new Color(0.25f, 0.035f, 0.024f), 0.05f, 1f, 0.3f);
            _poolMat = Liquid(new Color(0.36f, 0.006f, 0.010f), 1f, 1f, 0.84f);
            _lipMat = Mats.Lit(new Color(0.55f, 0.16f, 0.14f), 0.55f);
            _rawMat = Mats.Lit(new Color(0.62f, 0.06f, 0.07f), 0.8f);
            _deepMat = Mats.Lit(new Color(0.16f, 0.0f, 0.01f), 0.9f);
            _boneMat = Mats.Lit(new Color(0.88f, 0.83f, 0.72f), 0.4f);
            _marrowMat = Mats.Lit(new Color(0.46f, 0.08f, 0.06f), 0.75f);
            _tendonMat = Mats.Lit(new Color(0.9f, 0.85f, 0.8f), 0.7f);
            // Hématome : frais (rouge), puis violet, puis bleu-noir
            _bruiseMats = new[]
            {
                Mats.Lit(new Color(0.62f, 0.2f, 0.2f), 0.35f), Mats.Lit(new Color(0.5f, 0.1f, 0.12f), 0.4f),
                Mats.Lit(new Color(0.42f, 0.15f, 0.32f), 0.35f), Mats.Lit(new Color(0.3f, 0.08f, 0.26f), 0.4f),
                Mats.Lit(new Color(0.22f, 0.1f, 0.3f), 0.35f), Mats.Lit(new Color(0.16f, 0.05f, 0.2f), 0.4f),
            };
        }

        void Init()
        {
            InitMats();
            _drop = DropMesh();
            for (int k = 0; k < 8; k++) _blobs.Add(BlobMesh(k, 28));
            // Gouttes de sang : petits maillages 3D brillants, étirés dans le sens de leur vitesse
            var g = new GameObject("Sang");
            g.transform.SetParent(transform, false);
            _ps = g.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _ps.main;
            main.loop = false; main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 1f;
            main.maxParticles = 3000;
            main.startSpeed = 0f;
            main.startSize3D = true;
            var em = _ps.emission; em.enabled = false;
            var sh = _ps.shape; sh.enabled = false;
            var sz = _ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.85f, 0.9f), new Keyframe(1f, 0f)));
            var col = _ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World; col.mode = ParticleSystemCollisionMode.Collision3D;
            col.collidesWith = Layers.WorldMask; col.dampen = 0.9f; col.bounce = 0.05f; col.lifetimeLoss = 0.7f; col.quality = ParticleSystemCollisionQuality.Low;
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = _drop;
            r.alignment = ParticleSystemRenderSpace.Velocity;
            r.sharedMaterial = _bloodMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            _ps.Play();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            // séchage : deux taches vérifiées par image
            for (int q = 0; q < 2; q++)
            {
                _dry = (_dry + 1) % MaxSplats; var st = _splats[_dry]; if (st == null || _splatAge[_dry] >= 2) continue; float age = Time.time - _splatT[_dry];
                if (_splatAge[_dry] == 0 && age > 35f) { _splatAge[_dry] = 1; st.GetComponent<MeshRenderer>().sharedMaterial = _splatMid; } else if (_splatAge[_dry] == 1 && age > 95f) { _splatAge[_dry] = 2; st.GetComponent<MeshRenderer>().sharedMaterial = _splatOld; }
            }
            for (int k = _drops.Count - 1; k >= 0; k--)
            {
                var d = _drops[k];
                var nv = d.V + Physics.gravity * dt;
                var np = d.P + (d.V + nv) * 0.5f * dt;
                var seg = np - d.P;
                if (Physics.Raycast(d.P, seg.normalized, out var hit, seg.magnitude + 0.01f, Layers.WorldMask, QueryTriggerInteraction.Ignore))
                {
                    PlaceSplat(hit.point, hit.normal, d.Size, d.V);
                    _drops.RemoveAt(k);
                    continue;
                }
                d.P = np; d.V = nv;
                if (d.P.y < -20f) { _drops.RemoveAt(k); continue; }
                _drops[k] = d;
            }
        }

        void PlaceSplat(Vector3 p, Vector3 n, float size, Vector3 vel)
        {
            var t = _splats[_nextSplat];
            if (t == null)
            {
                var go = new GameObject("TacheDeSang");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>();
                var mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = true;
                _splats[_nextSplat] = t = go.transform;
            }
            _splatT[_nextSplat] = Time.time + Random.Range(0f, 25f); _splatAge[_nextSplat] = 0;
            _nextSplat = (_nextSplat + 1) % MaxSplats;
            t.GetComponent<MeshFilter>().sharedMesh = _blobs[Random.Range(0, _blobs.Count)];
            t.GetComponent<MeshRenderer>().sharedMaterial = _splatNew;
            // Étirée dans le sens où la goutte arrivait (une goutte rasante fait une traînée)
            var flat = Vector3.ProjectOnPlane(vel, n);
            float slide = Mathf.Clamp(flat.magnitude / Mathf.Max(0.5f, vel.magnitude), 0f, 0.95f);
            var fwd = flat.sqrMagnitude > 1e-4f ? flat.normalized : Vector3.ProjectOnPlane(Random.onUnitSphere, n).normalized;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(Vector3.forward, n).normalized;
            t.SetPositionAndRotation(p + n * (0.0015f + Random.value * 0.002f), Quaternion.LookRotation(fwd, n));
            float s = size * Random.Range(0.75f, 1.25f);
            t.localScale = new Vector3(s * (1f - slide * 0.4f), s * 0.6f, s * (1f + slide * 2.2f));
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
            int n = Mathf.Clamp((int)(amount * 40f), 3, 110);
            for (int k = 0; k < n; k++)
            {
                var v = (dir + Random.insideUnitSphere * 0.32f).normalized * speed * Random.Range(0.4f, 1.15f);
                float s = Random.Range(0.005f, 0.014f) * Mathf.Lerp(0.8f, 1.5f, Mathf.Clamp01(amount));
                if (k % 4 == 0) s *= 0.45f; // fines gouttelettes
                var e = new ParticleSystem.EmitParams
                {
                    position = pos + Random.insideUnitSphere * 0.012f,
                    velocity = v,
                    startSize3D = new Vector3(s, s, s * Random.Range(1.6f, 3.2f)),
                    startLifetime = Random.Range(0.7f, 1.6f),
                    startColor = Color.white,
                    applyShapeToPosition = false
                };
                g._ps.Emit(e, 1);
                if (k % 3 == 0 && g._drops.Count < 700)
                    g._drops.Add(new Drop { P = e.position, V = v, Size = Random.Range(0.05f, 0.15f) * Mathf.Lerp(0.7f, 1.6f, Mathf.Clamp01(amount)) });
            }
        }

        /// <summary>Quelques gouttes qui tombent (saignement lent).</summary>
        public static void Drip(Vector3 pos, float amount, bool force = false)
        {
            if (!(Settings.Gore || (force && Settings.BloodOn))) return;
            var g = I;
            var v = new Vector3(Random.Range(-0.08f, 0.08f), -0.25f, Random.Range(-0.08f, 0.08f));
            float s = Random.Range(0.006f, 0.011f);
            g._ps.Emit(new ParticleSystem.EmitParams
            {
                position = pos, velocity = v, startSize3D = new Vector3(s, s, s * 1.8f), startLifetime = 1.4f,
                startColor = Color.white, applyShapeToPosition = false
            }, 1);
            if (g._drops.Count < 700) g._drops.Add(new Drop { P = pos, V = v, Size = Random.Range(0.035f, 0.07f) * Mathf.Clamp(amount, 0.5f, 1.5f) });
        }

        /// <summary>Flaque (maillage liquide brillant) qui s'étend sous un corps.</summary>
        public static Transform Pool(Vector3 p, Vector3 n)
        {
            I.GetType();
            var go = new GameObject("FlaqueDeSang");
            go.AddComponent<MeshFilter>().sharedMesh = _blobs[Random.Range(0, _blobs.Count)];
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _poolMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.SetPositionAndRotation(p + n * 0.003f, Quaternion.LookRotation(Vector3.ProjectOnPlane(Random.onUnitSphere, n).normalized + n * 0.001f, n));
            go.transform.localScale = new Vector3(0.05f, 0.4f, 0.05f);
            go.AddComponent<AutoDestroy>().Init(150f);
            Sandbox.Register(go);
            return go.transform;
        }

        /// <summary>
        /// Plaie sur un corps (collée au membre, elle suit ses mouvements). cut = entaille de lame (lèvres gonflées,
        /// chair à vif, filet de sang) ; sinon hématome qui gonfle et change de couleur.
        /// </summary>
        public static Transform Wound(Transform part, Vector3 point, Vector3 normal, Vector3 along, float size, bool cut, bool always = false, float gape = 1f)
        {
            if ((!Settings.Gore && !always) || part == null) return null;
            if (cut && !Settings.BloodOn) cut = false;
            if (part.childCount > 80) return null;
            I.GetType();
            if (!cut) return Hematoma(part, point, normal, size, Mathf.Clamp01(size / 0.2f));
            { var sp = SnapToSkin(part, ref point, ref normal); if (sp != null) part = sp; }
            var go = new GameObject("Entaille");
            go.AddComponent<GoreAttach>();
            var fwd = Vector3.ProjectOnPlane(along, normal);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(Random.onUnitSphere, normal);
            go.transform.SetPositionAndRotation(point + normal * 0.0008f, Quaternion.LookRotation(fwd.normalized, normal));
            go.transform.SetParent(part, true);
            SetWorldScale(go.transform, Vector3.one);
            go.AddComponent<MeshFilter>().sharedMesh = GashMesh(size, size * Random.Range(0.12f, 0.2f) * gape);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { _lipMat, _rawMat, _deepMat, _bloodMat };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (Settings.BloodOn) Trickle(part, point, normal, size * 0.15f);
            return go.transform;
        }

        /// <summary>Os visible au fond d'une entaille profonde (il traverse la plaie, entamé par la lame).</summary>
        public static void BoneInWound(Transform wound, float len, float radius)
        {
            if (wound == null || !Settings.Gore || radius < 0.003f) return;
            if (_boneMesh == null) _boneMesh = BoneMesh();
            var go = new GameObject("Os"); go.AddComponent<GoreAttach>();
            go.transform.SetParent(wound, false);
            go.transform.localPosition = new Vector3(0f, -radius * 0.45f, Random.Range(-0.1f, 0.1f) * len);
            go.transform.localRotation = Quaternion.Euler(0f, 90f + Random.Range(-10f, 10f), Random.Range(0f, 360f));
            SetWorldScale(go.transform, new Vector3(radius * 2f, radius * 2f, Mathf.Min(len * 0.3f, radius * 3f)));
            go.AddComponent<MeshFilter>().sharedMesh = _boneMesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = new[] { _boneMat, _marrowMat }; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Fracture ouverte : la peau éclate et l'os brisé sort de biais, avec des esquilles, du sang et un gonflement.</summary>
        public static void OpenFracture(Transform part, Vector3 point, Vector3 normal, Vector3 axis, float boneR, RagdollEnemy owner)
        {
            if (!Settings.Gore || part == null) return;
            I.GetType(); if (_boneMesh == null) _boneMesh = BoneMesh();
            Hematoma(part, point, normal, 0.13f, 1f);
            Wound(part, point, normal, axis, 0.085f, true, false, 2f);
            var skin = SnapToSkin(part, ref point, ref normal); if (skin == null) skin = part;
            axis = Vector3.ProjectOnPlane(axis, normal).normalized; if (axis.sqrMagnitude < 0.5f) axis = Vector3.ProjectOnPlane(Random.onUnitSphere, normal).normalized;
            var dir = (normal * 0.8f + axis * 0.62f).normalized; boneR = Mathf.Clamp(boneR, 0.006f, 0.022f);
            Shard(skin, point - dir * boneR * 0.8f, dir, boneR, boneR * Random.Range(5f, 7f));
            for (int k = 0; k < 3; k++) Shard(skin, point + Random.insideUnitSphere * boneR, (normal + Random.insideUnitSphere * 0.9f).normalized, boneR * Random.Range(0.22f, 0.4f), boneR * Random.Range(1.4f, 2.6f));
            Stump(skin, point + normal * 0.004f, normal, 0.55f, 0f, 12f, false, owner, 0.35f);
            Spray(point, normal, 0.8f, 2.4f);
            Sfx.Play("combat/gore_squelch", point, 0.7f, Random.Range(0.9f, 1.05f));
        }

        static void Shard(Transform parent, Vector3 pos, Vector3 dir, float radius, float len)
        {
            var go = new GameObject("Os"); go.AddComponent<GoreAttach>();
            go.transform.SetPositionAndRotation(pos + dir * len * 0.3f, Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
            go.transform.SetParent(parent, true); SetWorldScale(go.transform, new Vector3(radius * 2f, radius * 2f, len));
            go.AddComponent<MeshFilter>().sharedMesh = _boneMesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = new[] { _boneMat, _marrowMat }; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Sang frais et sang séché (lames tachées).</summary>
        public static Material FreshBlood { get { InitMats(); return _bloodMat; } }
        public static Material DryBlood { get { InitMats(); return _bloodDark; } }

        /// <summary>Trou de balle ou de lame : orifice sombre, bord à vif, auréole de contusion.</summary>
        public static Transform Hole(Transform part, Vector3 point, Vector3 normal, float radius)
        {
            if (!Settings.Gore || part == null || part.childCount > 80) return null;
            I.GetType();
            { var sp = SnapToSkin(part, ref point, ref normal); if (sp != null) part = sp; }
            var go = new GameObject("Plaie");
            go.AddComponent<GoreAttach>();
            go.transform.SetPositionAndRotation(point + normal * 0.0008f, Quaternion.LookRotation(Vector3.ProjectOnPlane(Random.onUnitSphere, normal).normalized, normal));
            go.transform.SetParent(part, true);
            SetWorldScale(go.transform, Vector3.one);
            go.AddComponent<MeshFilter>().sharedMesh = HoleMesh(radius);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { _bruiseMats[1], _lipMat, _deepMat };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (Settings.BloodOn) Trickle(part, point, normal, radius * 0.9f);
            return go.transform;
        }

        /// <summary>Hématome en relief : il gonfle puis vire du rouge au violet et au bleu-noir.</summary>
        public static Transform Hematoma(Transform part, Vector3 point, Vector3 normal, float size, float severity)
        {
            if (part == null || part.childCount > 80) return null;
            InitMats();
            // Personnage importé : l'hématome est un morceau de sa propre peau (il épouse les formes et suit l'animation)
            if (NearestSkin(part, point, 0.2f, out var smr, out int vi, out var spos, out var snrm))
            {
                var patch = SkinBruise(smr, spos, snrm, vi, size * 0.36f, severity);
                if (patch != null) return patch;
                Debug.Log("[BlockForge] Hématome sur la peau impossible (" + smr.name + ", sommet " + vi + ")");
            }
            else { Debug.Log("[BlockForge] Hématome : pas de peau de modèle près de " + part.name); SnapToSkin(part, ref point, ref normal); }
            // Un hématome au même endroit grossit au lieu d'en ajouter un autre
            foreach (var hm in part.GetComponentsInChildren<HematomaFx>())
                if ((hm.transform.position - point).sqrMagnitude < size * size * 0.2f) { hm.Add(severity, size); return hm.transform; }
            var go = new GameObject("Hematome");
            go.AddComponent<GoreAttach>();
            go.transform.SetPositionAndRotation(point, Quaternion.LookRotation(Vector3.ProjectOnPlane(Random.onUnitSphere, normal).normalized, normal));
            go.transform.SetParent(part, true);
            SetWorldScale(go.transform, Vector3.one);
            go.AddComponent<MeshFilter>().sharedMesh = DomeMesh(Random.Range(0, 6));
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var h = go.AddComponent<HematomaFx>();
            h.Init(size, severity, _bruiseMats);
            return go.transform;
        }

        /// <summary>Filet de sang qui coule le long du corps (vers le bas) depuis une plaie.</summary>
        public static void Trickle(Transform part, Vector3 point, Vector3 normal, float width)
        {
            if (!Settings.BloodOn || part == null) return;
            I.GetType();
            var down = Vector3.ProjectOnPlane(Vector3.down, normal);
            if (down.sqrMagnitude < 0.05f) return;
            var go = new GameObject("FiletDeSang");
            go.AddComponent<GoreAttach>();
            go.transform.SetPositionAndRotation(point + normal * 0.0012f, Quaternion.LookRotation(down.normalized, normal));
            go.transform.SetParent(part, true);
            SetWorldScale(go.transform, Vector3.one);
            go.AddComponent<MeshFilter>().sharedMesh = StreakMesh(Mathf.Clamp(width, 0.004f, 0.02f));
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _bloodMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<TrickleFx>().Init(Random.Range(0.06f, 0.16f));
        }

        // ───────────────────────── Collage sur la peau visible ─────────────────────────
        static readonly Dictionary<SkinnedMeshRenderer, (int frame, Vector3[] pos, Vector3[] nrm)> SkinCache = new Dictionary<SkinnedMeshRenderer, (int, Vector3[], Vector3[])>();
        static readonly Dictionary<Mesh, int[]> TriCache = new Dictionary<Mesh, int[]>();

        static void SkinData(SkinnedMeshRenderer smr, out Vector3[] pos, out Vector3[] nrm)
        {
            if (SkinCache.TryGetValue(smr, out var c) && c.frame == Time.frameCount) { pos = c.pos; nrm = c.nrm; return; }
            ModelRig.SkinWorld(smr, out pos, out nrm);
            if (SkinCache.Count > 40) SkinCache.Clear();
            SkinCache[smr] = (Time.frameCount, pos, nrm);
        }

        /// <summary>Sommet de peau le plus proche du point touché (personnages importés, non figés).</summary>
        static bool NearestSkin(Transform part, Vector3 point, float maxDist, out SkinnedMeshRenderer best, out int vi, out Vector3[] pos, out Vector3[] nrm)
        {
            best = null; vi = -1; pos = null; nrm = null;
            var rp = part != null ? part.GetComponentInParent<RagdollPart>() : null;
            var rig = rp != null ? ModelRig.Of(rp.Owner) : null;
            if (rig == null || rig.Frozen || rig.Skins == null) return false;
            float bd = maxDist * maxDist;
            foreach (var smr in rig.Skins)
            {
                if (smr == null || !smr.enabled || smr.sharedMesh == null || !smr.sharedMesh.isReadable) continue;
                if (!smr.bounds.Contains(point) && smr.bounds.SqrDistance(point) > bd) continue;
                SkinData(smr, out var p, out var n);
                for (int i = 0; i < p.Length; i++)
                {
                    float d = (p[i] - point).sqrMagnitude;
                    if (d < bd) { bd = d; best = smr; vi = i; pos = p; nrm = n; }
                }
            }
            return best != null;
        }

        /// <summary>
        /// Recale un point d'impact sur la surface réellement affichée : peau d'un modèle (et renvoie l'os qui la porte,
        /// pour que la plaie suive l'animation) ou cube visible d'un personnage en blocs.
        /// </summary>
        public static Transform SnapToSkin(Transform part, ref Vector3 point, ref Vector3 normal)
        {
            if (part == null) return null;
            if (NearestSkin(part, point, 0.2f, out var smr, out int vi, out var pos, out var nrm))
            {
                point = pos[vi]; normal = nrm[vi];
                var bw = smr.sharedMesh.boneWeights;
                var bones = smr.bones;
                if (vi < bw.Length && bones != null)
                {
                    var w = bw[vi];
                    int bi = w.boneIndex0; float bwt = w.weight0;
                    if (w.weight1 > bwt) { bi = w.boneIndex1; bwt = w.weight1; }
                    if (w.weight2 > bwt) { bi = w.boneIndex2; bwt = w.weight2; }
                    if (w.weight3 > bwt) { bi = w.boneIndex3; }
                    if (bi >= 0 && bi < bones.Length && bones[bi] != null) return bones[bi];
                }
                return smr.transform;
            }
            // Personnage en cubes : projection sur la face du cube visible la plus proche
            float best = 0.12f * 0.12f; Vector3 bp = point, bn = normal; bool found = false;
            foreach (var mf in part.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || !mf.sharedMesh.name.Contains("Cube") || mf.GetComponentInParent<GoreAttach>() != null) continue;
                var r = mf.GetComponent<Renderer>(); if (r == null || !r.enabled) continue;
                var t = mf.transform;
                var l = t.InverseTransformPoint(point);
                var c = new Vector3(Mathf.Clamp(l.x, -0.5f, 0.5f), Mathf.Clamp(l.y, -0.5f, 0.5f), Mathf.Clamp(l.z, -0.5f, 0.5f));
                Vector3 ln;
                if (c == l)
                {
                    // À l'intérieur : vers la face la plus proche (en distance réelle, selon l'échelle du cube)
                    var sc = t.lossyScale;
                    float dx = (0.5f - Mathf.Abs(l.x)) * Mathf.Abs(sc.x), dy = (0.5f - Mathf.Abs(l.y)) * Mathf.Abs(sc.y), dz = (0.5f - Mathf.Abs(l.z)) * Mathf.Abs(sc.z);
                    if (dx <= dy && dx <= dz) { c.x = Mathf.Sign(l.x) * 0.5f; ln = new Vector3(Mathf.Sign(l.x), 0, 0); }
                    else if (dy <= dz) { c.y = Mathf.Sign(l.y) * 0.5f; ln = new Vector3(0, Mathf.Sign(l.y), 0); }
                    else { c.z = Mathf.Sign(l.z) * 0.5f; ln = new Vector3(0, 0, Mathf.Sign(l.z)); }
                }
                else
                {
                    var o = l - c;
                    ln = Mathf.Abs(o.x) >= Mathf.Abs(o.y) && Mathf.Abs(o.x) >= Mathf.Abs(o.z) ? new Vector3(Mathf.Sign(o.x), 0, 0)
                       : Mathf.Abs(o.y) >= Mathf.Abs(o.z) ? new Vector3(0, Mathf.Sign(o.y), 0) : new Vector3(0, 0, Mathf.Sign(o.z));
                }
                var wp = t.TransformPoint(c);
                float d = (wp - point).sqrMagnitude;
                if (d < best) { best = d; bp = wp; bn = t.TransformDirection(ln).normalized; found = true; }
            }
            if (found) { point = bp; normal = bn; }
            return null;
        }

        /// <summary>Hématome taillé dans la peau même du personnage : mêmes os, mêmes poids, légèrement en relief.</summary>
        static Transform SkinBruise(SkinnedMeshRenderer smr, Vector3[] pos, Vector3[] nrm, int center, float radius, float sev)
        {
            var mesh = smr.sharedMesh;
            // Un hématome tout proche grossit au lieu d'en ajouter un autre
            foreach (var old in smr.GetComponentsInChildren<HematomaFx>())
                if (old.SkinCenter >= 0 && old.SkinCenter < pos.Length && (pos[old.SkinCenter] - pos[center]).sqrMagnitude < radius * radius * 0.5f) { old.Add(sev, radius * 2f); return old.transform; }
            if (smr.transform.childCount > 40) return null;
            if (!TriCache.TryGetValue(mesh, out var tris) || tris == null) { tris = mesh.triangles; TriCache[mesh] = tris; }
            var c = pos[center]; var nc = nrm[center];
            var seed = Random.Range(0f, 6f);
            var right = Vector3.Cross(nc, Mathf.Abs(nc.y) < 0.9f ? Vector3.up : Vector3.right).normalized; var up = Vector3.Cross(right, nc);
            int nv = pos.Length;
            var tval = new float[nv];
            for (int i = 0; i < nv; i++)
            {
                var d = pos[i] - c;
                float dist = d.magnitude;
                if (dist > radius * 1.35f || Vector3.Dot(nrm[i], nc) < 0.15f) { tval[i] = -1f; continue; }
                float a = Mathf.Atan2(Vector3.Dot(d, up), Vector3.Dot(d, right));
                float rr = radius * (1f + 0.22f * Mathf.Sin(a * 2f + seed) + 0.12f * Mathf.Sin(a * 5f + seed * 2f));
                tval[i] = dist < rr ? dist / rr : -1f;
            }
            var map = new Dictionary<int, int>();
            var outer = new List<int>(); var core = new List<int>();
            for (int k = 0; k + 2 < tris.Length; k += 3)
            {
                int a = tris[k], b = tris[k + 1], cc = tris[k + 2];
                if (tval[a] < 0f || tval[b] < 0f || tval[cc] < 0f) continue;
                var l = Mathf.Max(tval[a], Mathf.Max(tval[b], tval[cc])) < 0.5f ? core : outer;
                foreach (var v in new[] { a, b, cc }) { if (!map.TryGetValue(v, out int ni)) { ni = map.Count; map[v] = ni; } l.Add(map[v]); }
            }
            if (map.Count < 3) { Debug.Log("[BlockForge] Hématome : trop peu de sommets (" + map.Count + ", rayon " + radius.ToString("0.000") + ")"); return null; }
            var bv = mesh.vertices; var bnm = mesh.normals; var bw = mesh.boneWeights;
            bool hasN = bnm != null && bnm.Length == bv.Length;
            // Échelle du maillage (repère de liaison) par rapport au monde
            float k2w = smr.bounds.size.magnitude / Mathf.Max(1e-4f, mesh.bounds.size.magnitude);
            var verts = new Vector3[map.Count]; var norms = new Vector3[map.Count]; var wts = new BoneWeight[map.Count];
            foreach (var kv in map)
            {
                float t = tval[kv.Key];
                float lift = (0.0012f + 0.005f * sev * (1f - t * t)) / Mathf.Max(1e-4f, k2w);
                var n = hasN ? bnm[kv.Key].normalized : Vector3.up;
                verts[kv.Value] = bv[kv.Key] + n * lift; norms[kv.Value] = n;
                wts[kv.Value] = kv.Key < bw.Length ? bw[kv.Key] : new BoneWeight { weight0 = 1f };
            }
            var m = new Mesh { name = "Hematome (peau)", subMeshCount = 2 };
            m.vertices = verts; m.normals = norms; m.boneWeights = wts; m.bindposes = mesh.bindposes;
            m.SetTriangles(outer, 0); m.SetTriangles(core, 1);
            m.RecalculateBounds();
            var go = new GameObject("Hematome");
            go.AddComponent<GoreAttach>();
            go.layer = smr.gameObject.layer;
            go.transform.SetParent(smr.transform, false);
            var sk = go.AddComponent<SkinnedMeshRenderer>();
            sk.bones = smr.bones; sk.rootBone = smr.rootBone; sk.sharedMesh = m; sk.updateWhenOffscreen = true;
            sk.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Debug.Log("[BlockForge] Hématome taillé dans la peau : " + map.Count + " sommets, " + (outer.Count + core.Count) / 3 + " triangles, relief " + k2w.ToString("0.00"));
            var h = go.AddComponent<HematomaFx>();
            h.SkinCenter = center;
            h.Init(radius * 2f, sev, _bruiseMats);
            return go.transform;
        }

        static void SetWorldScale(Transform t, Vector3 world)
        {
            var p = t.parent != null ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(world.x / Mathf.Max(1e-4f, Mathf.Abs(p.x)), world.y / Mathf.Max(1e-4f, Mathf.Abs(p.y)), world.z / Mathf.Max(1e-4f, Mathf.Abs(p.z)));
        }

        /// <summary>
        /// Moignon : point de saignement collé à un morceau (jets artériels au rythme du cœur, écoulement, flaque),
        /// avec un os qui dépasse si boneRadius &gt; 0. outward = direction vers laquelle la tranche regarde.
        /// owner : corps vivant qui perd son sang par cette plaie (loss = sang perdu par seconde).
        /// </summary>
        public static Bleeder Stump(Transform piece, Vector3 pos, Vector3 outward, float strength, float boneRadius, float duration = 9f, bool always = false, RagdollEnemy owner = null, float loss = 0f)
        {
            if (!(Settings.Gore || (always && Settings.BloodOn)) || piece == null) return null;
            var go = new GameObject("Moignon");
            go.AddComponent<GoreAttach>();
            go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(outward.sqrMagnitude > 1e-4f ? outward.normalized : Vector3.up));
            go.transform.SetParent(piece, true);
            var b = go.AddComponent<Bleeder>();
            b.Strength = strength; b.Duration = duration; b.Always = always; b.Owner = owner; b.Loss = loss;
            if (boneRadius > 0.004f) Bone(go.transform, boneRadius);
            return b;
        }

        /// <summary>Chair déchirée au bout d'un membre arraché : peau, graisse, muscle en couches, lambeaux et tendons.</summary>
        public static void Torn(Transform piece, Vector3 pos, Vector3 outward, float size, CapStyle style)
        {
            if (!Settings.Gore || piece == null || style == null) return;
            InitMats();
            var go = new GameObject("ChairDechiree");
            go.AddComponent<GoreAttach>();
            var n = outward.sqrMagnitude > 1e-4f ? outward.normalized : Vector3.up;
            go.transform.SetPositionAndRotation(pos + n * 0.002f, Quaternion.LookRotation(n));
            go.transform.SetParent(piece, true);
            SetWorldScale(go.transform, Vector3.one);
            // Contour déchiqueté
            var loop = new List<Vector3>();
            int cnt = 26; float r = size * 0.5f; float sd = Random.value * 10f;
            for (int i = 0; i < cnt; i++)
            {
                float a = i * Mathf.PI * 2f / cnt;
                float k = 1f + 0.12f * Mathf.Sin(a * 5f + sd) + 0.08f * (Random.value - 0.5f);
                loop.Add(new Vector3(Mathf.Cos(a) * r * k, Mathf.Sin(a) * r * k, Random.Range(-0.15f, 0.15f) * r * 0.2f));
            }
            var mesh = MeshSlicer.CapMesh(loop, Vector3.forward, style, out var mats);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Lambeaux de muscle et tendons qui pendent
            int strands = Random.Range(3, 7);
            var mb = new Anatomy.MB();
            for (int s = 0; s < strands; s++)
            {
                var start = Random.insideUnitCircle * r * 0.75f;
                var path = new List<Vector3>(); var rad = new List<float>();
                var d = new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(-0.4f, 0.4f), 1f).normalized;
                var p = new Vector3(start.x, start.y, 0f);
                float len = r * Random.Range(0.4f, 1.3f); float w = r * Random.Range(0.06f, 0.14f);
                for (int k = 0; k <= 4; k++)
                {
                    path.Add(p); rad.Add(w * (1f - k / 5f));
                    d = (d + Random.insideUnitSphere * 0.5f).normalized; p += d * len / 4f;
                }
                mb.Tube(s % 3 == 2 ? (int)Anatomy.M.Cartilage : (int)Anatomy.M.Heart, path, rad, 6, 0.7f);
            }
            var sm = mb.Build(out var smats);
            for (int i = 0; i < smats.Length; i++) smats[i] = smats[i] == Anatomy.Mat(Anatomy.M.Cartilage) ? _tendonMat : _rawMat;
            var sg = new GameObject("Lambeaux");
            sg.transform.SetParent(go.transform, false);
            sg.AddComponent<MeshFilter>().sharedMesh = sm;
            var sr = sg.AddComponent<MeshRenderer>();
            sr.sharedMaterials = smats;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Os qui dépasse d'une coupe (diaphyse brisée en biseau, moelle rouge au bout).</summary>
        public static void Bone(Transform stump, float radius)
        {
            InitMats();
            if (_boneMesh == null) _boneMesh = BoneMesh();
            var go = new GameObject("Os");
            go.transform.SetParent(stump, false);
            float len = radius * Random.Range(2.2f, 4.2f);
            go.transform.localPosition = Vector3.forward * (len * 0.5f - radius * 0.6f);
            go.transform.localRotation = Quaternion.Euler(Random.Range(-12f, 12f), Random.Range(-12f, 12f), Random.Range(0f, 360f));
            SetWorldScale(go.transform, new Vector3(radius * 2f, radius * 2f, len));
            go.AddComponent<MeshFilter>().sharedMesh = _boneMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { _boneMat, _marrowMat };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ───────────────────────── Organes ─────────────────────────
        public enum Organ { Heart, Lung, Liver, Stomach, Kidney, Brain }
        static int _organs;
        static readonly Dictionary<Organ, Mesh> OrganMeshes = new Dictionary<Organ, Mesh>();

        /// <summary>Organe physique : on peut l'attraper, le lancer, le couper (il a son vrai intérieur).</summary>
        public static GameObject SpawnOrgan(Organ o, Vector3 pos, Vector3 vel, float scale)
        {
            if (!Settings.Gore || _organs > 70) return null;
            Vector3 dims; float mass;
            switch (o)
            {
                case Organ.Heart: dims = new Vector3(0.09f, 0.12f, 0.08f); mass = 0.3f; break;
                case Organ.Lung: dims = new Vector3(0.11f, 0.22f, 0.12f); mass = 0.55f; break;
                case Organ.Liver: dims = new Vector3(0.22f, 0.09f, 0.15f); mass = 1.4f; break;
                case Organ.Stomach: dims = new Vector3(0.15f, 0.1f, 0.1f); mass = 0.4f; break;
                case Organ.Kidney: dims = new Vector3(0.06f, 0.11f, 0.045f); mass = 0.15f; break;
                default: dims = new Vector3(0.14f, 0.11f, 0.17f); mass = 1.3f; break;
            }
            if (!OrganMeshes.TryGetValue(o, out var mesh) || mesh == null) OrganMeshes[o] = mesh = Anatomy.OrganMesh(o, out _);
            var main = Anatomy.OrganMaterials(o, out var mats);
            var go = new GameObject(OrganName(o));
            go.layer = Layers.Debris;
            go.transform.SetPositionAndRotation(pos, Random.rotation);
            go.transform.localScale = dims * scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            var bc = go.AddComponent<BoxCollider>(); bc.size = Vector3.one * 0.82f;
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = mass * scale * scale * scale;
            rb.linearDamping = 0.6f; rb.angularDamping = 1.2f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.linearVelocity = vel;
            var sl = go.AddComponent<Sliceable>();
            MeshSlicer.InsideOf.TryGetValue(main, out var inside);
            sl.CapMat = inside; sl.Inside = new Color(0.5f, 0.08f, 0.08f); sl.Bleeds = true; sl.MinVolume = 0.00004f; sl.BleedStrength = 0.25f;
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

        /// <summary>Viscères qui s'échappent d'un torse ouvert (les organes coupés restent dans les morceaux).</summary>
        public static void SpillOrgans(Vector3 pos, Vector3 outward, Vector3 baseVel, float scale, bool chest, Rigidbody attach, IList<Collider> ignore)
        {
            if (!Settings.Gore) return;
            outward = outward.sqrMagnitude > 1e-4f ? outward.normalized : Vector3.up;
            Vector3 V() => baseVel + (outward + Random.insideUnitSphere * 0.6f) * Random.Range(0.6f, 1.6f);
            if (chest) { if (Random.value < 0.5f) SpawnOrgan(Organ.Lung, pos, V(), scale); }
            else
            {
                Intestines(attach, pos, outward, scale, Random.Range(12, 18), ignore);
                if (Random.value < 0.4f) SpawnOrgan(Organ.Kidney, pos, V(), scale);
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
            if (_segMesh == null)
            {
                var mb = new Anatomy.MB();
                var path = new List<Vector3>(); var rad = new List<float>();
                for (int i = 0; i <= 6; i++) { float u = i / 6f; path.Add(new Vector3(0.06f * Mathf.Sin(u * 6f), 0f, u - 0.5f)); rad.Add(0.5f); }
                mb.Tube((int)Anatomy.M.Gut, path, rad, 10, 1f, null, 0.08f);
                _segMesh = mb.Build(out _);
            }
            float r = 0.024f * scale, len = 0.075f * scale;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.down;
            var mat = Anatomy.Mat(Anatomy.M.Gut);
            Rigidbody prev = attach;
            var cols = new List<Collider>();
            var p = pos;
            var d = dir;
            for (int k = 0; k < segs; k++)
            {
                d = (d + Random.insideUnitSphere * 0.7f + Vector3.down * 0.35f).normalized;
                var go = new GameObject("Intestin");
                go.layer = Layers.Debris;
                var center = p + d * len * 0.5f;
                go.transform.SetPositionAndRotation(center, Quaternion.LookRotation(d));
                go.transform.localScale = new Vector3(r * 2f, r * 2f, len * 1.15f);
                go.AddComponent<MeshFilter>().sharedMesh = _segMesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                var cc = go.AddComponent<CapsuleCollider>();
                cc.direction = 2; cc.radius = 0.5f; cc.height = 1f / 1.15f;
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
        /// <summary>Goutte : ellipsoïde allongé sur Z (aligné sur la vitesse).</summary>
        static Mesh DropMesh()
        {
            var mb = new Anatomy.MB();
            mb.Ellipsoid(0, Vector3.zero, new Vector3(0.5f, 0.5f, 0.5f), Quaternion.identity, 8, 6, 0f, (d, p) => { if (p.z < 0f) { p.x *= 1f + p.z * 0.9f; p.y *= 1f + p.z * 0.9f; } return p; });
            var m = mb.Build(out _);
            m.subMeshCount = 1;
            return m;
        }

        /// <summary>Tache de sang : contour irrégulier avec gouttelettes satellites, bombée au centre (relief liquide).</summary>
        static Mesh BlobMesh(int seed, int seg)
        {
            var rng = new System.Random(seed * 17 + 3);
            float R() => (float)rng.NextDouble();
            var v = new List<Vector3>(); var t = new List<int>();
            void Blob(Vector2 c, float rad, float h, float rough)
            {
                int b = v.Count;
                v.Add(new Vector3(c.x, h, c.y));
                float p1 = R() * 6f, p2 = R() * 6f;
                for (int i = 0; i < seg; i++)
                {
                    float a = i * Mathf.PI * 2f / seg;
                    float k = 1f + rough * (0.5f * Mathf.Sin(a * 3f + p1) + 0.35f * Mathf.Sin(a * 7f + p2) + 0.25f * (R() - 0.5f));
                    v.Add(new Vector3(c.x + Mathf.Cos(a) * rad * k, h * 0.35f, c.y + Mathf.Sin(a) * rad * k));
                    v.Add(new Vector3(c.x + Mathf.Cos(a) * rad * k * 1.06f, 0f, c.y + Mathf.Sin(a) * rad * k * 1.06f));
                }
                for (int i = 0; i < seg; i++)
                {
                    int a0 = b + 1 + i * 2, a1 = b + 1 + ((i + 1) % seg) * 2;
                    t.Add(b); t.Add(a1); t.Add(a0);
                    t.Add(a0); t.Add(a1); t.Add(a1 + 1);
                    t.Add(a0); t.Add(a1 + 1); t.Add(a0 + 1);
                }
            }
            Blob(Vector2.zero, 0.42f, 0.05f, 0.35f);
            int sat = 3 + (int)(R() * 7);
            for (int s = 0; s < sat; s++)
            {
                float a = R() * Mathf.PI * 2f, d = 0.5f + R() * 0.45f;
                Blob(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d, 0.03f + R() * 0.06f, 0.03f, 0.2f);
            }
            var m = new Mesh { name = "Tache" };
            m.SetVertices(v); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>Entaille : lèvres gonflées (0), chair à vif (1), fond sombre (2), sang qui perle (3). Z = longueur.</summary>
        static Mesh GashMesh(float len, float wid)
        {
            const int N = 14;
            var v = new List<Vector3>(); var subs = new[] { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
            float sd = Random.value * 10f;
            Vector3 Pt(float u, float side, float wf, float h) // u ∈ [-1,1] le long, side ±1
            {
                float w = wid * 0.5f * Mathf.Sqrt(Mathf.Max(0f, 1f - u * u)) * (0.85f + 0.3f * Mathf.Sin(u * 5f + sd));
                return new Vector3(side * w * wf, h, u * len * 0.5f * (1f + 0.04f * Mathf.Sin(sd + side)));
            }
            // Anneaux : bord extérieur (peau), crête des lèvres, bord intérieur, chair, fond
            float[] wf = { 1.9f, 1.25f, 0.85f, 0.45f, 0.08f };
            float[] hh = { 0f, wid * 0.22f, wid * 0.12f, wid * 0.05f, wid * 0.02f };
            int[] sm = { 0, 0, 1, 2 };
            int rows = wf.Length;
            for (int r = 0; r < rows; r++)
                for (int side = 0; side < 2; side++)
                    for (int i = 0; i <= N; i++)
                    {
                        float u = Mathf.Lerp(-1f, 1f, i / (float)N);
                        v.Add(Pt(u, side == 0 ? -1f : 1f, wf[r], hh[r] * Mathf.Sqrt(Mathf.Max(0f, 1f - u * u))));
                    }
            int Idx(int r, int side, int i) => (r * 2 + side) * (N + 1) + i;
            for (int r = 0; r < rows - 1; r++)
                for (int side = 0; side < 2; side++)
                    for (int i = 0; i < N; i++)
                    {
                        int a = Idx(r, side, i), b = Idx(r, side, i + 1), c = Idx(r + 1, side, i), d = Idx(r + 1, side, i + 1);
                        var l = subs[sm[r]];
                        if (side == 0) { l.Add(a); l.Add(c); l.Add(b); l.Add(b); l.Add(c); l.Add(d); }
                        else { l.Add(a); l.Add(b); l.Add(c); l.Add(b); l.Add(d); l.Add(c); }
                    }
            // Fond : relie les deux côtés
            for (int i = 0; i < N; i++)
            {
                int a = Idx(rows - 1, 0, i), b = Idx(rows - 1, 0, i + 1), c = Idx(rows - 1, 1, i), d = Idx(rows - 1, 1, i + 1);
                subs[2].Add(a); subs[2].Add(c); subs[2].Add(b); subs[2].Add(b); subs[2].Add(c); subs[2].Add(d);
            }
            // Perles de sang le long de la plaie
            int pb = v.Count;
            for (int k = 0; k < 5; k++)
            {
                float u = Random.Range(-0.7f, 0.7f);
                var c0 = new Vector3(Random.Range(-0.3f, 0.3f) * wid, wid * 0.08f, u * len * 0.5f);
                float br = wid * Random.Range(0.25f, 0.45f);
                int b0 = v.Count; v.Add(c0 + Vector3.up * br * 0.6f);
                for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4f; v.Add(c0 + new Vector3(Mathf.Cos(a) * br, 0f, Mathf.Sin(a) * br * 1.6f)); }
                for (int i = 0; i < 8; i++) { subs[3].Add(b0); subs[3].Add(b0 + 1 + (i + 1) % 8); subs[3].Add(b0 + 1 + i); }
            }
            var m = new Mesh { name = "Entaille", subMeshCount = 4 };
            m.SetVertices(v);
            for (int s = 0; s < 4; s++) m.SetTriangles(subs[s], s);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>Trou : auréole (0), bord à vif (1), orifice sombre (2).</summary>
        static Mesh HoleMesh(float r)
        {
            const int N = 16;
            var v = new List<Vector3>(); var subs = new[] { new List<int>(), new List<int>(), new List<int>() };
            float[] rf = { 2.6f, 1.5f, 1f, 0.55f, 0f };
            float[] hh = { 0f, r * 0.12f, r * 0.18f, r * 0.05f, -r * 0.05f };
            int[] sm = { 0, 1, 1, 2 };
            for (int k = 0; k < rf.Length; k++)
                for (int i = 0; i < N; i++)
                {
                    float a = i * Mathf.PI * 2f / N;
                    float j = k == 0 ? 1f + 0.2f * Mathf.Sin(a * 3f + r * 100f) : 1f + 0.12f * (Random.value - 0.5f);
                    v.Add(new Vector3(Mathf.Cos(a) * r * rf[k] * j, hh[k], Mathf.Sin(a) * r * rf[k] * j));
                }
            for (int k = 0; k < rf.Length - 1; k++)
                for (int i = 0; i < N; i++)
                {
                    int a = k * N + i, b = k * N + (i + 1) % N, c = a + N, d = b + N;
                    var l = subs[sm[k]];
                    l.Add(a); l.Add(c); l.Add(b); l.Add(b); l.Add(c); l.Add(d);
                }
            var m = new Mesh { name = "Trou", subMeshCount = 3 };
            m.SetVertices(v);
            for (int s = 0; s < 3; s++) m.SetTriangles(subs[s], s);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static readonly Dictionary<int, Mesh> Domes = new Dictionary<int, Mesh>();

        /// <summary>Bosse d'hématome (diamètre 1, hauteur 1) : bord (0), centre plus foncé (1).</summary>
        static Mesh DomeMesh(int seed)
        {
            if (Domes.TryGetValue(seed, out var c) && c != null) return c;
            const int N = 18, Rr = 5;
            var rng = new System.Random(seed + 11);
            var ph = new float[3]; for (int i = 0; i < 3; i++) ph[i] = (float)rng.NextDouble() * 6f;
            var v = new List<Vector3>(); var s0 = new List<int>(); var s1 = new List<int>();
            v.Add(new Vector3(0f, 1f, 0f));
            for (int k = 1; k <= Rr; k++)
            {
                float rr = k / (float)Rr;
                for (int i = 0; i < N; i++)
                {
                    float a = i * Mathf.PI * 2f / N;
                    float j = 1f + 0.18f * Mathf.Sin(a * 2f + ph[0]) + 0.1f * Mathf.Sin(a * 5f + ph[1]);
                    float h = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(rr * Mathf.PI * 0.5f)), 1.6f);
                    v.Add(new Vector3(Mathf.Cos(a) * rr * 0.5f * j, h, Mathf.Sin(a) * rr * 0.5f * j));
                }
            }
            for (int i = 0; i < N; i++) { s1.Add(0); s1.Add(1 + (i + 1) % N); s1.Add(1 + i); }
            for (int k = 1; k < Rr; k++)
                for (int i = 0; i < N; i++)
                {
                    int a = 1 + (k - 1) * N + i, b = 1 + (k - 1) * N + (i + 1) % N, cc = a + N, d = b + N;
                    var l = k < 2 ? s1 : s0;
                    l.Add(a); l.Add(b); l.Add(cc); l.Add(b); l.Add(d); l.Add(cc);
                }
            var m = new Mesh { name = "Hematome", subMeshCount = 2 };
            m.SetVertices(v); m.SetTriangles(s0, 0); m.SetTriangles(s1, 1);
            m.RecalculateNormals(); m.RecalculateBounds();
            Domes[seed] = m;
            return m;
        }

        /// <summary>Filet de sang : ruban qui s'élargit en goutte au bout (longueur 1 sur Z).</summary>
        static Mesh StreakMesh(float w)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            const int N = 10;
            float sd = Random.value * 10f;
            for (int i = 0; i <= N; i++)
            {
                float u = i / (float)N;
                float x = 0.12f * w * Mathf.Sin(u * 9f + sd) / Mathf.Max(0.001f, w) * w;
                float ww = w * (0.55f + 0.25f * Mathf.Sin(u * 7f + sd)) * (u > 0.85f ? 1.6f : 1f);
                v.Add(new Vector3(x - ww * 0.5f, 0f, u)); v.Add(new Vector3(x, ww * 0.25f, u)); v.Add(new Vector3(x + ww * 0.5f, 0f, u));
            }
            for (int i = 0; i < N; i++)
                for (int k = 0; k < 2; k++)
                {
                    int a = i * 3 + k, b = a + 1, c = a + 3, d = b + 3;
                    t.Add(a); t.Add(c); t.Add(b); t.Add(b); t.Add(c); t.Add(d);
                }
            var m = new Mesh { name = "Filet" };
            m.SetVertices(v); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>Os : cylindre (axe Z, longueur 1, diamètre 1) irrégulier, bout brisé en biseau, moelle en sous-maillage 1.</summary>
        static Mesh BoneMesh()
        {
            const int S = 12;
            var v = new List<Vector3>(); var side = new List<int>(); var cap = new List<int>();
            float Tip(float a) => 0.5f - 0.18f * (0.5f + 0.5f * Mathf.Cos(a)) + 0.05f * Mathf.Sin(a * 5f); // bout en biseau dentelé
            for (int k = 0; k <= S; k++)
            {
                float a = k * Mathf.PI * 2f / S;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                float wob = 0.5f * (1f + 0.08f * Mathf.Sin(a * 3f));
                v.Add(dir * wob + Vector3.back * 0.5f);
                v.Add(dir * wob * 0.95f + Vector3.forward * Tip(a));
            }
            for (int k = 0; k < S; k++)
            {
                int a = k * 2;
                side.Add(a); side.Add(a + 2); side.Add(a + 1);
                side.Add(a + 1); side.Add(a + 2); side.Add(a + 3);
            }
            int c0 = v.Count;
            v.Add(Vector3.forward * 0.36f);
            for (int k = 0; k <= S; k++)
            {
                float a = k * Mathf.PI * 2f / S;
                v.Add(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.28f + Vector3.forward * (Tip(a) - 0.03f));
            }
            for (int k = 0; k < S; k++) { cap.Add(c0); cap.Add(c0 + 1 + k); cap.Add(c0 + 2 + k); }
            int r0 = v.Count;
            for (int k = 0; k <= S; k++)
            {
                float a = k * Mathf.PI * 2f / S;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                v.Add(dir * 0.28f + Vector3.forward * (Tip(a) - 0.03f));
                v.Add(dir * 0.475f + Vector3.forward * Tip(a));
            }
            for (int k = 0; k < S; k++)
            {
                int a = r0 + k * 2;
                side.Add(a); side.Add(a + 1); side.Add(a + 2);
                side.Add(a + 1); side.Add(a + 3); side.Add(a + 2);
            }
            var m = new Mesh { name = "Os" };
            m.SetVertices(v);
            m.subMeshCount = 2; m.SetTriangles(side, 0); m.SetTriangles(cap, 1);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        // ───────────────────────── Tranches anatomiques ─────────────────────────
        public enum Section { Limb, Torso, Head, Animal }
        static readonly Dictionary<string, CapStyle> CapStyles = new Dictionary<string, CapStyle>();

        /// <summary>Tranche de chair en couches (peau, graisse, fascia, muscles) ; teinte (zombie plus sombre…).</summary>
        public static CapStyle Cap(Section s, Color tint)
        {
            string key = s + ColorUtility.ToHtmlStringRGB(tint);
            if (CapStyles.TryGetValue(key, out var st) && st != null) return st;
            Material L(Color c, float sm) { var k = c * tint; k.a = 1f; return new Material(Mats.Lit(k, sm)) { name = "Chair" + s }; }
            var skin = L(new Color(0.84f, 0.6f, 0.52f), 0.35f);
            var fat = L(new Color(0.95f, 0.84f, 0.52f), 0.55f);
            var fascia = L(new Color(0.9f, 0.8f, 0.78f), 0.7f);
            var muscle = L(new Color(0.58f, 0.06f, 0.07f), 0.72f);
            var muscle2 = L(new Color(0.44f, 0.035f, 0.05f), 0.78f);
            var cavity = L(new Color(0.24f, 0.015f, 0.035f), 0.85f);
            switch (s)
            {
                case Section.Torso:
                case Section.Animal:
                    st = new CapStyle { Mats = new[] { skin, fat, fascia, muscle, cavity }, Ends = new[] { 0.97f, 0.92f, 0.9f, 0.8f, 0f },
                                        MinThick = new[] { 0.0022f, 0.01f, 0.0012f, 0.014f, 0f }, Wobble = 0.06f, Lumps = 0.0022f }; break;
                case Section.Head:
                    st = new CapStyle { Mats = new[] { skin, muscle2, cavity }, Ends = new[] { 0.97f, 0.93f, 0f },
                                        MinThick = new[] { 0.002f, 0.004f, 0f }, Wobble = 0.04f, Lumps = 0.0015f }; break;
                default:
                    st = new CapStyle { Mats = new[] { skin, fat, fascia, muscle, fascia, muscle2 }, Ends = new[] { 0.97f, 0.9f, 0.88f, 0.55f, 0.52f, 0f },
                                        MinThick = new[] { 0.0022f, 0.007f, 0.0012f, 0f, 0.0015f, 0f }, Wobble = 0.08f, Lumps = 0.0014f }; break;
            }
            foreach (var m in st.Mats) MeshSlicer.InsideOf[m] = st;
            CapStyles[key] = st;
            return st;
        }
    }

    /// <summary>Marque les plaies, os et moignons collés à un corps (ignorés par la découpe).</summary>
    public sealed class GoreAttach : MonoBehaviour { }

    /// <summary>Hématome : gonfle en quelques secondes, puis vire du rouge au violet et au bleu-noir.</summary>
    public sealed class HematomaFx : MonoBehaviour
    {
        float _t, _size, _sev, _swell;
        Material[] _mats;
        Renderer _r;
        int _stage = -1;
        /// <summary>Hématome taillé dans la peau d'un modèle : index du sommet central (-1 sinon). Pas de mise à l'échelle.</summary>
        public int SkinCenter = -1;

        public void Init(float size, float severity, Material[] mats) { _size = size; _sev = severity; _mats = mats; _r = GetComponent<Renderer>(); Apply(); }
        public void Add(float severity, float size) { _sev = Mathf.Clamp01(_sev + severity * 0.6f); _size = Mathf.Max(_size, size) * 1.08f; _t = Mathf.Min(_t, 2f); }

        void Update()
        {
            _t += Time.deltaTime;
            if (_t < 40f || _swell < 0.999f) Apply();
        }

        void Apply()
        {
            _swell = Mathf.Clamp01(_t / 4f);
            if (SkinCenter >= 0)
            {
                int st = _t < 6f ? 0 : _t < 20f ? 1 : 2;
                if (st != _stage && _r != null) { _stage = st; _r.sharedMaterials = new[] { _mats[st * 2], _mats[st * 2 + 1] }; }
                return;
            }
            float d = _size * (0.55f + 0.3f * _swell);
            float h = _size * (0.02f + 0.055f * _sev) * Mathf.SmoothStep(0f, 1f, _swell);
            var p = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
            transform.localScale = new Vector3(d / Mathf.Max(1e-4f, p.x), Mathf.Max(0.0004f, h) / Mathf.Max(1e-4f, p.y), d / Mathf.Max(1e-4f, p.z));
            int stage = _t < 6f ? 0 : _t < 20f ? 1 : 2;
            if (stage != _stage && _r != null) { _stage = stage; _r.sharedMaterials = new[] { _mats[stage * 2], _mats[stage * 2 + 1] }; }
        }
    }

    /// <summary>Filet de sang qui descend lentement jusqu'à sa longueur.</summary>
    public sealed class TrickleFx : MonoBehaviour
    {
        float _len, _cur;
        public void Init(float len) { _len = len; _cur = 0.002f; Set(); }
        void Update() { if (_cur >= _len) { enabled = false; return; } _cur = Mathf.Min(_len, _cur + Time.deltaTime * 0.02f); Set(); }
        void Set()
        {
            var p = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
            transform.localScale = new Vector3(1f / Mathf.Max(1e-4f, p.x), 1f / Mathf.Max(1e-4f, p.y), _cur / Mathf.Max(1e-4f, p.z));
        }
    }

    /// <summary>
    /// Saignement d'un moignon ou d'une plaie. Sur un corps vivant, les jets suivent les battements du cœur (plus rapides
    /// quand il perd du sang, plus faibles quand la pression chute) et le corps se vide ; à sa mort le sang s'écoule puis s'arrête.
    /// </summary>
    public sealed class Bleeder : MonoBehaviour
    {
        public float Strength = 1f, Duration = 8f, Loss;
        public bool Always;
        public RagdollEnemy Owner;
        float _t, _nextPulse, _nextDrip, _deadT = -1f;
        Transform _pool;
        float _poolSize, _poolMax;
        Rigidbody _rb;
        static readonly List<Bleeder> Active = new List<Bleeder>();
        const int MaxActive = 36;

        public void Init(float strength, float duration) { Strength = strength; Duration = duration; }

        void OnEnable()
        {
            Active.Add(this);
            if (Active.Count > MaxActive)
            {
                // On arrête d'abord les saignements des morceaux détachés ou des corps morts
                for (int i = 0; i < Active.Count; i++)
                {
                    var old = Active[i];
                    if (old == this) continue;
                    if (old == null || old.Owner == null || !old.Owner.Alive) { Active.RemoveAt(i); if (old != null) Destroy(old); break; }
                }
            }
        }
        void OnDisable() => Active.Remove(this);

        void Start()
        {
            _rb = GetComponentInParent<Rigidbody>();
            _nextPulse = Time.time + Random.Range(0f, 0.15f);
            _poolMax = Mathf.Clamp(Strength * 0.6f, 0.15f, 1f);
        }

        void Update()
        {
            if (!(Settings.Gore || (Always && Settings.BloodOn))) { Destroy(this); return; }
            float dt = Time.deltaTime;
            _t += dt;
            bool living = Owner != null && Owner.Alive;
            if (Owner != null && !living && _deadT < 0f) _deadT = _t;
            float life;
            if (living)
            {
                // Une plaie artérielle ne se referme pas : seule la pression qui baisse affaiblit les jets
                float clot = Loss > 0.6f ? 0.55f : 0.15f;
                life = Mathf.Max(clot, 1f - _t / Mathf.Max(1f, Duration * 4f)) * Mathf.Lerp(0.25f, 1f, Owner.BloodPressure);
                if (Loss > 0f) Owner.Bleed(Loss * life * dt);
            }
            else if (_deadT >= 0f) life = Mathf.Clamp01(1f - (_t - _deadT) / 6f) * 0.4f;
            else life = Mathf.Clamp01(1f - _t / Duration);
            float k = Strength * life * life;
            var pos = transform.position;
            if (Time.time >= _nextPulse && k > 0.1f && (_deadT < 0f))
            {
                float bpm = living ? Owner.HeartRate : Mathf.Lerp(60f, 100f, life);
                _nextPulse = Time.time + 60f / Mathf.Max(30f, bpm);
                var dir = transform.forward + Random.insideUnitSphere * 0.15f;
                Gore.Spray(pos, dir, k * 0.9f, 1.1f + k * 2.6f, Always);
                if (k > 0.45f) Sfx.Play("combat/gore_spurt", pos, Mathf.Clamp01(k * 0.6f), Random.Range(0.9f, 1.1f));
            }
            if (Time.time >= _nextDrip && life > 0.01f)
            {
                _nextDrip = Time.time + Mathf.Lerp(0.5f, 0.06f, Mathf.Clamp01(k));
                Gore.Drip(pos + Random.insideUnitSphere * 0.01f, Mathf.Max(0.5f, k), Always);
            }
            bool still = _rb == null || _rb.linearVelocity.sqrMagnitude < 0.09f;
            if (still && _t > 0.8f && Strength > 0.3f && life > 0.02f)
            {
                if (_pool == null && Physics.Raycast(pos + Vector3.up * 0.2f, Vector3.down, out var hit, 1.6f, Layers.WorldMask, QueryTriggerInteraction.Ignore))
                { _pool = Gore.Pool(hit.point, hit.normal); _poolSize = 0.05f; }
                if (_pool != null && _poolSize < _poolMax)
                {
                    _poolSize = Mathf.Min(_poolMax, _poolSize + dt * 0.05f * (0.3f + life));
                    _pool.localScale = new Vector3(_poolSize, 0.4f, _poolSize * 1.15f);
                }
            }
            if (!living && _t > (_deadT >= 0f ? _deadT + 12f : Duration + 6f)) Destroy(this);
        }
    }
}
