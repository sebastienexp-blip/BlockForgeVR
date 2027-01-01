using UnityEngine;

namespace BlockForge.Player
{
    /// <summary>
    /// Corps complet du joueur (sans tête : la tête, c'est la caméra). Torse qui suit l'orientation du casque,
    /// bras à deux segments dont le coude est calculé (cinématique inverse) jusqu'au poignet de chaque main,
    /// jambes qui marchent au rythme du déplacement et se plient quand on s'accroupit.
    /// Purement visuel : aucune collision, pour ne jamais gêner les mains ni les déplacements.
    /// </summary>
    public sealed class PlayerAvatar : MonoBehaviour
    {
        VRRig _rig;
        Transform _fArmL2, _fArmR2, _elbowL, _elbowR, _shoulderL, _shoulderR;
        Transform _chest, _belly, _pelvis, _uArmL, _fArmL, _uArmR, _fArmR, _thighL, _shinL, _thighR, _shinR, _footL, _footR, _neck;
        Renderer[] _all;
        // Armures et vêtements portés : des « coques » un peu plus grandes que les membres qu'elles recouvrent
        sealed class Overlay { public Transform T, Src; public Vector3 Add; public ArmorSlot Slot; public Renderer R; }
        readonly System.Collections.Generic.List<Overlay> _overlays = new System.Collections.Generic.List<Overlay>();
        Transform _helmet, _cape, _capeTrim;
        string _armorKey = "";
        Renderer _fArmLR, _fArmRR;
        float _bodyYaw, _phase, _moveAmount;
        Vector3 _lastFeet, _vel;
        bool _init, _shown = true; float _lean; Vector3 _trail = Vector3.down;
        /// <summary>Buste : orientation stable même à plat ventre en vol.</summary>
        Quaternion ChestRot(Vector3 fwd, Vector3 spineUp) { var f = Vector3.ProjectOnPlane(Vector3.Lerp(fwd, Vector3.down, _lean * Mathf.Clamp01(Vector3.Dot(fwd, spineUp) * 1.2f)), spineUp); if (f.sqrMagnitude < 0.0004f) f = Vector3.ProjectOnPlane(Vector3.down, spineUp); if (f.sqrMagnitude < 0.0004f) f = fwd; return Quaternion.LookRotation(f.normalized, spineUp); }
        int _style = -1, _look = -1;
        AvatarModel _model;

        static bool _override;
        static Vector3 _ovPos;
        static Quaternion _ovRot;
        /// <summary>Captures : garde le corps à une position de tête donnée pendant que la caméra se déplace.</summary>
        public static void SetHeadOverride(Vector3 pos, Quaternion rot) { _override = true; _ovPos = pos; _ovRot = rot; }
        public static void ClearHeadOverride() => _override = false;

        static readonly Color Tunic = new Color(0.22f, 0.42f, 0.3f);
        static readonly Color Belt = new Color(0.32f, 0.22f, 0.12f);
        static readonly Color Pants = new Color(0.36f, 0.28f, 0.2f);
        static readonly Color Boots = new Color(0.25f, 0.17f, 0.1f);

        // Proportions (mètres) pour un joueur d'environ 1,75 m
        const float UpperArm = 0.29f, ForeArm = 0.25f, Thigh = 0.44f, Shin = 0.44f, ShoulderW = 0.19f, HipW = 0.095f;

        public static PlayerAvatar Create(VRRig rig)
        {
            var go = new GameObject("PlayerBody");
            var a = go.AddComponent<PlayerAvatar>();
            a._rig = rig;
            a._chest = a.Box("Chest", Tunic);
            a._belly = a.Box("Belt", Belt);
            a._pelvis = a.Box("Pelvis", Pants);
            a._neck = a.Box("Neck", new Color(0.86f, 0.66f, 0.52f));
            a._uArmL = a.Box("UpperArmL", Tunic); a._fArmL = a.Box("ForeArmL", Tunic);
            a._uArmR = a.Box("UpperArmR", Tunic); a._fArmR = a.Box("ForeArmR", Tunic);
            a._fArmL2 = a.Box("WristArmL", Tunic); a._fArmR2 = a.Box("WristArmR", Tunic);
            a._elbowL = a.Box("ElbowL", Tunic); a._elbowR = a.Box("ElbowR", Tunic);
            a._shoulderL = a.Box("ShoulderL", Tunic); a._shoulderR = a.Box("ShoulderR", Tunic);
            a._thighL = a.Box("ThighL", Pants); a._shinL = a.Box("ShinL", Pants);
            a._thighR = a.Box("ThighR", Pants); a._shinR = a.Box("ShinR", Pants);
            a._footL = a.Box("FootL", Boots); a._footR = a.Box("FootR", Boots);
            a.AddOverlay(a._chest, ArmorSlot.Chest, new Vector3(0.04f, 0.03f, 0.04f));
            a.AddOverlay(a._belly, ArmorSlot.Chest, new Vector3(0.04f, 0.0f, 0.04f));
            a.AddOverlay(a._uArmL, ArmorSlot.Chest, new Vector3(0.035f, 0.035f, -0.06f));
            a.AddOverlay(a._uArmR, ArmorSlot.Chest, new Vector3(0.035f, 0.035f, -0.06f));
            a.AddOverlay(a._pelvis, ArmorSlot.Legs, new Vector3(0.03f, 0.03f, 0.03f));
            a.AddOverlay(a._thighL, ArmorSlot.Legs, new Vector3(0.03f, 0.03f, 0f));
            a.AddOverlay(a._thighR, ArmorSlot.Legs, new Vector3(0.03f, 0.03f, 0f));
            a.AddOverlay(a._shinL, ArmorSlot.Legs, new Vector3(0.025f, 0.025f, -0.12f));
            a.AddOverlay(a._shinR, ArmorSlot.Legs, new Vector3(0.025f, 0.025f, -0.12f));
            a.AddOverlay(a._footL, ArmorSlot.Feet, new Vector3(0.03f, 0.1f, 0.03f));
            a.AddOverlay(a._footR, ArmorSlot.Feet, new Vector3(0.03f, 0.1f, 0.03f));
            a._helmet = a.Box("Helmet", Color.gray);
            a._cape = a.Box("Cape", Color.red);
            a._capeTrim = a.Box("CapeTrim", Color.yellow);
            a._all = go.GetComponentsInChildren<Renderer>(true);
            a._fArmLR = a._fArmL.GetComponent<Renderer>();
            a._fArmRR = a._fArmR.GetComponent<Renderer>();
            Application.onBeforeRender += a.Pose; // après la mise à jour de la tête (dernière pose du casque)
            return a;
        }

        void OnDestroy() { Application.onBeforeRender -= Pose; _model?.Destroy(); }

        /// <summary>Personnages jouables (dans l'ordre de Settings.LookNames) : fichier, caleçon, couleur des mains.</summary>
        static readonly (string file, bool shorts, Color skin)[] Looks =
        {
            ("", false, Color.white),
            ("James", true, new Color(0.86f, 0.66f, 0.54f)),
            ("James", false, new Color(0.86f, 0.66f, 0.54f)),
            ("Anatomique", false, new Color(0.58f, 0.12f, 0.11f)),
            ("Goku", false, new Color(0.96f, 0.76f, 0.6f)),
            ("Spider", false, new Color(0.72f, 0.07f, 0.09f)),
            ("Realiste", false, new Color(0.87f, 0.68f, 0.56f)),
        };

        /// <summary>Change de personnage quand le réglage « Apparence du joueur » change.</summary>
        void EnsureLook()
        {
            int look = Settings.PlayerLook;
            if (look == _look) return;
            _look = look;
            _model?.Destroy(); _model = null;
            PhysicsHand.SkinOverride = null;
            if (look <= 0 || look >= Looks.Length) { _rig?.LeftHand?.ApplyStyle(); _rig?.RightHand?.ApplyStyle(); return; }
            var lk = Looks[look];
            _model = AvatarModel.Load(lk.file, lk.shorts, lk.skin, Layers.Player);
            // Les mains physiques (doigts articulés) prennent la couleur du personnage
            if (_model != null) PhysicsHand.SkinOverride = lk.skin;
            _rig?.LeftHand?.ApplyStyle(); _rig?.RightHand?.ApplyStyle();
            if (_model != null)
            {
                _model.Root.transform.SetParent(transform, false);
                foreach (var r in _model.Root.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }

        void AddOverlay(Transform src, ArmorSlot slot, Vector3 add)
        {
            var t = Box(src.name + "_Armure", Color.gray);
            _overlays.Add(new Overlay { T = t, Src = src, Add = add, Slot = slot, R = t.GetComponent<Renderer>() });
        }

        static Material ArmorMat(ArmorPiece p, bool trim = false) => Mats.Lit(trim ? p.Trim : p.Color, p.Shiny ? 0.65f : 0.15f, p.Shiny ? 0.5f : 0f);

        /// <summary>Met à jour les couleurs et la visibilité des pièces portées quand l'équipement change.</summary>
        void RefreshArmor()
        {
            string key = string.Join(",", Inventory.Equipped);
            if (key == _armorKey) return;
            _armorKey = key;
            foreach (var o in _overlays)
            {
                var p = Inventory.EquippedPiece(o.Slot);
                o.T.gameObject.SetActive(p != null);
                if (p != null) o.R.sharedMaterial = ArmorMat(p);
            }
            var h = Inventory.EquippedPiece(ArmorSlot.Head);
            _helmet.gameObject.SetActive(h != null);
            if (h != null) _helmet.GetComponent<Renderer>().sharedMaterial = ArmorMat(h);
            var c = Inventory.EquippedPiece(ArmorSlot.Back);
            _cape.gameObject.SetActive(c != null); _capeTrim.gameObject.SetActive(c != null);
            if (c != null) { _cape.GetComponent<Renderer>().sharedMaterial = ArmorMat(c); _capeTrim.GetComponent<Renderer>().sharedMaterial = ArmorMat(c, true); }
        }

        Transform Box(string name, Color c)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(g.GetComponent<Collider>());
            g.name = name;
            g.layer = Layers.Player;
            g.transform.SetParent(transform, false);
            g.GetComponent<Renderer>().sharedMaterial = Mats.Lit(c, 0.15f);
            return g.transform;
        }

        void ApplyStyle()
        {
            if (_style == Settings.HandStyle) return;
            _style = Settings.HandStyle;
            // Avant-bras : manches retroussées (couleur des mains : peau, gants, robot, or)
            var skin = PhysicsHand.SkinColor(out float sm, out float me);
            var m = Mats.Lit(skin, sm, me);
            _fArmLR.sharedMaterial = m; _fArmRR.sharedMaterial = m;
            _fArmL2.GetComponent<Renderer>().sharedMaterial = m; _fArmR2.GetComponent<Renderer>().sharedMaterial = m;
            _elbowL.GetComponent<Renderer>().sharedMaterial = m; _elbowR.GetComponent<Renderer>().sharedMaterial = m;
            _neck.GetComponent<Renderer>().sharedMaterial = m;
        }

        /// <summary>Corps caché (à bord du vaisseau).</summary>
        public static bool Hidden;
        void Show(bool on)
        {
            if (Hidden) on = false;
            if (_shown == on) return;
            _shown = on;
            foreach (var r in _all) if (r != null) r.enabled = on;
        }

        void Pose()
        {
            if (_rig == null || _rig.Head == null) return;
            bool on = Settings.ShowBody && !Hidden;
            EnsureLook();
            Show(on && _model == null);
            if (_model != null) _model.Renderer.enabled = on;
            _rig.LeftHand.ShowSleeve(!on);
            _rig.RightHand.ShowSleeve(!on);
            if (!on) return;
            ApplyStyle();
            RefreshArmor();

            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            var head = _rig.Head;
            var headPos = _override ? _ovPos : head.position;
            var headRot = _override ? _ovRot : head.rotation;
            float floorY = _rig.transform.position.y;

            // Vitesse de déplacement (pour la marche)
            var feet = new Vector3(headPos.x, floorY, headPos.z);
            if (!_init) { _init = true; _lastFeet = feet; _bodyYaw = headRot.eulerAngles.y; }
            var v = (feet - _lastFeet) / dt; v.y = 0f;
            if (v.magnitude > 8f) v = Vector3.zero; // téléportation
            _lastFeet = feet;
            _vel = Vector3.Lerp(_vel, v, dt * 10f);
            float speed = _vel.magnitude;
            _moveAmount = Mathf.MoveTowards(_moveAmount, Mathf.Clamp01(speed / 1.2f), dt * 4f);
            // En vol rapide, le corps s'allonge derrière la tête, dans le sens du déplacement
            var rv = _rig.Velocity; float rs = rv.magnitude; bool flying = !_rig.Grounded && (PowerSystem.Flying || Cosmos.SpaceTravel.FreeFlight || Cosmos.SpaceTravel.Auto || rs > 22f);
            _lean = Mathf.MoveTowards(_lean, flying ? Mathf.Clamp01((rs - 5f) / 9f) : 0f, dt * 1.8f);
            if (rs > 3f) _trail = Vector3.Slerp(_trail, (-rv / rs + Vector3.down * 0.18f).normalized, 1f - Mathf.Exp(-dt * 5f)).normalized; else _trail = Vector3.Slerp(_trail, Vector3.down, dt * 2f).normalized;

            // Orientation du corps : suit le regard quand on se déplace ou quand on tourne beaucoup la tête
            var hf = headRot * Vector3.forward; hf.y = 0f;
            if (hf.sqrMagnitude < 0.05f) { hf = headRot * Vector3.up; hf.y = 0f; }
            float headYaw = Mathf.Atan2(hf.x, hf.z) * Mathf.Rad2Deg;
            // Les mains tirent aussi le buste vers elles (on se tourne vers ce qu'on fait)
            var hands = (_rig.LeftHand.transform.position + _rig.RightHand.transform.position) * 0.5f - headPos; hands.y = 0f;
            if (hands.sqrMagnitude > 0.02f)
            {
                float handsYaw = Mathf.Atan2(hands.x, hands.z) * Mathf.Rad2Deg;
                if (Mathf.Abs(Mathf.DeltaAngle(headYaw, handsYaw)) < 70f) headYaw += Mathf.DeltaAngle(headYaw, handsYaw) * 0.3f;
            }
            float diff = Mathf.DeltaAngle(_bodyYaw, headYaw);
            float follow = speed > 0.3f ? 8f : Mathf.Abs(diff) > 45f ? 5f : 0.8f;
            _bodyYaw = Mathf.MoveTowardsAngle(_bodyYaw, headYaw, Mathf.Abs(diff) * Mathf.Min(1f, follow * dt));
            var bodyRot = Quaternion.Euler(0f, _bodyYaw, 0f);
            var fwd = bodyRot * Vector3.forward;
            var right = bodyRot * Vector3.right;
            if (_model != null) { PoseModel(headPos, headRot, floorY, fwd, right, bodyRot, speed, dt); return; }

            // Cou et bassin (un peu en arrière des yeux)
            var neck = headPos + Vector3.down * 0.2f - fwd * 0.09f;
            float standHip = Thigh + Shin + 0.05f;
            float hipY = Mathf.Min(neck.y - 0.56f, floorY + standHip);
            var hips = new Vector3(neck.x, hipY, neck.z) - fwd * (0.03f + 0.05f * (1f - Mathf.Clamp01((hipY - floorY) / standHip)));
            if (_lean > 0.01f) hips = Vector3.Lerp(hips, neck + _trail * 0.57f, _lean);
            var spineUp = (neck - hips).normalized;
            var chestRot = ChestRot(fwd, spineUp);
            var chestBottom = Vector3.Lerp(neck, hips, 0.72f);
            Place(_chest, Vector3.Lerp(neck, chestBottom, 0.5f), chestRot, new Vector3(0.38f, Vector3.Distance(neck, chestBottom), 0.21f));
            Place(_belly, Vector3.Lerp(chestBottom, hips, 0.5f), chestRot, new Vector3(0.35f, Vector3.Distance(chestBottom, hips) + 0.02f, 0.2f));
            Place(_pelvis, hips + spineUp * -0.03f, chestRot, new Vector3(0.34f, 0.12f, 0.2f));
            Place(_neck, neck + spineUp * 0.02f, chestRot, new Vector3(0.11f, 0.06f, 0.11f));

            // Bras : épaule → coude (calculé) → poignet de la main physique
            Arm(_rig.LeftHand, neck + chestRot * new Vector3(-ShoulderW, -0.07f, 0f), -1f, chestRot, _uArmL, _fArmL);
            Arm(_rig.RightHand, neck + chestRot * new Vector3(ShoulderW, -0.07f, 0f), 1f, chestRot, _uArmR, _fArmR);

            // Jambes : pas alternés quand on avance, pieds à plat au sol
            float stride = 0.5f;
            if (speed > 0.05f) _phase += speed * dt / stride * Mathf.PI;
            else _phase = Mathf.MoveTowards(_phase, Mathf.Round(_phase / Mathf.PI) * Mathf.PI, dt * 3f);
            var moveDir = speed > 0.05f ? _vel / speed : fwd;
            float reach = Mathf.Min(speed * 0.16f, 0.3f) * _moveAmount;
            bool airborne = !_rig.Grounded;
            Leg(hips + chestRot * new Vector3(-HipW, -0.06f, 0f), floorY, fwd, right, moveDir, -1f, reach, Mathf.Sin(_phase), Mathf.Cos(_phase), airborne, _thighL, _shinL, _footL, bodyRot);
            Leg(hips + chestRot * new Vector3(HipW, -0.06f, 0f), floorY, fwd, right, moveDir, 1f, reach, -Mathf.Sin(_phase), -Mathf.Cos(_phase), airborne, _thighR, _shinR, _footR, bodyRot);

            // Armures et vêtements
            foreach (var o in _overlays)
            {
                if (!o.T.gameObject.activeSelf) continue;
                o.T.SetPositionAndRotation(o.Src.position, o.Src.rotation);
                var sc = o.Src.localScale + o.Add;
                o.T.localScale = new Vector3(Mathf.Max(0.01f, sc.x), Mathf.Max(0.01f, sc.y), Mathf.Max(0.01f, sc.z));
                if (o.Src == _shinL || o.Src == _shinR) o.T.position = o.Src.position + o.Src.forward * 0.06f; // genouillère vers le genou
            }
            if (_helmet.gameObject.activeSelf)
            {
                // Le casque n'est visible que si la caméra n'est pas dans la tête (captures, vue extérieure)
                bool away = _override;
                _helmet.GetComponent<Renderer>().enabled = away;
                _helmet.SetPositionAndRotation(headPos + headRot * new Vector3(0f, 0.03f, -0.07f), headRot);
                _helmet.localScale = new Vector3(0.26f, 0.24f, 0.28f);
            }
            if (_cape.gameObject.activeSelf)
            {
                // La cape pend dans le dos et se soulève un peu quand on court
                var capeRot = chestRot * Quaternion.Euler(8f + 28f * _moveAmount, 0f, 0f);
                var top = neck + chestRot * new Vector3(0f, -0.05f, -0.12f);
                _cape.SetPositionAndRotation(top + capeRot * new Vector3(0f, -0.5f, 0f), capeRot);
                _cape.localScale = new Vector3(0.42f, 1.0f, 0.025f);
                _capeTrim.SetPositionAndRotation(top + chestRot * new Vector3(0f, 0f, 0.02f), chestRot);
                _capeTrim.localScale = new Vector3(0.44f, 0.05f, 0.08f);
            }
        }

        /// <summary>
        /// Personnage 3D : os du modèle posés sur le corps du joueur (tête = casque, mains = manettes, jambes qui marchent).
        /// En vue à la première personne, la tête du modèle est repliée (on ne voit pas l'intérieur de son crâne).
        /// </summary>
        void PoseModel(Vector3 headPos, Quaternion headRot, float floorY, Vector3 fwd, Vector3 right, Quaternion bodyRot, float speed, float dt)
        {
            var m = _model;
            Vector3 hipsB = m.BindOf("hips"), neckB = m.BindOf("neck"), headB = m.BindOf("head"), chestB = m.BindOf("chest"), spineB = m.BindOf("spine");
            var neck = headPos + Vector3.down * (headB.y - neckB.y + 0.06f) - fwd * 0.07f;
            float torso = neckB.y - hipsB.y;
            float hipY = Mathf.Min(neck.y - torso, floorY + hipsB.y);
            var hips = new Vector3(neck.x, hipY, neck.z) - fwd * 0.02f;
            if (_lean > 0.01f) hips = Vector3.Lerp(hips, neck + _trail * torso, _lean);
            var spineUp = (neck - hips).normalized;
            var chestRot = ChestRot(fwd, spineUp);
            float stretch = Vector3.Distance(neck, hips) / Mathf.Max(0.1f, Vector3.Distance(neckB, hipsB));
            void Set(string n, Vector3 p, Quaternion r) { var t = m[n]; if (t != null) t.SetPositionAndRotation(p, r); }
            Set("hips", hips, chestRot);
            var spineP = hips + chestRot * (spineB - hipsB) * stretch; Set("spine", spineP, chestRot);
            var chestP = hips + chestRot * (chestB - hipsB) * stretch; Set("chest", chestP, chestRot);
            Set("neck", neck, Quaternion.Slerp(chestRot, headRot, 0.4f));
            Set("head", neck + headRot * (headB - neckB), headRot);
            var hb = m["head"]; if (hb != null) hb.localScale = Vector3.one * (_override ? 1f : 0.0001f);
            // Bras
            foreach (var side in new[] { -1f, 1f })
            {
                string s = side < 0 ? ".l" : ".r";
                var hand = side < 0 ? _rig.LeftHand : _rig.RightHand;
                Vector3 shB = m.BindOf("upperarm" + s), elB = m.BindOf("forearm" + s), wrB = m.BindOf("hand" + s);
                var shoulder = chestP + chestRot * (shB - chestB);
                var wrist = hand.WristPosition;
                var pole = shoulder + chestRot * new Vector3(side * 0.35f, -0.6f, -0.35f);
                var elbow = SolveTwoBone(shoulder, wrist, pole, Vector3.Distance(shB, elB), Vector3.Distance(elB, wrB));
                var upRot = Quaternion.FromToRotation(chestRot * (elB - shB), elbow - shoulder) * chestRot;
                var foRot = Quaternion.FromToRotation(upRot * (wrB - elB), wrist - elbow) * upRot;
                Set("upperarm" + s, shoulder, upRot);
                Set("forearm" + s, elbow, foRot);
                Set("hand" + s, wrist, foRot);
                var ht = m["hand" + s]; if (ht != null) ht.localScale = Vector3.one * 0.0001f; // la main physique la remplace
            }
            // Jambes
            float stride = 0.5f;
            if (speed > 0.05f) _phase += speed * dt / stride * Mathf.PI;
            else _phase = Mathf.MoveTowards(_phase, Mathf.Round(_phase / Mathf.PI) * Mathf.PI, dt * 3f);
            var moveDir = speed > 0.05f ? _vel / speed : fwd;
            float reach = Mathf.Min(speed * 0.16f, 0.3f) * _moveAmount;
            bool airborne = !_rig.Grounded;
            foreach (var side in new[] { -1f, 1f })
            {
                string s = side < 0 ? ".l" : ".r";
                Vector3 hiB = m.BindOf("thigh" + s), knB = m.BindOf("shin" + s), anB = m.BindOf("foot" + s);
                float lt = Vector3.Distance(hiB, knB), ls = Vector3.Distance(knB, anB);
                var hipJ = hips + chestRot * (hiB - hipsB);
                float sn = side < 0 ? Mathf.Sin(_phase) : -Mathf.Sin(_phase), cs = side < 0 ? Mathf.Cos(_phase) : -Mathf.Cos(_phase);
                Vector3 ankle;
                if (airborne) ankle = Vector3.Lerp(hipJ + Vector3.down * (lt + ls - 0.12f) + fwd * 0.05f * side, hipJ + _trail * (lt + ls - 0.05f) + chestRot * new Vector3(side * 0.03f, 0f, Mathf.Sin(Time.time * 3.1f + side) * 0.035f), _lean);
                else
                {
                    var basePos = new Vector3(hipJ.x, floorY + anB.y, hipJ.z) + right * side * 0.04f;
                    ankle = basePos + moveDir * (sn * reach) + Vector3.up * (Mathf.Max(0f, cs) * 0.11f * _moveAmount);
                }
                var knee = SolveTwoBone(hipJ, ankle, hipJ + Vector3.Lerp(fwd * 0.8f + Vector3.down * 0.2f, chestRot * Vector3.forward * 0.8f, _lean) + right * side * 0.08f, lt, ls);
                var thRot = Quaternion.FromToRotation(chestRot * (knB - hiB), knee - hipJ) * chestRot;
                var shRot = Quaternion.FromToRotation(thRot * (anB - knB), ankle - knee) * thRot;
                Set("thigh" + s, hipJ, thRot);
                Set("shin" + s, knee, shRot);
                // Pied à plat, dans l'axe du corps (la pointe s'écarte un peu comme au naturel)
                var toeB = m.TailOf("foot" + s) - anB; toeB.y = 0f;
                var footRot = Quaternion.Euler(0f, _bodyYaw + side * 8f, 0f) * Quaternion.Inverse(Quaternion.LookRotation(toeB.normalized)) ;
                if (_lean > 0.01f) footRot = Quaternion.Slerp(footRot, Quaternion.FromToRotation(Vector3.down, _trail) * footRot * Quaternion.Euler(35f, 0f, 0f), _lean);
                Set("foot" + s, ankle, footRot);
            }
        }

        void Arm(PhysicsHand hand, Vector3 shoulder, float side, Quaternion chestRot, Transform upper, Transform fore)
        {
            var wrist = hand.WristPosition;
            // Le coude part vers le bas, l'extérieur et un peu en arrière (posture naturelle)
            var pole = shoulder + chestRot * new Vector3(side * 0.35f, -0.6f, -0.35f);
            var elbow = SolveTwoBone(shoulder, wrist, pole, UpperArm, ForeArm);
            Bone(upper, shoulder, elbow, 0.092f, 0.088f, chestRot * Vector3.forward);
            // L'avant-bras s'oriente comme la main (le dessus du poignet suit le pouce) et s'affine vers le poignet
            var up = hand.VisualRotation * Vector3.up;
            var mid = Vector3.Lerp(elbow, wrist, 0.55f);
            Bone(fore, elbow, mid, 0.078f, 0.072f, up);
            var low = side < 0 ? _fArmL2 : _fArmR2;
            Bone(low, mid, wrist, 0.062f, 0.054f, up);
            var cap = side < 0 ? _elbowL : _elbowR;
            Place(cap, elbow, Quaternion.LookRotation(elbow - shoulder, up), Vector3.one * 0.082f);
            var sh = side < 0 ? _shoulderL : _shoulderR;
            Place(sh, shoulder + chestRot * new Vector3(side * 0.01f, 0.01f, 0f), chestRot, new Vector3(0.12f, 0.1f, 0.12f));
        }

        void Leg(Vector3 hip, float floorY, Vector3 fwd, Vector3 right, Vector3 moveDir, float side, float reach, float s, float c, bool airborne,
                 Transform thigh, Transform shin, Transform foot, Quaternion bodyRot)
        {
            Vector3 ankle;
            if (airborne)
            {
                // En l'air : jambes légèrement repliées sous le corps
                ankle = Vector3.Lerp(hip + Vector3.down * (Thigh + Shin - 0.12f) + fwd * 0.05f * side, hip + _trail * (Thigh + Shin - 0.04f) + right * side * 0.03f + Vector3.up * Mathf.Sin(Time.time * 3.1f + side) * 0.035f, _lean);
            }
            else
            {
                var basePos = new Vector3(hip.x, floorY + 0.07f, hip.z) + right * side * 0.02f;
                float lift = Mathf.Max(0f, c) * 0.11f * _moveAmount;
                ankle = basePos + moveDir * (s * reach) + Vector3.up * lift;
            }
            var knee = SolveTwoBone(hip, ankle, hip + fwd * 0.8f + Vector3.down * 0.2f + right * side * 0.08f, Thigh, Shin);
            Bone(thigh, hip, knee, 0.15f, 0.15f, fwd);
            Bone(shin, knee, ankle, 0.13f, 0.13f, fwd);
            if (_lean > 0.3f && airborne) Place(foot, ankle + _trail * 0.07f, Quaternion.LookRotation(_trail, Mathf.Abs(_trail.y) > 0.95f ? fwd : Vector3.up), new Vector3(0.12f, 0.07f, 0.24f));
            else Place(foot, ankle + fwd * 0.045f + Vector3.down * 0.035f, bodyRot, new Vector3(0.12f, 0.07f, 0.24f));
        }

        /// <summary>Coude / genou par la loi des cosinus (le membre s'étire un peu si la cible est trop loin).</summary>
        static Vector3 SolveTwoBone(Vector3 root, Vector3 target, Vector3 pole, float a, float b)
        {
            var d = target - root;
            float L = d.magnitude;
            if (L < 0.0001f) return root + Vector3.down * a;
            var dir = d / L;
            if (L >= a + b) { float k = L / (a + b); a *= k; b *= k; return root + dir * a; }
            L = Mathf.Max(L, Mathf.Abs(a - b) + 0.001f);
            float x = (a * a - b * b + L * L) / (2f * L);
            float h = Mathf.Sqrt(Mathf.Max(0f, a * a - x * x));
            var bendDir = Vector3.ProjectOnPlane(pole - root, dir);
            if (bendDir.sqrMagnitude < 0.0001f) bendDir = Vector3.ProjectOnPlane(Vector3.down, dir);
            if (bendDir.sqrMagnitude < 0.0001f) bendDir = Vector3.ProjectOnPlane(Vector3.forward, dir);
            return root + dir * x + bendDir.normalized * h;
        }

        static void Bone(Transform t, Vector3 a, Vector3 b, float w, float d, Vector3 upHint)
        {
            var dir = b - a;
            float len = dir.magnitude;
            if (len < 0.0001f) return;
            var n = dir / len;
            var up = Vector3.ProjectOnPlane(upHint, n);
            if (up.sqrMagnitude < 0.0001f) up = Vector3.ProjectOnPlane(Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.forward, n);
            t.SetPositionAndRotation((a + b) * 0.5f, Quaternion.LookRotation(n, up));
            t.localScale = new Vector3(w, d, len + 0.02f);
        }

        static void Place(Transform t, Vector3 pos, Quaternion rot, Vector3 size)
        {
            t.SetPositionAndRotation(pos, rot);
            t.localScale = size;
        }
    }
}
