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

        static readonly string[] Hidden = { "eyemoisture", "eyesocket", "occlusion", "tearline", "wet_eye" };

        static string Clean(string matName)
        {
            var n = matName.Replace(" (Instance)", "");
            int i = n.IndexOf('.'); if (i > 0) n = n.Substring(0, i);
            return n;
        }

        /// <summary>Crée le PNJ à partir du modèle ; null si le modèle est introuvable (on retombe alors sur les cubes).</summary>
        public static RagdollEnemy SpawnModel(CharacterSpec spec, Vector3 feet, float yaw, Vector3? home)
        {
            GameObject inst;
            if (spec.Model.StartsWith("@"))
            {
                // Personnage jouable (squelette et peau préparés) : aussi utilisable comme PNJ
                var av = spec.Real && spec.Outfit >= 0
                    ? Player.AvatarModel.Load(spec.Model.Substring(1), Player.Outfits.All[spec.Outfit], spec.Skin ?? new Color(0.86f, 0.66f, 0.54f), spec.HairColor, Layers.Enemy, spec.OutfitTint)
                    : Player.AvatarModel.Load(spec.Model.Substring(1), spec.Shorts, spec.Skin ?? new Color(0.86f, 0.66f, 0.54f), Layers.Enemy);
                if (av == null) return null;
                inst = av.Root;
                inst.name = spec.Model + " (source)";
                try { return BuildFromModel(spec, inst, feet, yaw, home); }
                catch (System.Exception ex) { Debug.LogException(ex); if (inst != null) Object.Destroy(inst); return null; }
            }
            var prefab = Resources.Load<GameObject>("Extras/" + spec.Model + "/" + spec.Model);
            if (prefab != null) inst = Object.Instantiate(prefab);
            else
            {
                // Modèle en plusieurs fichiers (corps, cheveux, yeux… en OBJ) : on les assemble
                var all = Resources.LoadAll<GameObject>("Extras/" + spec.Model);
                if (all == null || all.Length == 0) { Debug.LogWarning("[BlockForge] Modèle introuvable : " + spec.Model); return null; }
                inst = new GameObject();
                foreach (var p in all) { var c = Object.Instantiate(p, inst.transform); c.name = p.name; }
            }
            inst.name = spec.Model + " (source)";
            try { return BuildFromModel(spec, inst, feet, yaw, home); }
            catch (System.Exception ex) { Debug.LogException(ex); if (inst != null) Object.Destroy(inst); return null; }
        }

        // ───────────────────────── Recherche des os ─────────────────────────
        static List<Transform> Bones(Transform root, System.Func<string, bool> pred)
        {
            var l = BonesRaw(root, pred);
            // Squelettes Blender (Rigify) : seuls les os « DEF- » déforment la peau
            var def = l.FindAll(t => t.name.ToLowerInvariant().StartsWith("def"));
            if (def.Count > 0) return def;
            l.RemoveAll(t => { var n = t.name.ToLowerInvariant(); return n.StartsWith("mch") || n.StartsWith("org") || n.StartsWith("ctrl") || n.StartsWith("wgt") || n.StartsWith("vis"); });
            return l;
        }

        static List<Transform> BonesRaw(Transform root, System.Func<string, bool> pred)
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
            // Tenue choisie (modèles livrés avec plusieurs vêtements / coiffures superposés)
            if (spec.Keep != null)
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    var rn = r.name.ToLowerInvariant(); bool keep = false;
                    foreach (var k in spec.Keep) if (rn.Contains(k.ToLowerInvariant())) keep = true;
                    if (!keep) { r.enabled = false; r.gameObject.SetActive(false); }
                }
            var smrs = System.Array.FindAll(inst.GetComponentsInChildren<SkinnedMeshRenderer>(false), s => s.enabled);
            // Pas de squelette : on en fabrique un (pose en T ou en A) et on calcule les poids de la peau
            if (smrs.Length == 0) smrs = AutoRig(inst);
            if (smrs.Length == 0) throw new System.Exception("Pas de maillage utilisable");
            // Matériaux des objets non skinnés (lunettes, yeux… attachés à un os)
            foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(false))
            {
                var nm = new List<string>(); foreach (var mm in mr.sharedMaterials) nm.Add(mm != null ? Clean(mm.name) : "Peau");
                mr.sharedMaterials = Materials(spec.Model, nm);
            }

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
            // D'abord la vraie géométrie des yeux (les objets « œil » d'un OBJ ont souvent leur pivot à l'origine,
            // ce qui faisait croire que le personnage regardait derrière lui et il marchait à reculons)
            int eyeMeshes = 0;
            foreach (var rr in inst.GetComponentsInChildren<Renderer>(false))
            {
                var rn = rr.name.ToLowerInvariant();
                if (!rn.Contains("eye") || rn.Contains("lash") || rn.Contains("brow") || rn.Contains("lid") || rn.Contains("occlusion") || rn.Contains("tear")) continue;
                var bc = rr is SkinnedMeshRenderer sk && sk.sharedMesh != null ? sk.transform.TransformPoint(sk.sharedMesh.bounds.center) : rr.bounds.center;
                face += bc.z - head.position.z; eyeMeshes++;
            }
            if (eyeMeshes == 0) foreach (var ey in eyes) face += ey.position.z - head.position.z;
            if (eyeMeshes == 0 && eyes.Count == 0) face = (ftL.childCount > 0 ? ftL.GetChild(0).position.z - ftL.position.z : 1f);
            if (face < 0f) R.rotation = Quaternion.Euler(0f, 180f, 0f);
            // Après une rotation, gauche/droite s'inversent en x
            if (thL.position.x > thR.position.x) { (thL, thR) = (thR, thL); (shL, shR) = (shR, shL); (ftL, ftR) = (ftR, ftL); (uaL, uaR) = (uaR, uaL); (faL, faR) = (faR, faL); (hdL, hdR) = (hdR, hdL); }

            // Taille : ramène le modèle à une taille humaine (unités du fichier parfois en cm)
            var b0 = WorldBounds(smrs);
            float h0 = b0.size.y;
            Debug.Log("[BlockForge] Modèle " + spec.Model + " : " + smrs.Length + " maillages, taille " + b0.size + ", os : cuisse " + thL.name + " / jambe " + shL.name + " / bras " + uaL.name + " / avant-bras " + faL.name + " / tête " + head.name + " ; regard " + face);
            // Hauteur d'après les os (la tête est vers 88 % de la taille) : sert de contrôle quand le maillage cuit est faux
            float footY = Mathf.Min(ftL.position.y, ftR.position.y);
            float hb = (head.position.y - footY) / 0.86f;
            if (hb > 0.01f && (h0 / hb > 1.4f || h0 / hb < 0.75f)) { Debug.Log("[BlockForge] " + spec.Model + " : taille du maillage " + h0 + " incohérente avec les os (" + hb + "), on suit les os"); h0 = hb; }
            float scale = h0 > 0.01f ? (h0 > 3f || h0 < 0.6f ? 1.7f : Mathf.Clamp(h0, 1.45f, 2.05f)) / h0 : 1f;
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

            // ── Cuisson du maillage dans cette pose : mesures de chaque morceau (et vêtements éventuels) ──
            var pieces = new Piece[(int)P.Count];
            for (int k = 0; k < pieces.Length; k++) pieces[k] = new Piece();
            float armpit = Mathf.Min(shL0.y, shR0.y) - 0.05f;
            var breasts = Bones(R, n => n.Contains("breast"));
            float bustY = waistY + (neckY - waistY) * 0.62f;
            if (breasts.Count > 0) { float s0 = 0f; foreach (var b in breasts) s0 += b.position.y; bustY = s0 / breasts.Count; }
            bool dress = spec.AutoClothes || spec.Underwear;
            var clothes = new List<SkinnedMeshRenderer>();
            foreach (var smr in smrs)
            {
                var src = smr.sharedMesh;
                if (src == null || !src.isReadable) continue;
                ModelRig.SkinWorld(smr, out var bv, out var bn);
                var m = Matrix4x4.identity;
                var uv = src.uv;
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
                var top = new List<int>(); var bottom = new List<int>();
                for (int s = 0; s < src.subMeshCount; s++)
                {
                    string mn = s < mats.Length && mats[s] != null ? Clean(mats[s].name) : "Peau";
                    string low = mn.ToLowerInvariant();
                    bool hide = false; foreach (var h in Hidden) if (low.Contains(h)) hide = true;
                    if (hide) continue;
                    bool skinMat = low.Contains("torso") || low.StartsWith("gp_") || low.Contains("leg") || low.Contains("arm") || low.Contains("body") || low.Contains("skin");
                    var tri = src.GetTriangles(s);
                    for (int t2 = 0; t2 < tri.Length; t2 += 3)
                    {
                        int a = tri[t2], b = tri[t2 + 1], c = tri[t2 + 2];
                        P pa = vp[a], pb = vp[b], pc = vp[c];
                        P part = pb == pc ? pb : pa;
                        pieces[(int)part].Add(mn, wp, wn, uv, a, b, c, null, null);
                        if (!dress || !skinMat) continue;
                        float y = (wp[a].y + wp[b].y + wp[c].y) / 3f;
                        bool isTop, isBottom;
                        if (spec.Underwear)
                        {
                            // Soutien-gorge autour de la poitrine ; culotte du haut des cuisses à sous le nombril
                            isTop = part == P.Chest && y > bustY - 0.085f && y < bustY + 0.065f;
                            isBottom = (part == P.Pelvis && y < waistY - 0.035f) || ((part == P.ULegL || part == P.ULegR) && y > hipY - 0.085f);
                        }
                        else
                        {
                            isTop = (part == P.Chest && y > waistY - 0.04f && y < neckY - 0.05f) || ((part == P.UArmL || part == P.UArmR) && y > armpit - 0.1f);
                            isBottom = (part == P.Pelvis && y < waistY + 0.03f) || ((part == P.ULegL || part == P.ULegR) && y > Mathf.Lerp(knL.y, hipY, 0.5f));
                        }
                        if (isTop) { top.Add(a); top.Add(b); top.Add(c); }
                        else if (isBottom) { bottom.Add(a); bottom.Add(b); bottom.Add(c); }
                    }
                }
                if (top.Count + bottom.Count > 0)
                {
                    var cs = ClothSkin(smr, top, bottom, wp, spec.Underwear ? 0.004f : 0.006f, spec.Shirt, spec.Pants);
                    if (cs != null) clothes.Add(cs);
                }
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

            // ── Le modèle garde son vrai maillage skinné : ses os suivent les morceaux du ragdoll ──
            var parts = new[] { e._pelvis, e._chest, e._head, e._uArmL, e._lArmL, e._uArmR, e._lArmR, e._uLegL, e._lLegL, e._uLegR, e._lLegR };
            foreach (var pt in parts) { var vis = pt.transform.Find("Visual"); if (vis != null) Object.Destroy(vis.gameObject); }
            R.SetPositionAndRotation(feet + rot * R.position, rot * R.rotation);
            // Vertèbres entre le bassin (os des hanches) et le haut du dos : elles se partageront la flexion du tronc
            var spineChain = new List<Transform>();
            {
                var top = neck.parent != null && neck.parent != thL.parent ? neck.parent : null;
                for (var t = top != null ? top.parent : null; t != null && t != thL.parent && t != R; t = t.parent) spineChain.Insert(0, t);
                if (top == null || !top.IsChildOf(thL.parent)) spineChain.Clear();
            }
            void Attach(Transform bone, RagdollPart p) { if (bone != null && bone != R) bone.SetParent(p.transform, true); }
            Attach(thL.parent, e._pelvis);
            if (neck.parent != null && neck.parent != thL.parent) Attach(neck.parent, e._chest);
            Attach(head, e._head);
            Attach(uaL, e._uArmL); Attach(faL, e._lArmL); Attach(uaR, e._uArmR); Attach(faR, e._lArmR);
            Attach(thL, e._uLegL); Attach(shL, e._lLegL); Attach(thR, e._uLegR); Attach(shR, e._lLegR);
            R.SetParent(e._pelvis.transform, true);
            var ma = root.AddComponent<ModelAnim>();
            ma.Owner = e; ma.FootL = ftL; ma.FootR = ftR; ma.Pelvis = e._pelvis.transform; ma.Chest = e._chest.transform;
            ma.Bind(yaw, spineChain);
            var invisible = Mats.Transparent(new Color(1f, 1f, 1f, 0f));
            var skins = new List<SkinnedMeshRenderer>();
            foreach (var smr in smrs)
            {
                if (smr == null) continue;
                var mats = smr.sharedMaterials;
                var names = new List<string>();
                foreach (var mm in mats) names.Add(mm != null ? Clean(mm.name) : "Peau");
                var res = spec.Model.StartsWith("@") ? (Material[])smr.sharedMaterials.Clone() : Materials(spec.Model, names);
                for (int i = 0; i < res.Length; i++)
                {
                    var low = names[i].ToLowerInvariant();
                    foreach (var h in Hidden) if (low.Contains(h)) res[i] = invisible;
                }
                smr.sharedMaterials = res;
                smr.updateWhenOffscreen = true;
                smr.gameObject.layer = Layers.Enemy;
                skins.Add(smr);
            }
            foreach (var c in clothes) { c.updateWhenOffscreen = true; c.gameObject.layer = Layers.Enemy; skins.Add(c); }
            foreach (var s in skins) Debug.Log("[BlockForge] " + spec.Model + " rendu " + s.name + " : " + s.bounds.size + " à " + (s.bounds.center - feet) + " ; ragdoll tête " + (e._head.transform.position - feet));
            var rigC = root.AddComponent<ModelRig>();
            rigC.Owner = e; rigC.Skins = skins;
            e.Face = RigFace.Build(e._head.transform, head);

            e.FinishBody();
            Sandbox.Register(root);
            return e;
        }

        /// <summary>Vêtement skinné : triangles de peau choisis, gonflés de quelques millimètres, mêmes os que le corps.</summary>
        static SkinnedMeshRenderer ClothSkin(SkinnedMeshRenderer smr, List<int> top, List<int> bottom, Vector3[] wp, float offset, Color topC, Color bottomC)
        {
            var src = smr.sharedMesh;
            var sv = src.vertices; var sn = src.normals; var sw = src.boneWeights;
            // Échelle maillage → monde (pour un décalage en mètres)
            float k = 1f;
            var all = new List<int>(top); all.AddRange(bottom);
            for (int i = 0; i + 1 < all.Count; i += 3)
            {
                float dl = (sv[all[i]] - sv[all[i + 1]]).magnitude;
                if (dl > 1e-6f) { k = (wp[all[i]] - wp[all[i + 1]]).magnitude / dl; break; }
            }
            float off = offset / Mathf.Max(1e-5f, k);
            var map = new Dictionary<int, int>();
            var v = new List<Vector3>(); var n = new List<Vector3>(); var w = new List<BoneWeight>();
            List<int> Remap(List<int> src2)
            {
                var o = new List<int>(src2.Count);
                foreach (var i in src2)
                {
                    if (!map.TryGetValue(i, out var d))
                    {
                        d = v.Count; map[i] = d;
                        var nn = sn != null && sn.Length == sv.Length ? sn[i] : Vector3.up;
                        v.Add(sv[i] + nn * off); n.Add(nn); w.Add(sw.Length == sv.Length ? sw[i] : new BoneWeight { weight0 = 1f });
                    }
                    o.Add(d);
                }
                return o;
            }
            var tt = Remap(top); var bt = Remap(bottom);
            var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, name = "Vetement" };
            m.SetVertices(v); m.SetNormals(n); m.boneWeights = w.ToArray(); m.bindposes = src.bindposes;
            m.subMeshCount = 2; m.SetTriangles(tt, 0); m.SetTriangles(bt, 1);
            m.RecalculateBounds();
            var go = new GameObject("Vetement");
            go.transform.SetParent(smr.transform.parent, false);
            go.transform.localPosition = smr.transform.localPosition; go.transform.localRotation = smr.transform.localRotation; go.transform.localScale = smr.transform.localScale;
            var c = go.AddComponent<SkinnedMeshRenderer>();
            c.bones = smr.bones; c.rootBone = smr.rootBone; c.sharedMesh = m;
            c.sharedMaterials = new[] { Mats.Lit(topC, 0.25f), Mats.Lit(bottomC, 0.25f) };
            return c;
        }

        static bool DefaultMat(string n)
        {
            var l = n.ToLowerInvariant();
            return l.StartsWith("default") || l == "no name" || l == "none" || l.StartsWith("lambert1") || l.StartsWith("initialshading");
        }

        /// <summary>
        /// Squelette automatique pour un modèle sans os (pose en T ou en A) : articulations placées d'après les
        /// proportions humaines et la forme du maillage, poids de peau calculés selon la distance aux os
        /// (mélange doux aux articulations). Chaque objet (corps, maillot, cheveux, yeux…) devient un maillage skinné.
        /// </summary>
        static SkinnedMeshRenderer[] AutoRig(GameObject inst)
        {
            var R = inst.transform;
            var mfs = new List<MeshFilter>();
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(false)) if (mf.sharedMesh != null && mf.sharedMesh.isReadable && mf.GetComponent<MeshRenderer>() != null && mf.GetComponent<MeshRenderer>().enabled) mfs.Add(mf);
            if (mfs.Count == 0) return new SkinnedMeshRenderer[0];
            // Nuage de points du corps (le plus gros maillage) et boîte englobante de tout
            MeshFilter body = mfs[0];
            foreach (var mf in mfs) if (mf.sharedMesh.vertexCount > body.sharedMesh.vertexCount) body = mf;
            var bodyV = new List<Vector3>();
            foreach (var v in body.sharedMesh.vertices) bodyV.Add(body.transform.TransformPoint(v));
            var bb = new Bounds(bodyV[0], Vector3.zero); foreach (var v in bodyV) bb.Encapsulate(v);
            float H = bb.size.y, g = bb.min.y, cx = bb.center.x;
            Vector3 J(float x, float yFrac) { float y = g + yFrac * H; float sz = 0f; int n = 0; foreach (var v in bodyV) if (Mathf.Abs(v.y - y) < 0.02f * H && Mathf.Abs(v.x - x) < 0.05f * H) { sz += v.z; n++; } return new Vector3(x, y, n > 0 ? sz / n : bb.center.z); }
            // Bras : bouts des doigts = points les plus écartés de chaque côté (au-dessus de la taille)
            Vector3 tipL = bb.center, tipR = bb.center; float mnx = float.MaxValue, mxx = float.MinValue;
            foreach (var v in bodyV) { if (v.y < g + 0.45f * H) continue; if (v.x < mnx) { mnx = v.x; tipL = v; } if (v.x > mxx) { mxx = v.x; tipR = v; } }
            var shL = J(cx - 0.105f * H, 0.815f); var shR = J(cx + 0.105f * H, 0.815f);
            Vector3 dL = (tipL - shL).normalized, dR = (tipR - shR).normalized;
            if ((tipL - shL).magnitude < 0.2f * H) dL = Vector3.down; if ((tipR - shR).magnitude < 0.2f * H) dR = Vector3.down;
            Vector3 elL = shL + dL * 0.186f * H, wrL = elL + dL * 0.146f * H, elR = shR + dR * 0.186f * H, wrR = elR + dR * 0.146f * H;
            // Jambes : milieu des pieds de chaque côté
            float fl = 0f, fr = 0f; int nl = 0, nr = 0; float fzl = 0f, fzr = 0f; float azl = 0f, azr = 0f; int al = 0, ar = 0;
            foreach (var v in bodyV)
            {
                if (v.y < g + 0.04f * H) { if (v.x < cx) { fl += v.x; fzl += v.z; nl++; } else { fr += v.x; fzr += v.z; nr++; } }
                else if (v.y < g + 0.09f * H) { if (v.x < cx) { azl += v.z; al++; } else { azr += v.z; ar++; } }
            }
            float footL = nl > 0 ? fl / nl : cx - 0.09f * H, footR = nr > 0 ? fr / nr : cx + 0.09f * H;
            // Devant = côté où les pieds dépassent des chevilles
            float front = ((nl > 0 && al > 0 ? fzl / nl - azl / al : 0f) + (nr > 0 && ar > 0 ? fzr / nr - azr / ar : 0f)) >= 0f ? 1f : -1f;
            var hipL = J(cx - 0.095f * H, 0.52f); var hipR = J(cx + 0.095f * H, 0.52f);
            var knL = J(Mathf.Lerp(hipL.x, footL, 0.6f), 0.285f); var knR = J(Mathf.Lerp(hipR.x, footR, 0.6f), 0.285f);
            var anL = J(footL, 0.05f); var anR = J(footR, 0.05f);
            var toL = anL + new Vector3(0f, -0.03f * H, front * 0.1f * H); var toR = anR + new Vector3(0f, -0.03f * H, front * 0.1f * H);
            var hips = J(cx, 0.53f); var spine = J(cx, 0.62f); var chest = J(cx, 0.72f); var neck = J(cx, 0.835f); var head = J(cx, 0.875f);
            var top = new Vector3(cx, bb.max.y, head.z);

            // Os (rotation neutre) et hiérarchie
            var bones = new List<Transform>(); var segA = new List<Vector3>(); var segB = new List<Vector3>(); var side = new List<int>();
            Transform B(string name, Vector3 pos, Transform parent, Vector3 end, int sd)
            {
                var t = new GameObject(name).transform;
                t.SetParent(parent != null ? parent : R, true); t.position = pos; t.rotation = Quaternion.identity;
                bones.Add(t); segA.Add(pos); segB.Add(end); side.Add(sd);
                return t;
            }
            var tHips = B("hips", hips, null, spine, 0);
            var tSpine = B("spine", spine, tHips, chest, 0);
            var tChest = B("chest", chest, tSpine, neck, 0);
            var tNeck = B("neck", neck, tChest, head, 0);
            var tHead = B("head", head, tNeck, top, 0);
            var tUaL = B("upperarm.l", shL, tChest, elL, -1); var tFaL = B("forearm.l", elL, tUaL, wrL, -1); B("hand.l", wrL, tFaL, tipL, -1);
            var tUaR = B("upperarm.r", shR, tChest, elR, 1); var tFaR = B("forearm.r", elR, tUaR, wrR, 1); B("hand.r", wrR, tFaR, tipR, 1);
            var tThL = B("thigh.l", hipL, tHips, knL, -1); var tShL = B("shin.l", knL, tThL, anL, -1); var tFtL = B("foot.l", anL, tShL, toL, -1); B("toes.l", toL, tFtL, toL + (toL - anL) * 0.3f, -1);
            var tThR = B("thigh.r", hipR, tHips, knR, 1); var tShR = B("shin.r", knR, tThR, anR, 1); var tFtR = B("foot.r", anR, tShR, toR, 1); B("toes.r", toR, tFtR, toR + (toR - anR) * 0.3f, 1);
            int limbStart = 5; // os des bras / jambes : seulement leur côté du corps

            var result = new List<SkinnedMeshRenderer>();
            foreach (var mf in mfs)
            {
                var src = mf.sharedMesh;
                var mesh = Object.Instantiate(src);
                mesh.name = src.name + " (skin)";
                var verts = src.vertices;
                var bw = new BoneWeight[verts.Length];
                for (int i = 0; i < verts.Length; i++)
                {
                    var p = mf.transform.TransformPoint(verts[i]);
                    int b1 = 0, b2 = 0; float d1 = float.MaxValue, d2 = float.MaxValue;
                    for (int b = 0; b < bones.Count; b++)
                    {
                        if (b >= limbStart && Mathf.Abs(p.x - cx) > 0.02f * H && Mathf.Sign(p.x - cx) != side[b]) continue;
                        var ab = segB[b] - segA[b];
                        float tt = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - segA[b], ab) / ab.sqrMagnitude) : 0f;
                        float d = (p - (segA[b] + ab * tt)).magnitude;
                        if (d < d1) { d2 = d1; b2 = b1; d1 = d; b1 = b; } else if (d < d2) { d2 = d; b2 = b; }
                    }
                    float w1 = 1f / Mathf.Pow(d1 + 0.004f * H, 4f), w2 = d2 < d1 * 1.8f ? 1f / Mathf.Pow(d2 + 0.004f * H, 4f) : 0f;
                    float s = w1 + w2;
                    bw[i] = new BoneWeight { boneIndex0 = b1, weight0 = w1 / s, boneIndex1 = b2, weight1 = w2 / s };
                }
                mesh.boneWeights = bw;
                var binds = new Matrix4x4[bones.Count];
                var go = new GameObject(mf.name);
                go.transform.SetParent(R, false);
                go.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation);
                go.transform.localScale = mf.transform.lossyScale;
                for (int b = 0; b < bones.Count; b++) binds[b] = bones[b].worldToLocalMatrix * go.transform.localToWorldMatrix;
                mesh.bindposes = binds;
                var smr = go.AddComponent<SkinnedMeshRenderer>();
                smr.bones = bones.ToArray(); smr.rootBone = tHips; smr.sharedMesh = mesh;
                // Matériau sans nom (OBJ sans .mtl) : on prend le nom du fichier
                var mats = mf.GetComponent<MeshRenderer>().sharedMaterials;
                var fileName = mf.transform;
                while (fileName.parent != null && fileName.parent != R) fileName = fileName.parent;
                for (int k = 0; k < mats.Length; k++)
                    if (mats[k] == null || DefaultMat(mats[k].name)) mats[k] = new Material(mats[k] != null ? mats[k] : Mats.Lit(Color.white)) { name = fileName.name };
                smr.sharedMaterials = mats;
                mf.gameObject.SetActive(false);
                result.Add(smr);
            }
            return result.ToArray();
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
                ModelRig.SkinWorld(s, out var wv, out _);
                foreach (var w in wv) { if (first) { b = new Bounds(w, Vector3.zero); first = false; } else b.Encapsulate(w); }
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
                    if (m == null && DefaultMat(names[i])) m = Resources.Load<Material>("Extras/" + model + "/Materials/" + model);
                    if (m == null && names[i].StartsWith("GP_Torso")) m = Resources.Load<Material>("Extras/" + model + "/Materials/Torso");
                    if (m == null) { Debug.Log("[BlockForge] Matériau absent : Extras/" + model + "/Materials/" + names[i]); m = Mats.Lit(new Color(0.85f, 0.68f, 0.58f), 0.3f); }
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

    /// <summary>
    /// Corps skinné d'un modèle importé. Avant une découpe ou un arrachage, il est « figé » : le maillage est cuit
    /// dans sa pose actuelle et réparti en morceaux rigides sur chaque partie du ragdoll (la découpe et le gore
    /// fonctionnent alors comme pour les autres PNJ).
    /// </summary>
    public sealed class ModelRig : MonoBehaviour
    {
        public RagdollEnemy Owner;
        public List<SkinnedMeshRenderer> Skins;
        public bool Frozen { get; private set; }

        static readonly List<ModelRig> AllRigs = new List<ModelRig>();
        void OnEnable() { if (!AllRigs.Contains(this)) AllRigs.Add(this); }
        void OnDisable() => AllRigs.Remove(this);
        /// <summary>Corps skinné d'un PNJ (null si ce n'est pas un modèle importé).</summary>
        public static ModelRig Of(RagdollEnemy e)
        {
            if (e == null) return null;
            for (int i = 0; i < AllRigs.Count; i++) if (AllRigs[i] != null && AllRigs[i].Owner == e) return AllRigs[i];
            return null;
        }

        static RagdollPart PartOf(Transform t, Dictionary<Transform, RagdollPart> cache, RagdollPart fallback)
        {
            if (t == null) return fallback;
            if (cache.TryGetValue(t, out var p)) return p;
            var r = t.GetComponentInParent<RagdollPart>();
            p = r != null ? r : fallback;
            cache[t] = p;
            return p;
        }

        /// <summary>
        /// Positions et normales de la peau dans le monde, calculées à partir des os (indépendant des échelles du
        /// fichier, contrairement à BakeMesh) ; les formes du visage (blendshapes) actives sont incluses.
        /// </summary>
        public static void SkinWorld(SkinnedMeshRenderer smr, out Vector3[] pos, out Vector3[] nrm)
        {
            var mesh = smr.sharedMesh;
            var v = mesh.vertices; var n = mesh.normals;
            bool hasN = n != null && n.Length == v.Length;
            // Formes du visage
            if (mesh.blendShapeCount > 0)
            {
                var dv = new Vector3[v.Length]; var dn = new Vector3[v.Length]; var dt = new Vector3[v.Length];
                for (int s = 0; s < mesh.blendShapeCount; s++)
                {
                    float w = smr.GetBlendShapeWeight(s) / 100f;
                    if (w <= 0.001f) continue;
                    int fr = mesh.GetBlendShapeFrameCount(s) - 1;
                    mesh.GetBlendShapeFrameVertices(s, fr, dv, dn, dt);
                    for (int i = 0; i < v.Length; i++) { v[i] += dv[i] * w; if (hasN) n[i] += dn[i] * w; }
                }
            }
            var bones = smr.bones; var binds = mesh.bindposes; var bw = mesh.boneWeights;
            pos = new Vector3[v.Length]; nrm = new Vector3[v.Length];
            if (bones == null || bones.Length == 0 || bw.Length != v.Length || binds.Length != bones.Length)
            {
                var M = smr.transform.localToWorldMatrix;
                for (int i = 0; i < v.Length; i++) { pos[i] = M.MultiplyPoint3x4(v[i]); nrm[i] = hasN ? M.MultiplyVector(n[i]).normalized : Vector3.up; }
                return;
            }
            var mats = new Matrix4x4[bones.Length];
            for (int b = 0; b < bones.Length; b++) mats[b] = bones[b] != null ? bones[b].localToWorldMatrix * binds[b] : smr.transform.localToWorldMatrix;
            for (int i = 0; i < v.Length; i++)
            {
                var w = bw[i];
                var p = Vector3.zero; var q = Vector3.zero;
                void Acc(int bi, float wt) { if (wt <= 0f) return; var M = mats[bi]; p += M.MultiplyPoint3x4(v[i]) * wt; if (hasN) q += M.MultiplyVector(n[i]) * wt; }
                Acc(w.boneIndex0, w.weight0); Acc(w.boneIndex1, w.weight1); Acc(w.boneIndex2, w.weight2); Acc(w.boneIndex3, w.weight3);
                float tot = w.weight0 + w.weight1 + w.weight2 + w.weight3;
                if (tot > 1e-5f && Mathf.Abs(tot - 1f) > 1e-3f) p /= tot;
                pos[i] = p; nrm[i] = hasN && q.sqrMagnitude > 1e-12f ? q.normalized : Vector3.up;
            }
        }

        /// <summary>Diagnostic : étendue avant/arrière de chaque pied, maillage par maillage (repère du personnage).</summary>
        public static void FootReport(RagdollEnemy e, string when)
        {
            var fwd = Quaternion.Euler(0f, e.RootYaw, 0f) * Vector3.forward;
            var sb = new System.Text.StringBuilder("[BlockForge] Pieds " + (e.Spec != null ? e.Spec.Model : "?") + " (" + when + ") :");
            foreach (var smr in e.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                if (smr.sharedMesh == null || !smr.sharedMesh.isReadable) continue;
                SkinWorld(smr, out var pos, out _);
                var bw = smr.sharedMesh.boneWeights; var bones = smr.bones;
                if (bw.Length != pos.Length) continue;
                foreach (var side in new[] { " l ", "l foot", ".l", "_l" })
                {
                    float mn = 9f, mx = -9f; int n = 0; Vector3 anc = Vector3.zero; bool have = false;
                    for (int i = 0; i < pos.Length; i++)
                    {
                        var b = bw[i].boneIndex0 < bones.Length ? bones[bw[i].boneIndex0] : null;
                        if (b == null) continue;
                        var bn = b.name.ToLowerInvariant();
                        if (!(bn.Contains("foot") || bn.Contains("toe")) || !bn.Contains(side)) continue;
                        if (!have) { var f = b; while (f != null && !f.name.ToLowerInvariant().Contains("foot")) f = f.parent; anc = (f != null ? f : b).position; have = true; }
                        float d = Vector3.Dot(pos[i] - anc, fwd); mn = Mathf.Min(mn, d); mx = Mathf.Max(mx, d); n++;
                    }
                    if (n > 0) { sb.Append(" [" + smr.name + " '" + side + "' " + n + " pts avant " + mx.ToString("0.00") + " arrière " + mn.ToString("0.00") + "]"); break; }
                }
            }
            Debug.Log(sb.ToString());
        }

        public void Freeze()
        {
            if (Frozen || Skins == null) return;
            Frozen = true;
            var cache = new Dictionary<Transform, RagdollPart>();
            RagdollPart pelvis = null;
            foreach (var rp in GetComponentsInChildren<RagdollPart>()) if (rp.name == "Pelvis") pelvis = rp;
            foreach (var smr in Skins)
            {
                if (smr == null || !smr.enabled || smr.sharedMesh == null) continue;
                var src = smr.sharedMesh;
                SkinWorld(smr, out var bv, out var bn);
                var m = Matrix4x4.identity;
                var uv = src.uv;
                var bw = src.boneWeights; var bones = smr.bones;
                var vpart = new RagdollPart[bv.Length];
                for (int i = 0; i < bv.Length; i++)
                {
                    var bone = bw.Length == bv.Length && bw[i].boneIndex0 < bones.Length ? bones[bw[i].boneIndex0] : smr.rootBone;
                    vpart[i] = PartOf(bone, cache, pelvis);
                }
                var mats = smr.sharedMaterials;
                // Par morceau : sommets (repère du morceau) et triangles par sous-maillage
                var build = new Dictionary<RagdollPart, (List<Vector3> v, List<Vector3> n, List<Vector2> u, List<int>[] t, Dictionary<int, int> map)>();
                for (int s = 0; s < src.subMeshCount; s++)
                {
                    var tri = src.GetTriangles(s);
                    for (int k = 0; k < tri.Length; k += 3)
                    {
                        int a = tri[k], b = tri[k + 1], c = tri[k + 2];
                        var part = vpart[b] == vpart[c] ? vpart[b] : vpart[a];
                        if (part == null) continue;
                        if (!build.TryGetValue(part, out var B))
                        {
                            B = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new List<int>[src.subMeshCount], new Dictionary<int, int>());
                            build[part] = B;
                        }
                        if (B.t[s] == null) B.t[s] = new List<int>();
                        foreach (var i in new[] { a, b, c })
                        {
                            if (!B.map.TryGetValue(i, out var d))
                            {
                                d = B.v.Count; B.map[i] = d;
                                var pt = part.transform;
                                B.v.Add(pt.InverseTransformPoint(m.MultiplyPoint3x4(bv[i])));
                                B.n.Add(pt.InverseTransformDirection(bn.Length == bv.Length ? m.MultiplyVector(bn[i]) : Vector3.up));
                                B.u.Add(uv != null && i < uv.Length ? uv[i] : Vector2.zero);
                            }
                            B.t[s].Add(d);
                        }
                    }
                }
                foreach (var kv in build)
                {
                    var B = kv.Value;
                    var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, name = "Morceau" };
                    mesh.SetVertices(B.v); mesh.SetNormals(B.n); mesh.SetUVs(0, B.u);
                    var used = new List<Material>(); var subs = new List<List<int>>();
                    for (int s = 0; s < B.t.Length; s++) if (B.t[s] != null && B.t[s].Count > 0) { subs.Add(B.t[s]); used.Add(s < mats.Length ? mats[s] : null); }
                    mesh.subMeshCount = subs.Count;
                    for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s);
                    mesh.RecalculateBounds();
                    var go = new GameObject("Modele");
                    go.layer = Layers.Enemy;
                    go.transform.SetParent(kv.Key.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = used.ToArray();
                }
                smr.enabled = false;
            }
            Owner?.Face?.Kill();
        }
    }
}
