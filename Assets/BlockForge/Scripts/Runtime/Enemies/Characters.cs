using System.Collections.Generic;
using BlockForge.Items;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Enemies
{
    public enum Faction { Monster, Villager, Ally, Bandit }
    public enum NpcWeapon { None, Sword, Axe, Hammer, Bow, Staff, Pitchfork, Book, Rod, Spear, Shield }
    public enum NpcHat { None, Straw, Cap, Hood, Helmet, KnightHelm, Wizard, Crown, Bandana, Chef, Pirate }

    /// <summary>Fiche d'un personnage humain en cubes (design original) : tenue, accessoires, arme et comportement.</summary>
    public sealed class CharacterSpec
    {
        public string Name;
        public Faction Faction = Faction.Villager;
        public Color? Skin;                          // null = teinte de peau au hasard
        public Color Shirt = new Color(0.5f, 0.5f, 0.5f), Pants = new Color(0.3f, 0.3f, 0.35f), Shoes = new Color(0.25f, 0.18f, 0.12f);
        public Color Hair = new Color(0.25f, 0.17f, 0.1f);
        public bool Bald, LongHair, Beard, Glasses, Skeleton;
        public NpcHat Hat;
        public Color HatColor = new Color(0.5f, 0.5f, 0.5f);
        public Color Apron = new Color(0, 0, 0, 0), Cape = new Color(0, 0, 0, 0), Armor = new Color(0, 0, 0, 0);
        public NpcWeapon Weapon, OffHand;
        public float Health = 80f, Speed = 1.4f, Damage = 12f;
        public bool FollowPlayer;
        public string[] Phrases;
        /// <summary>Modèle 3D importé (dossier Resources/Extras/&lt;Model&gt;) ; null = personnage en cubes.</summary>
        public string Model;
        /// <summary>Exclu du gore et du démembrement (ni découpe, ni sang, ni plaies).</summary>
        public bool NoGore;
        /// <summary>Modèle importé : ajoute une tenue simple (haut et short) par-dessus le corps.</summary>
        public bool AutoClothes;
        /// <summary>Modèle importé : ajoute des sous-vêtements (soutien-gorge et culotte) par-dessus le corps.</summary>
        public bool Underwear;
        /// <summary>Modèle à plusieurs tenues : seuls les maillages dont le nom contient un de ces mots sont gardés.</summary>
        public string[] Keep;
        /// <summary>Personnage jouable (Resources/Avatars) : avec le caleçon du modèle.</summary>
        public bool Shorts;
        /// <summary>Personnage réaliste à tenues (Resources/Avatars/Real_*) : tenue choisie (indice dans Outfits.All, -1 = au hasard).</summary>
        public bool Real, Female;
        public int Outfit = -1;
        public Color? OutfitTint;
        public Color HairColor = new Color(0.2f, 0.13f, 0.08f);
        /// <summary>Arme réelle tenue en main (personnages importés) ; Count = aucune.</summary>
        public Items.ItemKind Held = Items.ItemKind.Count;
        public bool Gunner { get { var b = Items.ItemFactory.BaseOf(Held); return b >= Items.ItemKind.Pistol && b <= Items.ItemKind.Sniper; } }
        public bool Armed => Held != Items.ItemKind.Count || Weapon != NpcWeapon.None;

        public CharacterSpec Clone() => (CharacterSpec)MemberwiseClone();

        /// <summary>Indice des « PNJ extra » dans l'inventaire (ils n'apparaissent que si le joueur les pose).</summary>
        public const int ExtraBase = 1000;
        /// <summary>PNJ extra : modèles ajoutés par le joueur. Jamais générés automatiquement (villages, vagues…).</summary>
        public static readonly List<CharacterSpec> Extras = new List<CharacterSpec>
        {
            new CharacterSpec { Name = "Girl", Model = "Girl", NoGore = true, Faction = Faction.Villager, Shirt = new Color(0.16f, 0.17f, 0.2f), Pants = new Color(0.22f, 0.28f, 0.42f), Health = 90f, Speed = 1.35f,
                                Phrases = new[] { "Salut !", "Tu construis quoi ?", "Il fait beau aujourd'hui.", "Fais attention aux zombies.", "J'adore cet endroit." } },
            new CharacterSpec { Name = "James", Model = "@James", Shorts = true, Faction = Faction.Villager, Health = 110f, Speed = 1.4f,
                                Phrases = new[] { "Salut !", "Belle journée.", "Besoin d'un coup de main ?", "On construit quoi ?" } },
            new CharacterSpec { Name = "James (nu)", Model = "@James", NoGore = true, Faction = Faction.Villager, Health = 110f, Speed = 1.4f,
                                Phrases = new[] { "Salut !", "Belle journée.", "Besoin d'un coup de main ?" } },
            new CharacterSpec { Name = "Homme anatomique", Model = "@Anatomique", Faction = Faction.Villager, Health = 110f, Speed = 1.4f,
                                Phrases = new[] { "...", "Tu vois mes muscles ?", "Salut." } },
            new CharacterSpec { Name = "Goku", Model = "@Goku", Faction = Faction.Ally, Health = 220f, Speed = 1.7f, Damage = 18f,
                                Phrases = new[] { "Salut !", "On s'entraîne ?", "J'ai faim !", "Tu es fort ?" } },
            new CharacterSpec { Name = "Spider-Man", Model = "@Spider", Faction = Faction.Ally, Health = 180f, Speed = 1.8f, Damage = 14f,
                                Phrases = new[] { "Salut !", "Belle journée pour patrouiller.", "Besoin d'aide ?" } },
            new CharacterSpec { Name = "Girl (sous-vêtements)", Model = "Girl", Underwear = true, Faction = Faction.Villager, Shirt = new Color(0.08f, 0.08f, 0.09f), Pants = new Color(0.08f, 0.08f, 0.09f), Health = 90f, Speed = 1.35f,
                                Phrases = new[] { "Salut !", "Tu construis quoi ?", "Il fait beau aujourd'hui.", "Fais attention aux zombies.", "J'adore cet endroit." } },
            new CharacterSpec { Name = "Homme réaliste", Model = "@Realiste", Faction = Faction.Villager, Health = 110f, Speed = 1.4f,
                                Phrases = new[] { "Salut !", "Ça va ?", "Belle journée.", "Tu construis quoi ?", "Fais gaffe aux zombies." } },
                    new CharacterSpec { Name = "Lucas (homme)", Model = "@Real_H1", Real = true, Female = false, Skin = new Color(0.87f, 0.68f, 0.56f), HairColor = new Color(0.24f, 0.15f, 0.09f),
                                Faction = Faction.Villager, Health = 115f, Speed = 1.45f, Damage = 16f, Phrases = new[] { "Salut !", "Ça va ?", "Belle journée.", "Tu as besoin d'aide ?", "On fait équipe ?" } },
            new CharacterSpec { Name = "Malik (homme)", Model = "@Real_H2", Real = true, Female = false, Skin = new Color(0.42f, 0.27f, 0.18f), HairColor = new Color(0.07f, 0.06f, 0.05f),
                                Faction = Faction.Villager, Health = 115f, Speed = 1.45f, Damage = 16f, Phrases = new[] { "Salut !", "Ça va ?", "Belle journée.", "Tu as besoin d'aide ?", "On fait équipe ?" } },
            new CharacterSpec { Name = "Kenji (homme)", Model = "@Real_H3", Real = true, Female = false, Skin = new Color(0.88f, 0.72f, 0.56f), HairColor = new Color(0.05f, 0.04f, 0.04f),
                                Faction = Faction.Villager, Health = 115f, Speed = 1.45f, Damage = 16f, Phrases = new[] { "Salut !", "Ça va ?", "Belle journée.", "Tu as besoin d'aide ?", "On fait équipe ?" } },
            new CharacterSpec { Name = "Bernard (homme)", Model = "@Real_H4", Real = true, Female = false, Skin = new Color(0.84f, 0.66f, 0.56f), HairColor = new Color(0.68f, 0.68f, 0.66f),
                                Faction = Faction.Villager, Health = 115f, Speed = 1.45f, Damage = 16f, Phrases = new[] { "Salut !", "Ça va ?", "Belle journée.", "Tu as besoin d'aide ?", "On fait équipe ?" } },
            new CharacterSpec { Name = "Emma (femme)", Model = "@Real_F1", Real = true, Female = true, Skin = new Color(0.92f, 0.75f, 0.64f), HairColor = new Color(0.58f, 0.36f, 0.16f),
                                Faction = Faction.Villager, Health = 100f, Speed = 1.45f, Damage = 16f, Phrases = new[] { "Salut !", "Ça va ?", "Belle journée.", "Tu as besoin d'aide ?", "On fait équipe ?" } },
            new CharacterSpec { Name = "Aïcha (femme)", Model = "@Real_F2", Real = true, Female = true, Skin = new Color(0.46f, 0.3f, 0.21f), HairColor = new Color(0.08f, 0.06f, 0.05f),
                                Faction = Faction.Villager, Health = 100f, Speed = 1.45f, Damage = 16f, Phrases = new[] { "Salut !", "Ça va ?", "Belle journée.", "Tu as besoin d'aide ?", "On fait équipe ?" } },
            new CharacterSpec { Name = "Mei (femme)", Model = "@Real_F3", Real = true, Female = true, Skin = new Color(0.9f, 0.76f, 0.6f), HairColor = new Color(0.06f, 0.05f, 0.05f),
                                Faction = Faction.Villager, Health = 100f, Speed = 1.45f, Damage = 16f, Phrases = new[] { "Salut !", "Ça va ?", "Belle journée.", "Tu as besoin d'aide ?", "On fait équipe ?" } },
            new CharacterSpec { Name = "Sylvie (femme)", Model = "@Real_F4", Real = true, Female = true, Skin = new Color(0.86f, 0.7f, 0.6f), HairColor = new Color(0.45f, 0.3f, 0.2f),
                                Faction = Faction.Villager, Health = 100f, Speed = 1.45f, Damage = 16f, Phrases = new[] { "Salut !", "Ça va ?", "Belle journée.", "Tu as besoin d'aide ?", "On fait équipe ?" } },
        };

        static Color C(float r, float g, float b) => new Color(r, g, b);
        static readonly string[] VillagerLines = { "Bonjour, voyageur !", "Belle journée, hein ?", "Attention aux zombies la nuit !", "Bienvenue au village !", "Tu as vu mes moutons ?", "Hmm…", "Prends garde à toi." };

        public static readonly List<CharacterSpec> All = new List<CharacterSpec>
        {
            // ── Villageois
            new CharacterSpec { Name = "Fermier", Shirt = C(0.85f, 0.75f, 0.55f), Pants = C(0.25f, 0.35f, 0.6f), Hat = NpcHat.Straw, HatColor = C(0.9f, 0.8f, 0.4f), Weapon = NpcWeapon.Pitchfork, Phrases = new[] { "Les récoltes sont bonnes cette année !", "Tu veux une citrouille ?", "Ne piétine pas mon champ !" } },
            new CharacterSpec { Name = "Forgeron", Shirt = C(0.35f, 0.3f, 0.28f), Pants = C(0.25f, 0.22f, 0.2f), Apron = C(0.4f, 0.25f, 0.15f), Bald = true, Beard = true, Hair = C(0.2f, 0.12f, 0.08f), Weapon = NpcWeapon.Hammer, Health = 110f, Phrases = new[] { "Il te faut une épée ?", "Le fer, c'est la vie !", "Attention, c'est chaud !" } },
            new CharacterSpec { Name = "Bibliothécaire", Shirt = C(0.85f, 0.85f, 0.8f), Pants = C(0.2f, 0.22f, 0.3f), Glasses = true, Hair = C(0.6f, 0.6f, 0.6f), Weapon = NpcWeapon.None, OffHand = NpcWeapon.Book, Speed = 1.1f, Phrases = new[] { "Chut, je lis.", "Connais-tu l'histoire des cubes ?", "Un livre, c'est un monde." } },
            new CharacterSpec { Name = "Marchand", Shirt = C(0.55f, 0.15f, 0.35f), Pants = C(0.2f, 0.2f, 0.22f), Hat = NpcHat.Cap, HatColor = C(0.85f, 0.65f, 0.15f), Beard = true, Phrases = new[] { "Approche, j'ai de belles affaires !", "Tout est à vendre !", "Des émeraudes ? J'adore !" } },
            new CharacterSpec { Name = "Boulanger", Shirt = C(0.95f, 0.95f, 0.95f), Pants = C(0.85f, 0.85f, 0.85f), Hat = NpcHat.Chef, HatColor = Color.white, Apron = C(0.9f, 0.9f, 0.88f), Phrases = new[] { "Le pain est tout chaud !", "Une baguette ?", "Ça sent bon, non ?" } },
            new CharacterSpec { Name = "Pêcheur", Shirt = C(0.2f, 0.45f, 0.4f), Pants = C(0.35f, 0.3f, 0.2f), Hat = NpcHat.Bandana, HatColor = C(0.85f, 0.75f, 0.2f), Weapon = NpcWeapon.Rod, Beard = true, Phrases = new[] { "Ça mord aujourd'hui !", "J'ai vu un requin dans le lac…", "Rien de tel que le calme de l'eau." } },
            new CharacterSpec { Name = "Bûcheron", Shirt = C(0.7f, 0.15f, 0.12f), Pants = C(0.2f, 0.25f, 0.4f), Beard = true, Hair = C(0.45f, 0.25f, 0.1f), Weapon = NpcWeapon.Axe, Health = 100f, Phrases = new[] { "Encore un arbre à abattre !", "Le bois de chêne, c'est le meilleur.", "Hop, une bûche !" } },
            new CharacterSpec { Name = "Médecin", Shirt = Color.white, Pants = C(0.3f, 0.6f, 0.65f), Glasses = true, Hair = C(0.15f, 0.1f, 0.08f), LongHair = true, OffHand = NpcWeapon.Book, Phrases = new[] { "Tu es blessé ?", "Bois de l'eau et repose-toi.", "Fais attention aux chutes !" } },
            // ── Alliés
            new CharacterSpec { Name = "Garde du village", Faction = Faction.Ally, Shirt = C(0.25f, 0.35f, 0.6f), Pants = C(0.2f, 0.2f, 0.25f), Armor = C(0.7f, 0.72f, 0.75f), Hat = NpcHat.Helmet, HatColor = C(0.7f, 0.72f, 0.75f), Weapon = NpcWeapon.Spear, Health = 160f, Speed = 1.8f, Damage = 22f, Phrases = new[] { "Je protège le village.", "Rien à signaler.", "Reste derrière moi !" } },
            new CharacterSpec { Name = "Chevalier", Faction = Faction.Ally, Shirt = C(0.6f, 0.15f, 0.15f), Pants = C(0.5f, 0.5f, 0.52f), Armor = C(0.82f, 0.84f, 0.88f), Hat = NpcHat.KnightHelm, HatColor = C(0.82f, 0.84f, 0.88f), Cape = C(0.65f, 0.12f, 0.12f), Weapon = NpcWeapon.Sword, OffHand = NpcWeapon.Shield, Health = 220f, Speed = 2f, Damage = 30f, FollowPlayer = true, Phrases = new[] { "À ton service !", "Pour l'honneur !", "Je te suis partout." } },
            new CharacterSpec { Name = "Archère", Faction = Faction.Ally, Shirt = C(0.25f, 0.5f, 0.2f), Pants = C(0.35f, 0.28f, 0.18f), Hat = NpcHat.Hood, HatColor = C(0.2f, 0.42f, 0.18f), LongHair = true, Hair = C(0.85f, 0.65f, 0.3f), Weapon = NpcWeapon.Bow, Health = 110f, Speed = 2f, Damage = 18f, FollowPlayer = true, Phrases = new[] { "Je couvre tes arrières.", "Aucune cible ne m'échappe.", "En avant !" } },
            new CharacterSpec { Name = "Roi", Faction = Faction.Ally, Shirt = C(0.5f, 0.12f, 0.45f), Pants = C(0.2f, 0.15f, 0.3f), Hat = NpcHat.Crown, HatColor = C(1f, 0.82f, 0.2f), Cape = C(0.7f, 0.1f, 0.15f), Beard = true, Hair = C(0.85f, 0.85f, 0.85f), Weapon = NpcWeapon.Staff, Health = 150f, Speed = 1.1f, Damage = 10f, Phrases = new[] { "Bienvenue dans mon royaume !", "Mes gardes veillent sur toi.", "Construis-moi un château !" } },
            // ── Ennemis
            new CharacterSpec { Name = "Bandit", Faction = Faction.Bandit, Shirt = C(0.3f, 0.25f, 0.22f), Pants = C(0.18f, 0.16f, 0.15f), Hat = NpcHat.Bandana, HatColor = C(0.6f, 0.1f, 0.1f), Beard = true, Weapon = NpcWeapon.Axe, Health = 100f, Speed = 2f, Damage = 16f, Phrases = new[] { "Ta bourse ou ta vie !", "Hé hé hé…", "Attrapez-le !" } },
            new CharacterSpec { Name = "Chef bandit", Faction = Faction.Bandit, Shirt = C(0.15f, 0.15f, 0.15f), Pants = C(0.1f, 0.1f, 0.1f), Armor = C(0.35f, 0.3f, 0.28f), Hat = NpcHat.Hood, HatColor = C(0.12f, 0.12f, 0.12f), Cape = C(0.12f, 0.12f, 0.12f), Weapon = NpcWeapon.Sword, Health = 200f, Speed = 2.1f, Damage = 26f, Phrases = new[] { "Personne ne m'échappe.", "Tu vas le regretter !" } },
            new CharacterSpec { Name = "Pirate", Faction = Faction.Bandit, Shirt = C(0.85f, 0.85f, 0.8f), Pants = C(0.2f, 0.2f, 0.35f), Hat = NpcHat.Pirate, HatColor = C(0.1f, 0.1f, 0.1f), Beard = true, Hair = C(0.1f, 0.08f, 0.06f), Weapon = NpcWeapon.Sword, Health = 110f, Speed = 1.9f, Damage = 18f, Phrases = new[] { "À l'abordage !", "Où est mon trésor ?" } },
            new CharacterSpec { Name = "Ninja", Faction = Faction.Bandit, Shirt = C(0.1f, 0.1f, 0.12f), Pants = C(0.1f, 0.1f, 0.12f), Shoes = C(0.1f, 0.1f, 0.1f), Hat = NpcHat.Hood, HatColor = C(0.1f, 0.1f, 0.12f), Weapon = NpcWeapon.Sword, Health = 80f, Speed = 3.2f, Damage = 20f, Phrases = new[] { "…" } },
            new CharacterSpec { Name = "Squelette archer", Faction = Faction.Monster, Skin = C(0.88f, 0.88f, 0.82f), Shirt = C(0.85f, 0.85f, 0.8f), Pants = C(0.82f, 0.82f, 0.76f), Shoes = C(0.8f, 0.8f, 0.74f), Skeleton = true, Bald = true, Weapon = NpcWeapon.Bow, Health = 70f, Speed = 1.6f, Damage = 14f },
            new CharacterSpec { Name = "Mage noir", Faction = Faction.Monster, Shirt = C(0.2f, 0.1f, 0.3f), Pants = C(0.15f, 0.08f, 0.22f), Hat = NpcHat.Wizard, HatColor = C(0.18f, 0.08f, 0.28f), Cape = C(0.25f, 0.1f, 0.35f), Beard = true, Hair = C(0.6f, 0.6f, 0.6f), Weapon = NpcWeapon.Staff, Health = 120f, Speed = 1.3f, Damage = 18f, Phrases = new[] { "Mwahaha !", "Ma magie est sans limite !" } },
        };

        public static CharacterSpec Find(string name) => All.Find(c => c.Name == name);
        public string RandomPhrase() => Phrases != null && Phrases.Length > 0 && Random.value < 0.7f ? Phrases[Random.Range(0, Phrases.Length)] : VillagerLines[Random.Range(0, VillagerLines.Length)];
        public bool Ranged => Weapon == NpcWeapon.Bow || Gunner;
        public bool Mage => Weapon == NpcWeapon.Staff && Faction == Faction.Monster;
    }

    public sealed partial class RagdollEnemy
    {
        /// <summary>Personne ne se bat (captures d'écran).</summary>
        public static bool Peaceful;
        public CharacterSpec Spec { get; private set; }
        public Faction Faction { get; private set; } = Faction.Monster;
        public bool IsHostile => Kind != EnemyKind.Dummy && (Faction == Faction.Monster || Faction == Faction.Bandit);

        Vector3 _home, _wander;
        float _nextWander, _nextShot, _nextTalk, _bubbleUntil;

        // ───────────────────────── Arme réelle tenue en main (personnages importés) ─────────────────────────
        GameObject _heldVis;
        Items.ItemKind _heldKind = Items.ItemKind.Count;
        Items.GunSpec _gun;
        int _burst;

        /// <summary>Met une vraie arme dans la main droite du PNJ (épée, hache, pistolet, fusil…).</summary>
        public void EquipHeld(Items.ItemKind kind)
        {
            if (_lArmR == null || _lArmR.Col == null || kind == Items.ItemKind.Count) return;
            if (_heldVis != null) Destroy(_heldVis);
            var go = Items.ItemFactory.Visual(kind, Layers.Enemy, out _gun);
            _heldKind = kind;
            var b = _lArmR.Col.bounds;
            var hand = new Vector3(b.center.x, b.min.y - 0.055f * _scale, b.center.z);
            var fwd = Quaternion.Euler(0, RootYaw, 0) * Vector3.forward;
            go.transform.position = hand;
            // Arme blanche tenue prête (pointe vers l'avant et le haut), arme à feu canon vers l'avant
            go.transform.rotation = _gun != null ? Quaternion.LookRotation(fwd, Vector3.up) : Quaternion.LookRotation((fwd + Vector3.up * 0.7f).normalized, -fwd + Vector3.up * 0.3f);
            go.transform.localScale *= _scale;
            go.transform.SetParent(_lArmR.transform, true);
            _heldVis = go;
        }

        /// <summary>À la mort : l'arme tombe au sol (vraie arme, ramassable).</summary>
        static Items.ItemKind ItemOf(NpcWeapon w)
        {
            switch (w)
            {
                case NpcWeapon.Sword: return Items.ItemKind.RSword; case NpcWeapon.Axe: return Items.ItemKind.RAxe; case NpcWeapon.Hammer: return Items.ItemKind.RHammer;
                case NpcWeapon.Spear: case NpcWeapon.Pitchfork: case NpcWeapon.Staff: return Items.ItemKind.RSpear; case NpcWeapon.Bow: return Items.ItemKind.RBow; default: return Items.ItemKind.Count;
            }
        }

        /// <summary>L'arme des personnages en cubes tombe pour de vrai : une arme que le joueur peut ramasser.</summary>
        void DropBuilt()
        {
            if (Spec == null || Spec.Weapon == NpcWeapon.None || Spec.Mage) return; var w = Spec.Weapon; var arm = w == NpcWeapon.Bow ? _lArmL : _lArmR; if (arm == null) return; var t = arm.transform.Find("Arme_" + w); if (t == null) return;
            var k = ItemOf(w); if (k != Items.ItemKind.Count) { var item = Items.ItemFactory.Spawn(k, t.position, t.rotation); var rb = item.GetComponent<Rigidbody>(); if (rb != null && arm.Body != null) { rb.linearVelocity = arm.Body.linearVelocity + Vector3.up * 0.6f; rb.angularVelocity = Random.insideUnitSphere * 3f; } item.AddComponent<AutoDestroy>().Init(75f); foreach (var c in item.GetComponentsInChildren<Collider>()) foreach (var p in _parts) if (p != null && p.Col != null) Physics.IgnoreCollision(c, p.Col, true); }
            Destroy(t.gameObject); Spec = Spec.Clone(); Spec.Weapon = NpcWeapon.None; _hitDamage *= 0.55f;      // il se bat maintenant à mains nues
        }

        void DropHeld()
        {
            DropBuilt();
            if (_heldVis == null) return;
            var t = _heldVis.transform;
            var item = Items.ItemFactory.Spawn(_heldKind, t.position, t.rotation);
            var rb = item.GetComponent<Rigidbody>();
            if (rb != null && _lArmR != null && _lArmR.Body != null) rb.linearVelocity = _lArmR.Body.linearVelocity;
            Destroy(_heldVis); _heldVis = null; _heldKind = Items.ItemKind.Count;
        }

        Vector3 MuzzlePos => _heldVis != null && _gun != null ? _heldVis.transform.TransformPoint(_gun.Muzzle) : _chest.transform.position + _chest.transform.forward * 0.5f;

        static readonly List<LineRenderer> Tracers = new List<LineRenderer>();

        /// <summary>Tir d'un PNJ armé d'une arme à feu : balles instantanées, précision selon la distance, traçantes et éclair.</summary>
        void GunAttack(VRRig rig, Vector3 target, float dist)
        {
            var gs = _gun;
            if (Time.time < _nextShot || dist > Mathf.Min(gs.Range, 45f) || dist < 0.8f) return;
            var from = MuzzlePos;
            if (Physics.Linecast(from, target, Layers.WorldMask, QueryTriggerInteraction.Ignore)) return; // pas de vue
            if (IsHostile) Alarm(from, 20f, 8f);
            // Rafales pour les armes automatiques, un coup à la fois sinon
            if (gs.Auto) { _burst++; _nextShot = Time.time + (_burst % 5 == 0 ? Random.Range(0.9f, 1.6f) : gs.Interval * 1.6f); }
            else _nextShot = Time.time + Mathf.Max(gs.Interval * 2.5f, 0.45f) + Random.Range(0.1f, 0.7f);
            Sfx.Play(gs.Shot, from, 0.95f, Random.Range(0.95f, 1.05f));
            FX.Hit(from, new Color(1f, 0.8f, 0.4f), 5);
            bool atPlayer = _targetChar == null && _targetAnimal == null && rig != null;
            float accuracy = 1.2f + dist * 0.12f + (gs.Pellets > 1 ? 0f : gs.Spread * 0.5f);
            for (int p = 0; p < Mathf.Max(1, gs.Pellets); p++)
            {
                var aim = target - from;
                var dir = Quaternion.Euler(Random.Range(-accuracy, accuracy) + (gs.Pellets > 1 ? Random.Range(-gs.Spread, gs.Spread) : 0f), Random.Range(-accuracy, accuracy) + (gs.Pellets > 1 ? Random.Range(-gs.Spread, gs.Spread) : 0f), 0) * aim.normalized;
                dir = Quaternion.LookRotation(aim) * Quaternion.Inverse(Quaternion.LookRotation(aim)) * dir;
                Vector3 end = from + dir * Mathf.Min(gs.Range, 120f);
                if (atPlayer)
                {
                    // Le joueur n'a pas de corps physique : touché si la balle passe assez près de sa tête/torse
                    var head = rig.Head.position; var torso = head - Vector3.up * 0.45f;
                    float miss = Mathf.Min(DistToRay(from, dir, head), DistToRay(from, dir, torso));
                    if (miss < 0.28f && Vector3.Dot(dir, head - from) > 0f)
                    {
                        if (!Powers.Invisible) rig.Damage(gs.Damage * 0.35f * Settings.EnemyDamageMult);
                        Sfx.Play("guns/bullet_impact", head, 0.6f, Random.Range(1.1f, 1.3f));
                        end = torso;
                    }
                    else if (miss < 1.2f) Sfx.Play("guns/ricochet", head + dir * 0.5f, 0.35f, Random.Range(1.1f, 1.4f));
                }
                var hits = Physics.RaycastAll(from, dir, Mathf.Min(gs.Range, 120f), ~((1 << Layers.Player) | (1 << Layers.Hands) | (1 << Layers.UI)), QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
                foreach (var h in hits)
                {
                    var part = h.collider.GetComponent<RagdollPart>();
                    if (part != null && part.Owner == this) continue;
                    if (_heldVis != null && h.collider.transform.IsChildOf(_heldVis.transform)) continue;
                    end = h.point;
                    if (part != null && part.Owner != null)
                    {
                        part.Owner.TakeHit(part, gs.Damage * 0.8f, false, dir * gs.Push, h.point);
                        if (Settings.Gore) part.Owner.GoreHit(part, h.point, dir * 40f, gs.Damage, true, false);
                    }
                    else
                    {
                        var an = h.collider.GetComponentInParent<Animal>();
                        if (an != null) an.Hurt(gs.Damage, h.point);
                        else { FX.Hit(h.point, new Color(0.7f, 0.65f, 0.55f), 6); if (h.rigidbody != null) h.rigidbody.AddForceAtPosition(dir * gs.Push, h.point, ForceMode.Impulse); }
                        Sfx.Play("guns/bullet_impact", h.point, 0.6f, Random.Range(0.9f, 1.1f));
                    }
                    break;
                }
                Tracer(from, end);
            }
        }

        static float DistToRay(Vector3 o, Vector3 d, Vector3 p) => Vector3.Cross(d, p - o).magnitude;

        void Tracer(Vector3 a, Vector3 b)
        {
            LineRenderer lr = null;
            foreach (var t in Tracers) if (t != null && !t.enabled) { lr = t; break; }
            if (lr == null)
            {
                var g = new GameObject("Traçante PNJ");
                lr = g.AddComponent<LineRenderer>();
                lr.positionCount = 2; lr.startWidth = 0.014f; lr.endWidth = 0.005f;
                lr.sharedMaterial = Mats.Beam(); lr.startColor = new Color(1f, 0.9f, 0.5f, 0.9f); lr.endColor = new Color(1f, 0.7f, 0.3f, 0f);
                Tracers.Add(lr);
            }
            lr.SetPosition(0, a); lr.SetPosition(1, b); lr.enabled = true;
            StartCoroutine(HideTracer(lr));
        }

        static System.Collections.IEnumerator HideTracer(LineRenderer lr) { yield return new WaitForSeconds(0.05f); if (lr != null) lr.enabled = false; }
        RagdollEnemy _targetChar;
        Animal _targetAnimal;
        TextMesh _bubble;
        Transform _bubbleRoot;

        static readonly Color[] SkinTones = { new Color(0.96f, 0.8f, 0.65f), new Color(0.87f, 0.66f, 0.5f), new Color(0.72f, 0.5f, 0.35f), new Color(0.5f, 0.33f, 0.22f), new Color(0.36f, 0.24f, 0.16f) };

        // ───────────────────────── Fabrication ─────────────────────────
        public static RagdollEnemy SpawnCharacter(CharacterSpec spec, Vector3 feet, float yaw, Vector3? home = null)
        {
            // Personnages importés posés par le joueur : tenue, arme et camp choisis dans la montre
            if (spec.Model != null && spec.Model.StartsWith("@"))
            {
                spec = spec.Clone();
                if (spec.Real)
                {
                    spec.Outfit = Player.NpcLoadout.Outfit >= 0 ? Player.NpcLoadout.Outfit : Player.Outfits.Random(spec.Female);
                    var o = Player.Outfits.All[spec.Outfit];
                    spec.OutfitTint = o.Variants != null ? o.Variants[Random.Range(0, o.Variants.Length)] : (Color?)null;
                }
                spec.Held = Player.NpcLoadout.PickWeapon();
                switch (Player.NpcLoadout.Camp)
                {
                    case 1: spec.Faction = Faction.Ally; break;
                    case 2: spec.Faction = Faction.Villager; break;
                    case 3: spec.Faction = Faction.Bandit; break;
                }
                if (spec.Held != Items.ItemKind.Count) spec.Damage = Mathf.Max(spec.Damage, spec.Gunner ? 14f : 24f);
            }
            if (spec.Model != null) { var m = SpawnModel(spec, feet, yaw, home); if (m != null) { if (spec.Held != Items.ItemKind.Count) m.EquipHeld(spec.Held); return m; } }
            var root = new GameObject(spec.Name);
            var e = root.AddComponent<RagdollEnemy>();
            e.Kind = EnemyKind.Human;
            e.Spec = spec;
            e.Faction = spec.Faction;
            e._scale = 1f;
            bool hostile = spec.Faction == Faction.Monster || spec.Faction == Faction.Bandit;
            e.Health = spec.Health * (hostile ? Settings.EnemyHealthMult : 1f);
            e._speed = spec.Speed * (hostile ? Settings.EnemySpeedMult : 1f);
            e._hitDamage = spec.Damage;
            e._home = home ?? feet;
            var skin = spec.Skin ?? SkinTones[Random.Range(0, SkinTones.Length)];
            e._poofColor = spec.Skeleton ? new Color(0.9f, 0.9f, 0.85f) : new Color(0.75f, 0.72f, 0.68f);
            e.BuildBody(root, feet, Quaternion.Euler(0, yaw, 0), skin, spec.Shirt, spec.Pants, spec.Armor.a > 0 ? spec.Shirt : skin, spec.Shoes);
            foreach (var p in new[] { e._head, e._uArmL, e._uArmR, e._uLegL, e._uLegR, e._lArmL, e._lArmR, e._lLegL, e._lLegR }) p.CanSever = true;
            e.Dress(spec, skin);
            e.FinishBody();
            Sandbox.Register(root);
            return e;
        }

        static GameObject Acc(Transform part, Vector3 pos, Vector3 size, Color c, bool collider = false, bool unlit = false)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (!collider) DestroyImmediate(g.GetComponent<Collider>());
            g.layer = Layers.Enemy;
            g.transform.SetParent(part, false);
            g.transform.localPosition = pos;
            g.transform.localScale = size;
            c.a = 1f;
            g.GetComponent<Renderer>().sharedMaterial = unlit ? Mats.Unlit(c) : Mats.Lit(c, 0.2f);
            return g;
        }

        void Dress(CharacterSpec sp, Color skin)
        {
            var h = _head.transform; var ch = _chest.transform; var pel = _pelvis.transform;
            // Visage
            if (sp.Skeleton) AddEyes(new Color(0.05f, 0.05f, 0.05f));
            else
            {
                Color[] irises = { new Color(0.25f, 0.15f, 0.07f), new Color(0.12f, 0.25f, 0.5f), new Color(0.2f, 0.35f, 0.18f), new Color(0.35f, 0.25f, 0.12f), new Color(0.1f, 0.08f, 0.05f) };
                var browC = sp.Bald && !sp.Beard ? skin * 0.55f : sp.Hair;
                Face = Enemies.Face.Build(h, _scale, skin, irises[Random.Range(0, irises.Length)], browC, false);
            }
            if (sp.Skeleton)
            {
                Acc(h, new Vector3(0, -0.09f, 0.172f), new Vector3(0.2f, 0.035f, 0.01f), new Color(0.15f, 0.15f, 0.15f));
                for (int i = 0; i < 4; i++) Acc(ch, new Vector3(0, 0.15f - i * 0.1f, 0.123f), new Vector3(0.34f, 0.03f, 0.01f), new Color(0.3f, 0.3f, 0.28f));
            }
            if (!sp.Bald && !sp.Skeleton)
            {
                Acc(h, new Vector3(0, 0.185f, -0.01f), new Vector3(0.36f, 0.05f, 0.37f), sp.Hair);
                Acc(h, new Vector3(0, 0.07f, -0.18f), new Vector3(0.36f, 0.22f, 0.03f), sp.Hair);
                if (sp.LongHair) Acc(h, new Vector3(0, -0.12f, -0.19f), new Vector3(0.36f, 0.4f, 0.04f), sp.Hair);
            }
            if (sp.Beard) Acc(h, new Vector3(0, -0.12f, 0.178f), new Vector3(0.3f, 0.12f, 0.03f), sp.Bald ? new Color(0.35f, 0.2f, 0.12f) : sp.Hair);
            if (sp.Glasses)
            {
                Acc(h, new Vector3(0, 0.03f, 0.182f), new Vector3(0.28f, 0.02f, 0.01f), new Color(0.1f, 0.1f, 0.1f));
                foreach (var x in new[] { -0.075f, 0.075f }) Acc(h, new Vector3(x, 0.03f, 0.18f), new Vector3(0.09f, 0.07f, 0.008f), new Color(0.6f, 0.8f, 0.95f), false, true);
            }
            // Chapeaux
            var hc = sp.HatColor;
            switch (sp.Hat)
            {
                case NpcHat.Straw: Acc(h, new Vector3(0, 0.19f, 0), new Vector3(0.6f, 0.025f, 0.6f), hc); Acc(h, new Vector3(0, 0.25f, 0), new Vector3(0.36f, 0.11f, 0.36f), hc); Acc(h, new Vector3(0, 0.215f, 0), new Vector3(0.37f, 0.03f, 0.37f), new Color(0.6f, 0.2f, 0.15f)); break;
                case NpcHat.Cap: Acc(h, new Vector3(0, 0.2f, 0), new Vector3(0.37f, 0.08f, 0.37f), hc); Acc(h, new Vector3(0, 0.175f, 0.24f), new Vector3(0.3f, 0.02f, 0.14f), hc * 0.85f); break;
                case NpcHat.Hood:
                    Acc(h, new Vector3(0, 0.2f, 0), new Vector3(0.4f, 0.05f, 0.4f), hc);
                    foreach (var x in new[] { -0.2f, 0.2f }) Acc(h, new Vector3(x, 0.02f, -0.01f), new Vector3(0.04f, 0.38f, 0.39f), hc);
                    Acc(h, new Vector3(0, 0.02f, -0.2f), new Vector3(0.4f, 0.38f, 0.04f), hc);
                    break;
                case NpcHat.Helmet: Acc(h, new Vector3(0, 0.13f, 0), new Vector3(0.39f, 0.15f, 0.39f), hc); Acc(h, new Vector3(0, 0.0f, 0.19f), new Vector3(0.04f, 0.14f, 0.02f), hc * 0.9f); break;
                case NpcHat.KnightHelm:
                    Acc(h, new Vector3(0, 0.01f, 0), new Vector3(0.39f, 0.39f, 0.39f), hc);
                    Acc(h, new Vector3(0, 0.04f, 0.197f), new Vector3(0.3f, 0.035f, 0.01f), new Color(0.05f, 0.05f, 0.05f), false, true);
                    Acc(h, new Vector3(0, 0.27f, -0.05f), new Vector3(0.05f, 0.14f, 0.25f), new Color(0.75f, 0.1f, 0.1f));
                    break;
                case NpcHat.Wizard:
                    Acc(h, new Vector3(0, 0.19f, 0), new Vector3(0.55f, 0.03f, 0.55f), hc);
                    Acc(h, new Vector3(0, 0.27f, 0), new Vector3(0.32f, 0.14f, 0.32f), hc);
                    Acc(h, new Vector3(0, 0.39f, -0.02f), new Vector3(0.2f, 0.12f, 0.2f), hc);
                    Acc(h, new Vector3(0, 0.49f, -0.05f), new Vector3(0.1f, 0.1f, 0.1f), hc);
                    break;
                case NpcHat.Crown:
                    Acc(h, new Vector3(0, 0.22f, 0), new Vector3(0.38f, 0.09f, 0.38f), hc, false, true);
                    foreach (var p in new[] { new Vector3(-0.15f, 0.29f, 0.15f), new Vector3(0.15f, 0.29f, 0.15f), new Vector3(0, 0.29f, 0.19f), new Vector3(-0.15f, 0.29f, -0.15f), new Vector3(0.15f, 0.29f, -0.15f) })
                        Acc(h, p, new Vector3(0.06f, 0.06f, 0.06f), hc, false, true);
                    Acc(h, new Vector3(0, 0.22f, 0.192f), new Vector3(0.05f, 0.05f, 0.01f), new Color(0.85f, 0.1f, 0.2f), false, true);
                    break;
                case NpcHat.Bandana: Acc(h, new Vector3(0, 0.12f, 0), new Vector3(0.365f, 0.09f, 0.365f), hc); Acc(h, new Vector3(0.05f, 0.08f, -0.2f), new Vector3(0.06f, 0.12f, 0.04f), hc); break;
                case NpcHat.Chef: Acc(h, new Vector3(0, 0.3f, 0), new Vector3(0.33f, 0.25f, 0.33f), hc); Acc(h, new Vector3(0, 0.44f, 0), new Vector3(0.38f, 0.06f, 0.38f), hc); break;
                case NpcHat.Pirate: Acc(h, new Vector3(0, 0.22f, 0), new Vector3(0.52f, 0.12f, 0.3f), hc); Acc(h, new Vector3(0, 0.22f, 0.152f), new Vector3(0.1f, 0.06f, 0.01f), Color.white, false, true); break;
            }
            // Tenue
            if (sp.Apron.a > 0f)
            {
                Acc(ch, new Vector3(0, -0.04f, 0.125f), new Vector3(0.36f, 0.44f, 0.02f), sp.Apron);
                Acc(pel, new Vector3(0, -0.08f, 0.105f), new Vector3(0.34f, 0.3f, 0.02f), sp.Apron);
            }
            if (sp.Armor.a > 0f)
            {
                Acc(ch, new Vector3(0, 0.03f, 0), new Vector3(0.46f, 0.42f, 0.29f), sp.Armor);
                foreach (var ua in new[] { _uArmL.transform, _uArmR.transform }) Acc(ua, new Vector3(0, 0.12f, 0), new Vector3(0.17f, 0.12f, 0.17f), sp.Armor * 0.92f);
                Acc(pel, new Vector3(0, 0, 0), new Vector3(0.38f, 0.16f, 0.22f), sp.Armor * 0.85f);
            }
            if (sp.Cape.a > 0f) Acc(ch, new Vector3(0, -0.25f, -0.135f), new Vector3(0.44f, 0.95f, 0.025f), sp.Cape);
            Acc(pel, new Vector3(0, 0.07f, 0), new Vector3(0.37f, 0.05f, 0.21f), new Color(0.3f, 0.2f, 0.12f)); // ceinture

            // Armes : main droite (avant-bras droit), main gauche (avant-bras gauche)
            Weapon(_lArmR.transform, sp.Weapon, sp.Faction);
            Weapon(_lArmL.transform, sp.OffHand, sp.Faction);
            if (sp.Weapon == NpcWeapon.Bow) { Weapon(_lArmL.transform, NpcWeapon.Bow, sp.Faction); DestroyBowFromRight(); }
        }

        void DestroyBowFromRight()
        {
            var t = _lArmR.transform.Find("Arme_Bow");
            if (t != null) Destroy(t.gameObject);
        }

        void Weapon(Transform arm, NpcWeapon w, Faction f)
        {
            if (w == NpcWeapon.None) return;
            var root = new GameObject("Arme_" + w).transform;
            root.SetParent(arm, false);
            root.localPosition = new Vector3(0, -0.17f, 0.02f);   // dans le poing (bout de l'avant-bras)
            root.gameObject.layer = Layers.Enemy;
            var wood = new Color(0.45f, 0.3f, 0.16f); var iron = new Color(0.75f, 0.77f, 0.8f);
            switch (w)
            {
                // L'arme sort du poing vers l'avant (+Z) quand le bras pend
                case NpcWeapon.Sword:
                    Acc(root, new Vector3(0, 0, -0.03f), new Vector3(0.035f, 0.035f, 0.14f), wood);
                    Acc(root, new Vector3(0, 0, 0.05f), new Vector3(0.17f, 0.03f, 0.03f), new Color(0.85f, 0.7f, 0.2f));
                    Acc(root, new Vector3(0, 0, 0.4f), new Vector3(0.05f, 0.014f, 0.66f), f == Faction.Bandit || f == Faction.Monster ? new Color(0.45f, 0.45f, 0.5f) : iron, true);
                    break;
                case NpcWeapon.Axe:
                    Acc(root, new Vector3(0, 0, 0.22f), new Vector3(0.035f, 0.035f, 0.6f), wood, true);
                    Acc(root, new Vector3(0, 0.07f, 0.46f), new Vector3(0.03f, 0.17f, 0.14f), iron, true);
                    break;
                case NpcWeapon.Hammer:
                    Acc(root, new Vector3(0, 0, 0.2f), new Vector3(0.04f, 0.04f, 0.55f), wood, true);
                    Acc(root, new Vector3(0, 0, 0.47f), new Vector3(0.12f, 0.12f, 0.2f), iron * 0.8f, true);
                    break;
                case NpcWeapon.Spear:
                    Acc(root, new Vector3(0, 0, 0.35f), new Vector3(0.035f, 0.035f, 1.5f), wood, true);
                    Acc(root, new Vector3(0, 0, 1.15f), new Vector3(0.06f, 0.02f, 0.18f), iron, true);
                    break;
                case NpcWeapon.Pitchfork:
                    root.localRotation = Quaternion.Euler(-80f, 0, 0); // tenue verticale
                    Acc(root, new Vector3(0, 0, 0.3f), new Vector3(0.035f, 0.035f, 1.3f), wood, true);
                    Acc(root, new Vector3(0, 0, 0.95f), new Vector3(0.2f, 0.025f, 0.03f), iron);
                    foreach (var x in new[] { -0.09f, 0f, 0.09f }) Acc(root, new Vector3(x, 0, 1.05f), new Vector3(0.025f, 0.025f, 0.18f), iron);
                    break;
                case NpcWeapon.Staff:
                    root.localRotation = Quaternion.Euler(-80f, 0, 0);
                    Acc(root, new Vector3(0, 0, 0.35f), new Vector3(0.045f, 0.045f, 1.5f), new Color(0.3f, 0.2f, 0.12f), true);
                    Acc(root, new Vector3(0, 0, 1.12f), new Vector3(0.12f, 0.12f, 0.12f), f == Faction.Monster ? new Color(0.7f, 0.2f, 1f) : new Color(0.3f, 0.8f, 1f), false, true);
                    break;
                case NpcWeapon.Rod:
                    root.localRotation = Quaternion.Euler(-40f, 0, 0);
                    Acc(root, new Vector3(0, 0, 0.6f), new Vector3(0.02f, 0.02f, 1.3f), wood);
                    break;
                case NpcWeapon.Book:
                    Acc(root, new Vector3(0, 0.02f, 0.05f), new Vector3(0.05f, 0.18f, 0.14f), new Color(0.5f, 0.15f, 0.12f));
                    break;
                case NpcWeapon.Shield:
                    root.localPosition = new Vector3(-0.08f, -0.05f, 0.04f);
                    Acc(root, Vector3.zero, new Vector3(0.04f, 0.5f, 0.38f), new Color(0.55f, 0.35f, 0.18f), true);
                    Acc(root, new Vector3(-0.025f, 0, 0), new Vector3(0.01f, 0.2f, 0.16f), new Color(0.85f, 0.7f, 0.2f));
                    break;
                case NpcWeapon.Bow:
                    // Arc vertical dans la main gauche quand le bras vise vers l'avant
                    root.localPosition = new Vector3(0, -0.18f, 0);
                    Acc(root, Vector3.zero, new Vector3(0.04f, 0.04f, 0.14f), new Color(0.3f, 0.2f, 0.12f));
                    foreach (var sz in new[] { -1f, 1f })
                    {
                        var limb = Acc(root, new Vector3(0, -0.04f, sz * 0.25f), new Vector3(0.03f, 0.03f, 0.34f), wood);
                        limb.transform.localRotation = Quaternion.Euler(sz * 12f, 0, 0);
                    }
                    Acc(root, new Vector3(0, -0.12f, 0), new Vector3(0.006f, 0.006f, 0.8f), new Color(0.9f, 0.88f, 0.8f), false, true);
                    break;
            }
        }

        // ───────────────────────── Décisions ─────────────────────────
        /// <summary>Captures de contrôle : les personnages importés marchent vers ce point.</summary>
        public static Vector3? DebugGoal;

        void ChooseGoal(VRRig rig, out Vector3 target, out float stopDist, out float speedMul, out bool aggressive)
        {
            var me = _pelvis.transform.position;
            target = me; stopDist = 0.85f; speedMul = 1f; aggressive = false;
            _targetChar = null; _targetAnimal = null;
            if (DebugGoal.HasValue && Spec != null && Spec.Model != null) { target = DebugGoal.Value; stopDist = 0.3f; return; }
            if (Kind == EnemyKind.Dummy || _speed <= 0f) { stopDist = 99f; return; }
            if (Peaceful) { Wander(ref target, 3f, ref speedMul); return; }
            bool ranged = Spec != null && (Spec.Ranged || Spec.Mage);

            if (IsHostile)
            {
                float best = 16f;
                bool playerOk = rig != null && Settings.EnemiesAttack && !Powers.Invisible;
                if (playerOk) { float d = Vector3.Distance(rig.Head.position, me); if (d < 30f) { best = Mathf.Min(d, 30f); target = rig.Head.position; aggressive = true; } }
                foreach (var o in All)
                {
                    if (o == this || o == null || !o.Alive || o.IsHostile || o.Kind == EnemyKind.Dummy) continue;
                    float d = Vector3.Distance(o._chest.transform.position, me);
                    if (d < best - 0.5f) { best = d; target = o._chest.transform.position; _targetChar = o; aggressive = true; }
                }
                stopDist = ranged ? 8f : 0.85f;
                if (!aggressive) Wander(ref target, 12f, ref speedMul);
                return;
            }

            if (Faction == Faction.Ally)
            {
                float best = 18f;
                foreach (var o in All)
                {
                    if (o == this || o == null || !o.Alive || !o.IsHostile) continue;
                    float d = Vector3.Distance(o._chest.transform.position, me);
                    if (d < best) { best = d; target = o._chest.transform.position; _targetChar = o; aggressive = true; }
                }
                foreach (var a in Animal.All)
                {
                    if (a == null || a.Sp.Temper != Temper.Hostile) continue;
                    float d = Vector3.Distance(a.transform.position, me);
                    if (d < best) { best = d; target = a.transform.position; _targetChar = null; _targetAnimal = a; aggressive = true; }
                }
                if (aggressive) { stopDist = ranged ? 7f : 1f; speedMul = 1.3f; return; }
                if (Spec != null && Spec.FollowPlayer && rig != null && Vector3.Distance(rig.Head.position, me) < 40f)
                {
                    target = rig.Head.position; stopDist = 3f;
                    speedMul = Vector3.Distance(rig.Head.position, me) > 8f ? 1.6f : 1f;
                    return;
                }
                Wander(ref target, 9f, ref speedMul);
                return;
            }

            // Villageois : fuit les dangers, sinon se promène autour de chez lui
            RagdollEnemy threat = null; float tb = 8f;
            foreach (var o in All)
            {
                if (o == null || !o.Alive || !o.IsHostile) continue;
                float d = Vector3.Distance(o._chest.transform.position, me);
                if (d < tb) { tb = d; threat = o; }
            }
            if (threat != null)
            {
                var away = me - threat._chest.transform.position; away.y = 0f;
                target = me + away.normalized * 6f; stopDist = 0.2f; speedMul = 1.9f;
                return;
            }
            Wander(ref target, 10f, ref speedMul);
        }

        void Wander(ref Vector3 target, float radius, ref float speedMul)
        {
            var me = _pelvis.transform.position;
            if (Time.time > _nextWander || _wander == Vector3.zero)
            {
                _nextWander = Time.time + Random.Range(4f, 10f);
                if (Random.value < 0.35f) _wander = me; // pause
                else
                {
                    var p = _home + new Vector3(Random.Range(-radius, radius), 0, Random.Range(-radius, radius));
                    var w = VoxelWorld.Instance;
                    if (w != null && !w.IsWater(new Vector3(p.x, VoxelWorld.SeaLevel + 0.5f, p.z))) _wander = p;
                    else _wander = me;
                }
            }
            target = _wander;
            speedMul = 0.55f;
        }

        // ───────────────────────── Animation et attaques ─────────────────────────
        float _guardUntil, _nextGuardRoll;

        void AnimateCharacter(float swing, float dt, bool aggressive, float dist)
        {
            bool ranged = Spec.Ranged || Spec.Mage;
            // Garde : un coup arrive vers la tête, il lève les avant-bras pour se protéger
            var rg = VRRig.Instance;
            if (aggressive && !ranged && rg != null && _attackT < 0f && Time.time > _nextGuardRoll)
                foreach (var h in new[] { rg.LeftHand, rg.RightHand })
                {
                    var b = h.Held != null ? h.Held : h.Body;
                    if (b == null || b.linearVelocity.sqrMagnitude < 9f || (b.position - _head.transform.position).sqrMagnitude > 1.7f) continue;
                    _nextGuardRoll = Time.time + 0.8f;
                    if (IsHostile && MeleeFighter && TryDodge(rg.Head.position)) break;
                    if (Random.value < 0.6f) _guardUntil = Time.time + 0.7f;
                    break;
                }
            if (Time.time < _guardUntil && _attackT < 0f && !ranged && !Exposed)
            {
                Pose(_uArmL, -118f, 0, 28f); Pose(_lArmL, -110f);
                Pose(_uArmR, -118f, 0, -28f); Pose(_lArmR, -110f);
                return;
            }
            if (_attackT >= 0f)
            {
                ParryStep(rg);
                if (_attackT >= 0f) AttackPose(dt);
            }
            else if (aggressive && ranged && dist < 26f)
            {
                // Viser : bras gauche tendu (arc ou bâton), bras droit qui tire la corde
                Pose(_uArmL, -88f, 0, 0); Pose(_lArmL, 0f);
                Pose(_uArmR, Spec.Ranged ? -88f : -60f, Spec.Ranged ? -25f : 0f, 0); Pose(_lArmR, Spec.Ranged ? -70f : -10f);
            }
            else if (Time.time < _bubbleUntil)
            {
                // Salue en parlant
                Pose(_uArmR, -160f + Mathf.Sin(Time.time * 8f) * 15f, 0, 20f); Pose(_lArmR, -20f);
                Pose(_uArmL, -swing * 0.4f); Pose(_lArmL, -10f);
            }
            else
            {
                // Bras qui balancent en marchant ; arme pointée devant si en garde
                float guard = aggressive && !ranged ? -35f : 0f;
                Pose(_uArmL, -swing * 0.5f); Pose(_lArmL, -12f);
                Pose(_uArmR, guard + swing * 0.5f); Pose(_lArmR, aggressive && !ranged ? -60f : -12f);
            }
        }

        void CharacterAttack(VRRig rig, Vector3 target, float dist, bool aggressive)
        {
            if (!aggressive || _hitDamage <= 0f) return;
            if (IsHostile && _targetChar == null && _targetAnimal == null && (!Settings.EnemiesAttack || Powers.Invisible)) return;
            var sp = Spec;
            // Bras cassé : plus d'arme à deux mains ; il continue de l'autre main, ou renonce
            bool rightOk = ArmOk(true), leftOk = ArmOk(false);
            if ((!rightOk && (!leftOk || sp.Ranged || sp.Mage || sp.Gunner)) || (sp.Ranged && !leftOk)) return;
            if (sp.Gunner && _gun != null) { GunAttack(rig, target, dist); return; }
            if (sp.Ranged || sp.Mage)
            {
                if (Time.time < _nextShot || dist > 26f || dist < 1.5f) return;
                var from = _chest.transform.position + Vector3.up * 0.3f + _chest.transform.forward * 0.55f;
                if (Physics.Linecast(from, target, Layers.WorldMask, QueryTriggerInteraction.Ignore)) return; // pas de vue
                _nextShot = Time.time + (sp.Mage ? Random.Range(2.5f, 3.5f) : Random.Range(1.8f, 2.6f));
                var aim = target + Vector3.up * (dist * 0.025f) + Random.insideUnitSphere * 0.25f;
                var dir = (aim - from).normalized;
                if (sp.Mage) MagicOrb.Cast(from, dir * 12f, _hitDamage, IsHostile, this);
                else Arrow.Shoot(from, Quaternion.LookRotation(dir), dir * 30f, IsHostile, _hitDamage, _parts);
                Sfx.Play(sp.Mage ? "combat/swish_heavy" : "combat/bow_release", from, 0.7f, sp.Mage ? 0.7f : 1f);
                return;
            }
            bool longArm = sp.Weapon == NpcWeapon.Spear || Items.ItemFactory.BaseOf(sp.Held) == Items.ItemKind.Spear;
            float reach = (longArm ? 1.9f : sp.Weapon == NpcWeapon.None && sp.Held == Items.ItemKind.Count ? 1f : 1.4f) * _scale;
            if (dist < reach && Time.time > _nextAttack && Mathf.Abs(target.y - _head.transform.position.y) < 1.4f)
            {
                if (IsHostile && _targetChar == null && _targetAnimal == null && MeleeFighter && Time.time > _engageUntil) return;   // il attend son tour
                _engageUntil = Time.time + 4f;
                _nextAttack = Time.time + Random.Range(1.25f, 1.9f);
                _attackStyle = !rightOk ? 3 : longArm ? 2 : Random.Range(0, 3);
                _attackT = 0f;
                _attackHitDone = false;
                Sfx.Play(Spec != null && Spec.Weapon != NpcWeapon.None ? "combat/swish_heavy" : "combat/swish_light", _chest.transform.position, 0.5f, 1f);
            }
        }

        /// <summary>Coup porté à un autre personnage ou à un animal (le joueur, lui, est touché physiquement).</summary>
        void HitTargetNpc()
        {
            var me = _chest.transform.position;
            float reach = (Spec != null && Spec.Weapon == NpcWeapon.Spear ? 2.2f : 1.7f) * _scale;
            if (_targetChar != null && _targetChar.Alive && Vector3.Distance(_targetChar._chest.transform.position, me) < reach)
            {
                _targetChar.TakeDamage(_hitDamage, _targetChar._chest, false);
                _targetChar._chest.Body.AddForce((_targetChar._chest.transform.position - me).normalized * 2.5f + Vector3.up * 0.8f, ForceMode.VelocityChange);
                FX.Poof(_targetChar._chest.transform.position, _targetChar._poofColor, 8);
                bool armed = Spec != null && Spec.Armed;
                Sfx.Play(armed ? "combat/slash" : (Random.value < 0.5f ? "combat/punch_face" : "combat/punch_body"), me, 0.75f, Random.Range(0.9f, 1.1f));
                if (Settings.Gore && armed) _targetChar.GoreHit(_targetChar._chest, _targetChar._chest.transform.position + (me - _targetChar._chest.transform.position).normalized * 0.12f, _targetChar._chest.transform.position - me, _hitDamage, true, false);
            }
            else if (_targetAnimal != null && Vector3.Distance(_targetAnimal.transform.position, me) < reach + _targetAnimal.Sp.Body.z * 0.5f)
            {
                _targetAnimal.Hurt(_hitDamage, _targetAnimal.transform.position + Vector3.up * 0.5f);
                Sfx.Play(Sfx.Hit, me, 0.7f, 1f);
            }
            else if (_targetChar == null && _targetAnimal == null && _heldVis != null && IsHostile && !Powers.Invisible)
            {
                // PNJ armé (arme réelle) contre le joueur : la lame atteint plus loin que la main
                var rg = VRRig.Instance;
                if (rg != null && Vector3.Distance(rg.Head.position - Vector3.up * 0.35f, me) < reach + 0.3f)
                {
                    if (Guarded(rg)) return;
                    rg.Damage(_hitDamage * 0.7f * Settings.EnemyDamageMult);
                    Sfx.Play("combat/slash", rg.Head.position, 0.8f, Random.Range(0.9f, 1.1f));
                }
            }
        }

        // ───────────────────────── Bulles de dialogue ─────────────────────────
        void Update()
        {
            if (Spec == null || !Alive || _head == null) { if (_bubbleRoot != null) _bubbleRoot.gameObject.SetActive(false); return; }
            var rig = VRRig.Instance;
            if (rig == null) return;
            float d = Vector3.Distance(rig.Head.position, _head.transform.position);
            if (Face != null)
            {
                // Humeur : en colère au combat, apeuré blessé, souriant en parlant au joueur
                float maxH = Spec.Health > 0 ? Spec.Health : 100f;
                bool fighting = _targetChar != null || _targetAnimal != null || (IsHostile && d < 9f && !Peaceful);
                Face.SetBase(fighting ? Expression.Angry : (!IsHostile && Health < maxH * 0.35f) ? Expression.Fear : Expression.Neutral);
            }
            if (!IsHostile && d < 3.2f && Time.time > _nextTalk) Say(Spec.RandomPhrase());
            else if (IsHostile && d < 7f && Time.time > _nextTalk && Spec.Phrases != null && Random.value < 0.01f) Say(Spec.RandomPhrase());
            if (_bubbleRoot != null)
            {
                bool on = Time.time < _bubbleUntil;
                if (_bubbleRoot.gameObject.activeSelf != on) _bubbleRoot.gameObject.SetActive(on);
                if (on)
                {
                    _bubbleRoot.position = _head.transform.position + Vector3.up * 0.42f;
                    var look = _bubbleRoot.position - rig.Head.position;
                    if (look.sqrMagnitude > 0.001f) _bubbleRoot.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
                }
            }
        }

        void Say(string text)
        {
            _nextTalk = Time.time + Random.Range(8f, 14f);
            _bubbleUntil = Time.time + 3.5f;
            if (Face != null) { Face.Talk(Mathf.Clamp(text.Length * 0.07f, 0.8f, 3f)); if (!IsHostile) Face.Show(Expression.Happy, 3f); }
            if (_bubbleRoot == null)
            {
                _bubbleRoot = new GameObject("Bulle").transform;
                _bubbleRoot.SetParent(transform, false);
                var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
                DestroyImmediate(bg.GetComponent<Collider>());
                bg.transform.SetParent(_bubbleRoot, false);
                bg.transform.localPosition = new Vector3(0, 0, 0.003f);
                bg.name = "Fond";
                bg.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(new Color(0.97f, 0.97f, 0.95f));
                _bubble = WristDisplay.MakeText(_bubbleRoot, "Texte", 0.0045f, new Color(0.1f, 0.1f, 0.12f), TextAnchor.MiddleCenter);
                _bubble.alignment = TextAlignment.Center;
            }
            _bubble.text = text;
            var bgT = _bubbleRoot.Find("Fond");
            if (bgT != null) bgT.localScale = new Vector3(Mathf.Max(0.3f, text.Length * 0.024f + 0.06f), 0.1f, 1f);
            Sfx.Play(Spec != null && Spec.Skeleton ? "creatures/skeleton" : Spec != null && Spec.LongHair ? "voices/villager_f" : "voices/villager", _head.transform.position, 0.6f, 1f);
        }
    }
}
