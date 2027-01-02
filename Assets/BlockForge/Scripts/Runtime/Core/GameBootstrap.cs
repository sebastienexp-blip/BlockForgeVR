using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge
{
    /// <summary>Démarrage : construit tout le jeu par code (lumière, ciel, monde, joueur VR, sons, effets, armurerie).</summary>
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Object.FindFirstObjectByType<VoxelWorld>() != null) return;

            Settings.Load();
            Stats.Load();
            Time.fixedDeltaTime = 1f / 72f;
            Physics.defaultSolverIterations = 8; Physics.reuseCollisionCallbacks = true;
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            Physics.defaultSolverVelocityIterations = 2;
            Physics.bounceThreshold = 1.5f;
            Physics.autoSyncTransforms = false;
            Layers.Setup();
            QualitySettings.shadowDistance = 28f;

            // Soleil et ambiance
            var sun = new GameObject("Soleil").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
            sun.intensity = 1.15f;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.shadows = LightShadows.Hard;
            sun.shadowStrength = 0.65f;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight; Shader.SetGlobalVector("_BF_Probe", new Vector4(0f, 0f, 0f, 1f)); Shader.SetGlobalFloat("_BF_Dark", 0.20f);
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.7f, 0.85f);
            RenderSettings.ambientEquatorColor = new Color(0.5f, 0.5f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.28f, 0.25f, 0.22f);
            var sky = Mats.Sky();
            if (sky != null) RenderSettings.skybox = sky;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 55f;
            RenderSettings.fogEndDistance = 120f;
            RenderSettings.fogColor = new Color(0.72f, 0.8f, 0.93f);

            Sfx.Create();
            FX.Create();
            WeatherSystem.Create();
            StarField.Create();
            SkySystem.Create(sky != null && sky.shader != null && sky.shader.name == "BlockForge/Sky");
            var world = VoxelWorld.Create();
            var spawn = world.SpawnPoint();
            var rig = VRRig.Create(spawn);
            if (sky == null) { rig.Cam.clearFlags = CameraClearFlags.SolidColor; rig.Cam.backgroundColor = RenderSettings.fogColor; }
            PlayerAvatar.Create(rig);
            WristDisplay.Attach(rig.LeftHand);
            ComfortVignette.Attach(rig);
            Holsters.Create(rig);
            var sandbox = Sandbox.Create();
            Inventory.Load();
            if (world.IsPlanet) Cosmos.PlanetFauna.Populate(Cosmos.StarSystem.Here);
            else
            {
                sandbox.BuildArmory(spawn, world.SpawnForward);
                sandbox.SpawnAnimals(Sandbox.AnimalsForMap);
                sandbox.SpawnVillagers();
            }
            var sign = HelpSign(spawn + new Vector3(-2.2f, 0f, 2.2f), world);
            UI.GameMenu.Create();
            UI.InventoryMenu.Create();
            UI.WatchMenu.Create();
            EnvironmentController.Create(sun, sky, sign);
            PostFx.Create();
            Achievements.Create();
            Wildlife.Create();
            SurvivalMode.Create();
            Cosmos.SpaceTravel.Create();
            Cosmos.SpaceLife.Create();
            Cosmos.Drone.Create();
            Missions.Create();
            PerfGuard.Create();
            Music.Create();
            GrassField.Create();
            Scanner.Create();
            Cosmos.PlanetSites.Create();
            Cosmos.AncientTemple.Create();
            Cosmos.Wreck.Create();
            Petting.Create();
            WaterPhysics.Create();
            Live.LiveLink.Create();
            ArenaCrowd.Create();
            XRayVision.Create();
            CaptureDirector.TryStart();
        }

        /// <summary>Panneau d'aide planté près du point de départ.</summary>
        static GameObject HelpSign(Vector3 pos, VoxelWorld world)
        {
            int x = Mathf.FloorToInt(pos.x), z = Mathf.FloorToInt(pos.z);
            pos.y = world.SurfaceY(x, z);
            var root = new GameObject("Panneau");
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0, -45f, 0);

            void Wood(string n, Vector3 p, Vector3 s, Color c, bool solid = false)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n; g.transform.SetParent(root.transform, false); g.transform.localPosition = p; g.transform.localScale = s;
                g.GetComponent<Renderer>().sharedMaterial = Mats.Lit(c, 0.25f); if (!solid) Object.Destroy(g.GetComponent<Collider>());
            }
            var frame = new Color(0.44f, 0.29f, 0.16f); const float cy = 1.52f, W = 1.66f, H = 1.34f;
            Wood("Poteau", new Vector3(-0.62f, 0.95f, 0.07f), new Vector3(0.1f, 1.9f, 0.1f), frame * 0.8f, true); Wood("Poteau", new Vector3(0.62f, 0.95f, 0.07f), new Vector3(0.1f, 1.9f, 0.1f), frame * 0.8f, true);
            Wood("Ardoise", new Vector3(0, cy, 0), new Vector3(W, H, 0.04f), new Color(0.055f, 0.075f, 0.085f), true);
            foreach (float k in new[] { -1f, 1f }) { Wood("Cadre", new Vector3(k * W / 2f, cy, -0.01f), new Vector3(0.08f, H + 0.08f, 0.09f), frame); Wood("Cadre", new Vector3(0, cy + k * H / 2f, -0.01f), new Vector3(W + 0.08f, 0.08f, 0.09f), frame); }
            Wood("Toit", new Vector3(0, cy + H / 2f + 0.12f, 0.0f), new Vector3(W + 0.34f, 0.06f, 0.36f), frame * 0.7f);
            TextMesh Line(string s, float y, float size, Color c) { var m = WristDisplay.MakeText(root.transform, "Aide", size, c, TextAnchor.UpperCenter); m.alignment = TextAlignment.Center; m.transform.localPosition = new Vector3(0, y, -0.03f); m.transform.localRotation = Quaternion.identity; m.text = s; return m; }
            Line("BLOCKFORGE VR", cy + 0.61f, 0.013f, new Color(1f, 0.82f, 0.4f));
            Line("Double A : voler, jusqu'à l'espace et aux planètes !", cy + 0.475f, 0.0068f, new Color(0.5f, 0.9f, 1f));
            var t = Line("", cy + 0.375f, 0.0068f, new Color(0.93f, 0.94f, 0.90f)); t.lineSpacing = 1.08f;
            t.text =
                "Joystick gauche : marcher (clic : courir)\n" +
                "Joystick droit : tourner     A : sauter\n" +
                "Poignée : attraper, grimper partout\n" +
                "Gâchette, main vide : droite pose, gauche retire\n" +
                "Gâchette en tenant : utiliser l'objet\n" +
                "B : case suivante     Clic joystick droit : inventaire\n" +
                "Montre ou Y : menu rapide     X : créer\n" +
                "Bouton Menu : options\n" +
                "Frappe les blocs pour les casser !";
            return root;
        }
    }
}
