using System.Collections.Generic;
using UnityEngine;

namespace BlockForge.Enemies
{
    /// <summary>
    /// PNJ à partir d'un modèle 3D importé (FBX avec squelette) : convertit n'importe quel humanoïde en ragdoll
    /// physique du jeu. Le modèle est remis en pose « bras le long du corps », découpé par os en morceaux rigides
    /// (bassin, torse, tête, bras, avant-bras, cuisses, jambes) posés sur les articulations du ragdoll : il marche,
    /// saute, se bat, tombe… avec le même moteur que les autres PNJ, et toute la découpe / le gore s'appliquent.
    /// La tête reste « skinnée » avec ses os du visage (mâchoire, paupières, yeux) pour les expressions.
    /// Dossier attendu : Resources/Extras/&lt;Nom&gt;/&lt;Nom&gt;.fbx (+ Materials/ créés par l'éditeur).
    /// </summary>
    public sealed partial class RagdollEnemy
    {
        enum P { Pelvis, Chest, Head, UArmL, LArmL, UArmR, LArmR, ULegL, LLegL, ULegR, LLegR, Count }

        static readonly string[] Hidden = { "eyemoisture", "eyesocket" };

        static string Clean(string matName)
        {
            var n = matName.Replace(" (Instance)", "");
            int i = n.IndexOf('.'); if (i > 0) n = n.Substring(0, i);
            return n;
        }

        /// <summary>Crée le PNJ à partir du modèle ; null si le modèle est introuvable (on retombe alors sur les cubes).</summary>
        public static RagdollEnemy SpawnModel(CharacterSpec spec, Vector3 feet, float yaw, Vector3? home)
        {
            var prefab = Resources.Load<GameObject>("Extras/" + spec.Model + "/" + spec.Model);
            if (prefab == null) { Debug.LogWarning("[BlockForge] Modèle introuvable : " + spec.Model); return null; }
            var inst = Object.Instantiate(prefab);
            inst.name = spec.Model + " (source)";
            try { return BuildFromModel(spec, inst, feet, yaw, home); }
            catch (System.Exception ex) { Debug.LogException(ex); return null; }
            finally { if (inst != null) Object.Destroy(inst); }
        }

        // ───────────────────────── Recherche des os ─────────────────────────
        static List<Transform> Bones(Transform root, System.Func<string, bool> pred)
        {
            var l = new List<Transform>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                var n = t.name.ToLowerInvariant();
                int c = n.IndexOf(':'); if (c >= 0) n = n.Substring(c + 1);
                if (n.Contains("twist") || n.Contains("ik") && !n.Contains("pik") || n.Contains("pole") || n.Contains("roll") || n.Contains("end") || n.Contains("armature")) continue;
                if (pred(n)) l.Add(t);
            }
            return l;
        }

        /// <summary>Deux os (gauche / droite) : on garde les deux plus « hauts » dans la hiérarchie, triés par x.</summary>
        static bool Pair(List<Transform> l, out Transform left, out Transform right)
        {
            left = right = null;
            if (l.Count < 2) return false;
            // Retire les os dont un ancêtre est aussi dans la liste (garde le premier de chaque chaîne)
            var top = l.FindAll(t => !l.Exists(o => o != t && t.IsChildOf(o)));
            if (top.Count < 2) top = l;
            top.Sort((a, b) => a.position.x.CompareTo(b.position.x));
            left = top[0]; right = top[top.Count - 1];
            return left != right;
        }

        static RagdollEnemy BuildFromModel(CharacterSpec spec, GameObject inst, Vector3 feet, float yaw, Vector3? home)
        {
            foreach (var an in inst.GetComponentsInChildren<Animator>(true)) Object.Destroy(an);
            var R = inst.transform;
            R.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var smrs = inst.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (smrs.Length == 0) throw new System.Exception("Pas de maillage avec squelette");

            Transform Find1(System.Func<string, bool> pr) { var l = Bones(R, pr); l.RemoveAll(t => l.Exists(o => o != t && t.IsChildOf(o))); return l.Count > 0 ? l[0] : null; }
            Pair(Bones(R, n => n.Contains("thigh") || n.Contains("upleg") || n.Contains("upperleg")), out var thL, out var thR);
            Pair(Bones(R, n => (n.Contains("leg") && !n.Contains("upleg") && !n.Contains("upperleg")) || n.Contains("calf") || n.Contains("shin") || n.Contains("knee")), out var shL, out var shR);
            Pair(Bones(R, n => n.Contains("foot")), out var ftL, out var ftR);
            Pair(Bones(R, n => (n.Contains("arm") && !n.Contains("fore") && !n.Contains("lower")) || n.Contains("upperarm")), out var uaL, out var uaR);
            Pair(Bones(R, n => n.Contains("forearm") || n.Contains("lowerarm") || n.Contains("elbow")), out var faL, out var faR);
            Pair(Bones(R, n => n.Contains("hand") && !n.Contains("index") && !n.Contains("thumb")), out var hdL, out var hdR);
            var neck = Find1(n => n.Contains("neck"));
            var head = Find1(n => n.StartsWith("head") || n == "head.x" || n.EndsWith("head"));
            if (thL == null || shL == null || uaL == null || faL == null || head == null) throw new System.Exception("Squelette non reconnu");
            // Des jambes : si le pied n'existe pas, la cheville = bout de la jambe
            if (ftL == null) { ftL = shL.childCount > 0 ? shL.GetChild(0) : shL; ftR = shR.childCount > 0 ? shR.GetChild(0) : shR; }
            if (hdL == null) { hdL = faL.childCount > 0 ? faL.GetChild(0) : faL; hdR = faR.childCount > 0 ? faR.GetChild(0) : faR; }
            if (neck == null) neck = head.parent;

            // Orientation : le personnage doit regarder vers +Z (les yeux / orteils devant)
            var eyes = Bones(R, n => n.Contains("eye") && !n.Contains("lid") && !n.Contains("brow") && !n.Contains("lash"));
            float face = 0f;
            foreach (var ey in eyes) face += ey.position.z - head.position.z;
            if (eyes.Count == 0) face = (ftL.childCount > 0 ? ftL.GetChild(0).position.z - ftL.position.z : 1f);
            if (face < 0f) R.rotation = Quaternion.Euler(0f, 180f, 0f);
            // Après une rotation, gauche/droite s'inversent en x
            if (thL.position.x > thR.position.x) { (thL, thR) = (thR, thL); (shL, shR) = (shR, shL); (ftL, ftR) = (ftR, ftL); (uaL, uaR) = (uaR, uaL); (faL, faR) = (faR, faL); (hdL, hdR) = (hdR, hdL); }

            // Taille : ramène le modèle à une taille humaine (unités du fichier parfois en cm)
            var b0 = WorldBounds(smrs);
            float h0 = b0.size.y;
            float scale = h0 > 0.01f ? Mathf.Clamp(h0, 1.45f, 2.05f) / h0 : 1f;
            R.localScale *= scale;
            // Pose « bras le long du corps » (légèrement écartés) et jambes droites
            Aim(uaL, faL, Quaternion.Euler(0, 0, -7f) * Vector3.down);
            Aim(faL, hdL, Quaternion.Euler(0, 0, -5f) * Vector3.down);
            Aim(uaR, faR, Quaternion.Euler(0, 0, 7f) * Vector3.down);
            Aim(faR, hdR, Quaternion.Euler(0, 0, 5f) * Vector3.down);
            Aim(thL, shL, Vector3.down); Aim(shL, ftL, Vector3.down);
            Aim(thR, shR, Vector3.down); Aim(shR, ftR, Vector3.down);
            // Pieds au sol, centré sur le bassin
            var b1 = WorldBounds(smrs);
            var hipMid = (thL.position + thR.position) * 0.5f;
            R.position += new Vector3(-hipMid.x, -b1.min.y, -hipMid.z);

            // ── Mesures du corps ──
            float hipY = hipMid.y - b1.min.y;
            float neckY = neck.position.y, headTop = WorldBounds(smrs).max.y;
            float waistY = hipY + (neckY - hipY) * 0.28f;
            Vector3 shL0 = uaL.position, shR0 = uaR.position, elL = faL.position, elR = faR.position, wrL = hdL.position, wrR = hdR.position;
            Vector3 hpL = thL.position, hpR = thR.position, knL = shL.position, knR = shR.position;

            // Os → morceau
            var partOf = new Dictionary<Transform, P>();
            void Mark(Transform t, P p) { foreach (var c in t.GetComponentsInChildren<Transform>(true)) partOf[c] = p; }
            foreach (var t in R.GetComponentsInChildren<Transform>(true)) partOf[t] = P.Pelvis;
            Mark(neck.parent != null && neck.parent != R ? neck.parent : neck, P.Chest);
            // Les clavicules / épaules sont sous le haut du dos
            Mark(uaL.parent, P.Chest); Mark(uaR.parent, P.Chest);
            Mark(neck, P.Head);
            Mark(uaL, P.UArmL); Mark(faL, P.LArmL); Mark(uaR, P.UArmR); Mark(faR, P.LArmR);
            Mark(thL, P.ULegL); Mark(shL, P.LLegL); Mark(thR, P.ULegR); Mark(shR, P.LLegR);
            // Os « twist » (exclus de la recherche) : rattachés à leur voisin par la position
            foreach (var t in R.GetComponentsInChildren<Transform>(true))
            {
                var n = t.name.ToLowerInvariant();
                if (!n.Contains("twist")) continue;
                if (n.Contains("fore")) partOf[t] = t.position.x < 0 ? P.LArmL : P.LArmR;
                else if (n.Contains("arm")) partOf[t] = t.position.x < 0 ? P.UArmL : P.UArmR;
                else if (n.Contains("thigh") || n.Contains("upleg")) partOf[t] = t.position.x < 0 ? P.ULegL : P.ULegR;
                else if (n.Contains("leg")) partOf[t] = t.position.x < 0 ? P.LLegL : P.LLegR;
            }

            // ── Cuisson du maillage dans cette pose et répartition des triangles ──
            var pieces = new Piece[(int)P.Count];
            for (int k = 0; k < pieces.Length; k++) pieces[k] = new Piece();
            var headSkin = new Piece();
            foreach (var smr in smrs)
            {
                var src = smr.sharedMesh;
                if (src == null || !src.isReadable) continue;
                var baked = new Mesh();
                smr.BakeMesh(baked, true);
                var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                var bv = baked.vertices; var bn = baked.normals; var uv = src.uv;
                var bw = src.boneWeights;
                var bones = smr.bones;
                var vp = new P[bv.Length];
                var wp = new Vector3[bv.Length]; var wn = new Vector3[bv.Length];
                for (int i = 0; i < bv.Length; i++)
                {
                    wp[i] = m.MultiplyPoint3x4(bv[i]);
                    wn[i] = bn.Length == bv.Length ? m.MultiplyVector(bn[i]).normalized : Vector3.up;
                    var bone = bw.Length == bv.Length && bw[i].boneIndex0 < bones.Length ? bones[bw[i].boneIndex0] : smr.rootBone;
                    var p = bone != null && partOf.TryGetValue(bone, out var pp) ? pp : P.Pelvis;
                    if (p == P.Pelvis || p == P.Chest) p = wp[i].y < waistY ? P.Pelvis : P.Chest;
                    vp[i] = p;
                }
                var mats = smr.sharedMaterials;
                for (int s = 0; s < src.subMeshCount; s++)
                {
                    string mn = s < mats.Length && mats[s] != null ? Clean(mats[s].name) : "Peau";
                    string low = mn.ToLowerInvariant();
                    bool hide = false; foreach (var h in Hidden) if (low.Contains(h)) hide = true;
                    if (hide) continue;
                    var tri = src.GetTriangles(s);
                    for (int t = 0; t < tri.Length; t += 3)
                    {
                        int a = tri[t], b = tri[t + 1], c = tri[t + 2];
                        // Triangle → morceau du sommet majoritaire
                        P pa = vp[a], pb = vp[b], pc = vp[c];
                        P part = pb == pc ? pb : pa;
                        var target = part == P.Head ? headSkin : pieces[(int)part];
                        target.Add(mn, wp, wn, uv, a, b, c, part == P.Head ? bw : null, part == P.Head ? bones : null);
                    }
                }
                Object.Destroy(baked);
            }

            // ── Ragdoll aux mesures du modèle ──
            var spec2 = spec;
            var root = new GameObject(spec.Name);
            var e = root.AddComponent<RagdollEnemy>();
            e.Kind = EnemyKind.Human; e.Spec = spec2; e.Faction = spec.Faction; e._scale = 1f;
            bool hostile = spec.Faction == Faction.Monster || spec.Faction == Faction.Bandit;
            e.Health = spec.Health * (hostile ? Settings.EnemyHealthMult : 1f);
            e._speed = spec.Speed * (hostile ? Settings.EnemySpeedMult : 1f);
            e._hitDamage = spec.Damage;
            e._home = home ?? feet;
            e._poofColor = new Color(0.75f, 0.72f, 0.68f);
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var skin = new Color(0.85f, 0.68f, 0.58f);
            Vector3 Mid(Vector3 a, Vector3 b) => (a + b) * 0.5f;
            Vector3 Sz(Piece pc, float minW, float len) { var ext = pc.Extents(); return new Vector3(Mathf.Clamp(ext.x, minW, 0.5f), len, Mathf.Clamp(ext.z, minW, 0.4f)); }
            float wristL = Mathf.Min(wrL.y, pieces[(int)P.LArmL].MinY), wristR = Mathf.Min(wrR.y, pieces[(int)P.LArmR].MinY);
            var pelC = new Vector3(0, (hipY - 0.06f + waistY) * 0.5f, Mid(hpL, hpR).z);
            e._pelvis = e.Part("Pelvis", root, feet, rot, pelC, Sz(pieces[0], 0.16f, waistY - hipY + 0.06f), 8f, skin, null, Vector3.zero, 0, 0, 0, 0);
            var chC = new Vector3(0, (waistY + neckY) * 0.5f, pieces[1].CenterZ);
            e._chest = e.Part("Chest", root, feet, rot, chC, Sz(pieces[1], 0.16f, neckY - waistY), 10f, skin, e._pelvis, new Vector3(0, waistY, pelC.z), -45, 30, 25, 20);
            var hdC = new Vector3(0, (neckY + headTop) * 0.5f, neck.position.z);
            float hs = Mathf.Clamp(headTop - neckY, 0.2f, 0.4f);
            e._head = e.Part("Head", root, feet, rot, hdC, new Vector3(hs * 0.82f, hs, hs * 0.92f), 4f, skin, e._chest, new Vector3(0, neckY, neck.position.z), -40, 40, 50, 25);
            e._uArmL = e.Part("UpperArmL", root, feet, rot, Mid(shL0, elL), Sz(pieces[(int)P.UArmL], 0.08f, shL0.y - elL.y), 2.5f, skin, e._chest, shL0, -50, 160, 60, 70);
            e._lArmL = e.Part("LowerArmL", root, feet, rot, new Vector3(elL.x, (elL.y + wristL) * 0.5f, elL.z), Sz(pieces[(int)P.LArmL], 0.07f, elL.y - wristL), 2f, skin, e._uArmL, elL, -5, 140, 10, 10);
            e._uArmR = e.Part("UpperArmR", root, feet, rot, Mid(shR0, elR), Sz(pieces[(int)P.UArmR], 0.08f, shR0.y - elR.y), 2.5f, skin, e._chest, shR0, -50, 160, 60, 70);
            e._lArmR = e.Part("LowerArmR", root, feet, rot, new Vector3(elR.x, (elR.y + wristR) * 0.5f, elR.z), Sz(pieces[(int)P.LArmR], 0.07f, elR.y - wristR), 2f, skin, e._uArmR, elR, -5, 140, 10, 10);
            e._uLegL = e.Part("UpperLegL", root, feet, rot, Mid(hpL, knL), Sz(pieces[(int)P.ULegL], 0.1f, hpL.y - knL.y), 5f, skin, e._pelvis, hpL, -40, 90, 15, 30);
            e._lLegL = e.Part("LowerLegL", root, feet, rot, new Vector3(knL.x, knL.y * 0.5f, knL.z), Sz(pieces[(int)P.LLegL], 0.09f, knL.y), 4f, skin, e._uLegL, knL, -130, 5, 10, 10);
            e._uLegR = e.Part("UpperLegR", root, feet, rot, Mid(hpR, knR), Sz(pieces[(int)P.ULegR], 0.1f, hpR.y - knR.y), 5f, skin, e._pelvis, hpR, -40, 90, 15, 30);
            e._lLegR = e.Part("LowerLegR", root, feet, rot, new Vector3(knR.x, knR.y * 0.5f, knR.z), Sz(pieces[(int)P.LLegR], 0.09f, knR.y), 4f, skin, e._uLegR, knR, -130, 5, 10, 10);
            e._head.IsHead = true;
            e._lArmL.IsHand = e._lArmR.IsHand = true;
            foreach (var p in new[] { e._head, e._uArmL, e._uArmR, e._uLegL, e._uLegR, e._lArmL, e._lArmR, e._lLegL, e._lLegR }) p.CanSever = !spec.NoGore;

            // ── Habillage : morceaux du modèle à la place des cubes ──
            var parts = new[] { e._pelvis, e._chest, e._head, e._uArmL, e._lArmL, e._uArmR, e._lArmR, e._uLegL, e._lLegL, e._uLegR, e._lLegR };
            var centers = new[] { pelC, chC, hdC, Mid(shL0, elL), new Vector3(elL.x, (elL.y + wristL) * 0.5f, elL.z), Mid(shR0, elR), new Vector3(elR.x, (elR.y + wristR) * 0.5f, elR.z), Mid(hpL, knL), new Vector3(knL.x, knL.y * 0.5f, knL.z), Mid(hpR, knR), new Vector3(knR.x, knR.y * 0.5f, knR.z) };
            var shirt = spec.Shirt; var pants = spec.Pants;
            float armpit = Mathf.Min(shL0.y, shR0.y) - 0.05f;
            // Hauteur de la poitrine (os « breast » s'il y en a, sinon aux deux tiers du torse)
            var breasts = Bones(R, n => n.Contains("breast"));
            float bustY = waistY + (neckY - waistY) * 0.62f;
            if (breasts.Count > 0) { float s0 = 0f; foreach (var b in breasts) s0 += b.position.y; bustY = s0 / breasts.Count; }
            for (int k = 0; k < parts.Length; k++)
            {
                var vis = parts[k].transform.Find("Visual");
                if (vis != null) Object.Destroy(vis.gameObject);
                if (k == (int)P.Head) continue;
                var pc = pieces[k];
                if (pc.Count == 0) continue;
                var go = new GameObject("Modele");
                go.layer = Layers.Enemy;
                go.transform.SetParent(parts[k].transform, false);
                var mesh = pc.Build(centers[k], out var names);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = Materials(spec.Model, names);
                // Vêtements : haut (torse, haut des bras) et short (bassin, haut des cuisses)
                bool top = k == (int)P.Chest || k == (int)P.UArmL || k == (int)P.UArmR;
                bool bottom = k == (int)P.Pelvis || k == (int)P.ULegL || k == (int)P.ULegR;
                if (spec.Underwear) { top = k == (int)P.Chest; }
                if ((spec.AutoClothes || spec.Underwear) && (top || bottom))
                {
                    float lo = top ? (k == (int)P.Chest ? waistY - 0.04f : armpit - 0.1f) : Mathf.Lerp(knL.y, hipY, 0.5f);
                    float hi = top ? (k == (int)P.Chest ? neckY - 0.05f : 9f) : waistY + 0.03f;
                    if (spec.Underwear)
                    {
                        // Soutien-gorge autour de la poitrine ; culotte du haut des cuisses à sous le nombril
                        if (top) { lo = bustY - 0.085f; hi = bustY + 0.065f; }
                        else if (k == (int)P.Pelvis) { lo = -9f; hi = waistY - 0.035f; }
                        else { lo = hipY - 0.085f; hi = 9f; }
                    }
                    var cloth = pc.Cloth(centers[k], lo, hi, 0.006f);
                    if (cloth != null)
                    {
                        var cg = new GameObject("Vetement");
                        cg.layer = Layers.Enemy;
                        cg.transform.SetParent(parts[k].transform, false);
                        cg.AddComponent<MeshFilter>().sharedMesh = cloth;
                        cg.AddComponent<MeshRenderer>().sharedMaterial = Mats.Lit(top ? shirt : pants, 0.12f);
                    }
                }
            }

            // ── Tête animée : maillage skinné sur les os du visage, rattachés à la tête du ragdoll ──
            R.SetPositionAndRotation(feet + rot * R.position, rot * R.rotation);
            var headPart = e._head.transform;
            var hgo = new GameObject("ModeleTete");
            hgo.layer = Layers.Enemy;
            hgo.transform.SetParent(headPart, false);
            var faceBones = new List<Transform> { hgo.transform };
            var boneIndex = new Dictionary<Transform, int>();
            foreach (var t in head.GetComponentsInChildren<Transform>(true)) { boneIndex[t] = faceBones.Count; faceBones.Add(t); }
            var hm = headSkin.BuildSkinned(hdC, boneIndex, out var hnames);
            // Les os du visage passent sous la tête du ragdoll (même position)
            head.SetParent(headPart, true);
            var smrH = hgo.AddComponent<SkinnedMeshRenderer>();
            var binds = new Matrix4x4[faceBones.Count];
            for (int i = 0; i < faceBones.Count; i++) binds[i] = faceBones[i].worldToLocalMatrix * hgo.transform.localToWorldMatrix;
            hm.bindposes = binds;
            smrH.bones = faceBones.ToArray();
            smrH.rootBone = hgo.transform;
            smrH.sharedMesh = hm;
            smrH.sharedMaterials = Materials(spec.Model, hnames);
            smrH.localBounds = new Bounds(Vector3.zero, Vector3.one * 0.6f);
            smrH.updateWhenOffscreen = false;
            e.Face = RigFace.Build(headPart, head);

            e.FinishBody();
            Sandbox.Register(root);
            return e;
        }

        static void Aim(Transform bone, Transform child, Vector3 dir)
        {
            if (bone == null || child == null || bone == child) return;
            var cur = child.position - bone.position;
            if (cur.sqrMagnitude < 1e-8f) return;
            bone.rotation = Quaternion.FromToRotation(cur, dir) * bone.rotation;
        }

        static Bounds WorldBounds(SkinnedMeshRenderer[] smrs)
        {
            bool first = true; var b = new Bounds();
            foreach (var s in smrs)
            {
                if (s.sharedMesh == null) continue;
                var m = new Mesh(); s.BakeMesh(m, true);
                var mt = Matrix4x4.TRS(s.transform.position, s.transform.rotation, Vector3.one);
                foreach (var v in m.vertices) { var w = mt.MultiplyPoint3x4(v); if (first) { b = new Bounds(w, Vector3.zero); first = false; } else b.Encapsulate(w); }
                Object.Destroy(m);
            }
            return b;
        }

        static readonly Dictionary<string, Material> ModelMats = new Dictionary<string, Material>();
        static Material[] Materials(string model, List<string> names)
        {
            var arr = new Material[names.Count];
            for (int i = 0; i < names.Count; i++)
            {
                string key = model + "/" + names[i];
                if (!ModelMats.TryGetValue(key, out var m) || m == null)
                {
                    m = Resources.Load<Material>("Extras/" + model + "/Materials/" + names[i]);
                    if (m == null && names[i].StartsWith("GP_Torso")) m = Resources.Load<Material>("Extras/" + model + "/Materials/Torso");
                    if (m == null) m = Mats.Lit(new Color(0.85f, 0.68f, 0.58f), 0.3f);
                    ModelMats[key] = m;
                }
                arr[i] = m;
            }
            return arr;
        }

        /// <summary>Morceau de maillage en construction (sommets en coordonnées du modèle, triangles par matériau).</summary>
        sealed class Piece
        {
            readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
            readonly List<Vector2> _uv = new List<Vector2>();
            readonly List<BoneWeight> _w = new List<BoneWeight>();
            readonly List<Transform[]> _wb = new List<Transform[]>();
            readonly Dictionary<string, List<int>> _tris = new Dictionary<string, List<int>>();
            readonly Dictionary<long, int> _map = new Dictionary<long, int>();
            int _srcId;
            object _lastSrc;
            public int Count => _v.Count;
            public float MinY { get { float m = float.MaxValue; foreach (var v in _v) m = Mathf.Min(m, v.y); return m == float.MaxValue ? 0f : m; } }
            public float CenterZ { get { if (_v.Count == 0) return 0f; float s = 0; foreach (var v in _v) s += v.z; return s / _v.Count; } }

            public Vector3 Extents()
            {
                if (_v.Count == 0) return Vector3.one * 0.1f;
                var b = new Bounds(_v[0], Vector3.zero);
                foreach (var v in _v) b.Encapsulate(v);
                return b.size * 0.92f;
            }

            public void Add(string mat, Vector3[] wp, Vector3[] wn, Vector2[] uv, int a, int b, int c, BoneWeight[] bw, Transform[] bones)
            {
                if (!ReferenceEquals(_lastSrc, wp)) { _lastSrc = wp; _srcId++; _map.Clear(); }
                if (!_tris.TryGetValue(mat, out var l)) _tris[mat] = l = new List<int>();
                l.Add(V(a, wp, wn, uv, bw, bones)); l.Add(V(b, wp, wn, uv, bw, bones)); l.Add(V(c, wp, wn, uv, bw, bones));
            }

            int V(int i, Vector3[] wp, Vector3[] wn, Vector2[] uv, BoneWeight[] bw, Transform[] bones)
            {
                long key = ((long)_srcId << 32) | (uint)i;
                if (_map.TryGetValue(key, out var idx)) return idx;
                idx = _v.Count;
                _v.Add(wp[i]); _n.Add(wn[i]); _uv.Add(uv != null && i < uv.Length ? uv[i] : Vector2.zero);
                if (bw != null) { _w.Add(i < bw.Length ? bw[i] : new BoneWeight { weight0 = 1f }); _wb.Add(bones); }
                _map[key] = idx;
                return idx;
            }

            public Mesh Build(Vector3 center, out List<string> names)
            {
                var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, name = "Morceau" };
                var v = new List<Vector3>(_v.Count);
                foreach (var p in _v) v.Add(p - center);
                m.SetVertices(v); m.SetNormals(_n); m.SetUVs(0, _uv);
                names = new List<string>(_tris.Keys);
                m.subMeshCount = names.Count;
                for (int s = 0; s < names.Count; s++) m.SetTriangles(_tris[names[s]], s);
                m.RecalculateBounds();
                return m;
            }

            /// <summary>Tête : maillage skinné dont les os sont ceux du visage (les autres poids vont à la tête elle-même).</summary>
            public Mesh BuildSkinned(Vector3 center, Dictionary<Transform, int> boneIndex, out List<string> names)
            {
                var m = Build(center, out names);
                var w = new BoneWeight[_v.Count];
                for (int i = 0; i < _v.Count; i++)
                {
                    var bw = _w[i]; var bones = _wb[i];
                    var acc = new Dictionary<int, float>();
                    void Add(int bi, float wt)
                    {
                        if (wt <= 0f) return;
                        int ni = 0;
                        if (bones != null && bi >= 0 && bi < bones.Length && bones[bi] != null && boneIndex.TryGetValue(bones[bi], out var f)) ni = f;
                        acc[ni] = (acc.TryGetValue(ni, out var o) ? o : 0f) + wt;
                    }
                    Add(bw.boneIndex0, bw.weight0); Add(bw.boneIndex1, bw.weight1); Add(bw.boneIndex2, bw.weight2); Add(bw.boneIndex3, bw.weight3);
                    var list = new List<KeyValuePair<int, float>>(acc);
                    list.Sort((x, y) => y.Value.CompareTo(x.Value));
                    float tot = 0f; for (int k = 0; k < list.Count && k < 4; k++) tot += list[k].Value;
                    if (tot <= 0f) { w[i] = new BoneWeight { boneIndex0 = 0, weight0 = 1f }; continue; }
                    var r = new BoneWeight();
                    if (list.Count > 0) { r.boneIndex0 = list[0].Key; r.weight0 = list[0].Value / tot; }
                    if (list.Count > 1) { r.boneIndex1 = list[1].Key; r.weight1 = list[1].Value / tot; }
                    if (list.Count > 2) { r.boneIndex2 = list[2].Key; r.weight2 = list[2].Value / tot; }
                    if (list.Count > 3) { r.boneIndex3 = list[3].Key; r.weight3 = list[3].Value / tot; }
                    w[i] = r;
                }
                m.boneWeights = w;
                return m;
            }

            /// <summary>Vêtement : triangles de peau entre deux hauteurs, gonflés le long des normales.</summary>
            public Mesh Cloth(Vector3 center, float lo, float hi, float offset)
            {
                var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
                var map = new Dictionary<int, int>();
                foreach (var kv in _tris)
                {
                    var low = kv.Key.ToLowerInvariant();
                    if (!(low.Contains("torso") || low.StartsWith("gp_") || low.Contains("leg") || low.Contains("arm") || low.Contains("body") || low.Contains("skin") || low.Contains("peau"))) continue;
                    var l = kv.Value;
                    for (int i = 0; i < l.Count; i += 3)
                    {
                        float y0 = _v[l[i]].y, y1 = _v[l[i + 1]].y, y2 = _v[l[i + 2]].y;
                        float ym = (y0 + y1 + y2) / 3f;
                        if (ym < lo || ym > hi) continue;
                        for (int k = 0; k < 3; k++)
                        {
                            int s = l[i + k];
                            if (!map.TryGetValue(s, out var d)) { d = v.Count; map[s] = d; v.Add(_v[s] + _n[s] * offset - center); n.Add(_n[s]); }
                            t.Add(d);
                        }
                    }
                }
                if (t.Count == 0) return null;
                var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, name = "Vetement" };
                m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds();
                return m;
            }
        }
    }
}
