using UnityEngine;

namespace BlockForge.Items
{
    public enum ItemKind { Sword, Axe, Pickaxe, Shovel, Hammer, Spear, Blaster, Tnt, Crate, Ball, Bow, Torch, Count }

    /// <summary>Fabrique des objets en cubes (style Minecraft), entièrement physiques.</summary>
    public static class ItemFactory
    {
        static readonly Color Wood = new Color(0.45f, 0.3f, 0.16f);
        static readonly Color Iron = new Color(0.78f, 0.8f, 0.84f);
        static readonly Color Diamond = new Color(0.35f, 0.9f, 0.9f);
        static readonly Color Gold = new Color(0.98f, 0.8f, 0.25f);

        public static string Name(ItemKind k)
        {
            switch (k)
            {
                case ItemKind.Sword: return "Épée";
                case ItemKind.Axe: return "Hache";
                case ItemKind.Pickaxe: return "Pioche";
                case ItemKind.Shovel: return "Pelle";
                case ItemKind.Hammer: return "Masse";
                case ItemKind.Spear: return "Lance";
                case ItemKind.Blaster: return "Lance-pierres";
                case ItemKind.Tnt: return "TNT";
                case ItemKind.Crate: return "Caisse";
                case ItemKind.Ball: return "Ballon";
                case ItemKind.Bow: return "Arc";
                case ItemKind.Torch: return "Torche";
                default: return k.ToString();
            }
        }

        public static GameObject Spawn(ItemKind kind, Vector3 pos, Quaternion rot)
        {
            var root = new GameObject(Name(kind));
            root.layer = Layers.Props;
            root.transform.SetPositionAndRotation(pos, rot);
            var rb = root.AddComponent<Rigidbody>();
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.maxAngularVelocity = 40f;
            var g = root.AddComponent<Grabbable>();
            g.DisplayName = Name(kind);
            ImpactDealer d = null;

            switch (kind)
            {
                case ItemKind.Sword:
                {
                    Part(root, new Vector3(0, 0, 0), new Vector3(0.035f, 0.035f, 0.17f), Wood);
                    Part(root, new Vector3(0, 0, -0.1f), new Vector3(0.05f, 0.05f, 0.04f), Diamond * 0.8f);
                    // Tranchants tournés vers l'avant et l'arrière de la main (axe Y), garde dans le même plan
                    Part(root, new Vector3(0, 0, 0.1f), new Vector3(0.04f, 0.2f, 0.04f), Gold);
                    var blade = Part(root, new Vector3(0, 0, 0.52f), new Vector3(0.016f, 0.065f, 0.8f), Diamond, 0.8f, 0.3f);
                    Part(root, new Vector3(0, 0, 0.95f), new Vector3(0.014f, 0.035f, 0.08f), Diamond, 0.8f, 0.3f);
                    rb.mass = 1.3f;
                    g.SetGrip(Vector3.zero, Vector3.zero);
                    g.SetShaft(-0.05f, 0.04f);
                    d = Dealer(root, 9f, 1.2f, true, ToolKind.None);
                    d.Sharp.Add(blade.GetComponent<Collider>());
                    var imp = root.AddComponent<Impaler>(); imp.Blade = blade.GetComponent<Collider>(); imp.Length = 0.8f;
                    break;
                }
                case ItemKind.Axe:
                {
                    Part(root, new Vector3(0, 0, 0.25f), new Vector3(0.04f, 0.04f, 0.75f), Wood);
                    // Tranchant vers l'avant de la main (-Y local de la poignée)
                    var head = Part(root, new Vector3(0, -0.08f, 0.55f), new Vector3(0.035f, 0.2f, 0.16f), Iron, 0.7f, 0.4f);
                    Part(root, new Vector3(0, 0.035f, 0.55f), new Vector3(0.05f, 0.05f, 0.08f), Iron * 0.8f);
                    rb.mass = 2f;
                    g.SetGrip(Vector3.zero, Vector3.zero);
                    g.SetShaft(-0.1f, 0.42f);
                    d = Dealer(root, 8.5f, 1.6f, true, ToolKind.Axe);
                    d.Sharp.Add(head.GetComponent<Collider>());
                    break;
                }
                case ItemKind.Pickaxe:
                {
                    Part(root, new Vector3(0, 0, 0.25f), new Vector3(0.04f, 0.04f, 0.75f), Wood);
                    Part(root, new Vector3(0, 0, 0.6f), new Vector3(0.05f, 0.5f, 0.05f), Diamond, 0.7f, 0.3f);
                    Part(root, new Vector3(0, 0.27f, 0.58f), new Vector3(0.04f, 0.06f, 0.06f), Diamond, 0.7f, 0.3f);
                    Part(root, new Vector3(0, -0.27f, 0.58f), new Vector3(0.04f, 0.06f, 0.06f), Diamond, 0.7f, 0.3f);
                    rb.mass = 2f;
                    g.SetGrip(Vector3.zero, Vector3.zero);
                    g.SetShaft(-0.1f, 0.45f);
                    d = Dealer(root, 6f, 1.7f, true, ToolKind.Pickaxe);
                    break;
                }
                case ItemKind.Shovel:
                {
                    Part(root, new Vector3(0, 0, 0.3f), new Vector3(0.04f, 0.04f, 0.8f), Wood);
                    Part(root, new Vector3(0, 0, 0.78f), new Vector3(0.2f, 0.03f, 0.24f), Iron, 0.7f, 0.4f);
                    rb.mass = 1.8f;
                    g.SetGrip(Vector3.zero, Vector3.zero);
                    g.SetShaft(-0.08f, 0.6f);
                    d = Dealer(root, 5f, 1.6f, true, ToolKind.Shovel);
                    break;
                }
                case ItemKind.Hammer:
                {
                    Part(root, new Vector3(0, 0, 0.3f), new Vector3(0.045f, 0.045f, 0.85f), Wood);
                    Part(root, new Vector3(0, 0, 0.72f), new Vector3(0.24f, 0.24f, 0.3f), Iron * 0.85f, 0.6f, 0.5f);
                    Part(root, new Vector3(0, 0, -0.12f), new Vector3(0.06f, 0.06f, 0.05f), Iron);
                    rb.mass = 5f;
                    g.SetGrip(Vector3.zero, Vector3.zero);
                    g.SetShaft(-0.08f, 0.5f);
                    d = Dealer(root, 13f, 2.6f, true, ToolKind.None);
                    break;
                }
                case ItemKind.Spear:
                {
                    Part(root, new Vector3(0, 0, 0.45f), new Vector3(0.035f, 0.035f, 1.8f), Wood);
                    var tip = Part(root, new Vector3(0, 0, 1.45f), new Vector3(0.02f, 0.07f, 0.22f), Iron, 0.8f, 0.4f);
                    rb.mass = 1.8f;
                    g.SetGrip(new Vector3(0, 0, -0.1f), Vector3.zero);
                    g.SetShaft(-0.4f, 1.2f);
                    d = Dealer(root, 11f, 0.9f, true, ToolKind.None);
                    d.Sharp.Add(tip.GetComponent<Collider>());
                    var imp2 = root.AddComponent<Impaler>(); imp2.Blade = tip.GetComponent<Collider>(); imp2.Length = 0.9f; imp2.MinSpeed = 1.8f;
                    break;
                }
                case ItemKind.Blaster:
                {
                    Part(root, new Vector3(0, -0.05f, -0.01f), new Vector3(0.04f, 0.11f, 0.05f), new Color(0.25f, 0.25f, 0.28f));
                    Part(root, new Vector3(0, 0.03f, 0.08f), new Vector3(0.06f, 0.06f, 0.26f), new Color(0.3f, 0.55f, 0.85f), 0.5f, 0.3f);
                    Part(root, new Vector3(0, 0.03f, 0.22f), new Vector3(0.045f, 0.045f, 0.05f), new Color(0.15f, 0.15f, 0.15f));
                    rb.mass = 1.2f;
                    // Tenu comme un pistolet : le manche traverse le poing, le canon pointe vers l'avant de la main
                    g.SetGrip(new Vector3(0, -0.05f, -0.01f), Quaternion.LookRotation(Vector3.up, Vector3.back));
                    d = Dealer(root, 3f, 0.6f, true, ToolKind.None);
                    root.AddComponent<Blaster>();
                    break;
                }
                case ItemKind.Tnt:
                {
                    Part(root, Vector3.zero, new Vector3(0.36f, 0.36f, 0.36f), new Color(0.85f, 0.2f, 0.15f));
                    var band = Part(root, Vector3.zero, new Vector3(0.37f, 0.14f, 0.37f), new Color(0.95f, 0.95f, 0.92f));
                    Object.DestroyImmediate(band.GetComponent<Collider>());
                    var fuse = Part(root, new Vector3(0, 0.22f, 0), new Vector3(0.03f, 0.08f, 0.03f), new Color(0.2f, 0.2f, 0.2f));
                    Object.DestroyImmediate(fuse.GetComponent<Collider>());
                    rb.mass = 3f;
                    root.AddComponent<TntItem>();
                    break;
                }
                case ItemKind.Crate:
                {
                    Part(root, Vector3.zero, new Vector3(0.6f, 0.6f, 0.6f), new Color(0.7f, 0.52f, 0.3f));
                    foreach (var s in new[] { -1f, 1f })
                    {
                        var e = Part(root, new Vector3(0, 0, s * 0.301f), new Vector3(0.62f, 0.1f, 0.01f), new Color(0.45f, 0.3f, 0.16f));
                        Object.DestroyImmediate(e.GetComponent<Collider>());
                    }
                    rb.mass = 8f;
                    d = Dealer(root, 3f, 0.8f, false, ToolKind.None);
                    break;
                }
                case ItemKind.Ball:
                {
                    var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    s.transform.SetParent(root.transform, false);
                    s.transform.localScale = Vector3.one * 0.35f;
                    s.layer = Layers.Props;
                    s.GetComponent<Renderer>().sharedMaterial = Mats.Lit(new Color(0.95f, 0.35f, 0.2f), 0.6f);
                    s.GetComponent<Collider>().sharedMaterial = new PhysicsMaterial("Bouncy")
                    {
                        bounciness = 0.8f, dynamicFriction = 0.4f, staticFriction = 0.5f, bounceCombine = PhysicsMaterialCombine.Maximum
                    };
                    rb.mass = 0.45f;
                    d = Dealer(root, 1.5f, 0.3f, false, ToolKind.None);
                    break;
                }
                case ItemKind.Bow:
                {
                    var wood = new Color(0.5f, 0.33f, 0.18f);
                    Part(root, Vector3.zero, new Vector3(0.04f, 0.14f, 0.045f), new Color(0.3f, 0.2f, 0.12f));
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Part(root, new Vector3(0, s * 0.17f, -0.03f), new Vector3(0.03f, 0.22f, 0.03f), wood).transform.localRotation = Quaternion.Euler(-s * 12f, 0, 0);
                        Part(root, new Vector3(0, s * 0.38f, -0.09f), new Vector3(0.026f, 0.24f, 0.026f), wood).transform.localRotation = Quaternion.Euler(-s * 25f, 0, 0);
                        Part(root, new Vector3(0, s * 0.51f, -0.13f), new Vector3(0.03f, 0.04f, 0.03f), Gold);
                    }
                    rb.mass = 0.9f;
                    // Arc tenu verticalement : le poing serre la poignée (axe du poing = haut de l'arc).
                    // Sur la poignée Touch, +Y pointe vers le poignet (donc vers le tireur) : le sens de tir +Z de l'arc
                    // est donc -Y de la main, et la corde est du côté du joueur.
                    g.SetGrip(Vector3.zero, Quaternion.LookRotation(Vector3.up, Vector3.back));
                    root.AddComponent<Bow>();
                    break;
                }
                case ItemKind.Torch:
                {
                    Part(root, new Vector3(0, 0, 0.05f), new Vector3(0.035f, 0.035f, 0.42f), new Color(0.45f, 0.3f, 0.16f));
                    var flame = Part(root, new Vector3(0, 0, 0.29f), new Vector3(0.06f, 0.06f, 0.07f), new Color(1f, 0.75f, 0.2f));
                    flame.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(new Color(1f, 0.8f, 0.3f));
                    rb.mass = 0.5f;
                    g.SetGrip(Vector3.zero, Vector3.zero);
                    g.SetShaft(-0.15f, 0.18f);
                    d = Dealer(root, 3f, 0.6f, false, ToolKind.None);
                    TorchLight.Attach(root, new Vector3(0, 0, 0.36f));
                    break;
                }
            }
            if (d != null) d.MinSpeed = 1.8f;
            Sandbox.Register(root);
            return root;
        }

        static GameObject Part(GameObject root, Vector3 pos, Vector3 size, Color c, float smooth = 0.2f, float metal = 0f)
        {
            var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            p.layer = Layers.Props;
            p.transform.SetParent(root.transform, false);
            p.transform.localPosition = pos;
            p.transform.localScale = size;
            c.a = 1f;
            p.GetComponent<Renderer>().sharedMaterial = Mats.Lit(c, smooth, metal);
            return p;
        }

        static ImpactDealer Dealer(GameObject root, float dmg, float mining, bool metal, ToolKind tool)
        {
            var d = root.AddComponent<ImpactDealer>();
            d.DamagePerSpeed = dmg;
            d.MiningPerSpeed = mining;
            d.Metal = metal;
            d.Tool = tool;
            return d;
        }
    }
}
