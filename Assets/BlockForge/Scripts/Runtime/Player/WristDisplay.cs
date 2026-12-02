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

        public static WristDisplay Attach(PhysicsHand leftHand)
        {
            var root = new GameObject("Wrist");
            root.transform.SetParent(leftHand.transform, false);
            root.transform.localPosition = PhysicsHand.ModelRot * new Vector3(-0.06f, 0.045f, -0.14f); // au-dessus de l'avant-bras gauche
            var w = root.AddComponent<WristDisplay>();
            w._panel = root.transform;

            var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            DestroyImmediate(bg.GetComponent<Collider>());
            bg.transform.SetParent(root.transform, false);
            bg.transform.localPosition = new Vector3(0.02f, 0f, 0.002f);
            bg.transform.localScale = new Vector3(0.27f, 0.072f, 1f);
            bg.GetComponent<Renderer>().sharedMaterial = Mats.Transparent(new Color(0.05f, 0.06f, 0.1f, 0.75f));
            w._bgGo = bg;

            w._text = MakeText(root.transform, "Text", 0.0022f, Color.white, TextAnchor.MiddleLeft);
            w._text.transform.localPosition = new Vector3(-0.083f, 0f, 0f);

            var pv = new GameObject("Preview");
            pv.transform.SetParent(root.transform, false);
            pv.transform.localPosition = new Vector3(-0.1f, 0f, -0.012f);
            pv.transform.localScale = Vector3.one * 0.026f;
            w._preview = pv.AddComponent<MeshFilter>();
            var mr = pv.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mats.Voxel(TextureAtlas.Build());
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return w;
        }

        void LateUpdate()
        {
            var rig = VRRig.Instance;
            if (rig == null) return;
            bool show = Settings.ShowWrist;
            if (_bgGo.activeSelf != show) { _bgGo.SetActive(show); _text.gameObject.SetActive(show); _preview.gameObject.SetActive(show); }
            if (!show) return;
            // Le panneau se tourne vers les yeux
            var toEye = rig.Head.position - _panel.position;
            if (toEye.sqrMagnitude > 0.0001f) _panel.rotation = Quaternion.LookRotation(-toEye.normalized, Vector3.up);

            var b = Sandbox.SelectedBlock;
            var cur = Inventory.Current;
            bool blockSel = cur.Type == EntryType.Block;
            if (_preview.gameObject.activeSelf != blockSel) _preview.gameObject.SetActive(blockSel);
            if (b != _shown) { _shown = b; _preview.sharedMesh = BlockMesh.Get(b); }
            _preview.transform.localRotation = Quaternion.Euler(20f, Time.time * 60f, 0f);

            var sb = Sandbox.Instance;
            string txt = "Main : " + cur.Name + "  (" + (Inventory.Selected + 1) + "/9)  [B]\n" +
                         "Créer : " + (sb != null ? sb.SpawnName : "-") + "   [Y] [X]\n" +
                         "Vie " + Mathf.CeilToInt(rig.Health) + "   Armure " + Mathf.RoundToInt(Inventory.ArmorPoints) + "   Vaincus " + (sb != null ? sb.Kills : 0) + "   [Menu] [Inv: clic droit]";
            if (TowerCourse.Instance != null && TowerCourse.Instance.Nearest != null)
            {
                var tc = TowerCourse.Instance.Nearest;
                txt += "\n" + tc.Name + " : " + Mathf.Min(TowerCourse.PlayerHeight, tc.Height) + " / " + tc.Height + "   record " + tc.Best;
            }
            if (Settings.ShowFps) txt += "    " + Mathf.RoundToInt(UI.FpsCounter.Fps) + " i/s";
            if (Settings.Invincible) txt += "  (invincible)";
            if (txt != _last) { _last = txt; _text.text = txt; }
        }
    }
}
