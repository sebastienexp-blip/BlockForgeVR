using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace BlockForge.Live
{
    public enum LiveTrigger { Cadeau, Commentaire, Likes, Abonnement, Partage, Arrivee }

    public enum LiveAct
    {
        Zombie, Horde, Boss, Pnj, Allie, Animal, Arme, PluieArmes, Objet,
        Explosion, Meteores, Foudre, PluieTnt, PluieBlocs, Meteo, Nuit, Jour,
        GraviteLune, Ralenti, Propulsion, Soin, Degats, Tour, Mur, Cage,
        FeuArtifice, Remerciement, ToutSupprimer, TousAuSol, Teleportation,
        // v0.28 : 50 interactions de plus
        Ennemi, PluieZombies, Invasion, Bagarre, GardeDuCorps, Tireurs, ArmeeAllies, Troupeau, Zoo, PluieAnimaux,
        Coffre, PluieNourriture, PluieOr, PluieBallons, PluieCaisses, PluieFleches, Maison, Pyramide, Escalier, ArbreGeant,
        Trappe, Piscine, Inondation, ChampDeMines, BombeNucleaire, FrappeAerienne, Tornade, TrouNoir, OndeDeChoc, Seisme,
        Aimant, Levitation, GraviteInversee, GraviteLourde, SuperSaut, Vitesse, Invincible, Brouillard, Eclipse, TempsAccelere,
        Purge, Geler, Fete, Confettis, CommentaireGeant, PhotoGeante, Statue, RoueChance, ToutNormal, Glissade,
        Familier,
        // v0.29
        PluiePoissons, BouquetFinal, VoteDuChat, Trampolines, Aurore, Gadget, Voyage, Hyperespace, RaidPirates, Ovni, EtoilesFilantes, CreditsSpatiaux, VerGeant,
        // v0.30
        Ovation, Duel, Gladiateurs, CrochePied, MotoVolante,
        Count
    }

    public enum LiveCat { Creatures, Objets, Construction, Destruction, Ciel, Physique, Joueur, Special }

    /// <summary>Une règle « déclencheur → action », entièrement réglable dans le jeu (onglet Live de la montre).</summary>
    [Serializable]
    public sealed class LiveRule
    {
        public bool on = true;
        public LiveTrigger trig;
        public string gift = "";        // nom du cadeau (vide = n'importe lequel)
        public int minValue;            // valeur minimale du cadeau (0 = aucune)
        public string word = "";        // mot-clé du commentaire (vide = n'importe quel commentaire)
        public int likeEvery = 100;     // tous les N likes
        public LiveAct act;
        public string what = "";        // précision : nom du PNJ, de l'animal, de l'arme, de la météo, du bloc… (vide = au hasard)
        public int count = 1;
        public float power = 1f;
        public float duration = 15f;
        public bool combo = true;       // multiplier par le nombre de cadeaux envoyés d'un coup
        public int maxCount = 20;
        public float cooldown;          // délai minimal entre deux déclenchements (toutes personnes)
        public float userCooldown;      // délai minimal par spectateur
        public int chance = 100;        // probabilité (%)
        public bool announce = true;    // grand message « Merci … » devant le joueur
        public bool tag = true;         // pseudo du spectateur au-dessus de ce qui apparaît

        [NonSerialized] public float lastFire = -9999f;
        [NonSerialized] public Dictionary<string, float> lastByUser = new Dictionary<string, float>();
        [NonSerialized] public long likeMark;

        public LiveRule Copy() { var r = (LiveRule)MemberwiseClone(); r.lastByUser = new Dictionary<string, float>(); r.lastFire = -9999f; return r; }
    }

    [Serializable]
    public sealed class GiftPrice { public string name; public int coins; }

    [Serializable]
    public sealed class LiveConfig
    {
        public List<LiveRule> rules = new List<LiveRule>();
        public int feedMode;            // 0 montre, 1 devant les yeux, 2 masqué
        public int feedLines = 9;
        public float feedSize = 1f;
        public bool showLikes, showJoins = true, showGifts = true, showFollows = true;
        public bool alerts = true, tags = true;
        public int maxNpc = 25;
        public int actionsPerSecond = 4;
        public float spawnMin = 4f, spawnMax = 10f;   // distance d'apparition autour du joueur
        public bool paused;
        // Modération
        public List<string> banned = new List<string>();      // identifiants bannis (leurs messages et actions sont ignorés)
        public bool protectPlayer;                             // bloque les actions qui touchent le joueur (dégâts, propulsion, téléport, cage…)
        public bool filterWords = true;                        // masque les commentaires grossiers
        public List<string> badWords = new List<string> { "con", "connard", "pute", "salope", "encule", "enculé", "fdp", "ntm", "nique", "batard", "bâtard", "merde" };
        public bool calm;                                      // mode calme : quantités et puissances divisées par deux
        public float globalCooldown;                           // délai minimal entre deux actions, toutes règles confondues
        public bool followersOnly;                             // réservé à ceux qui ont envoyé au moins un cadeau ou suivi
        public int maxQueue = 40;
        // Affichage avancé
        public float alertSeconds = 3.2f;
        public bool alertSound = true;
        public float tagScale = 1f;
        public bool showPhotos = true;
        public bool showActions = true;                         // lignes « → action » dans le fil
        public bool likeGoal = true;                            // barre d'objectif de likes au-dessus de la montre
        // Familiers
        public bool petsReturn = true;                          // le familier revient quand son maître écrit / like / offre
        public int petsMax = 30;                                // familiers présents en même temps
        public int petsAtStart = 8;                             // familiers déjà là au lancement
        // Panneau des cadeaux et effets (dans le monde)
        // Événements : vote du chat, objectif de pièces
        public int rev;                                         // version des réglages (ajout des nouvelles règles)
        public int voteEvery = 0, voteOptions = 3;              // minutes entre deux votes automatiques (0 = à la main)
        public float voteSeconds = 30f;
        public int goalCoins = 0, goalAct = (int)LiveAct.Fete;   // objectif de pièces (0 = pas d'objectif)
        public bool goalRepeat = true;
        public bool boardShow = true;
        public float boardX, boardY = -999f, boardZ, boardYaw, boardScale = 1f;
        public bool boardCoins = true, boardCommands = true, boardLikes = true;
        public List<GiftPrice> prices = new List<GiftPrice>();   // prix appris pendant les lives
    }

    /// <summary>Moteur de règles : reçoit les événements du live et déclenche les actions configurées.</summary>
    public static class LiveRules
    {
        public static LiveConfig Cfg = new LiveConfig();
        public static readonly List<string> RecentGifts = new List<string>();
        public static readonly List<string> RecentWords = new List<string>();
        static long _likes;
        static string PathFile => System.IO.Path.Combine(Application.persistentDataPath, "live_rules.json");

        /// <summary>Cadeaux TikTok courants (noms envoyés par TikTok, du moins cher au plus cher).</summary>
        public static readonly string[] CommonGifts =
        {
            "Rose", "TikTok", "GG", "Ice Cream Cone", "Heart Me", "Finger Heart", "Friendship Necklace", "Doughnut",
            "Perfume", "Hand Hearts", "Confetti", "Hand Wave", "Cap", "Corgi", "Sunglasses", "Hat and Mustache",
            "Money Gun", "Swan", "Galaxy", "Fireworks", "Train", "Gaming Chair", "Sports Car", "Interstellar",
            "Rosa Nebula", "Lion", "Universe", "TikTok Universe"
        };

        public static readonly string[] PresetWords =
        {
            "!zombie", "!horde", "!boss", "!pnj", "!ami", "!vache", "!animal", "!arme", "!armes", "!boom", "!meteore",
            "!foudre", "!tnt", "!blocs", "!pluie", "!orage", "!neige", "!soleil", "!nuit", "!jour", "!lune", "!ralenti",
            "!saut", "!soin", "!tour", "!mur", "!cage", "!feu", "!ko", "!teleport", "!merci", "bonjour",
            "!photo", "!tornade", "!roue", "!fete", "!dis", "!troupeau", "!statue", "!aimant", "!trounoir", "!maison", "!coffre", "!or",
            "!confettis", "!seisme", "!geler", "!purge", "!invasion", "!bagarre", "!garde", "!zoo", "!pyramide", "!escalier", "!piscine", "!vitesse", "!familier", "!chien", "!chat", "!poisson", "!fusee", "!vote", "!trampoline", "!aurore", "!gadget"
        };

        public static readonly string[] TrigNames = { "Cadeau", "Commentaire", "Likes", "Abonnement", "Partage", "Arrivée" };
        public static readonly string[] ActNames =
        {
            "Zombie", "Horde de zombies", "Boss géant", "PNJ", "Allié", "Animal", "Arme dans la main", "Pluie d'armes", "Objet",
            "Explosion", "Pluie de météores", "Foudre", "Pluie de TNT", "Pluie de blocs", "Météo", "Nuit", "Jour",
            "Gravité lunaire", "Ralenti", "Propulsion", "Soin", "Dégâts au joueur", "Tour de blocs", "Mur de blocs", "Cage",
            "Feu d'artifice", "Remerciement", "Tout supprimer", "Tout le monde au sol", "Téléportation",
            "Ennemi (type)", "Pluie de zombies", "Invasion (tout autour)", "Bagarre alliés/zombies", "Garde du corps", "Tireurs armés",
            "Armée d'alliés", "Troupeau", "Zoo", "Pluie d'animaux",
            "Coffre au trésor", "Pluie de nourriture", "Pluie d'or", "Pluie de ballons", "Pluie de caisses", "Pluie de flèches",
            "Maison", "Pyramide", "Escalier vers le ciel", "Arbre géant",
            "Trappe sous le joueur", "Piscine", "Inondation", "Champ de mines", "Bombe nucléaire", "Frappe aérienne",
            "Tornade", "Trou noir", "Onde de choc", "Séisme",
            "Aimant à objets", "Lévitation", "Gravité inversée", "Gravité lourde", "Super saut", "Super vitesse", "Invincible",
            "Brouillard", "Éclipse", "Temps accéléré",
            "Purge des ennemis", "Geler tout le monde", "Fête", "Confettis", "Commentaire en grand", "Photo géante",
            "Statue du spectateur", "Roue de la chance", "Tout redevient normal", "Tout rebondit",
            "Familier (chien ou chat)",
            "Pluie de poissons", "Bouquet final (fusées)", "Vote du chat", "Trampolines", "Aurore boréale", "Gadget dans la main", "Voyage vers une planète", "Hyperespace (autre système)",
            "Raid de vaisseaux pirates", "OVNI (enlèvement)", "Pluie d'étoiles filantes", "Crédits spatiaux offerts", "Ver géant",
            "Ovation du public", "Duel contre le joueur", "Combat de gladiateurs", "Croche-pied général", "Moto volante"
        };

        public static readonly string[] CatNames = { "Créatures", "Objets", "Constructions", "Destruction", "Ciel & météo", "Physique", "Joueur", "Spécial" };

        public static LiveCat CatOf(LiveAct a)
        {
            switch (a)
            {
                case LiveAct.Zombie: case LiveAct.Horde: case LiveAct.Boss: case LiveAct.Pnj: case LiveAct.Allie: case LiveAct.Animal:
                case LiveAct.Ennemi: case LiveAct.PluieZombies: case LiveAct.Invasion: case LiveAct.Bagarre: case LiveAct.GardeDuCorps:
                case LiveAct.Tireurs: case LiveAct.ArmeeAllies: case LiveAct.Troupeau: case LiveAct.Zoo: case LiveAct.PluieAnimaux: case LiveAct.Familier: case LiveAct.RaidPirates: case LiveAct.Ovni: case LiveAct.VerGeant: case LiveAct.Duel: case LiveAct.Gladiateurs:
                    return LiveCat.Creatures;
                case LiveAct.Arme: case LiveAct.PluieArmes: case LiveAct.Objet: case LiveAct.Coffre: case LiveAct.PluieNourriture:
                case LiveAct.PluieOr: case LiveAct.PluieBallons: case LiveAct.PluieCaisses: case LiveAct.PluieFleches: case LiveAct.PluieBlocs: case LiveAct.PluiePoissons: case LiveAct.Gadget:
                    return LiveCat.Objets;
                case LiveAct.Tour: case LiveAct.Mur: case LiveAct.Cage: case LiveAct.Maison: case LiveAct.Pyramide: case LiveAct.Escalier:
                case LiveAct.ArbreGeant: case LiveAct.Piscine: case LiveAct.Statue: case LiveAct.Trampolines:
                    return LiveCat.Construction;
                case LiveAct.Explosion: case LiveAct.Meteores: case LiveAct.Foudre: case LiveAct.PluieTnt: case LiveAct.Trappe: case LiveAct.Inondation:
                case LiveAct.ChampDeMines: case LiveAct.BombeNucleaire: case LiveAct.FrappeAerienne: case LiveAct.Seisme: case LiveAct.Purge:
                    return LiveCat.Destruction;
                case LiveAct.Meteo: case LiveAct.Nuit: case LiveAct.Jour: case LiveAct.Brouillard: case LiveAct.Eclipse: case LiveAct.TempsAccelere:
                case LiveAct.FeuArtifice: case LiveAct.Confettis: case LiveAct.BouquetFinal: case LiveAct.Aurore: case LiveAct.EtoilesFilantes:
                    return LiveCat.Ciel;
                case LiveAct.GraviteLune: case LiveAct.Ralenti: case LiveAct.Tornade: case LiveAct.TrouNoir: case LiveAct.OndeDeChoc: case LiveAct.Aimant:
                case LiveAct.Levitation: case LiveAct.GraviteInversee: case LiveAct.GraviteLourde: case LiveAct.TousAuSol: case LiveAct.CrochePied: case LiveAct.Geler: case LiveAct.Glissade:
                    return LiveCat.Physique;
                case LiveAct.Propulsion: case LiveAct.Soin: case LiveAct.Degats: case LiveAct.Teleportation: case LiveAct.SuperSaut: case LiveAct.Vitesse: case LiveAct.Invincible:
                    return LiveCat.Joueur;
                default: return LiveCat.Special;
            }
        }

        /// <summary>Actions qui touchent directement le joueur (bloquables dans l'onglet Modération).</summary>
        public static bool HarmsPlayer(LiveAct a) => a == LiveAct.Degats || a == LiveAct.Propulsion || a == LiveAct.Teleportation || a == LiveAct.Cage
            || a == LiveAct.Trappe || a == LiveAct.GraviteInversee || a == LiveAct.BombeNucleaire || a == LiveAct.Voyage || a == LiveAct.Hyperespace || a == LiveAct.VerGeant;

        public static List<LiveAct> ActsIn(LiveCat c)
        {
            var l = new List<LiveAct>();
            for (int i = 0; i < (int)LiveAct.Count; i++) if (CatOf((LiveAct)i) == c) l.Add((LiveAct)i);
            return l;
        }

        /// <summary>Paramètres utiles pour chaque action (affichage de l'éditeur).</summary>
        public static bool UsesCount(LiveAct a) => CountActs.Contains(a) || a == LiveAct.Zombie || a == LiveAct.Horde || a == LiveAct.Pnj || a == LiveAct.Allie || a == LiveAct.Animal
            || a == LiveAct.PluieArmes || a == LiveAct.Objet || a == LiveAct.Meteores || a == LiveAct.Foudre || a == LiveAct.PluieTnt || a == LiveAct.PluieBlocs
            || a == LiveAct.FeuArtifice || a == LiveAct.Boss || a == LiveAct.Explosion;
        static readonly HashSet<LiveAct> CountActs = new HashSet<LiveAct>
        {
            LiveAct.Ennemi, LiveAct.PluieZombies, LiveAct.Invasion, LiveAct.Bagarre, LiveAct.GardeDuCorps, LiveAct.Tireurs, LiveAct.ArmeeAllies,
            LiveAct.Troupeau, LiveAct.Zoo, LiveAct.PluieAnimaux, LiveAct.Coffre, LiveAct.PluieNourriture, LiveAct.PluieOr, LiveAct.PluieBallons,
            LiveAct.PluieCaisses, LiveAct.PluieFleches, LiveAct.ChampDeMines, LiveAct.FrappeAerienne, LiveAct.Confettis, LiveAct.PluiePoissons, LiveAct.BouquetFinal, LiveAct.Trampolines, LiveAct.RaidPirates, LiveAct.CreditsSpatiaux, LiveAct.Gladiateurs
        };
        static readonly HashSet<LiveAct> PowerActs = new HashSet<LiveAct>
        {
            LiveAct.BombeNucleaire, LiveAct.FrappeAerienne, LiveAct.Tornade, LiveAct.TrouNoir, LiveAct.OndeDeChoc, LiveAct.Seisme, LiveAct.Aimant,
            LiveAct.ArbreGeant, LiveAct.Pyramide, LiveAct.Escalier, LiveAct.Inondation, LiveAct.Piscine, LiveAct.SuperSaut, LiveAct.Vitesse, LiveAct.Trappe, LiveAct.VerGeant, LiveAct.Duel, LiveAct.CrochePied
        };
        static readonly HashSet<LiveAct> DurationActs = new HashSet<LiveAct>
        {
            LiveAct.Tornade, LiveAct.TrouNoir, LiveAct.Seisme, LiveAct.Aimant, LiveAct.Levitation, LiveAct.GraviteInversee, LiveAct.GraviteLourde,
            LiveAct.SuperSaut, LiveAct.Vitesse, LiveAct.Invincible, LiveAct.Brouillard, LiveAct.Eclipse, LiveAct.TempsAccelere, LiveAct.Geler, LiveAct.Glissade, LiveAct.Fete, LiveAct.Aurore, LiveAct.Trampolines, LiveAct.EtoilesFilantes
        };
        static readonly HashSet<LiveAct> WhatActs = new HashSet<LiveAct>
        {
            LiveAct.Ennemi, LiveAct.Troupeau, LiveAct.PluieAnimaux, LiveAct.GardeDuCorps, LiveAct.Familier, LiveAct.Maison, LiveAct.Pyramide, LiveAct.Escalier, LiveAct.Statue, LiveAct.Gadget
        };

        public static bool UsesPower(LiveAct a) => PowerActs.Contains(a) || a == LiveAct.Boss || a == LiveAct.Explosion || a == LiveAct.Meteores || a == LiveAct.Foudre || a == LiveAct.Propulsion
            || a == LiveAct.Soin || a == LiveAct.Degats || a == LiveAct.Tour || a == LiveAct.Mur || a == LiveAct.TousAuSol || a == LiveAct.PluieTnt;
        public static bool UsesDuration(LiveAct a) => DurationActs.Contains(a) || a == LiveAct.GraviteLune || a == LiveAct.Ralenti || a == LiveAct.Meteo;
        public static bool UsesWhat(LiveAct a) => WhatActs.Contains(a) || a == LiveAct.Pnj || a == LiveAct.Allie || a == LiveAct.Animal || a == LiveAct.Arme || a == LiveAct.PluieArmes
            || a == LiveAct.Objet || a == LiveAct.Meteo || a == LiveAct.PluieBlocs || a == LiveAct.Tour || a == LiveAct.Mur || a == LiveAct.Cage;

        // ───────────── sauvegarde ─────────────
        public static void Load()
        {
            try
            {
                if (File.Exists(PathFile))
                {
                    var c = JsonUtility.FromJson<LiveConfig>(File.ReadAllText(PathFile));
                    if (c != null && c.rules != null)
                    {
                        Cfg = c;
                        if (Cfg.rev < 29) { Cfg.rules.AddRange(V29Rules().FindAll(nr => !Cfg.rules.Exists(x => x.trig == nr.trig && x.gift == nr.gift && x.word == nr.word))); Cfg.rev = 29; try { File.WriteAllText(PathFile, JsonUtility.ToJson(Cfg, true)); } catch { } }
                        if (Cfg.rev < 30) { Cfg.rules.AddRange(V30Rules().FindAll(nr => !Cfg.rules.Exists(x => x.trig == nr.trig && x.gift == nr.gift && x.word == nr.word))); Cfg.rev = 30; try { File.WriteAllText(PathFile, JsonUtility.ToJson(Cfg, true)); } catch { } }
                        foreach (var r in Cfg.rules) r.lastByUser = new Dictionary<string, float>();
                        ApplyDisplay(); return;
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("[Live] Règles illisibles : " + e.Message); }
            Cfg = Defaults();
            ApplyDisplay();
        }

        public static void Save()
        {
            try { File.WriteAllText(PathFile, JsonUtility.ToJson(Cfg, true)); }
            catch (Exception e) { Debug.LogWarning("[Live] Sauvegarde impossible : " + e.Message); }
            ApplyDisplay();
        }

        public static void ResetDefaults() { var keep = Cfg; Cfg = Defaults(); Cfg.banned = keep.banned; Save(); }

        // Profils de règles (3 emplacements) : par exemple « live calme », « live chaos », « live quiz »
        static string ProfilePath(int i) => System.IO.Path.Combine(Application.persistentDataPath, "live_profil_" + i + ".json");
        public static bool ProfileExists(int i) => File.Exists(ProfilePath(i));
        public static void SaveProfile(int i) { try { File.WriteAllText(ProfilePath(i), JsonUtility.ToJson(Cfg, true)); } catch { } }
        public static void LoadProfile(int i)
        {
            try
            {
                var c = JsonUtility.FromJson<LiveConfig>(File.ReadAllText(ProfilePath(i)));
                if (c == null || c.rules == null) return;
                foreach (var r in c.rules) r.lastByUser = new Dictionary<string, float>();
                c.banned = Cfg.banned;
                Cfg = c; Save();
            }
            catch { }
        }

        public static void ApplyDisplay()
        {
            LiveFeed.Mode = Cfg.feedMode; LiveFeed.MaxLines = Mathf.Clamp(Cfg.feedLines, 3, 16); LiveFeed.Size = Mathf.Clamp(Cfg.feedSize, 0.6f, 2f);
            LiveFeed.ShowLikes = Cfg.showLikes; LiveFeed.ShowJoins = Cfg.showJoins; LiveFeed.ShowGifts = Cfg.showGifts; LiveFeed.ShowFollows = Cfg.showFollows;
            LiveFeed.Alerts = Cfg.alerts; LiveFeed.Tags = Cfg.tags;
            LiveActions.Paused = Cfg.paused; LiveActions.MaxNpc = Cfg.maxNpc;
            LiveFeed.Version++;
        }

        static LiveRule G(string gift, LiveAct a, int count = 1, string what = "", float power = 1f, bool combo = true)
            => new LiveRule { trig = LiveTrigger.Cadeau, gift = gift, act = a, count = count, what = what, power = power, combo = combo };
        static LiveRule C(string word, LiveAct a, int count = 1, string what = "", float userCd = 20f, float cd = 3f)
            => new LiveRule { trig = LiveTrigger.Commentaire, word = word, act = a, count = count, what = what, userCooldown = userCd, cooldown = cd, announce = false };

        /// <summary>Règles ajoutées en v0.29 (aussi ajoutées aux réglages déjà sauvegardés).</summary>
        static List<LiveRule> V29Rules() => new List<LiveRule>
        {
            C("!poisson", LiveAct.PluiePoissons, 1, "", 45f, 8f),
            C("!fusee", LiveAct.BouquetFinal, 1, "", 60f, 10f),
            C("!trampoline", LiveAct.Trampolines, 1, "", 40f, 8f),
            C("!aurore", LiveAct.Aurore, 1, "", 120f, 60f),
            C("!gadget", LiveAct.Gadget, 1, "", 60f, 10f),
            C("!ver", LiveAct.VerGeant, 1, "", 120f, 45f),
            C("!ovni", LiveAct.Ovni, 1, "", 60f, 20f),
            C("!pirates", LiveAct.RaidPirates, 2, "", 90f, 30f),
            C("!etoile", LiveAct.EtoilesFilantes, 1, "", 60f, 15f),
        };

        /// <summary>Règles ajoutées en v0.30.</summary>
        static List<LiveRule> V30Rules() => new List<LiveRule>
        {
            C("!bravo", LiveAct.Ovation, 1, "", 30f, 6f),
            C("!duel", LiveAct.Duel, 1, "", 90f, 20f),
            C("!gladiateur", LiveAct.Gladiateurs, 1, "", 90f, 25f),
            C("!crochepied", LiveAct.CrochePied, 1, "", 60f, 15f),
            C("!moto", LiveAct.MotoVolante, 1, "", 120f, 60f),
        };

        public static LiveConfig Defaults()
        {
            var c = new LiveConfig();
            var r = c.rules;
            r.Add(G("Rose", LiveAct.Zombie));
            r.Add(G("TikTok", LiveAct.FeuArtifice, 3));
            r.Add(G("GG", LiveAct.Foudre, 1));
            r.Add(G("Ice Cream Cone", LiveAct.Animal, 1));
            r.Add(G("Heart Me", LiveAct.Soin, 1, "", 1f, false));
            r.Add(G("Finger Heart", LiveAct.Horde, 5, "", 1f, false));
            r.Add(G("Doughnut", LiveAct.PluieArmes, 6, "", 1f, false));
            r.Add(G("Perfume", LiveAct.Meteores, 8, "", 1f, false));
            r.Add(G("Hand Hearts", LiveAct.Boss, 1, "", 1.5f, false));
            r.Add(G("Confetti", LiveAct.PluieTnt, 6, "", 1f, false));
            r.Add(G("Corgi", LiveAct.Allie, 2, "Chevalier", 1f, false));
            r.Add(G("Money Gun", LiveAct.Explosion, 3, "", 2f, false));
            r.Add(G("Galaxy", LiveAct.GraviteLune, 1, "", 1f, false));
            r.Add(G("Fireworks", LiveAct.FeuArtifice, 12, "", 1f, false));
            r.Add(G("Lion", LiveAct.Horde, 20, "", 1f, false));
            r.Add(G("Universe", LiveAct.Meteores, 40, "", 2f, false));
            r.Add(G("", LiveAct.Remerciement, 1, "", 1f, false)); // tout cadeau sans règle : merci
            r[r.Count - 1].minValue = 0;
            r.Add(C("!zombie", LiveAct.Zombie));
            r.Add(C("!vache", LiveAct.Animal, 1, "Vache"));
            r.Add(C("!animal", LiveAct.Animal));
            r.Add(C("!pnj", LiveAct.Pnj));
            r.Add(C("!boom", LiveAct.Explosion, 1, "", 45f, 8f));
            r.Add(C("!foudre", LiveAct.Foudre, 1, "", 45f, 8f));
            r.Add(C("!pluie", LiveAct.Meteo, 1, "Pluie", 60f, 30f));
            r.Add(C("!soleil", LiveAct.Meteo, 1, "Ensoleillé", 60f, 30f));
            r.Add(C("!nuit", LiveAct.Nuit, 1, "", 60f, 30f));
            r.Add(C("!jour", LiveAct.Jour, 1, "", 60f, 30f));
            r.Add(C("!saut", LiveAct.Propulsion, 1, "", 60f, 15f));
            r.Add(C("!blocs", LiveAct.PluieBlocs, 5, "", 30f, 5f));
            r.Add(G("Hand Wave", LiveAct.Confettis, 1, "", 1f, false));
            r.Add(G("Cap", LiveAct.Coffre, 4, "", 1f, false));
            r.Add(G("Sunglasses", LiveAct.Fete, 1, "", 1f, false));
            r.Add(G("Hat and Mustache", LiveAct.Statue, 1, "", 1f, false));
            r.Add(G("Swan", LiveAct.Tornade, 1, "", 1f, false));
            r.Add(G("Train", LiveAct.FrappeAerienne, 8, "", 1f, false));
            r.Add(G("Sports Car", LiveAct.Invasion, 25, "", 1f, false));
            r.Add(G("Interstellar", LiveAct.TrouNoir, 1, "", 1.5f, false));
            r.Add(G("Rosa Nebula", LiveAct.BombeNucleaire, 1, "", 1f, false));
            r.Add(G("Friendship Necklace", LiveAct.GardeDuCorps, 1, "", 1f, false));
            r.Add(G("Gaming Chair", LiveAct.Bagarre, 8, "", 1f, false));
            r.Add(C("!photo", LiveAct.PhotoGeante, 1, "", 60f, 10f));
            r.Add(C("!tornade", LiveAct.Tornade, 1, "", 120f, 30f));
            r.Add(C("!roue", LiveAct.RoueChance, 1, "", 90f, 15f));
            r.Add(C("!fete", LiveAct.Fete, 1, "", 120f, 30f));
            r.Add(C("!dis", LiveAct.CommentaireGeant, 1, "", 30f, 5f));
            r.Add(C("!troupeau", LiveAct.Troupeau, 4, "", 60f, 10f));
            r.Add(new LiveRule { trig = LiveTrigger.Likes, likeEvery = 200, act = LiveAct.Zombie, count = 2, announce = false, tag = false });
            r.Add(new LiveRule { trig = LiveTrigger.Likes, likeEvery = 500, act = LiveAct.PluieOr, count = 10, announce = true, tag = false });
            r.Add(new LiveRule { trig = LiveTrigger.Likes, likeEvery = 1000, act = LiveAct.FeuArtifice, count = 6, announce = true, tag = false });
            r.Add(new LiveRule { trig = LiveTrigger.Abonnement, act = LiveAct.Familier, count = 1 });
            r.Add(C("!familier", LiveAct.Familier, 1, "", 30f, 2f));
            r.Add(new LiveRule { trig = LiveTrigger.Partage, act = LiveAct.FeuArtifice, count = 2 });
            r.Add(new LiveRule { on = false, trig = LiveTrigger.Arrivee, act = LiveAct.Pnj, count = 1, announce = false, userCooldown = 600f });
            r.AddRange(V29Rules()); r.AddRange(V30Rules());
            c.rev = 29;
            return c;
        }

        // ───────────── texte ─────────────
        public static string Norm(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var d = s.ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(d.Length);
            foreach (var ch in d) if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
            return sb.ToString().Trim();
        }

        public static string Describe(LiveRule r)
        {
            string t;
            switch (r.trig)
            {
                case LiveTrigger.Cadeau: t = string.IsNullOrEmpty(r.gift) ? "Tout cadeau" + (r.minValue > 0 ? " ≥" + r.minValue : "") : r.gift; break;
                case LiveTrigger.Commentaire: t = string.IsNullOrEmpty(r.word) ? "Tout commentaire" : "« " + r.word + " »"; break;
                case LiveTrigger.Likes: t = r.likeEvery + " likes"; break;
                default: t = TrigNames[(int)r.trig]; break;
            }
            string a = ActNames[(int)r.act];
            if (UsesWhat(r.act) && !string.IsNullOrEmpty(r.what)) a += " (" + r.what + ")";
            if (UsesCount(r.act) && r.count > 1) a += " x" + r.count;
            return t + "  →  " + a;
        }

        // ───────────── moteur ─────────────
        public static string CurrentText = "";

        /// <summary>Prix TikTok connus (en pièces) ; corrigés automatiquement par les vrais cadeaux reçus.</summary>
        static readonly Dictionary<string, int> KnownPrices = new Dictionary<string, int>
        {
            {"rose",1},{"tiktok",1},{"gg",1},{"ice cream cone",1},{"heart me",1},{"finger heart",5},{"friendship necklace",10},
            {"perfume",20},{"doughnut",30},{"hand wave",9},{"hand hearts",100},{"confetti",100},{"cap",99},{"hat and mustache",99},
            {"sunglasses",199},{"corgi",299},{"money gun",500},{"swan",699},{"train",899},{"galaxy",1000},{"fireworks",1088},
            {"gaming chair",1200},{"sports car",7000},{"interstellar",10000},{"rosa nebula",15000},{"lion",29999},{"universe",34999},{"tiktok universe",44999}
        };

        public static int PriceOf(string gift)
        {
            var k = Norm(gift);
            foreach (var p in Cfg.prices) if (Norm(p.name) == k) return p.coins;
            return KnownPrices.TryGetValue(k, out var c) ? c : 0;
        }

        static void LearnPrice(string gift, int coins)
        {
            if (string.IsNullOrEmpty(gift) || coins <= 0) return;
            var k = Norm(gift);
            foreach (var p in Cfg.prices) if (Norm(p.name) == k) { if (p.coins != coins) { p.coins = coins; Save(); } return; }
            Cfg.prices.Add(new GiftPrice { name = gift, coins = coins });
            Save();
        }
        public static readonly HashSet<string> Supporters = new HashSet<string>();

        public static bool IsBanned(string id) => !string.IsNullOrEmpty(id) && Cfg.banned.Contains(id);

        public static bool IsRude(string text)
        {
            if (!Cfg.filterWords || string.IsNullOrEmpty(text)) return false;
            var t = " " + Norm(text) + " ";
            foreach (var w in Cfg.badWords) { var n = Norm(w); if (n.Length > 0 && (t.Contains(" " + n + " ") || t.Contains(" " + n + "s "))) return true; }
            return false;
        }

        public static void Handle(LiveMsg m)
        {
            if (IsBanned(m.u)) return;
            CurrentText = m.t == "chat" ? (m.m ?? "") : "";
            LiveStats.Count(m);
            if (m.t == "gift" || m.t == "follow" || m.t == "sub") Supporters.Add(m.u ?? "");
            if (m.t == "chat" && IsRude(m.m)) return;
            var who = Viewer.From(m);
            string uid = who.Id;
            switch (m.t)
            {
                case "gift":
                    Remember(RecentGifts, m.g, 24);
                    LearnPrice(m.g, m.d);
                    LiveEvents.OnGift(who, Math.Max(1, m.c) * Math.Max(1, m.d > 0 ? m.d : PriceOf(m.g)));
                    FireMatching(r => r.trig == LiveTrigger.Cadeau && GiftMatches(r, m), who, uid, Mathf.Max(1, m.c), "pour " + m.g + (m.c > 1 ? " x" + m.c : ""), true);
                    break;
                case "chat":
                    if (LiveEvents.OnChat(who, m.m)) break;   // c'était un vote
                    var words = Norm(m.m).Split(new[] { ' ', ',', '.', '?' }, StringSplitOptions.RemoveEmptyEntries);
                    if (words.Length > 0 && words[0].StartsWith("!")) Remember(RecentWords, words[0], 24);
                    FireMatching(r => r.trig == LiveTrigger.Commentaire && WordMatches(r, m.m), who, uid, 1, "", false);
                    break;
                case "like":
                    long before = _likes;
                    _likes = Math.Max(_likes + Math.Max(1, m.c), m.total);
                    foreach (var r in Cfg.rules)
                    {
                        if (!r.on || r.trig != LiveTrigger.Likes || r.likeEvery <= 0) continue;
                        long steps = _likes / r.likeEvery - before / r.likeEvery;
                        for (int k = 0; k < Math.Min(steps, 5); k++) TryFire(r, who, uid, 1, "pour les " + (_likes / r.likeEvery * r.likeEvery) + " likes", false);
                    }
                    break;
                case "follow": FireMatching(r => r.trig == LiveTrigger.Abonnement, who, uid, 1, "pour l'abonnement", false); break;
                case "share": FireMatching(r => r.trig == LiveTrigger.Partage, who, uid, 1, "pour le partage", false); break;
                case "join": FireMatching(r => r.trig == LiveTrigger.Arrivee, who, uid, 1, "", false); break;
            }
        }

        static void Remember(List<string> list, string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return;
            list.Remove(s); list.Insert(0, s);
            while (list.Count > max) list.RemoveAt(list.Count - 1);
        }

        static bool GiftMatches(LiveRule r, LiveMsg m)
        {
            if (string.IsNullOrEmpty(r.gift)) return r.minValue <= 0 || m.d >= r.minValue;
            return Norm(r.gift) == Norm(m.g);
        }

        static bool WordMatches(LiveRule r, string comment)
        {
            if (string.IsNullOrEmpty(r.word)) return true;
            var c = " " + Norm(comment) + " ";
            var w = Norm(r.word);
            if (w.StartsWith("!")) return c.Contains(" " + w + " ") || c.Contains(" " + w);   // commande
            return c.Contains(w);
        }

        /// <summary>Déclenche les règles qui correspondent ; un cadeau sans règle spécifique utilise les règles « tout cadeau ».</summary>
        static void FireMatching(Func<LiveRule, bool> match, Viewer who, string uid, int mult, string why, bool gift)
        {
            bool specific = false;
            if (gift)
                foreach (var r in Cfg.rules) if (r.on && match(r) && !string.IsNullOrEmpty(r.gift)) { specific = true; break; }
            foreach (var r in Cfg.rules)
            {
                if (!r.on || !match(r)) continue;
                if (gift && specific && string.IsNullOrEmpty(r.gift) && r.act == LiveAct.Remerciement) continue;
                TryFire(r, who, uid, mult, why, gift);
            }
        }

        static float _lastAny = -999f;

        static void TryFire(LiveRule r, Viewer who, string uid, int mult, string why, bool gift)
        {
            float now = Time.unscaledTime;
            if (Cfg.protectPlayer && HarmsPlayer(r.act)) return;
            if (Cfg.followersOnly && !gift && r.trig == LiveTrigger.Commentaire && !Supporters.Contains(uid ?? "")) return;
            if (Cfg.globalCooldown > 0f && now - _lastAny < Cfg.globalCooldown && r.act != LiveAct.Remerciement) return;
            if (r.cooldown > 0f && now - r.lastFire < r.cooldown) return;
            if (r.userCooldown > 0f && r.lastByUser.TryGetValue(uid ?? "", out var lu) && now - lu < r.userCooldown) return;
            if (r.chance < 100 && UnityEngine.Random.Range(0, 100) >= r.chance) return;
            r.lastFire = now; _lastAny = now;
            r.lastByUser[uid ?? ""] = now;
            if (r.lastByUser.Count > 2000) r.lastByUser.Clear();
            int n = Mathf.Max(1, r.count) * (r.combo && gift ? Mathf.Max(1, mult) : 1);
            n = Mathf.Min(n, Mathf.Max(1, r.maxCount));
            if (Cfg.calm) n = Mathf.Max(1, n / 2);
            LiveActions.Enqueue(r, who, n, why);
        }
    }
}
