using System;
using UnityEngine;

namespace BlockForge
{
    /// <summary>Tous les réglages du jeu, sauvegardés automatiquement (PlayerPrefs).</summary>
    public static class Settings
    {
        public static event Action Changed;

        // ── Jeu
        public static bool Invincible;
        public static int Difficulty = 1;          // 0 facile, 1 normal, 2 difficile, 3 cauchemar
        public static int AutoSpawn = 0;           // 0 aucun, 1 peu, 2 normal, 3 horde
        public static float TimeScale = 1f;        // ralenti
        public static float Gravity = 1f;
        public static int MaxObjects = 70;
        public static bool PauseInMenu;
        public static bool EnemiesAttack = true;

        // ── Déplacement
        public static float MoveSpeed = 3.2f;
        public static float SprintMult = 1.75f;
        public static bool SmoothTurn;
        public static int SnapAngle = 45;
        public static float TurnSpeed = 120f;
        public static bool AutoJump = true;
        public static float JumpPower = 1f;
        public static int Vignette = 1;            // 0 non, 1 légère, 2 forte
        public static float HeightOffset;
        public static bool Seated;
        public static bool HeadRelativeMove = true;
        public static bool Footsteps = true;

        // ── Mains & combat
        public static float HandStrength = 1f;
        public static bool HeavyFeel = true;
        public static bool ShowBody = true;          // corps complet visible (bras, torse, jambes)
        public static int PlayerLook;                // apparence du joueur : 0 classique, 1 James, 2 James (nu)
        public static readonly string[] LookNames = { "Classique (blocs)", "James", "James (nu)", "Homme anatomique", "Goku", "Spider-Man", "Homme réaliste" };
        public static float ThrowPower = 1.25f;
        public static float Haptics = 1f;
        public static bool Climbing = true;
        public static float WeaponDamage = 1f;
        public static bool Dismember = true;
        /// <summary>Os brisés par les coups et les torsions ; lames qui demandent force et bon angle pour trancher.</summary>
        public static bool BreakBones = true, RealCuts = true;
        public static int HandStyle;               // 0 peau, 1 gants, 2 robot, 3 or
        public static float GrabRadius = 0.11f;
        public static bool Blood;
        /// <summary>Mode ultra gore : os, chair, organes, sang qui gicle, plaies, éviscération.</summary>
        public static bool Gore;
        public static bool BloodOn => Blood || Gore;

        // ── Construction
        public static float LaserRange = 9f;
        public static bool ShowGhost = true;
        public static bool LaserBreak = true;
        public static float MiningPower = 1f;
        public static bool BreakEffects = true;

        // ── Graphismes
        public static float RenderScale = 1f;
        public static int Shadows = 2;             // 0 non, 1 oui
        public static float FogDistance = 120f;
        public static float Particles = 1f;
        public static bool DayCycle;
        public static float DayMinutes = 12f;
        public static float TimeOfDay = 11f;       // heures
        public static int Msaa = 4;
        public static bool ShowFps;
        public static bool ShowWrist = true;
        public static bool ShowSign = true;
        public static bool AmbientOcclusion = true;  // coins de blocs ombrés (au prochain lancement)
        public static bool HdTextures = true;        // textures haute définition lissées (au prochain lancement)
        public static bool Cinematic = true;
        public static bool Pirates = true;          // des pirates attaquent parfois dans l'espace
        public static bool Drone;                   // drone compagnon (acheté à la station)
        public static bool AutoPerf = true;         // fluidité automatique
        public static bool Foveated = true;         // rendu fovéal (bords de l'image allégés)
        public static bool Scan = true;             // analyser les espèces en les regardant
        public static bool Grass = true;            // herbe 3D autour du joueur
        public static bool FreeFly = true;          // vol libre pour tout le monde (double appui sur A)
        public static bool CubeClouds;              // nuages en cubes à la place des nuages réalistes
        public static bool Wildlife = true;         // oiseaux, papillons, lucioles, poissons         // rendu cinéma : tonemapping + étalonnage des couleurs
        public static bool Collapse = true;          // blocs non soutenus qui s'effondrent
        public static bool WaterPhysics = true;      // flottaison et freinage dans l'eau
        public static bool LiveEnabled = true;       // mode Live TikTok (connexion au pont Termux)
        public static string LiveHost = "";          // adresse du pont si la découverte automatique échoue
        public static int LiveFeedMode;              // 0 montre, 1 devant les yeux, 2 masqué

        // ── Météo
        public static int Weather;                 // voir WeatherSystem.Names
        public static bool WeatherAuto;
        public static float WeatherIntensity = 1f;
        public static bool Clouds = true;

        // ── Audio
        public static float MasterVolume = 1f;
        public static float SfxVolume = 1f;
        public static float AmbienceVolume = 0.5f;
        public static float MusicVolume = 0.35f;

        // ── Monde
        public static int MapType;                 // 0 monde, 1 arène romaine, 2 tour du ciel
        public static bool ArenaIndestructible = true, TowerCheckpoints = true;
        public static readonly string[] MapNames = { "Monde ouvert", "Arène romaine", "Tour du ciel (300 blocs)", "Salon (modèle 3D)", "Manhattan (toiles d'araignée)", "Bac à sable Live (TikTok)", "Île tropicale", "Planète (exploration spatiale)" };
        public static int SystemId, PlanetIndex = 3, SiteX, SiteZ;      // système solaire, planète et lieu d'atterrissage
        public static bool DonorPlanets = true;                          // les planètes portent le nom des meilleurs donateurs
        public static int HomeMap;                                       // dernière map terrestre
        public static int WorldType;               // 0 normal, 1 plat, 2 montagnes, 3 désert, 4 forêt

        public static readonly string[] DifficultyNames = { "Facile", "Normal", "Difficile", "Cauchemar" };
        public static readonly string[] AutoSpawnNames = { "Aucun", "Peu", "Normal", "Horde" };
        public static readonly string[] VignetteNames = { "Non", "Légère", "Forte" };
        public static readonly string[] HandNames = { "Peau", "Gants", "Robot", "Or" };
        public static readonly string[] WorldNames = { "Normal", "Plat", "Montagnes", "Désert", "Forêt" };
        public static readonly int[] SnapAngles = { 15, 30, 45, 60, 90 };
        public static readonly int[] MsaaValues = { 1, 2, 4 };

        public static float EnemyDamageMult => new[] { 0.5f, 1f, 1.6f, 2.5f }[Mathf.Clamp(Difficulty, 0, 3)];
        public static float EnemyHealthMult => new[] { 0.7f, 1f, 1.5f, 2.2f }[Mathf.Clamp(Difficulty, 0, 3)];
        public static float EnemySpeedMult => new[] { 0.8f, 1f, 1.2f, 1.45f }[Mathf.Clamp(Difficulty, 0, 3)];

        const string P = "bf.";

        public static void Load()
        {
            Invincible = B("inv", Invincible); Difficulty = I("diff", Difficulty); AutoSpawn = I("auto", AutoSpawn);
            TimeScale = F("ts", TimeScale); Gravity = F("grav", Gravity); MaxObjects = I("maxobj", MaxObjects);
            PauseInMenu = B("pause", PauseInMenu); EnemiesAttack = B("eatk", EnemiesAttack);
            MoveSpeed = F("move", MoveSpeed); SprintMult = F("sprint", SprintMult); SmoothTurn = B("smooth", SmoothTurn);
            SnapAngle = I("snap", SnapAngle); TurnSpeed = F("turn", TurnSpeed); AutoJump = B("autojump", AutoJump);
            JumpPower = F("jump", JumpPower); Vignette = I("vig", Vignette); HeightOffset = F("height", HeightOffset);
            Seated = B("seated", Seated); HeadRelativeMove = B("headmove", HeadRelativeMove); Footsteps = B("steps", Footsteps);
            HandStrength = F("hand", HandStrength); HeavyFeel = B("heavy", HeavyFeel); ThrowPower = F("throw", ThrowPower);
            Haptics = F("hapt", Haptics); Climbing = B("climb", Climbing); WeaponDamage = F("wdmg", WeaponDamage);
            Dismember = B("dism", Dismember); BreakBones = B("bones", BreakBones); RealCuts = B("rcut", RealCuts); Blood = B("blood", Blood); Gore = B("gore", Gore); HandStyle = I("hstyle", HandStyle); ShowBody = B("body", ShowBody); PlayerLook = Mathf.Clamp(I("plook", PlayerLook), 0, LookNames.Length - 1); GrabRadius = F("grab", GrabRadius);
            LaserRange = F("laser", LaserRange); ShowGhost = B("ghost", ShowGhost); LaserBreak = B("lbreak", LaserBreak);
            MiningPower = F("mine", MiningPower); BreakEffects = B("bfx", BreakEffects);
            RenderScale = F("rscale", RenderScale); Shadows = I("shadows", Shadows); if (PlayerPrefs.GetInt("bf_mig29", 0) == 0) { PlayerPrefs.SetInt("bf_mig29", 1); if (Shadows == 1) Shadows = 2; } FogDistance = F("fog", FogDistance);
            Particles = F("parts", Particles); DayCycle = B("daycyc", DayCycle); DayMinutes = F("daymin", DayMinutes);
            TimeOfDay = F("tod", TimeOfDay); Msaa = I("msaa", Msaa); ShowFps = B("fps", ShowFps);
            ShowWrist = B("wrist", ShowWrist); ShowSign = B("sign", ShowSign);
            AmbientOcclusion = B("ao", AmbientOcclusion); HdTextures = B("hdtex", HdTextures); Cinematic = B("cine", Cinematic); Wildlife = B("wild", Wildlife); CubeClouds = B("cubecl", CubeClouds); FreeFly = B("freefly", FreeFly); Pirates = B("pirates", Pirates); Grass = B("grass3d", Grass); Scan = B("scan", Scan); AutoPerf = B("autoperf", AutoPerf); Foveated = B("fovea", Foveated); Drone = B("drone", Drone);
            Collapse = B("collapse", Collapse); WaterPhysics = B("wphys", WaterPhysics);
            LiveEnabled = B("live", LiveEnabled); LiveHost = PlayerPrefs.GetString("bf_livehost", LiveHost);
            MasterVolume = F("vol", MasterVolume); SfxVolume = F("sfx", SfxVolume); AmbienceVolume = F("amb", AmbienceVolume); MusicVolume = F("musvol", MusicVolume);
            WorldType = I("wtype", WorldType); SystemId = I("sysid", SystemId); PlanetIndex = I("planet", PlanetIndex); SiteX = I("sitex", SiteX); SiteZ = I("sitez", SiteZ); HomeMap = I("homemap", HomeMap); DonorPlanets = B("donorpl", DonorPlanets); MapType = Mathf.Clamp(I("map", MapType), 0, MapNames.Length - 1); ArenaIndestructible = B("arenaprot", ArenaIndestructible); TowerCheckpoints = B("towercp", TowerCheckpoints);
            Weather = I("weather", Weather); WeatherAuto = B("wauto", WeatherAuto); WeatherIntensity = F("wint", WeatherIntensity); Clouds = B("clouds", Clouds);
        }

        public static void Save()
        {
            SB("inv", Invincible); SI("diff", Difficulty); SI("auto", AutoSpawn); SF("ts", TimeScale); SF("grav", Gravity);
            SI("maxobj", MaxObjects); SB("pause", PauseInMenu); SB("eatk", EnemiesAttack);
            SF("move", MoveSpeed); SF("sprint", SprintMult); SB("smooth", SmoothTurn); SI("snap", SnapAngle); SF("turn", TurnSpeed);
            SB("autojump", AutoJump); SF("jump", JumpPower); SI("vig", Vignette); SF("height", HeightOffset); SB("seated", Seated);
            SB("headmove", HeadRelativeMove); SB("steps", Footsteps);
            SF("hand", HandStrength); SB("heavy", HeavyFeel); SF("throw", ThrowPower); SF("hapt", Haptics); SB("climb", Climbing);
            SF("wdmg", WeaponDamage); SB("dism", Dismember); SB("bones", BreakBones); SB("rcut", RealCuts); SB("blood", Blood); SB("gore", Gore); SI("hstyle", HandStyle); SB("body", ShowBody); SI("plook", PlayerLook); SF("grab", GrabRadius);
            SF("laser", LaserRange); SB("ghost", ShowGhost); SB("lbreak", LaserBreak); SF("mine", MiningPower); SB("bfx", BreakEffects);
            SF("rscale", RenderScale); SI("shadows", Shadows); SF("fog", FogDistance); SF("parts", Particles); SB("daycyc", DayCycle);
            SF("daymin", DayMinutes); SF("tod", TimeOfDay); SI("msaa", Msaa); SB("fps", ShowFps); SB("wrist", ShowWrist); SB("sign", ShowSign);
            SB("ao", AmbientOcclusion); SB("hdtex", HdTextures); SB("cine", Cinematic); SB("wild", Wildlife); SB("cubecl", CubeClouds); SB("freefly", FreeFly); SB("pirates", Pirates); SB("grass3d", Grass); SB("scan", Scan); SB("autoperf", AutoPerf); SB("fovea", Foveated); SB("drone", Drone); SB("collapse", Collapse); SB("wphys", WaterPhysics); SB("live", LiveEnabled); PlayerPrefs.SetString("bf_livehost", LiveHost ?? "");
            SF("vol", MasterVolume); SF("sfx", SfxVolume); SF("amb", AmbienceVolume); SF("musvol", MusicVolume); SI("wtype", WorldType); SI("sysid", SystemId); SI("planet", PlanetIndex); SI("sitex", SiteX); SI("sitez", SiteZ); SI("homemap", HomeMap); SB("donorpl", DonorPlanets); SI("map", MapType); SB("arenaprot", ArenaIndestructible); SB("towercp", TowerCheckpoints);
            SI("weather", Weather); SB("wauto", WeatherAuto); SF("wint", WeatherIntensity); SB("clouds", Clouds);
            PlayerPrefs.Save();
        }

        /// <summary>À appeler après chaque modification : applique et sauvegarde.</summary>
        public static void Notify()
        {
            Save();
            Changed?.Invoke();
        }

        public static void ResetAll()
        {
            PlayerPrefs.DeleteAll();
            Invincible = false; Difficulty = 1; AutoSpawn = 0; TimeScale = 1f; Gravity = 1f; MaxObjects = 70; PauseInMenu = false; EnemiesAttack = true;
            MoveSpeed = 3.2f; SprintMult = 1.75f; SmoothTurn = false; SnapAngle = 45; TurnSpeed = 120f; AutoJump = true; JumpPower = 1f;
            Vignette = 1; HeightOffset = 0f; Seated = false; HeadRelativeMove = true; Footsteps = true;
            HandStrength = 1f; HeavyFeel = true; ThrowPower = 1.25f; Haptics = 1f; Climbing = true; WeaponDamage = 1f; Dismember = true; BreakBones = true; RealCuts = true; Blood = false; Gore = false; HandStyle = 0; ShowBody = true; GrabRadius = 0.11f;
            LaserRange = 9f; ShowGhost = true; LaserBreak = true; MiningPower = 1f; BreakEffects = true;
            RenderScale = 1f; Shadows = 2; FogDistance = 120f; Particles = 1f; DayCycle = false; DayMinutes = 12f; TimeOfDay = 11f; Msaa = 4;
            ShowFps = false; ShowWrist = true; ShowSign = true;
            AmbientOcclusion = true; HdTextures = true; Cinematic = true; Collapse = true; WaterPhysics = true;
            MasterVolume = 1f; SfxVolume = 1f; AmbienceVolume = 0.5f; WorldType = 0;
            Weather = 0; WeatherAuto = false; WeatherIntensity = 1f; Clouds = true;
            Notify();
        }

        static bool B(string k, bool d) => PlayerPrefs.GetInt(P + k, d ? 1 : 0) != 0;
        static int I(string k, int d) => PlayerPrefs.GetInt(P + k, d);
        static float F(string k, float d) => PlayerPrefs.GetFloat(P + k, d);
        static void SB(string k, bool v) => PlayerPrefs.SetInt(P + k, v ? 1 : 0);
        static void SI(string k, int v) => PlayerPrefs.SetInt(P + k, v);
        static void SF(string k, float v) => PlayerPrefs.SetFloat(P + k, v);
    }

    /// <summary>Statistiques de jeu (cumulées, sauvegardées).</summary>
    public static class Stats
    {
        public static int BlocksBroken, BlocksPlaced, Kills, ItemsSpawned, Explosions, Deaths, Bones;
        public static float PlaySeconds;

        public static void Load()
        {
            BlocksBroken = PlayerPrefs.GetInt("bfs.broken"); BlocksPlaced = PlayerPrefs.GetInt("bfs.placed");
            Kills = PlayerPrefs.GetInt("bfs.kills"); ItemsSpawned = PlayerPrefs.GetInt("bfs.items");
            Explosions = PlayerPrefs.GetInt("bfs.boom"); Bones = PlayerPrefs.GetInt("bfs.bones"); Deaths = PlayerPrefs.GetInt("bfs.deaths");
            PlaySeconds = PlayerPrefs.GetFloat("bfs.time");
        }

        public static void Save()
        {
            PlayerPrefs.SetInt("bfs.broken", BlocksBroken); PlayerPrefs.SetInt("bfs.placed", BlocksPlaced);
            PlayerPrefs.SetInt("bfs.kills", Kills); PlayerPrefs.SetInt("bfs.items", ItemsSpawned);
            PlayerPrefs.SetInt("bfs.boom", Explosions); PlayerPrefs.SetInt("bfs.bones", Bones); PlayerPrefs.SetInt("bfs.deaths", Deaths);
            PlayerPrefs.SetFloat("bfs.time", PlaySeconds);
            PlayerPrefs.Save();
        }
    }
}
