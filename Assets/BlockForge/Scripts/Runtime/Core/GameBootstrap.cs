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
            Physics.defaultSolverIterations = 8;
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
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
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
            Petting.Create();
            WaterPhysics.Create();
            Live.LiveLink.Create();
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

            var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.transform.SetParent(root.transform, false);
            post.transform.localPosition = new Vector3(0, 0.6f, 0);
            post.transform.localScale = new Vector3(0.1f, 1.2f, 0.1f);
            post.GetComponent<Renderer>().sharedMaterial = Mats.Lit(new Color(0.45f, 0.3f, 0.16f));

            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.transform.SetParent(root.transform, false);
            board.transform.localPosition = new Vector3(0, 1.55f, 0);
            board.transform.localScale = new Vector3(1.5f, 1.05f, 0.06f);
            board.GetComponent<Renderer>().sharedMaterial = Mats.Lit(new Color(0.72f, 0.56f, 0.33f));

            var t = WristDisplay.MakeText(root.transform, "Aide", 0.0085f, new Color(0.15f, 0.1f, 0.05f), TextAnchor.MiddleCenter);
            t.alignment = TextAlignment.Center;
            t.transform.localPosition = new Vector3(0, 1.55f, -0.035f);
            t.transform.localRotation = Quaternion.identity;
            t.text =
                "BLOCKFORGE VR\n\n" +
                "Joystick G : marcher (clic = courir)\n" +
                "Joystick D : tourner    A : sauter\n" +
                "Grip : attraper / grimper partout\n" +
                "Gâchette (main vide) :\n" +
                "  droite = poser   gauche = retirer\n" +
                "B : case suivante   Clic joystick D : inventaire\n" +
                "Y ou toucher la montre : menu   X : créer\n" +
                "Gâchette en tenant : utiliser (TNT…)\n" +
                "Frappe les blocs pour les casser !\n" +
                "Bouton Menu (G) : menu et options";
            return root;
        }
    }
}
