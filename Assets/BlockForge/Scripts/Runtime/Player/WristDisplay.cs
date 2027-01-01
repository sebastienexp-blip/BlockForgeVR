using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Player
{
    /// <summary>Montre au poignet gauche : bloc choisi (aperçu 3D), objet à faire apparaître, santé, ennemis vaincus.</summary>
    public sealed class WristDisplay : MonoBehaviour
    {
        TextMesh _text;
        MeshFilter _preview;
        Transform _panel;
        Block _shown = Block.Air;
        string _last;
        GameObject _bgGo;

        static Font _font;
        static Material _textMat;

        /// <summary>Matériau de texte partagé : police du jeu, caché par les objets devant lui.</summary>
        public static Material TextMat(Font font)
        {
            if (_textMat != null) { if (_textMat.mainTexture == null) _textMat.mainTexture = font.material.mainTexture; return _textMat; }
            var own = Mats.Own("BF_Text");
            if (own == null) return font.material;
            _textMat = own;
            _textMat.mainTexture = font.material.mainTexture;
            _textMat.renderQueue = 3060;
            Font.textureRebuilt += f => { if (f == font && _textMat != null) _textMat.mainTexture = f.material.mainTexture; };
            return _textMat;
        }

        public static Font UiFont
        {
            get
            {
                if (_font != null) return _font;
                Font f = Resources.Load<Font>("BFTex/BFUI");
                if (f != null) { _font = f; return f; }
                try { f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
                if (f == null) { try { f = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { } }
                return f;
            }
        }

        public static TextMesh MakeText(Transform parent, string name, float charSize, Color color, TextAnchor anchor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var tm = go.AddComponent<TextMesh>();
            var font = UiFont;
            if (font != null)
            {
                tm.font = font;
                go.GetComponent<MeshRenderer>().sharedMaterial = TextMat(font);
            }
            tm.fontSize = 64;
            tm.characterSize = charSize;
            tm.anchor = anchor;
            tm.alignment = TextAlignment.Left;
            tm.color = color;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return tm;
        }

        // ── Montre carrée, sanglée sur le dessus du poignet gauche (comme une vraie montre) ──
        const float SW = 0.058f;          // côté de l'écran
        const float BarW = 0.046f;
        Transform _screen, _hpFill, _arFill, _glow;
        TextMesh _clock, _name, _kills, _hint, _iconTxt;
        Renderer _iconBg;
        Entry _lastEntry;
        float _nextTap, _lastHp = -1f, _lastAr = -1f;
        bool _flip;
        Quaternion _baseRot;

        public static WristDisplay Instance { get; private set; }
        public Transform Screen => _screen;

        public static WristDisplay Attach(PhysicsHand leftHand)
        {
            var root = new GameObject("Montre");
            var parent = leftHand.Model != null ? leftHand.Model : leftHand.transform;
            root.transform.SetParent(parent, false);
            float side = leftHand.IsLeft ? -1f : 1f; // côté du dos de la main (repère du modèle)
            var w = root.AddComponent<WristDisplay>();
            Instance = w;
            w._panel = root.transform;
            // Bracelet autour de la manche
            var band = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(band.GetComponent<Collider>());
            band.transform.SetParent(root.transform, false);
            band.transform.localPosition = new Vector3(0f, 0f, -0.088f);
            band.transform.localScale = new Vector3(0.074f, 0.074f, 0.024f);
            band.GetComponent<Renderer>().sharedMaterial = Mats.Lit(new Color(0.08f, 0.08f, 0.09f), 0.35f);
            // Boîtier
            var cas = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(cas.GetComponent<Collider>());
            cas.transform.SetParent(root.transform, false);
            cas.transform.localPosition = new Vector3(side * 0.041f, 0f, -0.088f);
            cas.transform.localScale = new Vector3(0.01f, SW + 0.008f, SW + 0.008f);
            cas.GetComponent<Renderer>().sharedMaterial = Mats.Lit(new Color(0.55f, 0.57f, 0.6f), 0.85f, 0.9f);
            // Écran : droite = vers la main, haut = à l'opposé du pouce, face = vers l'extérieur du poignet
            var scr = new GameObject("Écran").transform;
            scr.SetParent(root.transform, false);
            scr.localPosition = new Vector3(side * 0.0465f, 0f, -0.088f);
            scr.localRotation = Quaternion.LookRotation(new Vector3(-side, 0f, 0f), Vector3.down);
            w._screen = scr; w._bgGo = scr.gameObject; w._baseRot = scr.localRotation;
            UI.VRUI.Quad(scr, "Fond", Vector2.zero, new Vector2(SW, SW), new Color(0.03f, 0.035f, 0.05f), 0f);
            w._glow = UI.VRUI.Quad(scr, "Lueur", Vector2.zero, new Vector2(SW + 0.003f, SW + 0.003f), UI.VRUI.Accent, -0.3f).transform;
            w._glow.gameObject.SetActive(false);
            float top = SW / 2f;
            w._clock = UI.VRUI.Label(scr, "", new Vector2(-SW / 2f + 0.004f, top - 0.0065f), 0.0011f, UI.VRUI.Text);
            w._kills = UI.VRUI.Label(scr, "", new Vector2(SW / 2f - 0.004f, top - 0.0065f), 0.0009f, UI.VRUI.TextDim, TextAnchor.MiddleRight);
            // Objet en main : vignette + nom
            w._iconBg = UI.VRUI.Quad(scr, "Vignette", new Vector2(-SW / 2f + 0.0125f, 0.004f), new Vector2(0.019f, 0.019f), UI.VRUI.Btn, 1f);
            var pv = new GameObject("Preview");
            pv.transform.SetParent(scr, false);
            pv.transform.localPosition = new Vector3(-SW / 2f + 0.0125f, 0.004f, -0.007f);
            pv.transform.localScale = Vector3.one * 0.0095f;
            w._preview = pv.AddComponent<MeshFilter>();
            var mr = pv.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mats.Voxel(TextureAtlas.Build());
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            w._iconTxt = UI.VRUI.Label(scr, "", new Vector2(-SW / 2f + 0.0125f, 0.004f), 0.0011f, Color.white, TextAnchor.MiddleCenter, 3f);
            w._name = UI.VRUI.Label(scr, "", new Vector2(-SW / 2f + 0.025f, 0.004f), 0.0011f, UI.VRUI.Text);
            // Vie (épaisse) et armure (fine)
            UI.VRUI.Quad(scr, "VieFond", new Vector2(0f, -0.0125f), new Vector2(BarW, 0.0045f), new Color(0.25f, 0.06f, 0.06f), 1f);
            w._hpFill = UI.VRUI.Quad(scr, "Vie", new Vector2(0f, -0.0125f), new Vector2(BarW, 0.0045f), new Color(0.25f, 0.8f, 0.3f), 2f).transform;
            UI.VRUI.Quad(scr, "ArmureFond", new Vector2(0f, -0.0172f), new Vector2(BarW, 0.0018f), new Color(0.08f, 0.1f, 0.18f), 1f);
            w._arFill = UI.VRUI.Quad(scr, "Armure", new Vector2(0f, -0.0172f), new Vector2(BarW, 0.0018f), new Color(0.35f, 0.6f, 1f), 2f).transform;
            w._hint = UI.VRUI.Label(scr, "Touche : menu", new Vector2(0f, -SW / 2f + 0.0045f), 0.00075f, UI.VRUI.TextDim, TextAnchor.MiddleCenter);
            w._text = w._name;
            return w;
        }

        static void Bar(Transform t, float k)
        {
            k = Mathf.Clamp01(k);
            t.localScale = new Vector3(Mathf.Max(0.0001f, BarW * k), t.localScale.y, 1f);
            t.localPosition = new Vector3(-BarW / 2f + BarW * k / 2f, t.localPosition.y, t.localPosition.z);
        }

        void LateUpdate()
        {
            var rig = VRRig.Instance;
            if (rig == null) return;
            bool show = Settings.ShowWrist;
            if (_panel.gameObject.activeSelf != show) _panel.gameObject.SetActive(show);
            if (!show) return;

            // Toucher l'écran avec l'index droit ouvre le menu de la montre
            var tip = rig.RightHand.IndexTip;
            var local = _screen.InverseTransformPoint(tip);
            bool near = Mathf.Abs(local.x) < SW * 0.75f && Mathf.Abs(local.y) < SW * 0.75f && local.z > -0.05f && local.z < 0.02f;
            if (_glow.gameObject.activeSelf != near) _glow.gameObject.SetActive(near);
            if (near && local.z > -0.012f && Time.unscaledTime > _nextTap && rig.RightHand.Held == null)
            {
                _nextTap = Time.unscaledTime + 0.7f;
                XRInput.Right.Haptic(0.4f, 0.04f); XRInput.Left.Haptic(0.3f, 0.03f);
                UI.WatchMenu.Toggle();
            }

            // Le texte n'est jamais à l'envers : l'écran pivote d'un demi-tour selon la façon dont on regarde le poignet
            float upDot = Vector3.Dot(_screen.up, rig.Head.up);
            if (upDot < -0.25f) { _flip = !_flip; _screen.localRotation = _baseRot * (_flip ? Quaternion.Euler(0, 0, 180f) : Quaternion.identity); }
            var now = System.DateTime.Now;
            string clk = now.Hour.ToString("00") + ":" + now.Minute.ToString("00");
            if (_clock.text != clk) _clock.text = clk;
            var sb = Sandbox.Instance;
            string kl = "K.O. " + (sb != null ? sb.Kills : 0);
            if (_kills.text != kl) _kills.text = kl;

            var cur = Inventory.Current;
            bool blockSel = cur.Type == EntryType.Block;
            if (_preview.gameObject.activeSelf != blockSel) _preview.gameObject.SetActive(blockSel);
            var b = Sandbox.SelectedBlock;
            if (blockSel && b != _shown) { _shown = b; _preview.sharedMesh = BlockMesh.Get(b); }
            _preview.transform.localRotation = Quaternion.Euler(20f, Time.time * 50f, 0f);
            if (cur.Type != _lastEntry.Type || cur.Index != _lastEntry.Index || _name.text.Length == 0)
            {
                _lastEntry = cur;
                _iconBg.sharedMaterial = Mats.Unlit(cur.Tint);
                var nm = cur.Type == EntryType.None ? "(vide)" : cur.Name;
                _iconTxt.text = blockSel ? "" : (nm.Length > 0 ? nm.Substring(0, 1).ToUpper() : "");
                _name.text = TwoLines(nm, 14);
            }
            float hp = Mathf.Clamp01(rig.Health / VRRig.MaxHealth);
            if (Mathf.Abs(hp - _lastHp) > 0.001f)
            {
                _lastHp = hp; Bar(_hpFill, hp);
                _hpFill.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(Color.Lerp(new Color(0.9f, 0.2f, 0.15f), new Color(0.25f, 0.8f, 0.3f), hp));
            }
            float ar = Inventory.ArmorPoints / 20f;
            if (Mathf.Abs(ar - _lastAr) > 0.001f) { _lastAr = ar; Bar(_arFill, ar); }
        }

        static string TwoLines(string s, int n)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= n) return s;
            int cut = s.LastIndexOf(' ', Mathf.Min(n, s.Length - 1));
            if (cut <= 0) return s.Substring(0, n - 1) + ".";
            var b = s.Substring(cut + 1);
            return s.Substring(0, cut) + "\n" + (b.Length > n ? b.Substring(0, n - 1) + "." : b);
        }
    }
}
