using UnityEngine;

namespace BlockForge.Items
{
    public enum ItemKind { Sword, Axe, Pickaxe, Shovel, Hammer, Spear, Blaster, Tnt, Crate, Ball, Bow, Torch,
        Dagger, Katana, BattleAxe, Mace, Halberd, Scythe, Shield, ThrowingKnife, Watermelon, Pumpkin, Barrel, Lantern, Chair,
        Apple, Pear, Banana, Orange, Grapes, Carrot, Potato, Tomato, Bread,
        Pistol, Revolver, Smg, Rifle, Shotgun, Sniper,
        // Doubles réalistes (même ordre que RealArms.Bases)
        RSword, RAxe, RPickaxe, RShovel, RHammer, RSpear, RSlingshot, RBow, RTorch, RDagger, RKatana, RBattleAxe, RMace, RHalberd,
        RScythe, RShield, RThrowingKnife, RPistol, RRevolver, RSmg, RRifle, RShotgun, RSniper,
        // v0.29 : gadgets et poissons (ajoutés après les doubles réalistes)
        Grapple, FishingRod, Boomerang, FireworkLauncher, Cod, Salmon, TropicalFish, Pufferfish, Count }

    /// <summary>Fabrique des objets en cubes (style Minecraft), entièrement physiques.</summary>
    public static class ItemFactory
    {
        static readonly Color Wood = new Color(0.45f, 0.3f, 0.16f);
        static readonly Color Iron = new Color(0.78f, 0.8f, 0.84f);
        static readonly Color Diamond = new Color(0.35f, 0.9f, 0.9f);
        static readonly Color Gold = new Color(0.98f, 0.8f, 0.25f);

        public const ItemKind FirstReal = ItemKind.RSword;
        /// <summary>Vrai pendant la fabrication d'un aperçu de menu (l'objet n'est pas compté dans la scène).</summary>
        public static bool Previewing;

        /// <summary>Apparence seule d'un objet (sans physique), poignée à l'origine — pour les armes tenues par les PNJ.</summary>
        public static GameObject Visual(ItemKind kind, int layer, out GunSpec gun)
        {
            GameObject go;
            Previewing = true;
            try { go = Spawn(kind, new Vector3(0, -500f, 0), Quaternion.identity); }
            finally { Previewing = false; }
            var g = go.GetComponent<Gun>();
            gun = g != null ? g.Spec : null;
            Strip(go);
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            return go;
        }

        static void Strip(GameObject go)
        {
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null) Object.DestroyImmediate(mb);
            foreach (var j in go.GetComponentsInChildren<Joint>(true)) Object.DestroyImmediate(j);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
            foreach (var l in go.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l);
            foreach (var a in go.GetComponentsInChildren<AudioSource>(true)) Object.DestroyImmediate(a);
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) Object.DestroyImmediate(ps.gameObject);
            foreach (var lr in go.GetComponentsInChildren<LineRenderer>(true)) lr.enabled = false;
        }

        /// <summary>Miniature immobile d'un objet (pour les menus) : uniquement l'apparence, centrée et mise à l'échelle.</summary>
        public static GameObject Preview(ItemKind kind, Transform parent, float size, int layer)
        {
            GameObject go;
            Previewing = true;
            try { go = Spawn(kind, new Vector3(0, -500f, 0), Quaternion.identity); }
            finally { Previewing = false; }
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null) Object.DestroyImmediate(mb);
            foreach (var j in go.GetComponentsInChildren<Joint>(true)) Object.DestroyImmediate(j);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
            foreach (var l in go.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l);
            foreach (var a in go.GetComponentsInChildren<AudioSource>(true)) Object.DestroyImmediate(a);
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) Object.DestroyImmediate(ps.gameObject);
            foreach (var lr in go.GetComponentsInChildren<LineRenderer>(true)) lr.enabled = false;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            var holder = new GameObject("Aperçu " + Name(kind)).transform;
            holder.SetParent(parent, false);
            holder.gameObject.layer = layer;
            var bk = BaseOf(kind);
            bool gun = bk >= ItemKind.Pistol && bk <= ItemKind.Sniper || bk == ItemKind.Blaster;
            go.transform.SetParent(holder, false);
            go.transform.localPosition = Vector3.zero;
            // La longueur de l'objet (son axe Z) dans le plan de l'écran, en diagonale ; armes à feu de profil
            go.transform.localRotation = (gun ? Quaternion.identity : Quaternion.Euler(0, 0, 45f)) * Quaternion.Euler(0, 90f, 0);
            var bb = new Bounds(); bool has = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (!has) { bb = r.bounds; has = true; } else bb.Encapsulate(r.bounds);
            }
            if (has)
            {
                float big = Mathf.Max(bb.size.x, bb.size.y);
                go.transform.position += holder.position - bb.center;
                holder.localScale = Vector3.one * (size / Mathf.Max(0.01f, big));
            }
            return holder.gameObject;
        }
        public static bool IsReal(ItemKind k) => k >= FirstReal && k <= ItemKind.RSniper;
        public static bool IsFish(ItemKind k) => k >= ItemKind.Cod && k <= ItemKind.Pufferfish;
        public static ItemKind BaseOf(ItemKind k) => IsReal(k) ? RealArms.Bases[k - FirstReal] : k;

        public static string Name(ItemKind k)
        {
            if (IsReal(k)) return Name(BaseOf(k)) + " réaliste";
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
                case ItemKind.Dagger: return "Dague";
                case ItemKind.Katana: return "Katana";
                case ItemKind.BattleAxe: return "Hache de guerre";
                case ItemKind.Mace: return "Masse d'armes";
                case ItemKind.Halberd: return "Hallebarde";
                case ItemKind.Scythe: return "Faux";
                case ItemKind.Shield: return "Bouclier";
                case ItemKind.ThrowingKnife: return "Couteau de lancer";
                case ItemKind.Watermelon: return "Pastèque";
                case ItemKind.Pumpkin: return "Citrouille";
                case ItemKind.Barrel: return "Tonneau";
                case ItemKind.Lantern: return "Lanterne";
                case ItemKind.Chair: return "Chaise";
                case ItemKind.Apple: return "Pomme";
                case ItemKind.Pear: return "Poire";
                case ItemKind.Banana: return "Banane";
                case ItemKind.Orange: return "Orange";
                case ItemKind.Grapes: return "Raisin";
                case ItemKind.Carrot: return "Carotte";
                case ItemKind.Potato: return "Pomme de terre";
                case ItemKind.Tomato: return "Tomate";
                case ItemKind.Bread: return "Pain";
                case ItemKind.Pistol: return "Pistolet";
                case ItemKind.Revolver: return "Revolver";
                case ItemKind.Smg: return "Mitraillette";
                case ItemKind.Rifle: return "Fusil d'assaut";
                case ItemKind.Shotgun: return "Fusil à pompe";
                case ItemKind.Sniper: return "Fusil de précision";
                case ItemKind.Grapple: return "Grappin";
                case ItemKind.FishingRod: return "Canne à pêche";
                case ItemKind.Boomerang: return "Boomerang";
                case ItemKind.FireworkLauncher: return "Lance-feux d'artifice";
                case ItemKind.Cod: return "Morue";
                case ItemKind.Salmon: return "Saumon";
                case ItemKind.TropicalFish: return "Poisson tropical";
                case ItemKind.Pufferfish: return "Poisson-globe";
                default: return k.ToString();
            }
        }

        public static GameObject Spawn(ItemKind kind, Vector3 pos, Quaternion rot)
        {
            if (IsReal(kind))
            {
                var b = BaseOf(kind);
                var go = Spawn(b, pos, rot);
                go.name = Name(kind);
                var gr = go.GetComponent<Grabbable>(); if (gr != null) gr.DisplayName = Name(kind);
                RealArms.Dress(go, b);
                return go;
            }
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
                    rb.mass = 0.85f;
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
                    rb.mass = 1.15f;
                    g.SetGrip(Vector3.zero, Vector3.zero);
                    g.SetShaft(-0.1f, 0.42f);
                    d = Dealer(root, 8.5f, 1.6f, true, ToolKind.Axe);
                    d.Sharp.Add(head.GetComponent<Collider>());
                    var impA = root.AddComponent<Impaler>(); impA.AddEdge(head.GetComponent<Collider>(), Vector3.down, 0.14f, true); impA.MinSpeed = 2.4f;
                    break;
                }
                case ItemKind.Pickaxe:
                {
                    Part(root, new Vector3(0, 0, 0.25f), new Vector3(0.04f, 0.04f, 0.75f), Wood);
                    Part(root, new Vector3(0, 0, 0.6f), new Vector3(0.05f, 0.5f, 0.05f), Diamond, 0.7f, 0.3f);
                    var pkU = Part(root, new Vector3(0, 0.27f, 0.58f), new Vector3(0.04f, 0.06f, 0.06f), Diamond, 0.7f, 0.3f);
                    var pkD = Part(root, new Vector3(0, -0.27f, 0.58f), new Vector3(0.04f, 0.06f, 0.06f), Diamond, 0.7f, 0.3f);
                    rb.mass = 1.15f;
                    g.SetGrip(Vector3.zero, Vector3.zero);
                    g.SetShaft(-0.1f, 0.45f);
                    d = Dealer(root, 6f, 1.7f, true, ToolKind.Pickaxe);
                    var impP = root.AddComponent<Impaler>(); impP.AddEdge(pkU.GetComponent<Collider>(), Vector3.up, 0.12f, false); impP.AddEdge(pkD.GetComponent<Collider>(), Vector3.down, 0.12f, false); impP.MinSpeed = 2.4f;
                    break;
                }
                case ItemKind.Shovel:
                {
                    Part(root, new Vector3(0, 0, 0.3f), new Vector3(0.04f, 0.04f, 0.8f), Wood);
                    Part(root, new Vector3(0, 0, 0.78f), new Vector3(0.2f, 0.03f, 0.24f), Iron, 0.7f, 0.4f);
                    rb.mass = 1f;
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
                    rb.mass = 2.6f;
                    g.SetGrip(Vector3.zero, Vector3.zero);
                    g.SetShaft(-0.08f, 0.5f);
                    d = Dealer(root, 13f, 2.6f, true, ToolKind.None);
                    break;
                }
                case ItemKind.Spear:
                {
                    Part(root, new Vector3(0, 0, 0.45f), new Vector3(0.035f, 0.035f, 1.8f), Wood);
                    var tip = Part(root, new Vector3(0, 0, 1.45f), new Vector3(0.02f, 0.07f, 0.22f), Iron, 0.8f, 0.4f);
                    rb.mass = 1.1f;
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
                case ItemKind.Dagger:
                {
                    var leather = new Color(0.32f, 0.2f, 0.12f);
                    Part(root, Vector3.zero, new Vector3(0.03f, 0.032f, 0.12f), leather);
                    Part(root, new Vector3(0, 0, -0.07f), new Vector3(0.04f, 0.04f, 0.025f), Gold);
                    Part(root, new Vector3(0, 0, 0.07f), new Vector3(0.03f, 0.1f, 0.025f), Gold);
                    var blade = Part(root, new Vector3(0, 0, 0.21f), new Vector3(0.012f, 0.042f, 0.26f), Iron, 0.85f, 0.6f);
                    Part(root, new Vector3(0, 0, 0.36f), new Vector3(0.01f, 0.022f, 0.05f), Iron, 0.85f, 0.6f);
                    rb.mass = 0.35f;
                    g.SetGrip(Vector3.zero, Vector3.zero);
                    g.SetShaft(-0.04f, 0.03f);
                    d = Dealer(root, 7.5f, 0.8f, true, ToolKind.None);
                    d.Sharp.Add(blade.GetComponent<Collider>());
                    var imp = root.AddComponent<Impaler>(); imp.Blade = blade.GetComponent<Collider>(); imp.Length = 0.28f; imp.MinSpeed = 2f;
                    break;
                }
                case ItemKind.Katana:
                {
                    var dark = new Color(0.12f, 0.1f, 0.12f);
                    Part(root, new Vector3(0, 0, -0.03f), new Vector3(0.03f, 0.036f, 0.28f), dark);
                    Part(root, new Vector3(0, 0, 0.12f), new Vector3(0.075f, 0.08f, 0.012f), Gold * 0.8f, 0.6f, 0.6f);
                    var b1 = Part(root, new Vector3(0, 0, 0.32f), new Vector3(0.009f, 0.036f, 0.38f), new Color(0.88f, 0.9f, 0.94f), 0.9f, 0.7f);
                    var b2 = Part(root, new Vector3(0, 0.012f, 0.68f), new Vector3(0.009f, 0.034f, 0.36f), new Color(0.88f, 0.9f, 0.94f), 0.9f, 0.7f);
                    b2.transform.localRotation = Quaternion.Euler(-3.5f, 0, 0); // légère courbure
                    var b3 = Part(root, new Vector3(0, 0.03f, 0.9f), new Vector3(0.008f, 0.022f, 0.1f), new Color(0.88f, 0.9f, 0.94f), 0.9f, 0.7f);
                    b3.transform.localRotation = Quaternion.Euler(-8f, 0, 0);
                    rb.mass = 0.8f;
                    g.SetGrip(Vector3.zero, Vector3.zero);
                    g.SetShaft(-0.14f, 0.08f);
                    d = Dealer(root, 10.5f, 1f, true, ToolKind.None);
                    d.Sharp.Add(b1.GetComponent<Collider>()); d.Sharp.Add(b2.GetComponent<Collider>()); d.Sharp.Add(b3.GetComponent<Collider>());
                    var impK = root.AddComponent<Impaler>(); impK.Blade = b3.GetComponent<Collider>(); impK.Length = 0.75f; impK.MinSpeed = 2f;
                    impK.AddEdge(b2.GetComponent<Collider>(), Vector3.forward, 0.6f, false);
                    break;
                }
                case ItemKind.BattleAxe:
                {
                    Part(root, new Vector3(0, 0, 0.3f), new Vector3(0.042f, 0.042f, 0.95f), Wood * 0.8f);
                    var h1 = Part(root, new Vector3(0, -0.1f, 0.68f), new Vector3(0.03f, 0.17f, 0.26f), Iron, 0.75f, 0.5f);
                    var h2 = Part(root, new Vector3(0, 0.1f, 0.68f), new Vector3(0.03f, 0.17f, 0.26f), Iron, 0.75f, 0.5f);
                    Part(root, new Vector3(0, 0, 0.68f), new Vector3(0.06f, 0.06f, 0.12f), Iron * 0.7f);
                    rb.mass = 1.6f;
                    g.SetGrip(Vector3.zero, Vector3.zero);
                    g.SetShaft(-0.12f, 0.5f);
                    d = Dealer(root, 11.5f, 1.8f, true, ToolKind.Axe);
                    d.Sharp.Add(h1.GetComponent<Collider>()); d.Sharp.Add(h2.GetComponent<Collider>());
                    var impB = root.AddComponent<Impaler>(); impB.AddEdge(h1.GetComponent<Collider>(), Vector3.down, 0.16f, true); impB.AddEdge(h2.GetComponent<Collider>(), Vector3.up, 0.16f, true); impB.MinSpeed = 2.4f;
                    break;
                }
                case ItemKind.Mace:
                {
                    Part(root, new Vector3(0, 0, 0.18f), new Vector3(0.04f, 0.04f, 0.6f), Wood * 0.7f);
                    Part(root, new Vector3(0, 0, 0.55f), new Vector3(0.13f, 0.13f, 0.15f), Iron * 0.75f, 0.6f, 0.6f);
                    foreach (var o in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right })
                    {
                        var sp = Part(root, new Vector3(0, 0, 0.55f) + o * 0.08f, new Vector3(0.035f, 0.035f, 0.035f), Iron, 0.8f, 0.7f);
                        sp.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
                    }
                    Part(root, new Vector3(0, 0, 0.65f), new Vector3(0.035f, 0.035f, 0.05f), Iron, 0.8f, 0.7f);
                    rb.mass = 1.5f;
                    g.SetGrip(Vector3.zero, Vector3.zero);
                    g.SetShaft(-0.08f, 0.3f);
                    d = Dealer(root, 12.5f, 1.4f, true, ToolKind.None);
                    break;
                }
                case ItemKind.Halberd:
                {
                    Part(root, new Vector3(0, 0, 0.55f), new Vector3(0.036f, 0.036f, 1.9f), Wood);
                    var blade = Part(root, new Vector3(0, -0.11f, 1.3f), new Vector3(0.025f, 0.2f, 0.28f), Iron, 0.75f, 0.5f);
                    Part(root, new Vector3(0, 0.07f, 1.32f), new Vector3(0.025f, 0.12f, 0.05f), Iron * 0.85f);
                    var tip = Part(root, new Vector3(0, 0, 1.6f), new Vector3(0.02f, 0.05f, 0.22f), Iron, 0.8f, 0.5f);
                    rb.mass = 1.6f;
                    g.SetGrip(new Vector3(0, 0, -0.1f), Vector3.zero);
                    g.SetShaft(-0.35f, 1.1f);
                    d = Dealer(root, 12f, 1f, true, ToolKind.Axe);
                    d.Sharp.Add(blade.GetComponent<Collider>()); d.Sharp.Add(tip.GetComponent<Collider>());
                    var imp = root.AddComponent<Impaler>(); imp.Blade = tip.GetComponent<Collider>(); imp.Length = 0.6f; imp.MinSpeed = 2f;
                    imp.AddEdge(blade.GetComponent<Collider>(), Vector3.down, 0.16f, true);
                    break;
                }
                case ItemKind.Scythe:
                {
                    Part(root, new Vector3(0, 0, 0.45f), new Vector3(0.034f, 0.034f, 1.55f), Wood * 0.85f);
                    Part(root, new Vector3(0, -0.07f, 0.35f), new Vector3(0.03f, 0.12f, 0.03f), Wood * 0.85f); // poignée de côté
                    var b1 = Part(root, new Vector3(0, -0.3f, 1.2f), new Vector3(0.012f, 0.55f, 0.07f), new Color(0.75f, 0.77f, 0.8f), 0.85f, 0.6f);
                    var b2 = Part(root, new Vector3(0, -0.66f, 1.15f), new Vector3(0.012f, 0.22f, 0.05f), new Color(0.75f, 0.77f, 0.8f), 0.85f, 0.6f);
                    b2.transform.localRotation = Quaternion.Euler(-18f, 0, 0);
                    rb.mass = 1.3f;
                    g.SetGrip(Vector3.zero, Vector3.zero);
                    g.SetShaft(-0.25f, 0.9f);
                    d = Dealer(root, 11f, 0.8f, true, ToolKind.None);
                    d.BladeAxis = Vector3.down; // la lame part sur le côté du manche
                    d.Sharp.Add(b1.GetComponent<Collider>()); d.Sharp.Add(b2.GetComponent<Collider>());
                    var impS = root.AddComponent<Impaler>(); impS.AddEdge(b2.GetComponent<Collider>(), Vector3.down, 0.3f, false); impS.AddEdge(b1.GetComponent<Collider>(), Vector3.back, 0.08f, true); impS.MinSpeed = 2.2f;
                    break;
                }
                case ItemKind.Shield:
                {
                    // Tenu par la poignée : la face du bouclier regarde vers l'avant de la main
                    Part(root, Vector3.zero, new Vector3(0.03f, 0.03f, 0.13f), Wood * 0.6f);
                    var board = Part(root, new Vector3(0, -0.06f, 0.04f), new Vector3(0.5f, 0.04f, 0.62f), new Color(0.55f, 0.15f, 0.12f));
                    foreach (var z in new[] { -0.26f, 0.34f }) Object.DestroyImmediate(Part(root, new Vector3(0, -0.063f, z), new Vector3(0.52f, 0.045f, 0.035f), Iron * 0.8f).GetComponent<Collider>());
                    foreach (var x in new[] { -0.24f, 0.24f }) Object.DestroyImmediate(Part(root, new Vector3(x, -0.063f, 0.04f), new Vector3(0.035f, 0.045f, 0.64f), Iron * 0.8f).GetComponent<Collider>());
                    Part(root, new Vector3(0, -0.09f, 0.04f), new Vector3(0.12f, 0.03f, 0.12f), Gold, 0.7f, 0.6f);
                    rb.mass = 1.4f;
                    g.SetGrip(Vector3.zero, Vector3.zero);
                    d = Dealer(root, 4f, 0.5f, false, ToolKind.None);
                    break;
                }
                case ItemKind.ThrowingKnife:
                {
                    Part(root, Vector3.zero, new Vector3(0.022f, 0.026f, 0.09f), new Color(0.15f, 0.15f, 0.17f));
                    var blade = Part(root, new Vector3(0, 0, 0.11f), new Vector3(0.008f, 0.03f, 0.14f), Iron, 0.9f, 0.6f);
                    rb.mass = 0.18f;
                    g.SetGrip(Vector3.zero, Vector3.zero);
                    d = Dealer(root, 8f, 0.4f, true, ToolKind.None);
                    d.Sharp.Add(blade.GetComponent<Collider>());
                    var imp = root.AddComponent<Impaler>(); imp.Blade = blade.GetComponent<Collider>(); imp.Length = 0.16f; imp.MinSpeed = 3f;
                    break;
                }
                case ItemKind.Watermelon:
                {
                    Part(root, Vector3.zero, new Vector3(0.3f, 0.28f, 0.4f), new Color(0.2f, 0.55f, 0.18f));
                    foreach (var x in new[] { -0.09f, 0f, 0.09f })
                        Object.DestroyImmediate(Part(root, new Vector3(x, 0.001f, 0), new Vector3(0.035f, 0.285f, 0.405f), new Color(0.1f, 0.35f, 0.1f)).GetComponent<Collider>());
                    rb.mass = 3f;
                    var sl = root.AddComponent<Sliceable>(); sl.Inside = new Color(0.92f, 0.2f, 0.25f); sl.MinVolume = 0.0003f; sl.Bleeds = false;
                    var wf = root.AddComponent<Food>(); wf.Nutrition = 40f; wf.Bites = 8; wf.Crunchy = true; wf.Inside = sl.Inside;
                    break;
                }
                case ItemKind.Pumpkin:
                {
                    Part(root, Vector3.zero, new Vector3(0.38f, 0.32f, 0.38f), new Color(0.95f, 0.55f, 0.1f));
                    Object.DestroyImmediate(Part(root, new Vector3(0, 0.19f, 0), new Vector3(0.05f, 0.08f, 0.05f), new Color(0.35f, 0.5f, 0.15f)).GetComponent<Collider>());
                    rb.mass = 3.5f;
                    var sl = root.AddComponent<Sliceable>(); sl.Inside = new Color(1f, 0.7f, 0.25f); sl.Bleeds = false; sl.MinVolume = 0.0003f;
                    break;
                }
                case ItemKind.Barrel:
                {
                    var oak = new Color(0.55f, 0.36f, 0.18f);
                    Part(root, Vector3.zero, new Vector3(0.5f, 0.7f, 0.5f), oak);
                    foreach (var y in new[] { -0.24f, 0.24f })
                        Object.DestroyImmediate(Part(root, new Vector3(0, y, 0), new Vector3(0.52f, 0.05f, 0.52f), new Color(0.3f, 0.3f, 0.32f), 0.5f, 0.6f).GetComponent<Collider>());
                    rb.mass = 9f;
                    var sl = root.AddComponent<Sliceable>(); sl.Inside = new Color(0.75f, 0.58f, 0.35f); sl.Bleeds = false;
                    break;
                }
                case ItemKind.Lantern:
                {
                    var iron = new Color(0.25f, 0.25f, 0.27f);
                    Part(root, Vector3.zero, new Vector3(0.16f, 0.2f, 0.16f), iron, 0.4f, 0.6f);
                    var glow = Part(root, Vector3.zero, new Vector3(0.12f, 0.15f, 0.12f), Color.white);
                    glow.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(new Color(1f, 0.85f, 0.45f));
                    Object.DestroyImmediate(glow.GetComponent<Collider>());
                    Part(root, new Vector3(0, 0.15f, 0), new Vector3(0.03f, 0.08f, 0.03f), iron);
                    rb.mass = 0.6f;
                    g.SetGrip(new Vector3(0, 0.17f, 0), Quaternion.Euler(-90f, 0, 0));
                    TorchLight.Attach(root, Vector3.zero);
                    break;
                }
                case ItemKind.Chair:
                {
                    var oak = new Color(0.6f, 0.42f, 0.24f);
                    Part(root, new Vector3(0, 0.22f, 0), new Vector3(0.42f, 0.05f, 0.42f), oak);
                    foreach (var x in new[] { -0.18f, 0.18f }) foreach (var z in new[] { -0.18f, 0.18f })
                        Part(root, new Vector3(x, 0, z), new Vector3(0.05f, 0.42f, 0.05f), oak * 0.85f);
                    Part(root, new Vector3(0, 0.5f, -0.19f), new Vector3(0.42f, 0.5f, 0.04f), oak);
                    rb.mass = 4f;
                    var sl = root.AddComponent<Sliceable>(); sl.Inside = new Color(0.8f, 0.62f, 0.4f); sl.Bleeds = false;
                    d = Dealer(root, 3f, 0.4f, false, ToolKind.None);
                    break;
                }
                case ItemKind.Grapple:
                {
                    var dark = new Color(0.2f, 0.2f, 0.22f);
                    Part(root, new Vector3(0, -0.05f, -0.01f), new Vector3(0.04f, 0.11f, 0.05f), new Color(0.35f, 0.22f, 0.12f));
                    Part(root, new Vector3(0, 0.03f, 0.1f), new Vector3(0.07f, 0.07f, 0.3f), dark, 0.6f, 0.6f);
                    Part(root, new Vector3(0, 0.03f, 0.06f), new Vector3(0.09f, 0.09f, 0.08f), new Color(0.75f, 0.2f, 0.15f), 0.5f, 0.3f);
                    var hook = new GameObject("Crochet"); hook.transform.SetParent(root.transform, false);
                    hook.transform.localPosition = new Vector3(0, 0.03f, 0.28f);
                    NoCol(Part(hook, Vector3.zero, new Vector3(0.02f, 0.02f, 0.08f), Iron, 0.8f, 0.8f));
                    for (int k = 0; k < 3; k++)
                    {
                        var prong = NoCol(Part(hook, Vector3.zero, new Vector3(0.012f, 0.05f, 0.012f), Iron, 0.8f, 0.8f));
                        prong.transform.localRotation = Quaternion.Euler(0, 0, k * 120f) * Quaternion.Euler(-35f, 0, 0);
                        prong.transform.localPosition = prong.transform.localRotation * new Vector3(0, 0.02f, 0) + new Vector3(0, 0, 0.03f);
                    }
                    rb.mass = 1.3f;
                    g.SetGrip(new Vector3(0, -0.05f, -0.01f), Quaternion.LookRotation(Vector3.up, Vector3.back));
                    d = Dealer(root, 3f, 0.5f, true, ToolKind.None);
                    root.AddComponent<GrapplingHook>();
                    break;
                }
                case ItemKind.FishingRod:
                {
                    Part(root, new Vector3(0, 0, 0.0f), new Vector3(0.035f, 0.035f, 0.3f), new Color(0.2f, 0.15f, 0.1f), 0.3f);
                    Part(root, new Vector3(0, 0, 0.8f), new Vector3(0.018f, 0.018f, 1.5f), new Color(0.55f, 0.4f, 0.22f), 0.5f);
                    NoCol(Part(root, new Vector3(0, -0.045f, 0.08f), new Vector3(0.03f, 0.06f, 0.06f), new Color(0.6f, 0.62f, 0.65f), 0.7f, 0.7f));
                    NoCol(Part(root, new Vector3(0.025f, -0.045f, 0.08f), new Vector3(0.012f, 0.012f, 0.04f), new Color(0.15f, 0.15f, 0.15f)));
                    rb.mass = 0.6f;
                    g.SetGrip(Vector3.zero, Vector3.zero);
                    g.SetShaft(-0.12f, 0.12f, false);
                    root.AddComponent<FishingRod>();
                    break;
                }
                case ItemKind.Boomerang:
                {
                    var c = new Color(0.75f, 0.45f, 0.2f);
                    var a = Part(root, new Vector3(0.11f, 0, 0.06f), new Vector3(0.26f, 0.018f, 0.06f), c, 0.5f);
                    a.transform.localRotation = Quaternion.Euler(0, -30f, 0);
                    var b2 = Part(root, new Vector3(-0.11f, 0, 0.06f), new Vector3(0.26f, 0.018f, 0.06f), c, 0.5f);
                    b2.transform.localRotation = Quaternion.Euler(0, 30f, 0);
                    NoCol(Part(root, new Vector3(0, 0.01f, 0.12f), new Vector3(0.06f, 0.004f, 0.06f), new Color(0.15f, 0.45f, 0.75f)));
                    rb.mass = 0.3f;
                    g.SetGrip(new Vector3(0.2f, 0, 0.0f), Quaternion.Euler(0, 0, 90f));
                    d = Dealer(root, 4f, 0.5f, false, ToolKind.None);
                    root.AddComponent<Boomerang>();
                    break;
                }
                case ItemKind.FireworkLauncher:
                {
                    Part(root, new Vector3(0, -0.05f, -0.01f), new Vector3(0.04f, 0.11f, 0.05f), new Color(0.2f, 0.2f, 0.2f));
                    Part(root, new Vector3(0, 0.04f, 0.12f), new Vector3(0.09f, 0.09f, 0.46f), new Color(0.15f, 0.35f, 0.75f), 0.5f, 0.2f);
                    for (int k = 0; k < 4; k++)
                        NoCol(Part(root, new Vector3(0, 0.04f, -0.02f + k * 0.1f), new Vector3(0.095f, 0.095f, 0.025f), Color.HSVToRGB(k / 4f, 0.8f, 1f)));
                    rb.mass = 1.6f;
                    g.SetGrip(new Vector3(0, -0.05f, -0.01f), Quaternion.LookRotation(Vector3.up, Vector3.back));
                    root.AddComponent<FireworkLauncher>();
                    break;
                }
                case ItemKind.Cod: case ItemKind.Salmon: case ItemKind.TropicalFish: case ItemKind.Pufferfish:
                {
                    Color body, belly, fin; Vector3 size;
                    switch (kind)
                    {
                        case ItemKind.Salmon: body = new Color(0.62f, 0.36f, 0.34f); belly = new Color(0.9f, 0.55f, 0.45f); fin = new Color(0.35f, 0.4f, 0.42f); size = new Vector3(0.07f, 0.1f, 0.34f); break;
                        case ItemKind.TropicalFish: body = new Color(0.98f, 0.5f, 0.1f); belly = Color.white; fin = new Color(0.1f, 0.1f, 0.1f); size = new Vector3(0.04f, 0.1f, 0.15f); break;
                        case ItemKind.Pufferfish: body = new Color(0.9f, 0.8f, 0.3f); belly = new Color(0.95f, 0.95f, 0.85f); fin = new Color(0.45f, 0.6f, 0.75f); size = new Vector3(0.13f, 0.13f, 0.15f); break;
                        default: body = new Color(0.62f, 0.55f, 0.4f); belly = new Color(0.9f, 0.86f, 0.74f); fin = new Color(0.5f, 0.42f, 0.3f); size = new Vector3(0.06f, 0.09f, 0.3f); break;
                    }
                    Part(root, Vector3.zero, size, body, 0.75f);
                    NoCol(Part(root, new Vector3(0, -size.y * 0.32f, 0), new Vector3(size.x * 1.02f, size.y * 0.4f, size.z * 0.9f), belly, 0.75f));
                    NoCol(Part(root, new Vector3(0, 0, -size.z * 0.6f), new Vector3(size.x * 0.4f, size.y * 1.1f, size.z * 0.22f), fin, 0.5f));
                    NoCol(Part(root, new Vector3(0, size.y * 0.55f, 0), new Vector3(size.x * 0.3f, size.y * 0.3f, size.z * 0.4f), fin, 0.5f));
                    foreach (var sx in new[] { -1f, 1f })
                        NoCol(Part(root, new Vector3(sx * size.x * 0.5f, size.y * 0.15f, size.z * 0.36f), new Vector3(0.006f, size.y * 0.16f, size.y * 0.16f), Color.black, 0.9f));
                    if (kind == ItemKind.TropicalFish)
                        foreach (var z in new[] { 0.02f, -0.03f }) NoCol(Part(root, new Vector3(0, 0, z), new Vector3(size.x * 1.05f, size.y * 1.02f, 0.015f), Color.white, 0.6f));
                    if (kind == ItemKind.Pufferfish)
                        for (int k = 0; k < 10; k++) { var sp = NoCol(Part(root, Random.onUnitSphere * 0.07f, new Vector3(0.01f, 0.01f, 0.03f), new Color(0.95f, 0.9f, 0.7f))); sp.transform.localRotation = Quaternion.LookRotation(sp.transform.localPosition); }
                    MakeFood(root, rb, kind == ItemKind.Salmon ? 0.9f : 0.6f, FoodKind.Meat, kind == ItemKind.Pufferfish ? -20f : 18f, 4, false, new Color(0.95f, 0.75f, 0.65f));
                    root.GetComponent<Sliceable>().Bleeds = true;
                    root.AddComponent<FishFlop>();
                    break;
                }
                case ItemKind.Apple:
                {
                    Part(root, Vector3.zero, new Vector3(0.085f, 0.078f, 0.085f), new Color(0.8f, 0.1f, 0.1f), 0.55f);
                    NoCol(Part(root, new Vector3(0, 0.05f, 0), new Vector3(0.008f, 0.025f, 0.008f), new Color(0.35f, 0.22f, 0.1f)));
                    var leaf = NoCol(Part(root, new Vector3(0.012f, 0.058f, 0), new Vector3(0.022f, 0.004f, 0.012f), new Color(0.25f, 0.6f, 0.15f)));
                    leaf.transform.localRotation = Quaternion.Euler(0, 0, 20f);
                    MakeFood(root, rb, 0.18f, FoodKind.Fruit, 14f, 4, true, new Color(0.97f, 0.93f, 0.72f));
                    break;
                }
                case ItemKind.Pear:
                {
                    var c = new Color(0.72f, 0.82f, 0.25f);
                    Part(root, Vector3.zero, new Vector3(0.078f, 0.065f, 0.078f), c, 0.5f);
                    Part(root, new Vector3(0, 0.05f, 0), new Vector3(0.05f, 0.05f, 0.05f), c, 0.5f);
                    NoCol(Part(root, new Vector3(0, 0.085f, 0), new Vector3(0.007f, 0.025f, 0.007f), new Color(0.35f, 0.22f, 0.1f)));
                    MakeFood(root, rb, 0.17f, FoodKind.Fruit, 13f, 4, true, new Color(0.96f, 0.95f, 0.75f));
                    break;
                }
                case ItemKind.Banana:
                {
                    var y = new Color(0.98f, 0.85f, 0.2f);
                    for (int k = -1; k <= 1; k++)
                    {
                        var seg = Part(root, new Vector3(0, -Mathf.Abs(k) * -0.012f, k * 0.06f), new Vector3(0.032f, 0.03f, 0.068f), y, 0.4f);
                        seg.transform.localRotation = Quaternion.Euler(k * 14f, 0, 0);
                    }
                    NoCol(Part(root, new Vector3(0, 0.02f, 0.105f), new Vector3(0.012f, 0.012f, 0.025f), new Color(0.35f, 0.25f, 0.1f)));
                    NoCol(Part(root, new Vector3(0, 0.02f, -0.1f), new Vector3(0.01f, 0.01f, 0.012f), new Color(0.25f, 0.18f, 0.08f)));
                    MakeFood(root, rb, 0.15f, FoodKind.Fruit, 14f, 4, false, new Color(0.98f, 0.95f, 0.78f));
                    break;
                }
                case ItemKind.Orange:
                {
                    Part(root, Vector3.zero, new Vector3(0.082f, 0.08f, 0.082f), new Color(1f, 0.55f, 0.08f), 0.45f);
                    NoCol(Part(root, new Vector3(0, 0.042f, 0), new Vector3(0.015f, 0.006f, 0.015f), new Color(0.3f, 0.45f, 0.15f)));
                    MakeFood(root, rb, 0.2f, FoodKind.Fruit, 13f, 4, false, new Color(1f, 0.62f, 0.15f));
                    break;
                }
                case ItemKind.Grapes:
                {
                    var p = new Color(0.4f, 0.12f, 0.45f);
                    int n = 0;
                    for (int ly = 0; ly < 4; ly++)
                        for (int k = 0; k < 4 - ly; k++)
                        {
                            float a = k * 6.283f / Mathf.Max(1, 4 - ly) + ly;
                            var g2 = Part(root, new Vector3(Mathf.Cos(a) * 0.022f * (4 - ly) / 3f, ly * 0.026f, Mathf.Sin(a) * 0.022f * (4 - ly) / 3f), Vector3.one * 0.026f, p * (0.85f + 0.05f * (n++ % 3)), 0.7f);
                            if (n > 3) g2.GetComponent<Collider>().enabled = false;
                        }
                    NoCol(Part(root, new Vector3(0, 0.1f, 0), new Vector3(0.008f, 0.03f, 0.008f), new Color(0.35f, 0.3f, 0.12f)));
                    MakeFood(root, rb, 0.2f, FoodKind.Fruit, 12f, 5, false, new Color(0.8f, 0.85f, 0.5f));
                    break;
                }
                case ItemKind.Carrot:
                {
                    var o = new Color(0.98f, 0.5f, 0.1f);
                    Part(root, new Vector3(0, 0, 0.04f), new Vector3(0.036f, 0.036f, 0.07f), o, 0.35f);
                    Part(root, new Vector3(0, 0, -0.025f), new Vector3(0.028f, 0.028f, 0.06f), o, 0.35f);
                    Part(root, new Vector3(0, 0, -0.07f), new Vector3(0.016f, 0.016f, 0.04f), o, 0.35f);
                    foreach (float a in new[] { -18f, 0f, 18f })
                    {
                        var lf = NoCol(Part(root, new Vector3(0, 0, 0.1f), new Vector3(0.006f, 0.02f, 0.06f), new Color(0.25f, 0.65f, 0.15f)));
                        lf.transform.localRotation = Quaternion.Euler(a, 0, 0);
                    }
                    MakeFood(root, rb, 0.1f, FoodKind.Vegetable, 10f, 3, true, new Color(1f, 0.58f, 0.15f));
                    break;
                }
                case ItemKind.Potato:
                {
                    Part(root, Vector3.zero, new Vector3(0.07f, 0.052f, 0.09f), new Color(0.75f, 0.58f, 0.32f), 0.15f);
                    MakeFood(root, rb, 0.17f, FoodKind.Vegetable, 8f, 3, true, new Color(0.98f, 0.93f, 0.7f));
                    break;
                }
                case ItemKind.Tomato:
                {
                    Part(root, Vector3.zero, new Vector3(0.075f, 0.064f, 0.075f), new Color(0.88f, 0.12f, 0.08f), 0.7f);
                    NoCol(Part(root, new Vector3(0, 0.034f, 0), new Vector3(0.04f, 0.006f, 0.012f), new Color(0.2f, 0.5f, 0.12f)));
                    NoCol(Part(root, new Vector3(0, 0.034f, 0), new Vector3(0.012f, 0.006f, 0.04f), new Color(0.2f, 0.5f, 0.12f)));
                    MakeFood(root, rb, 0.12f, FoodKind.Vegetable, 9f, 3, false, new Color(0.95f, 0.3f, 0.22f));
                    break;
                }
                case ItemKind.Pistol: case ItemKind.Revolver: case ItemKind.Smg:
                case ItemKind.Rifle: case ItemKind.Shotgun: case ItemKind.Sniper:
                    d = BuildGun(kind, root, rb, g);
                    break;
                case ItemKind.Bread:
                {
                    Part(root, Vector3.zero, new Vector3(0.1f, 0.065f, 0.22f), new Color(0.78f, 0.5f, 0.22f), 0.2f);
                    NoCol(Part(root, new Vector3(0, 0.03f, 0), new Vector3(0.08f, 0.01f, 0.19f), new Color(0.88f, 0.65f, 0.32f)));
                    MakeFood(root, rb, 0.3f, FoodKind.Bread, 22f, 5, false, new Color(0.98f, 0.9f, 0.68f));
                    break;
                }
            }
            if (d != null) d.MinSpeed = 1.8f;
            if (!Previewing) Sandbox.Register(root);
            BodyProxy.Attach(root, 5f);
            return root;
        }


        static readonly Color GunBlack = new Color(0.12f, 0.12f, 0.13f), GunGrey = new Color(0.32f, 0.33f, 0.35f), GunWood = new Color(0.42f, 0.26f, 0.14f);

        /// <summary>Armes à feu en cubes : corps, canon, crosse, chargeur, viseur.</summary>
        static ImpactDealer BuildGun(ItemKind kind, GameObject root, Rigidbody rb, Grabbable g)
        {
            var gun = root.AddComponent<Gun>();
            var s = gun.Spec;
            // Poignée commune (le poing la traverse), canon vers +Z
            Part(root, new Vector3(0, -0.06f, -0.01f), new Vector3(0.035f, 0.11f, 0.05f), kind == ItemKind.Revolver ? GunWood : GunBlack, 0.3f);
            switch (kind)
            {
                case ItemKind.Pistol:
                    Part(root, new Vector3(0, 0.02f, 0.06f), new Vector3(0.035f, 0.045f, 0.2f), GunGrey, 0.6f, 0.7f);
                    Part(root, new Vector3(0, -0.01f, 0.04f), new Vector3(0.03f, 0.025f, 0.14f), GunBlack, 0.3f);
                    NoCol(Part(root, new Vector3(0, 0.047f, 0.14f), new Vector3(0.008f, 0.01f, 0.01f), GunBlack));
                    s.Shot = "guns/pistol_shot"; s.Damage = 24f; s.Interval = 0.16f; s.Mag = 15; s.Recoil = 1.1f; s.Kick = 7f; s.Muzzle = new Vector3(0, 0.02f, 0.17f);
                    rb.mass = 0.9f; break;
                case ItemKind.Revolver:
                    Part(root, new Vector3(0, 0.025f, 0.03f), new Vector3(0.04f, 0.05f, 0.08f), GunGrey, 0.7f, 0.8f);
                    Part(root, new Vector3(0, 0.03f, 0.03f), new Vector3(0.055f, 0.055f, 0.05f), GunGrey * 0.8f, 0.7f, 0.8f);
                    Part(root, new Vector3(0, 0.035f, 0.15f), new Vector3(0.022f, 0.022f, 0.18f), GunGrey, 0.8f, 0.9f);
                    s.Shot = "guns/revolver_shot"; s.Reload = "guns/revolver_cock"; s.Damage = 55f; s.Interval = 0.45f; s.Mag = 6; s.Recoil = 2.2f; s.Kick = 16f; s.Push = 14f; s.ReloadTime = 1.6f; s.Shells = false; s.Muzzle = new Vector3(0, 0.035f, 0.25f);
                    rb.mass = 1.2f; break;
                case ItemKind.Smg:
                    Part(root, new Vector3(0, 0.025f, 0.08f), new Vector3(0.045f, 0.06f, 0.28f), GunBlack, 0.4f, 0.4f);
                    Part(root, new Vector3(0, 0.03f, 0.25f), new Vector3(0.02f, 0.02f, 0.08f), GunGrey, 0.7f, 0.8f);
                    Part(root, new Vector3(0, -0.07f, 0.09f), new Vector3(0.025f, 0.12f, 0.03f), GunGrey);
                    Part(root, new Vector3(0, 0.02f, -0.1f), new Vector3(0.025f, 0.04f, 0.1f), GunBlack);
                    s.Shot = "guns/smg_shot"; s.Damage = 14f; s.Interval = 0.07f; s.Auto = true; s.Mag = 32; s.Spread = 1.6f; s.Recoil = 0.55f; s.Kick = 3f; s.Muzzle = new Vector3(0, 0.03f, 0.3f);
                    rb.mass = 1.6f; break;
                case ItemKind.Rifle:
                    Part(root, new Vector3(0, 0.03f, 0.12f), new Vector3(0.05f, 0.07f, 0.36f), GunBlack, 0.4f, 0.4f);
                    Part(root, new Vector3(0, 0.035f, 0.42f), new Vector3(0.022f, 0.022f, 0.26f), GunGrey, 0.7f, 0.8f);
                    Part(root, new Vector3(0, -0.08f, 0.11f), new Vector3(0.03f, 0.13f, 0.05f), GunBlack);
                    Part(root, new Vector3(0, 0.0f, -0.18f), new Vector3(0.04f, 0.09f, 0.22f), GunBlack, 0.3f);
                    Part(root, new Vector3(0, 0.08f, 0.1f), new Vector3(0.03f, 0.03f, 0.12f), GunGrey, 0.6f, 0.6f);
                    s.Shot = "guns/rifle_shot"; s.Damage = 30f; s.Interval = 0.1f; s.Auto = true; s.Mag = 30; s.Spread = 0.9f; s.Recoil = 1f; s.Kick = 5f; s.Push = 9f; s.ReloadTime = 1.8f; s.Range = 200f; s.Muzzle = new Vector3(0, 0.035f, 0.56f);
                    rb.mass = 3f; break;
                case ItemKind.Shotgun:
                    Part(root, new Vector3(0, 0.03f, 0.1f), new Vector3(0.05f, 0.06f, 0.24f), GunBlack, 0.4f, 0.4f);
                    Part(root, new Vector3(0, 0.04f, 0.4f), new Vector3(0.03f, 0.03f, 0.42f), GunGrey, 0.7f, 0.8f);
                    Part(root, new Vector3(0, 0.005f, 0.36f), new Vector3(0.04f, 0.035f, 0.16f), GunWood, 0.3f);
                    Part(root, new Vector3(0, -0.005f, -0.18f), new Vector3(0.045f, 0.09f, 0.24f), GunWood, 0.3f);
                    s.Shot = "guns/shotgun_shot"; s.Reload = "guns/shotgun_pump"; s.Damage = 13f; s.Pellets = 9; s.Spread = 4.5f; s.Interval = 0.8f; s.Mag = 6; s.Recoil = 3f; s.Kick = 18f; s.Push = 10f; s.Range = 60f; s.ReloadTime = 1.5f; s.BlockDamage = 0.35f; s.Muzzle = new Vector3(0, 0.04f, 0.62f);
                    rb.mass = 3.2f; break;
                case ItemKind.Sniper:
                    Part(root, new Vector3(0, 0.03f, 0.14f), new Vector3(0.05f, 0.065f, 0.4f), GunBlack, 0.4f, 0.4f);
                    Part(root, new Vector3(0, 0.035f, 0.55f), new Vector3(0.024f, 0.024f, 0.45f), GunBlack, 0.7f, 0.7f);
                    Part(root, new Vector3(0, 0.095f, 0.14f), new Vector3(0.04f, 0.04f, 0.22f), GunBlack, 0.8f, 0.6f);
                    NoCol(Part(root, new Vector3(0, 0.095f, 0.255f), new Vector3(0.034f, 0.034f, 0.01f), new Color(0.3f, 0.6f, 0.9f), 0.95f));
                    Part(root, new Vector3(0, 0f, -0.22f), new Vector3(0.045f, 0.1f, 0.26f), GunGrey * 0.6f, 0.3f);
                    s.Shot = "guns/sniper_shot"; s.Damage = 140f; s.Interval = 1.3f; s.Mag = 5; s.Spread = 0.05f; s.Recoil = 3.4f; s.Kick = 20f; s.Push = 30f; s.Range = 400f; s.ReloadTime = 2.2f; s.BlockDamage = 1f; s.Muzzle = new Vector3(0, 0.035f, 0.79f);
                    rb.mass = 4f; break;
            }
            g.SetGrip(new Vector3(0, -0.06f, -0.01f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            return Dealer(root, 3f, 0.4f, true, ToolKind.None);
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

        static GameObject NoCol(GameObject p) { Object.DestroyImmediate(p.GetComponent<Collider>()); return p; }

        /// <summary>Rend un objet mangeable (et découpable).</summary>
        static void MakeFood(GameObject root, Rigidbody rb, float mass, FoodKind kind, float nutrition, int bites, bool crunchy, Color inside)
        {
            rb.mass = mass;
            var f = root.AddComponent<Food>();
            f.Kind = kind; f.Nutrition = nutrition; f.Bites = bites; f.Crunchy = crunchy; f.Inside = inside;
            var sl = root.AddComponent<Sliceable>(); sl.Inside = inside; sl.Bleeds = false; sl.MinVolume = 0.00004f;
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
