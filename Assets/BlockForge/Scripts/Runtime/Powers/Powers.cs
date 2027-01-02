using System.Collections.Generic;
using UnityEngine;

namespace BlockForge
{
    public enum PowerKind { Passive, Hand }

    /// <summary>Fiche d'un pouvoir : nom, catégorie, type (passif ou lancé à la main avec la gâchette) et description.</summary>
    public sealed class PowerDef
    {
        public int Id; public string Name, Category, Info; public PowerKind Kind; public Color Color;
    }

    /// <summary>
    /// Les pouvoirs du joueur (plus de 55) : on en active autant qu'on veut dans le menu « Pouvoirs ».
    /// Passifs : toujours actifs. Pouvoirs de main : en « mode pouvoirs » (B maintenu), chaque gâchette lance le
    /// pouvoir choisi pour cette main (B / Y pour passer au suivant).
    /// </summary>
    public static class Powers
    {
        public static readonly List<PowerDef> All = new List<PowerDef>();
        public static readonly string[] Categories = { "Déplacement", "Attaques", "Éléments", "Esprit & temps", "Défense & corps", "Invocations & monde" };
        static readonly HashSet<int> On = new HashSet<int>();
        public static bool PowerMode;

        static int Add(string cat, string name, PowerKind kind, Color c, string info)
        {
            var d = new PowerDef { Id = All.Count, Name = name, Category = cat, Kind = kind, Color = c, Info = info };
            All.Add(d);
            return d.Id;
        }

        static readonly Color Gold = new Color(1f, 0.85f, 0.3f), Blue = new Color(0.35f, 0.75f, 1f), Red = new Color(1f, 0.35f, 0.2f), Ice = new Color(0.7f, 0.95f, 1f),
                              Purple = new Color(0.75f, 0.4f, 1f), Green = new Color(0.4f, 1f, 0.5f), White = new Color(0.95f, 0.95f, 1f), Dark = new Color(0.35f, 0.15f, 0.5f);

        // ── Déplacement ──
        public static readonly int FlySuperman = Add("Déplacement", "Vol de super-héros", PowerKind.Passive, Red, "Double appui sur A pour décoller. Bras tendus devant : vitesse maximale. Joystick : diriger, A : monter, clic joystick gauche : descendre.");
        public static readonly int FlySaiyan = Add("Déplacement", "Vol du guerrier (aura)", PowerKind.Passive, Gold, "Double appui sur A : on s'envole entouré d'une aura dorée. Vol stationnaire et précis.");
        public static readonly int SuperSpeed = Add("Déplacement", "Super vitesse", PowerKind.Passive, Blue, "Course trois fois plus rapide.");
        public static readonly int SuperJump = Add("Déplacement", "Super saut", PowerKind.Passive, Green, "Sauts trois fois plus hauts.");
        public static readonly int DoubleJump = Add("Déplacement", "Double saut", PowerKind.Passive, White, "Ressauter en l'air (A).");
        public static readonly int TripleJump = Add("Déplacement", "Triple saut", PowerKind.Passive, White, "Deux sauts supplémentaires en l'air.");
        public static readonly int Glide = Add("Déplacement", "Planeur", PowerKind.Passive, White, "Maintenir A en tombant : chute lente.");
        public static readonly int LowGravity = Add("Déplacement", "Gravité lunaire", PowerKind.Passive, White, "Le joueur pèse six fois moins.");
        public static readonly int WaterWalk = Add("Déplacement", "Marche sur l'eau", PowerKind.Passive, Blue, "L'eau porte comme un sol.");
        public static readonly int SpiderClimb = Add("Déplacement", "Grimpeur araignée", PowerKind.Passive, Red, "S'agripper à n'importe quelle paroi, même le verre.");
        public static readonly int WebSwing = Add("Déplacement", "Toile d'araignée (balancement)", PowerKind.Hand, White, "Gâchette : lancer une toile et se balancer. Lâcher : garder l'élan. Tirer la main en arrière : remonter la toile.");
        public static readonly int WebZip = Add("Déplacement", "Toile tractrice", PowerKind.Hand, White, "Gâchette : la toile vous propulse jusqu'au point visé.");
        public static readonly int Teleport = Add("Déplacement", "Téléportation", PowerKind.Hand, Purple, "Gâchette : apparaître instantanément à l'endroit visé.");
        public static readonly int Dash = Add("Déplacement", "Ruée éclair", PowerKind.Hand, Blue, "Gâchette : fonce de 12 m dans la direction visée.");
        public static readonly int HeroLanding = Add("Déplacement", "Atterrissage de héros", PowerKind.Passive, Gold, "Une chute de haut : onde de choc qui projette tout autour.");

        // ── Attaques ──
        public static readonly int Kamehameha = Add("Attaques", "Vague d'énergie (charge)", PowerKind.Hand, Blue, "Maintenir la gâchette pour charger, lâcher : rayon d'énergie dévastateur.");
        public static readonly int KiBlast = Add("Attaques", "Boules d'énergie", PowerKind.Hand, Gold, "Gâchette : rafale de petites boules d'énergie.");
        public static readonly int SpiritBomb = Add("Attaques", "Bombe d'énergie géante", PowerKind.Hand, Ice, "Maintenir : une énorme sphère grossit au-dessus de la main. Lâcher : elle part et explose.");
        public static readonly int LaserEyes = Add("Attaques", "Vision laser", PowerKind.Hand, Red, "Maintenir la gâchette : rayons laser depuis les yeux, là où l'on regarde.");
        public static readonly int Repulsor = Add("Attaques", "Répulseur de paume", PowerKind.Hand, White, "Gâchette : décharge de la paume qui projette violemment.");
        public static readonly int ForcePush = Add("Attaques", "Poussée de force", PowerKind.Hand, Purple, "Gâchette : onde invisible en cône qui renverse tout.");
        public static readonly int ForcePull = Add("Attaques", "Attraction de force", PowerKind.Hand, Purple, "Gâchette : attire vers vous tout ce qui est visé.");
        public static readonly int Telekinesis = Add("Attaques", "Télékinésie", PowerKind.Hand, Purple, "Maintenir : saisir un objet ou un ennemi à distance et le déplacer avec la main. Lâcher en lançant : il part.");
        public static readonly int SonicScream = Add("Attaques", "Onde sonique", PowerKind.Hand, White, "Gâchette : cri destructeur qui brise les blocs et étourdit.");
        public static readonly int Boulder = Add("Attaques", "Lancer de rocher", PowerKind.Hand, new Color(0.6f, 0.5f, 0.4f), "Gâchette : un rocher surgit et part en avant.");
        public static readonly int LightArrows = Add("Attaques", "Flèches de lumière", PowerKind.Hand, Gold, "Gâchette : volée de flèches lumineuses.");
        public static readonly int ExplosivePunch = Add("Attaques", "Poings explosifs", PowerKind.Passive, Red, "Chaque gros coup de poing provoque une explosion.");
        public static readonly int ThunderFist = Add("Attaques", "Poings électriques", PowerKind.Passive, Blue, "Les coups de poing électrocutent et étourdissent.");
        public static readonly int SuperStrength = Add("Attaques", "Force surhumaine", PowerKind.Passive, Red, "Coups trois fois plus puissants, lancers trois fois plus forts.");
        public static readonly int SummonBlade = Add("Attaques", "Lame d'énergie", PowerKind.Hand, Blue, "Gâchette : un katana apparaît dans la main.");

        // ── Éléments ──
        public static readonly int Fireball = Add("Éléments", "Boule de feu", PowerKind.Hand, Red, "Gâchette : boule de feu qui explose à l'impact.");
        public static readonly int Flamethrower = Add("Éléments", "Lance-flammes", PowerKind.Hand, new Color(1f, 0.55f, 0.1f), "Maintenir : jet de flammes continu.");
        public static readonly int Lightning = Add("Éléments", "Éclair en chaîne", PowerKind.Hand, Blue, "Gâchette : éclair qui rebondit d'ennemi en ennemi.");
        public static readonly int ThunderStrike = Add("Éléments", "Foudre du ciel", PowerKind.Hand, White, "Gâchette : la foudre tombe du ciel à l'endroit visé.");
        public static readonly int IceBlast = Add("Éléments", "Rafale de glace", PowerKind.Hand, Ice, "Gâchette : éclats de glace qui gèlent les ennemis sur place.");
        public static readonly int FrostBreath = Add("Éléments", "Souffle glacé", PowerKind.Hand, Ice, "Maintenir : souffle gelant continu, l'eau devient glace.");
        public static readonly int MeteorRain = Add("Éléments", "Pluie de météores", PowerKind.Hand, Red, "Gâchette : des météores s'abattent autour du point visé.");
        public static readonly int Tornado = Add("Éléments", "Tornade", PowerKind.Hand, White, "Gâchette : une tornade avance et aspire tout sur son passage.");
        public static readonly int Earthquake = Add("Éléments", "Séisme", PowerKind.Hand, new Color(0.6f, 0.45f, 0.3f), "Gâchette : on frappe le sol, tout autour tremble et vole.");
        public static readonly int FireTrail = Add("Éléments", "Traînée de feu", PowerKind.Passive, Red, "En courant, on laisse des flammes derrière soi.");

        // ── Esprit & temps ──
        public static readonly int TimeStop = Add("Esprit & temps", "Arrêt du temps", PowerKind.Hand, Purple, "Gâchette : tout se fige pendant 8 secondes, sauf vous.");
        public static readonly int SlowMotion = Add("Esprit & temps", "Temps ralenti", PowerKind.Passive, Purple, "Le monde entier ralentit (bullet time).");
        public static readonly int SpiderSense = Add("Esprit & temps", "Sens d'araignée", PowerKind.Passive, Red, "Un ennemi attaque tout près : le temps ralentit un instant.");
        public static readonly int MindControl = Add("Esprit & temps", "Contrôle mental", PowerKind.Hand, Purple, "Gâchette : l'ennemi visé devient votre allié.");
        public static readonly int Fear = Add("Esprit & temps", "Terreur", PowerKind.Hand, Dark, "Gâchette : les ennemis proches sont repoussés et paralysés de peur.");
        public static readonly int InvisibleId = Add("Esprit & temps", "Invisibilité", PowerKind.Passive, White, "Les ennemis ne vous voient plus.");
        public static readonly int MassLevitation = Add("Esprit & temps", "Lévitation de masse", PowerKind.Hand, Purple, "Gâchette : tout ce qui est autour de vous s'élève dans les airs.");
        public static readonly int BlackHole = Add("Esprit & temps", "Trou noir", PowerKind.Hand, Dark, "Gâchette : un trou noir aspire tout pendant 6 secondes puis explose.");
        public static readonly int ShrinkRay = Add("Esprit & temps", "Rayon réducteur", PowerKind.Hand, Green, "Gâchette : l'objet visé rétrécit.");
        public static readonly int GrowRay = Add("Esprit & temps", "Rayon agrandisseur", PowerKind.Hand, Green, "Gâchette : l'objet visé grandit.");

        // ── Défense & corps ──
        public static readonly int Regeneration = Add("Défense & corps", "Régénération", PowerKind.Passive, Green, "La vie remonte très vite.");
        public static readonly int SteelSkin = Add("Défense & corps", "Peau d'acier", PowerKind.Passive, new Color(0.7f, 0.7f, 0.75f), "Quatre fois moins de dégâts.");
        public static readonly int InvincibleId = Add("Défense & corps", "Invincibilité", PowerKind.Passive, Gold, "Aucun dégât.");
        public static readonly int Vampire = Add("Défense & corps", "Vampirisme", PowerKind.Passive, Red, "Frapper un ennemi vous soigne.");
        public static readonly int HealAura = Add("Défense & corps", "Aura de soin", PowerKind.Passive, Green, "Vous et vos alliés proches guérissez en continu.");
        public static readonly int Shield = Add("Défense & corps", "Bulle de protection", PowerKind.Hand, Blue, "Gâchette : bulle d'énergie qui repousse ennemis et projectiles (8 s).");
        public static readonly int NightVision = Add("Défense & corps", "Vision nocturne", PowerKind.Passive, Green, "On y voit comme en plein jour.");
        public static readonly int AquaticId = Add("Défense & corps", "Corps aquatique", PowerKind.Passive, Blue, "Nage rapide dans toutes les directions.");
        public static readonly int Magnet = Add("Défense & corps", "Aimant à objets", PowerKind.Passive, new Color(0.8f, 0.8f, 0.8f), "Les objets proches viennent vers vous.");

        // ── Invocations & monde ──
        public static readonly int SummonAllies = Add("Invocations & monde", "Invocation de chevaliers", PowerKind.Hand, Gold, "Gâchette : deux chevaliers alliés apparaissent.");
        public static readonly int Clone = Add("Invocations & monde", "Double guerrier", PowerKind.Hand, Blue, "Gâchette : un guerrier allié combat à vos côtés.");
        public static readonly int InstantWall = Add("Invocations & monde", "Mur instantané", PowerKind.Hand, new Color(0.6f, 0.6f, 0.6f), "Gâchette : un mur de pierre surgit à l'endroit visé.");
        public static readonly int PillarRise = Add("Invocations & monde", "Pilier élévateur", PowerKind.Hand, new Color(0.6f, 0.6f, 0.6f), "Gâchette : une colonne de pierre jaillit sous vos pieds et vous soulève.");
        public static readonly int TntRain = Add("Invocations & monde", "Pluie de TNT", PowerKind.Hand, Red, "Gâchette : des TNT tombent du ciel autour du point visé.");
        public static readonly int SummonWeapons = Add("Invocations & monde", "Arsenal", PowerKind.Hand, White, "Gâchette : une arme au hasard apparaît devant vous.");
        public static readonly int Bridge = Add("Invocations & monde", "Pont de lumière", PowerKind.Hand, Ice, "Gâchette : un pont de verre se construit dans la direction visée.");
        // ── v0.30 (toujours à la fin : les numéros sont enregistrés) ──
        public static readonly int XRay = Add("Défense & corps", "Vision rayons X", PowerKind.Passive, Ice, "Vois le squelette et le cœur des corps proches à travers la peau. Os fêlés en orange, os brisés en rouge.");

        // ── État ──
        public static bool Has(int id) => On.Contains(id);
        public static void Set(int id, bool on) { if (on) On.Add(id); else On.Remove(id); Save(); PowerSystem.Instance?.OnChanged(); }
        public static void Toggle(int id) => Set(id, !Has(id));
        public static void Clear() { On.Clear(); PowerMode = false; Save(); PowerSystem.Instance?.OnChanged(); }
        public static int Count => On.Count;
        public static List<PowerDef> HandPowers()
        {
            var l = new List<PowerDef>();
            foreach (var d in All) if (d.Kind == PowerKind.Hand && On.Contains(d.Id)) l.Add(d);
            return l;
        }

        // Effets des passifs, lus par le joueur
        public static float SpeedMult => (Has(SuperSpeed) ? 3f : 1f) * LiveSpeed;
        public static float JumpMult => (Has(SuperJump) ? 2.2f : 1f) * LiveJump;
        /// <summary>Effets temporaires du mode Live (spectateurs).</summary>
        public static float LiveSpeed = 1f, LiveJump = 1f;
        public static bool LiveInvincible;
        public static float GravityMult => Has(LowGravity) ? 0.18f : 1f;
        public static int AirJumps => Has(TripleJump) ? 2 : Has(DoubleJump) ? 1 : 0;
        public static float DamageTaken => Has(SteelSkin) ? 0.25f : 1f;
        public static bool Invisible => Has(InvisibleId);
        public static float StrengthMult => Has(SuperStrength) ? 3f : 1f;
        /// <summary>Les gâchettes servent aux pouvoirs (et plus au laser de construction).</summary>
        public static bool HandsBusy => PowerMode && HandPowers().Count > 0;

        public static void Load()
        {
            On.Clear();
            var s = PlayerPrefs.GetString("bf_powers", "");
            foreach (var p in s.Split(',')) if (int.TryParse(p, out var i) && i >= 0 && i < All.Count) On.Add(i);
            PowerMode = PlayerPrefs.GetInt("bf_powermode", 0) == 1;
        }

        public static void Save()
        {
            PlayerPrefs.SetString("bf_powers", string.Join(",", On));
            PlayerPrefs.SetInt("bf_powermode", PowerMode ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
