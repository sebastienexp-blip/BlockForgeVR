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

        public static Font UiFont
        {
            get
            {
                Font f = null;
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
                go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }
            tm.fontSize = 64;
            tm.characterSize = charSize;
            tm.anchor = anchor;
            tm.alignment = TextAlignment.Left;
            tm.color = color;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return tm;
        }

        // Nouvelle montre : grande vignette de l'objet en main, nom lisible, barres de vie et d'armure, aide courte
        Transform _content, _icon, _hpFill, _arFill;
        Renderer _iconBg;
        TextMesh _name, _sub, _stats, _hint, _iconTxt;
        Entry _lastEntry;
        const float PW = 0.19f, PH = 0.092f, BarW = 0.172f;

        public static WristDisplay Attach(PhysicsHand leftHand)
        {
            var root = new GameObject("Wrist");
            root.transform.SetParent(leftHand.transform, false);
            root.transform.localPosition = PhysicsHand.ModelRot * new Vector3(-0.06f, 0.045f, -0.14f); // au-dessus de l'avant-bras gauche
            var w = root.AddComponent<WristDisplay>();
            w._panel = root.transform;
            var c = new GameObject("Contenu").transform; c.SetParent(root.transform, false); w._content = c;
            w._bgGo = c.gameObject;
            UI.VRUI.Quad(c, "Fond", Vector2.zero, new Vector2(PW, PH), new Color(0.05f, 0.06f, 0.1f), 0f);
            UI.VRUI.Quad(c, "Liseré", new Vector2(0f, PH / 2f - 0.002f), new Vector2(PW, 0.004f), UI.VRUI.Accent, 0.5f);
            // Vignette de l'objet en main
            w._iconBg = UI.VRUI.Quad(c, "Vignette", new Vector2(-PW / 2f + 0.03f, 0.016f), new Vector2(0.048f, 0.048f), UI.VRUI.Btn, 1f);
            var pv = new GameObject("Preview");
            pv.transform.SetParent(c, false);
            pv.transform.localPosition = new Vector3(-PW / 2f + 0.03f, 0.016f, -0.016f);
            pv.transform.localScale = Vector3.one * 0.024f;
            w._preview = pv.AddComponent<MeshFilter>();
            var mr = pv.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mats.Voxel(TextureAtlas.Build());
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            w._iconTxt = UI.VRUI.Label(c, "", new Vector2(-PW / 2f + 0.03f, 0.016f), 0.0022f, UI.VRUI.Text, TextAnchor.MiddleCenter, 3f);
            w._name = UI.VRUI.Label(c, "", new Vector2(-PW / 2f + 0.062f, 0.028f), 0.0024f, UI.VRUI.Text);
            w._sub = UI.VRUI.Label(c, "", new Vector2(-PW / 2f + 0.062f, 0.008f), 0.0015f, UI.VRUI.TextDim);
            // Barres de vie et d'armure
            UI.VRUI.Quad(c, "VieFond", new Vector2(0f, -0.016f), new Vector2(BarW, 0.009f), new Color(0.25f, 0.06f, 0.06f), 1f);
            w._hpFill = UI.VRUI.Quad(c, "Vie", new Vector2(0f, -0.016f), new Vector2(BarW, 0.009f), new Color(0.25f, 0.8f, 0.3f), 2f).transform;
            UI.VRUI.Quad(c, "ArmureFond", new Vector2(0f, -0.025f), new Vector2(BarW, 0.004f), new Color(0.08f, 0.1f, 0.18f), 1f);
            w._arFill = UI.VRUI.Quad(c, "Armure", new Vector2(0f, -0.025f), new Vector2(BarW, 0.004f), new Color(0.35f, 0.6f, 1f), 2f).transform;
            w._stats = UI.VRUI.Label(c, "", new Vector2(-BarW / 2f, -0.034f), 0.0013f, UI.VRUI.Text);
            w._hint = UI.VRUI.Label(c, "Maintiens B : main  ·  Maintiens Y : objets  ·  X : créer  ·  clic droit : inventaire", new Vector2(-BarW / 2f, -0.0415f), 0.00105f, UI.VRUI.TextDim);
            w._text = w._stats;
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
            bool show = Settings.ShowWrist && !UI.HandPicker.IsOpen;
            if (_content.gameObject.activeSelf != show) _content.gameObject.SetActive(show);
            if (!show) return;
            // Le panneau se tourne vers les yeux
            var toEye = rig.Head.position - _panel.position;
            if (toEye.sqrMagnitude > 0.0001f) _panel.rotation = Quaternion.LookRotation(-toEye.normalized, Vector3.up);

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
                var nm = cur.Name;
                _iconTxt.text = blockSel ? "" : (nm.Length > 0 ? nm.Substring(0, Mathf.Min(2, nm.Length)) : "");
                _name.text = nm.Length > 18 ? nm.Substring(0, 17) + "…" : nm;
            }
            var sb = Sandbox.Instance;
            string sub = "Créer : " + (sb != null ? sb.SpawnName : "-");
            if (_sub.text != sub) _sub.text = sub;
            float maxHp = 100f;
            Bar(_hpFill, rig.Health / maxHp);
            _hpFill.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(Color.Lerp(new Color(0.9f, 0.2f, 0.15f), new Color(0.25f, 0.8f, 0.3f), Mathf.Clamp01(rig.Health / maxHp)));
            Bar(_arFill, Inventory.ArmorPoints / 20f);
            string txt = "Vie " + Mathf.CeilToInt(rig.Health) + "    Armure " + Mathf.RoundToInt(Inventory.ArmorPoints) + "    Vaincus " + (sb != null ? sb.Kills : 0);
            if (TowerCourse.Instance != null && TowerCourse.Instance.Nearest != null)
            {
                var tc = TowerCourse.Instance.Nearest;
                txt += "    " + tc.Name + " " + Mathf.Min(TowerCourse.PlayerHeight, tc.Height) + "/" + tc.Height;
            }
            if (Settings.ShowFps) txt += "    " + Mathf.RoundToInt(UI.FpsCounter.Fps) + " i/s";
            if (Settings.Invincible) txt += "  (invincible)";
            if (txt != _last) { _last = txt; _stats.text = txt; }
        }
    }
}
