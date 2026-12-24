using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace Samosawala.EditorTools
{
    /// <summary>
    /// Menu: Samosawala > Build Prototype Scene
    /// Builds the whole evening street-stall scene from primitives and procedural textures,
    /// wires every component and saves it to Assets/Samosawala/Scenes/Samosawala.unity.
    /// Safe to run again: it regenerates the scene, textures and materials from scratch.
    /// </summary>
    public static class SamosawalaSceneBuilder
    {
        const string Root = "Assets/Samosawala";
        const string ScenePath = Root + "/Scenes/Samosawala.unity";
        const string TexDir = Root + "/Textures";

        static Shader _shader;
        static readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();

        // Shared textures (created once per build)
        static Texture2D _wood, _woodN, _plaster, _plasterN, _asphalt, _asphaltN, _pave, _paveN,
            _crust, _crustN, _stripes, _facade, _facadeGlow, _dot;

        [MenuItem("Samosawala/Build Prototype Scene", priority = 0)]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder(Root, "Materials");
            EnsureFolder(Root, "Scenes");
            EnsureFolder(Root, "Textures");
            _mats.Clear();
            // Built-in pipeline: Standard. If the project uses URP, use URP/Lit instead.
            _shader = GraphicsSettings.currentRenderPipeline != null ? Shader.Find("Universal Render Pipeline/Lit") : null;
            if (_shader == null) _shader = Shader.Find("Standard");

            ConfigureProject();
            MakeTextures();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildLighting();
            var env = new GameObject("Environment").transform;
            BuildStreet(env);
            var stall = new GameObject("Stall").transform;
            BuildStall(stall, out var fryer, out var serveZone, out var spawner);
            var props = new GameObject("Props").transform;
            BuildProps(props);
            BuildDressing(env);

            // Player + camera
            var player = BuildPlayer(out var cam, out var grabber);

            // Queue
            var queueGo = new GameObject("CustomerQueue");
            var queue = queueGo.AddComponent<CustomerQueue>();
            queue.slots = new[]
            {
                Point("Slot_1 (front)", new Vector3(0f, 0f, 1.05f), queueGo.transform),
                Point("Slot_2", new Vector3(0f, 0f, 2.1f), queueGo.transform),
                Point("Slot_3", new Vector3(0.15f, 0f, 3.15f), queueGo.transform),
                Point("Slot_4", new Vector3(0.6f, 0f, 4.15f), queueGo.transform),
            };
            queue.spawnPoint = Point("SpawnPoint", new Vector3(13f, 0f, 7f), queueGo.transform);
            queue.exitPoint = Point("ExitPoint", new Vector3(-13f, 0f, 7.5f), queueGo.transform);
            queue.customerMaterial = Mat("Customer", Color.white, 0.3f);

            serveZone.queue = queue;
            serveZone.grabber = grabber;

            // Game systems
            var gmGo = new GameObject("GameManager");
            gmGo.AddComponent<GameManager>();
            gmGo.AddComponent<RuntimeNavMesh>();
            var fx = gmGo.AddComponent<Fx>();
            fx.alphaMaterial = ParticleMat("FxAlpha", "Legacy Shaders/Particles/Alpha Blended");
            fx.additiveMaterial = ParticleMat("FxAdditive", "Legacy Shaders/Particles/Additive");
            var hud = gmGo.AddComponent<HUD>();
            hud.grabber = grabber;
            hud.fryer = fryer;
            hud.queue = queue;
            hud.cam = cam;

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = player;
            Debug.Log("[Samosawala] Scene built and saved to " + ScenePath + ". Press Play.");
        }

        // ------------------------------------------------------------------ project / textures

        static void ConfigureProject()
        {
            // Linear lighting looks far better with point lights and emissive bulbs.
            if (PlayerSettings.colorSpace != ColorSpace.Linear) PlayerSettings.colorSpace = ColorSpace.Linear;
            QualitySettings.antiAliasing = 4;
            QualitySettings.shadowDistance = 35f;
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.pixelLightCount = 10;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
        }

        static void MakeTextures()
        {
            _wood = SaveTex("WoodGrain", ProcTex.WoodGrain(), false);
            _woodN = SaveTex("WoodGrain_N", ProcTex.WoodGrain(), true, 0.04f);
            _plaster = SaveTex("Plaster", ProcTex.Plaster(), false);
            _plasterN = SaveTex("Plaster_N", ProcTex.Plaster(), true, 0.05f);
            _asphalt = SaveTex("Asphalt", ProcTex.Asphalt(), false);
            _asphaltN = SaveTex("Asphalt_N", ProcTex.Asphalt(), true, 0.06f);
            _pave = SaveTex("Pavement", ProcTex.Pavement(), false);
            _paveN = SaveTex("Pavement_N", ProcTex.Pavement(), true, 0.08f);
            _crust = SaveTex("Crust", ProcTex.Crust(), false);
            _crustN = SaveTex("Crust_N", ProcTex.Crust(), true, 0.12f);
            _stripes = SaveTex("AwningStripes", ProcTex.Stripes(new Color(0.95f, 0.5f, 0.08f), new Color(0.97f, 0.93f, 0.85f)), false);
            _facade = SaveTex("Facade", ProcTex.Facade(), false);
            _facadeGlow = SaveTex("FacadeGlow", ProcTex.FacadeGlow(), false);
            _dot = SaveTex("SoftDot", ProcTex.SoftDot(), false, 0f, true);
        }

        /// <summary>Writes a generated texture to a PNG asset and returns the imported texture.</summary>
        static Texture2D SaveTex(string name, Texture2D tex, bool normalMap, float bumpiness = 0.05f, bool alpha = false)
        {
            string path = TexDir + "/" + name + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp != null)
            {
                imp.wrapMode = alpha ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                imp.mipmapEnabled = true;
                imp.anisoLevel = 4;
                if (normalMap)
                {
                    imp.textureType = TextureImporterType.NormalMap;
                    imp.convertToNormalmap = true; // treat the greyscale image as a height map
                    imp.heightmapScale = bumpiness;
                }
                else
                {
                    imp.textureType = TextureImporterType.Default;
                    imp.sRGBTexture = true;
                    imp.alphaIsTransparency = alpha;
                }
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ------------------------------------------------------------------ world

        static void BuildLighting()
        {
            // Low golden-hour sun.
            var sun = new GameObject("Sun");
            var l = sun.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = new Color(1f, 0.72f, 0.45f);
            l.intensity = 1.15f;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 0.85f;
            sun.transform.rotation = Quaternion.Euler(24f, -50f, 0f);
            RenderSettings.sun = l;

            var skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                var sky = Mat("Sky", Color.white, 0f, shaderOverride: skyShader);
                sky.SetFloat("_SunSize", 0.05f);
                sky.SetFloat("_AtmosphereThickness", 1.6f);
                sky.SetColor("_SkyTint", new Color(0.62f, 0.5f, 0.55f));
                sky.SetColor("_GroundColor", new Color(0.35f, 0.3f, 0.28f));
                sky.SetFloat("_Exposure", 1.15f);
                RenderSettings.skybox = sky;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.5f, 0.62f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.48f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.2f, 0.16f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.85f, 0.62f, 0.48f);
            RenderSettings.fogDensity = 0.018f;

            // Realtime probe so steel, oil and plates pick up the warm street instead of black.
            var probeGo = new GameObject("ReflectionProbe");
            probeGo.transform.position = new Vector3(0f, 1.6f, 0f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.size = new Vector3(30f, 12f, 30f);
            probe.resolution = 128;
            probe.boxProjection = false;
        }

        static void BuildStreet(Transform parent)
        {
            var ground = Box("Ground", new Vector3(0f, -0.1f, 0f), new Vector3(32f, 0.2f, 32f),
                Mat("Ground", new Color(0.82f, 0.74f, 0.64f), 0.12f, _pave, new Vector2(16f, 16f), _paveN), parent, nav: true);
            ground.AddComponent<Floor>();

            var road = Mat("Road", new Color(0.36f, 0.35f, 0.35f), 0.2f, _asphalt, new Vector2(10f, 1.5f), _asphaltN);
            Box("Road", new Vector3(0f, 0.004f, 7.2f), new Vector3(32f, 0.006f, 4.5f), road, parent, collider: false);
            var kerb = Mat("Kerb", new Color(0.75f, 0.72f, 0.68f), 0.1f, _plaster, new Vector2(20f, 1f), _plasterN);
            Box("Kerb", new Vector3(0f, 0.04f, 4.92f), new Vector3(32f, 0.08f, 0.16f), kerb, parent, collider: false);
            Box("Kerb", new Vector3(0f, 0.04f, 9.48f), new Vector3(32f, 0.08f, 0.16f), kerb, parent, collider: false);
            for (int i = -7; i <= 7; i++)
                Box("RoadLine", new Vector3(i * 2.2f, 0.009f, 7.2f), new Vector3(1.1f, 0.004f, 0.12f), Mat("RoadLine", new Color(0.95f, 0.88f, 0.6f), 0.1f), parent, collider: false);

            // Buildings across the street and behind the stall: plaster facades with lit windows.
            var rng = new System.Random(3);
            Color[] wall = { new Color(0.9f, 0.6f, 0.45f), new Color(0.6f, 0.75f, 0.78f), new Color(0.95f, 0.85f, 0.55f), new Color(0.78f, 0.55f, 0.65f), new Color(0.65f, 0.8f, 0.6f) };
            for (int i = 0; i < 7; i++)
            {
                float hgt = 4f + (float)rng.NextDouble() * 5f;
                BuildBuilding(parent, new Vector3(-13.5f + i * 4.5f, 0f, 12.8f), new Vector3(4.2f, hgt, 3.5f), wall[i % wall.Length], i % wall.Length, true);
            }
            for (int i = 0; i < 5; i++)
            {
                float hgt = 4f + (float)rng.NextDouble() * 4f;
                BuildBuilding(parent, new Vector3(-10f + i * 5f, 0f, -6.5f), new Vector3(4.6f, hgt, 3f), wall[(i + 2) % wall.Length], (i + 2) % wall.Length, false);
            }

            // Overhead tangle of wires across the street (very Indian street).
            var wire = Mat("Wire", new Color(0.05f, 0.05f, 0.05f), 0.2f);
            for (int i = 0; i < 5; i++)
            {
                float x = -12f + i * 6f;
                var w = Box("Wire", new Vector3(x, 5.2f + (i % 2) * 0.4f, 3.2f), new Vector3(0.02f, 0.02f, 19f), wire, parent, collider: false);
                w.transform.rotation = Quaternion.Euler(0f, 8f * (i - 2), 0f);
                w.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        static void BuildBuilding(Transform parent, Vector3 basePos, Vector3 size, Color color, int matIndex, bool facesStreet)
        {
            var mat = Mat("Wall" + matIndex, color, 0.08f, _facade, new Vector2(Mathf.Round(size.x / 1.6f), Mathf.Round(size.y / 1.6f)), _plasterN,
                emissionMap: _facadeGlow, emission: new Color(1f, 0.7f, 0.4f) * 1.4f);
            var b = Box("Building", basePos + Vector3.up * size.y / 2f, size, mat, parent, nav: true);

            // Parapet / roof ledge and a shop shutter at street level.
            var trim = Mat("BuildingTrim", new Color(0.92f, 0.9f, 0.85f), 0.1f, _plaster, Vector2.one, _plasterN);
            Box("Ledge", basePos + new Vector3(0f, size.y + 0.1f, 0f), new Vector3(size.x + 0.15f, 0.2f, size.z + 0.15f), trim, parent, collider: false);
            float faceZ = basePos.z + (facesStreet ? -size.z / 2f - 0.02f : size.z / 2f + 0.02f);
            var shutter = Mat("Shutter", new Color(0.55f, 0.58f, 0.6f), 0.5f, _plaster, new Vector2(1f, 6f), _woodN, metallic: 0.4f);
            Box("Shutter", new Vector3(basePos.x, 1.2f, faceZ), new Vector3(size.x * 0.6f, 2.4f, 0.04f), shutter, parent, collider: false);
            Box("ShopBoard", new Vector3(basePos.x, 2.75f, faceZ + (facesStreet ? -0.03f : 0.03f)), new Vector3(size.x * 0.8f, 0.5f, 0.06f),
                Mat("ShopBoard" + matIndex, Color.Lerp(color, Color.black, 0.35f), 0.3f), parent, collider: false);
        }

        static void BuildStall(Transform parent, out Fryer fryer, out ServeZone serveZone, out SamosaSpawner spawner)
        {
            var wood = Mat("Wood", new Color(0.62f, 0.4f, 0.24f), 0.25f, _wood, new Vector2(1f, 1f), _woodN);
            var darkWood = Mat("DarkWood", new Color(0.38f, 0.24f, 0.14f), 0.25f, _wood, new Vector2(1f, 2f), _woodN);
            var cloth = Mat("Cloth", new Color(0.8f, 0.12f, 0.12f), 0.15f, _plaster, new Vector2(4f, 1f), _plasterN);
            var trimGold = Mat("GoldTrim", new Color(1f, 0.75f, 0.2f), 0.7f, metallic: 0.6f);
            var metal = Mat("Metal", new Color(0.16f, 0.16f, 0.18f), 0.65f, metallic: 0.7f);
            var steel = Mat("Steel", new Color(0.78f, 0.8f, 0.82f), 0.85f, metallic: 0.9f);
            var awning = Mat("Awning", Color.white, 0.1f, _stripes, new Vector2(1f, 1f), _plasterN);

            // Counter (customers on +Z, the player on -Z)
            Box("Counter", new Vector3(0f, 0.5f, 0f), new Vector3(4f, 1f, 0.8f), wood, parent, nav: true);
            Box("CounterFront", new Vector3(0f, 0.5f, 0.41f), new Vector3(3.9f, 0.85f, 0.02f), darkWood, parent, collider: false);
            Box("CounterCloth", new Vector3(0f, 1.004f, 0f), new Vector3(4.04f, 0.01f, 0.84f), cloth, parent, collider: false);
            Box("ClothTrim", new Vector3(0f, 0.97f, 0.425f), new Vector3(4.06f, 0.06f, 0.01f), trimGold, parent, collider: false);
            // Serving thali: steel plate with a green rim marks the serving spot.
            Box("ServeMarker", new Vector3(0f, 1.012f, 0.18f), new Vector3(1.4f, 0.006f, 0.38f),
                Mat("ServeMarker", new Color(0.3f, 0.85f, 0.35f), 0.4f, emission: new Color(0.1f, 0.4f, 0.12f)), parent, collider: false);
            Box("ServeThali", new Vector3(0f, 1.018f, 0.18f), new Vector3(1.3f, 0.006f, 0.3f), steel, parent, collider: false);

            var serveGo = new GameObject("ServeZone");
            serveGo.transform.SetParent(parent);
            serveGo.transform.position = new Vector3(0f, 1.17f, 0.18f);
            var serveCol = serveGo.AddComponent<BoxCollider>();
            serveCol.isTrigger = true;
            serveCol.size = new Vector3(1.4f, 0.34f, 0.38f);
            serveZone = serveGo.AddComponent<ServeZone>();

            // Frame, back wall, awning, sign
            Box("BackWall", new Vector3(0f, 1.3f, -2.7f), new Vector3(5.2f, 2.6f, 0.15f), darkWood, parent, nav: true);
            foreach (var x in new[] { -2.45f, 2.45f })
                foreach (var z in new[] { -2.6f, 0.35f })
                    Box("Post", new Vector3(x, 1.3f, z), new Vector3(0.12f, 2.6f, 0.12f), darkWood, parent, nav: true);
            var roof = Box("Awning", new Vector3(0f, 2.68f, -1.1f), new Vector3(5.3f, 0.08f, 3.5f), awning, parent, collider: false);
            roof.transform.rotation = Quaternion.Euler(-6f, 0f, 0f);
            // Scalloped awning valance along the front edge.
            for (int i = 0; i < 12; i++)
            {
                var v = Cylinder("Valance", new Vector3(-2.475f + i * 0.45f, 2.74f, 0.64f), new Vector3(0.45f, 0.01f, 0.25f), awning, parent);
                v.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            }

            var signMat = Mat("Sign", new Color(0.98f, 0.82f, 0.25f), 0.3f, emission: new Color(1f, 0.7f, 0.2f) * 0.6f);
            var sign = Box("Sign", new Vector3(0f, 3.15f, 0.48f), new Vector3(3.2f, 0.62f, 0.08f), signMat, parent, collider: false);
            Box("SignFrame", new Vector3(0f, 3.15f, 0.46f), new Vector3(3.34f, 0.76f, 0.06f), Mat("SignFrame", new Color(0.55f, 0.1f, 0.06f), 0.3f), parent, collider: false);
            AddText(sign.transform, "SAMOSAWALA", 64, new Color(0.55f, 0.08f, 0.04f), new Vector3(0f, 0.08f, 0.6f));
            AddText(sign.transform, "garam garam  *  Rs 15", 30, new Color(0.35f, 0.05f, 0.02f), new Vector3(0f, -0.28f, 0.6f));

            // Hanging bulb inside the stall (warm key light for the work area).
            BuildHangingBulb(parent, new Vector3(0f, 2.35f, -1.2f), 3.2f, 1.6f, true);

            // String lights along the awning edge.
            BuildStringLights(parent, new Vector3(-2.6f, 2.62f, 0.68f), new Vector3(2.6f, 2.62f, 0.68f), 14, 0.18f);

            // Stove + kadhai
            Box("Stove", new Vector3(-1.3f, 0.4f, -1.7f), new Vector3(0.9f, 0.8f, 0.9f), Mat("Stove", new Color(0.32f, 0.3f, 0.3f), 0.35f, _plaster, Vector2.one, _plasterN, metallic: 0.3f), parent, nav: true);
            Cylinder("Burner", new Vector3(-1.3f, 0.825f, -1.7f), new Vector3(0.5f, 0.025f, 0.5f), metal, parent);
            Cylinder("BurnerRing", new Vector3(-1.3f, 0.85f, -1.7f), new Vector3(0.78f, 0.005f, 0.78f),
                Mat("Flame", new Color(0.3f, 0.45f, 1f), 0.2f, emission: new Color(0.3f, 0.5f, 1f) * 2f), parent);
            Cylinder("KadhaiBowl", new Vector3(-1.3f, 0.885f, -1.7f), new Vector3(0.7f, 0.04f, 0.7f), metal, parent);
            Cylinder("KadhaiRim", new Vector3(-1.3f, 0.93f, -1.7f), new Vector3(0.86f, 0.05f, 0.86f), metal, parent);
            foreach (var sx in new[] { -1f, 1f }) // handles
                Box("KadhaiHandle", new Vector3(-1.3f + 0.47f * sx, 0.965f, -1.7f), new Vector3(0.1f, 0.03f, 0.16f), metal, parent, collider: false);
            var oil = Cylinder("Oil", new Vector3(-1.3f, 0.965f, -1.7f), new Vector3(0.74f, 0.01f, 0.74f),
                Mat("Oil", new Color(0.7f, 0.42f, 0.08f), 0.97f, metallic: 0.2f, emission: new Color(0.35f, 0.15f, 0.02f) * 0.6f), parent);
            oil.AddComponent<BoxCollider>(); // flat surface the samosas rest on
            Box("GasPipe", new Vector3(-1.3f, 0.6f, -2.2f), new Vector3(0.04f, 0.04f, 0.2f), Mat("Pipe", new Color(0.85f, 0.2f, 0.12f), 0.4f), parent, collider: false);

            // Invisible lip so samosas don't slide out of the kadhai.
            for (int i = 0; i < 4; i++)
            {
                bool alongX = i < 2;
                float sgn = i % 2 == 0 ? 1f : -1f;
                var lip = Box("KadhaiLip", new Vector3(-1.3f + (alongX ? 0f : 0.4f * sgn), 1.0f, -1.7f + (alongX ? 0.4f * sgn : 0f)),
                    alongX ? new Vector3(0.86f, 0.2f, 0.05f) : new Vector3(0.05f, 0.2f, 0.86f), metal, parent);
                lip.GetComponent<Renderer>().enabled = false;
                lip.layer = 2; // Ignore Raycast: don't block grabbing samosas out of the oil
            }

            var fryerGo = new GameObject("FryerZone (Kadhai)");
            fryerGo.transform.SetParent(parent);
            fryerGo.transform.position = new Vector3(-1.3f, 1.04f, -1.7f);
            var fc = fryerGo.AddComponent<BoxCollider>();
            fc.isTrigger = true;
            fc.size = new Vector3(0.74f, 0.16f, 0.74f);
            fryer = fryerGo.AddComponent<Fryer>();
            fryer.sizzleSource = fryerGo.AddComponent<AudioSource>();
            fryer.sizzleSource.playOnAwake = false;
            fryer.sizzleSource.minDistance = 0.8f;
            fryer.sizzleSource.maxDistance = 12f;

            var glowGo = new GameObject("KadhaiGlow");
            glowGo.transform.SetParent(fryerGo.transform);
            glowGo.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            var glow = glowGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.5f, 0.15f);
            glow.range = 2.4f;
            glow.intensity = 1.4f;
            glow.renderMode = LightRenderMode.ForcePixel;
            fryer.glow = glow;

            // Prep table + tray of raw samosas
            Box("PrepTable", new Vector3(1.3f, 0.4f, -1.7f), new Vector3(1.3f, 0.8f, 0.9f), wood, parent, nav: true);
            Box("Tray", new Vector3(1.1f, 0.815f, -1.7f), new Vector3(0.62f, 0.03f, 0.42f), steel, parent);
            Box("TrayRim", new Vector3(1.1f, 0.835f, -1.91f), new Vector3(0.62f, 0.03f, 0.02f), steel, parent, collider: false);

            var spawnGo = new GameObject("SamosaSpawner (Tray)");
            spawnGo.transform.SetParent(parent);
            spawnGo.transform.position = new Vector3(1.1f, 0.83f, -1.7f);
            spawner = spawnGo.AddComponent<SamosaSpawner>();
            spawner.samosaMaterial = Mat("Samosa", Samosa.RawColor, 0.45f, _crust, new Vector2(1f, 1f), _crustN, emission: Color.black, forceEmission: true);

            // Kachra dabba (dustbin) on the player's side of the counter.
            BuildDustbin(parent, new Vector3(2.05f, 0f, -0.75f));

            // Back-wall shelf with jars and a menu board.
            Box("Shelf", new Vector3(0f, 1.75f, -2.55f), new Vector3(3.2f, 0.04f, 0.25f), darkWood, parent, collider: false);
            Color[] jar = { new Color(0.9f, 0.6f, 0.1f), new Color(0.6f, 0.2f, 0.1f), new Color(0.3f, 0.6f, 0.2f), new Color(0.95f, 0.85f, 0.4f), new Color(0.8f, 0.3f, 0.3f) };
            for (int i = 0; i < 7; i++)
            {
                var j = Cylinder("Jar", new Vector3(-1.4f + i * 0.45f, 1.87f, -2.55f), new Vector3(0.14f, 0.1f, 0.14f), Mat("Jar" + (i % jar.Length), jar[i % jar.Length], 0.85f), parent);
                Cylinder("JarLid", j.transform.position + Vector3.up * 0.105f, new Vector3(0.15f, 0.01f, 0.15f), trimGold, parent);
            }
            var menu = Box("MenuBoard", new Vector3(1.3f, 2.2f, -2.6f), new Vector3(1.1f, 0.6f, 0.03f), Mat("MenuBoard", new Color(0.12f, 0.16f, 0.12f), 0.2f), parent, collider: false);
            AddText(menu.transform, "MENU", 34, new Color(1f, 0.9f, 0.6f), new Vector3(0f, 0.28f, 0.6f));
            AddText(menu.transform, "Samosa ..... Rs 15\nChai ........ Rs 10", 22, new Color(0.95f, 0.95f, 0.9f), new Vector3(0f, -0.15f, 0.6f));
        }

        static void BuildDustbin(Transform parent, Vector3 pos)
        {
            var binMat = Mat("Dustbin", new Color(0.15f, 0.55f, 0.3f), 0.45f);
            var root = new GameObject("Dustbin (Kachra Dabba)");
            root.transform.SetParent(parent);
            root.transform.position = pos;

            var body = Cylinder("BinBody", pos + Vector3.up * 0.33f, new Vector3(0.42f, 0.33f, 0.42f), binMat, root.transform);
            Cylinder("BinRim", pos + Vector3.up * 0.665f, new Vector3(0.46f, 0.02f, 0.46f), Mat("BinRim", new Color(0.1f, 0.35f, 0.2f), 0.5f), root.transform);
            Cylinder("BinInside", pos + Vector3.up * 0.655f, new Vector3(0.38f, 0.005f, 0.38f), Mat("BinInside", new Color(0.03f, 0.03f, 0.03f), 0.1f), root.transform);
            var solid = body.AddComponent<CapsuleCollider>(); // so the player bumps into it
            solid.radius = 0.5f;
            solid.height = 2f;

            var trigGo = new GameObject("BinTrigger");
            trigGo.transform.SetParent(root.transform);
            trigGo.transform.position = pos + Vector3.up * 0.75f;
            var trig = trigGo.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.size = new Vector3(0.48f, 0.3f, 0.48f);
            trigGo.AddComponent<Dustbin>();

            var label = new GameObject("BinLabel");
            label.transform.SetParent(root.transform);
            label.transform.position = pos + new Vector3(0f, 0.4f, -0.215f);
            var tm = label.AddComponent<TextMesh>();
            ConfigureText(tm, "KACHRA", 40, Color.white);
            label.transform.localScale = Vector3.one * 0.04f;

            var obs = root.AddComponent<NavMeshObstacle>();
            obs.shape = NavMeshObstacleShape.Capsule;
            obs.radius = 0.22f;
            obs.height = 0.7f;
            obs.center = new Vector3(0f, 0.35f, 0f);
        }

        static void BuildHangingBulb(Transform parent, Vector3 pos, float range, float intensity, bool shadows)
        {
            var cord = Box("BulbCord", pos + Vector3.up * 0.2f, new Vector3(0.01f, 0.4f, 0.01f), Mat("Wire", new Color(0.05f, 0.05f, 0.05f), 0.2f), parent, collider: false);
            cord.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(bulb.GetComponent<Collider>());
            bulb.name = "Bulb";
            bulb.transform.SetParent(parent);
            bulb.transform.position = pos;
            bulb.transform.localScale = Vector3.one * 0.09f;
            var r = bulb.GetComponent<Renderer>();
            r.sharedMaterial = Mat("Bulb", new Color(1f, 0.9f, 0.6f), 0.9f, emission: new Color(1f, 0.75f, 0.4f) * 3f);
            r.shadowCastingMode = ShadowCastingMode.Off;

            var lg = new GameObject("BulbLight");
            lg.transform.SetParent(bulb.transform, false);
            lg.transform.position = pos + Vector3.down * 0.08f; // just below the glass so the bulb itself doesn't shadow
            var light = lg.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.78f, 0.5f);
            light.range = range;
            light.intensity = intensity;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
        }

        static void BuildStringLights(Transform parent, Vector3 a, Vector3 b, int count, float sag)
        {
            var root = new GameObject("StringLights").transform;
            root.SetParent(parent);
            Color[] colors = { new Color(1f, 0.75f, 0.35f), new Color(1f, 0.35f, 0.25f), new Color(0.45f, 1f, 0.45f), new Color(0.4f, 0.6f, 1f) };
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)(count - 1);
                Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * sag * 4f * t * (1f - t);
                var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(bulb.GetComponent<Collider>());
                bulb.name = "Fairy";
                bulb.transform.SetParent(root);
                bulb.transform.position = p;
                bulb.transform.localScale = Vector3.one * 0.06f;
                var c = colors[i % colors.Length];
                var r = bulb.GetComponent<Renderer>();
                r.sharedMaterial = Mat("Fairy" + (i % colors.Length), c, 0.9f, emission: c * 2.5f);
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            // A few real lights spread along the string so the glow actually lands on things.
            for (int i = 0; i < 3; i++)
            {
                var lg = new GameObject("StringLightGlow");
                lg.transform.SetParent(root);
                lg.transform.position = Vector3.Lerp(a, b, 0.17f + i * 0.33f) + Vector3.down * (sag + 0.05f);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.7f, 0.45f);
                l.range = 3f;
                l.intensity = 0.8f;
            }
        }

        static void BuildDressing(Transform parent)
        {
            var wood = Mat("CrateWood", new Color(0.7f, 0.52f, 0.3f), 0.15f, _wood, new Vector2(1f, 1f), _woodN);

            // Crates of potatoes / onions beside the stall.
            Box("Crate", new Vector3(-2.95f, 0.25f, -1.2f), new Vector3(0.6f, 0.5f, 0.5f), wood, parent, nav: true);
            Box("Crate", new Vector3(-2.95f, 0.75f, -1.25f), new Vector3(0.55f, 0.5f, 0.45f), wood, parent, nav: true);
            Box("Crate", new Vector3(-2.95f, 0.25f, -1.8f), new Vector3(0.6f, 0.5f, 0.5f), wood, parent, nav: true);
            var potato = Mat("Potato", new Color(0.72f, 0.55f, 0.32f), 0.2f);
            var onion = Mat("Onion", new Color(0.65f, 0.25f, 0.3f), 0.5f);
            var rng = new System.Random(11);
            for (int i = 0; i < 9; i++)
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(s.GetComponent<Collider>());
                s.name = "Veg";
                s.transform.SetParent(parent);
                s.transform.position = new Vector3(-3.15f + (i % 3) * 0.2f, 1.03f, -1.38f + (i / 3) * 0.14f) + new Vector3((float)rng.NextDouble() * 0.04f, 0f, 0f);
                s.transform.localScale = new Vector3(0.12f, 0.09f, 0.1f);
                s.GetComponent<Renderer>().sharedMaterial = i % 4 == 0 ? onion : potato;
            }

            // Red gas cylinder next to the stove.
            var gas = Mat("GasCylinder", new Color(0.8f, 0.1f, 0.08f), 0.55f);
            Cylinder("GasCylinder", new Vector3(-2.1f, 0.38f, -2.3f), new Vector3(0.32f, 0.36f, 0.32f), gas, parent);
            Cylinder("GasValve", new Vector3(-2.1f, 0.78f, -2.3f), new Vector3(0.1f, 0.05f, 0.1f), Mat("Steel", Color.white, 0.85f), parent);

            // Street lamps.
            foreach (var x in new[] { -7f, 7.5f })
            {
                var pole = Mat("LampPole", new Color(0.2f, 0.25f, 0.22f), 0.4f, metallic: 0.5f);
                Cylinder("LampPole", new Vector3(x, 2.25f, 4.6f), new Vector3(0.12f, 2.25f, 0.12f), pole, parent);
                Box("LampArm", new Vector3(x, 4.45f, 4.95f), new Vector3(0.06f, 0.06f, 0.8f), pole, parent, collider: false);
                var head = Box("LampHead", new Vector3(x, 4.38f, 5.3f), new Vector3(0.3f, 0.1f, 0.4f),
                    Mat("LampGlass", new Color(1f, 0.85f, 0.6f), 0.8f, emission: new Color(1f, 0.7f, 0.35f) * 3f), parent, collider: false);
                head.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                var lg = new GameObject("LampLight");
                lg.transform.SetParent(parent);
                lg.transform.position = new Vector3(x, 4.1f, 5.3f);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Spot;
                l.spotAngle = 95f;
                l.range = 9f;
                l.intensity = 2.2f;
                l.color = new Color(1f, 0.72f, 0.42f);
                l.shadows = LightShadows.Soft;
                lg.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            }

            // Potted plants and a chai bench across the road for life.
            var pot = Mat("Pot", new Color(0.7f, 0.35f, 0.2f), 0.2f);
            var leaf = Mat("Leaf", new Color(0.25f, 0.55f, 0.2f), 0.3f);
            foreach (var p in new[] { new Vector3(-4.2f, 0f, 10.6f), new Vector3(3.6f, 0f, 10.6f), new Vector3(9.3f, 0f, 10.6f), new Vector3(-3.6f, 0f, -4.6f) })
            {
                Cylinder("Pot", p + Vector3.up * 0.25f, new Vector3(0.5f, 0.25f, 0.5f), pot, parent);
                var bush = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(bush.GetComponent<Collider>());
                bush.name = "Plant";
                bush.transform.SetParent(parent);
                bush.transform.position = p + Vector3.up * 0.8f;
                bush.transform.localScale = new Vector3(0.8f, 0.7f, 0.8f);
                bush.GetComponent<Renderer>().sharedMaterial = leaf;
            }
            var bench = Mat("Bench", new Color(0.3f, 0.45f, 0.65f), 0.3f, _wood, new Vector2(2f, 1f), _woodN);
            Box("Bench", new Vector3(-1f, 0.45f, 10.4f), new Vector3(2.2f, 0.08f, 0.5f), bench, parent, collider: false);
            foreach (var x in new[] { -1.9f, -0.1f })
                Box("BenchLeg", new Vector3(x, 0.22f, 10.4f), new Vector3(0.08f, 0.44f, 0.45f), bench, parent, collider: false);

            // Festive bunting strung across the street between the buildings.
            Color[] flags = { new Color(1f, 0.6f, 0.1f), new Color(1f, 1f, 1f), new Color(0.2f, 0.6f, 0.25f), new Color(0.9f, 0.2f, 0.4f), new Color(0.2f, 0.5f, 0.9f) };
            foreach (var x in new[] { -3.8f, 4.2f })
            {
                Vector3 a = new Vector3(x, 5f, -4.9f), b = new Vector3(x, 5f, 11f);
                for (int i = 0; i < 28; i++)
                {
                    float t = i / 27f;
                    Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * 0.9f * 4f * t * (1f - t);
                    var f = Box("Flag", p, new Vector3(0.005f, 0.22f, 0.2f), Mat("Flag" + (i % flags.Length), flags[i % flags.Length], 0.1f), parent, collider: false);
                    f.transform.rotation = Quaternion.Euler(45f, 0f, 0f);
                    f.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        static void BuildProps(Transform parent)
        {
            var plateMat = Mat("Plate", new Color(0.95f, 0.95f, 0.92f), 0.85f, metallic: 0.7f);
            for (int i = 0; i < 3; i++)
            {
                var plate = Cylinder("Plate", new Vector3(1.72f, 0.82f + i * 0.03f, -1.7f), new Vector3(0.26f, 0.01f, 0.26f), plateMat, parent);
                MakeDynamic(plate, 0.4f, "Steel plate", 1.2f, 5f, "Plate clattered!", meshCollider: true);
                plate.GetComponent<ImpactChaos>().clinkSound = true;
            }

            Color[] bottleColors = { new Color(0.2f, 0.6f, 0.25f), new Color(0.75f, 0.15f, 0.1f), new Color(0.6f, 0.75f, 0.9f) };
            string[] bottleNames = { "Green chutney", "Red chutney", "Water bottle" };
            Vector3[] bottlePos = { new Vector3(-1.75f, 1.15f, -0.15f), new Vector3(-1.55f, 1.15f, -0.22f), new Vector3(1.75f, 1.15f, -0.15f) };
            for (int i = 0; i < 3; i++)
            {
                var b = Cylinder("Bottle", bottlePos[i], new Vector3(0.09f, 0.14f, 0.09f), Mat("Bottle" + i, bottleColors[i], 0.9f), parent);
                // Cap (child, visual only)
                var cap = Cylinder("Cap", Vector3.zero, Vector3.one, Mat("BottleCap", new Color(0.95f, 0.95f, 0.95f), 0.5f), b.transform);
                cap.transform.localPosition = new Vector3(0f, 1.1f, 0f);
                cap.transform.localScale = new Vector3(0.45f, 0.15f, 0.45f);
                MakeDynamic(b, 0.6f, bottleNames[i], 1.2f, 4f, "Bottle knocked over!", meshCollider: true);
                b.GetComponent<ImpactChaos>().clinkSound = true;
            }

            BuildStool(parent, new Vector3(1.8f, 0f, 1.15f));
            BuildStool(parent, new Vector3(-1.9f, 0f, 1.25f));
        }

        static void BuildStool(Transform parent, Vector3 pos)
        {
            var wood = Mat("StoolWood", new Color(0.5f, 0.3f, 0.16f), 0.25f, _wood, Vector2.one, _woodN);
            var stool = new GameObject("Stool");
            stool.transform.SetParent(parent);
            stool.transform.position = pos;

            var seat = Cylinder("Seat", Vector3.zero, new Vector3(0.42f, 0.03f, 0.42f), wood, stool.transform);
            seat.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            var mc = seat.AddComponent<MeshCollider>();
            mc.convex = true;
            foreach (var x in new[] { -0.13f, 0.13f })
                foreach (var z in new[] { -0.13f, 0.13f })
                {
                    var leg = Box("Leg", Vector3.zero, new Vector3(0.05f, 0.5f, 0.05f), wood, stool.transform);
                    leg.transform.localPosition = new Vector3(x, 0.25f, z);
                }

            MakeDynamic(stool, 2.5f, "Stool", 1.6f, 6f, "Stool knocked over!", meshCollider: false);
            stool.GetComponent<ImpactChaos>().minImpactSpeed = 1.8f;

            var obs = stool.AddComponent<NavMeshObstacle>();
            obs.shape = NavMeshObstacleShape.Box;
            obs.center = new Vector3(0f, 0.3f, 0f);
            obs.size = new Vector3(0.45f, 0.6f, 0.45f);
            obs.carving = true;
            obs.carveOnlyStationary = true;
        }

        static GameObject BuildPlayer(out Camera cam, out PhysicsGrabber grabber)
        {
            var player = new GameObject("Player");
            player.layer = 2; // Ignore Raycast, so the grab ray never hits the player
            player.transform.position = new Vector3(0f, 0.02f, -0.85f);

            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.75f;
            cc.radius = 0.28f;
            cc.center = new Vector3(0f, 0.875f, 0f);
            cc.stepOffset = 0.3f;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 72f;
            cam.nearClipPlane = 0.05f;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            cam.clearFlags = CameraClearFlags.Skybox;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CameraShake>();

            var fpc = player.AddComponent<FirstPersonController>();
            fpc.cameraPivot = camGo.transform;
            grabber = player.AddComponent<PhysicsGrabber>();
            grabber.cam = cam;
            grabber.player = fpc;
            return player;
        }

        // ------------------------------------------------------------------ helpers

        static void MakeDynamic(GameObject go, float mass, string name, float holdDist, float chaos, string label, bool meshCollider)
        {
            if (meshCollider)
            {
                var old = go.GetComponent<Collider>();
                if (old != null) Object.DestroyImmediate(old);
                var mc = go.AddComponent<MeshCollider>();
                mc.convex = true;
            }
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var g = go.AddComponent<Grabbable>();
            g.displayName = name;
            g.holdDistance = holdDist;
            var ic = go.AddComponent<ImpactChaos>();
            ic.chaosAmount = chaos;
            ic.messLabel = label;
        }

        static GameObject Box(string name, Vector3 pos, Vector3 scale, Material mat, Transform parent, bool collider = true, bool nav = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            if (nav)
            {
                go.AddComponent<NavStatic>();
                go.isStatic = true;
            }
            return go;
        }

        /// <summary>Cylinder with its default capsule collider removed (add the right collider yourself).</summary>
        static GameObject Cylinder(string name, Vector3 pos, Vector3 scale, Material mat, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static Transform Point(string name, Vector3 pos, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            return go.transform;
        }

        /// <summary>Text on a (possibly non-uniformly scaled) board. flip = face +Z (toward the street).</summary>
        static void AddText(Transform board, string text, int size, Color color, Vector3 localPos, bool flip = true)
        {
            var textGo = new GameObject("Text");
            textGo.transform.SetParent(board, false);
            textGo.transform.localPosition = localPos;
            // Undo the parent's non-uniform scale so the letters aren't stretched.
            var s = board.localScale;
            textGo.transform.localScale = new Vector3(0.05f / s.x, 0.05f / s.y, 1f);
            textGo.transform.localRotation = flip ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            ConfigureText(textGo.AddComponent<TextMesh>(), text, size, color);
        }

        static void ConfigureText(TextMesh tm, string text, int size, Color color)
        {
            tm.text = text;
            tm.fontSize = size;
            tm.characterSize = 0.5f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            Font font = null;
            try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
            if (font == null) { try { font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { } }
            if (font != null)
            {
                tm.font = font;
                tm.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }
        }

        static Material ParticleMat(string name, string shaderName)
        {
            var sh = Shader.Find(shaderName);
            if (sh == null) sh = Shader.Find("Sprites/Default");
            var m = Mat(name, Color.white, 0f, shaderOverride: sh);
            m.mainTexture = _dot;
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Mat(string name, Color color, float smoothness, Texture2D albedo = null, Vector2 tiling = default(Vector2),
            Texture2D normal = null, float metallic = 0f, Texture2D emissionMap = null, Color emission = default(Color),
            bool forceEmission = false, Shader shaderOverride = null)
        {
            if (_mats.TryGetValue(name, out var cached)) return cached;
            var shader = shaderOverride != null ? shaderOverride : _shader;
            string path = Root + "/Materials/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != shader) m.shader = shader;

            if (shaderOverride == null)
            {
                if (tiling == Vector2.zero) tiling = Vector2.one;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
                if (m.HasProperty("_Color")) m.SetColor("_Color", color);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);

                m.mainTexture = albedo;
                m.mainTextureScale = tiling;
                if (m.HasProperty("_BumpMap"))
                {
                    m.SetTexture("_BumpMap", normal);
                    m.SetTextureScale("_BumpMap", tiling);
                    if (normal != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
                }

                bool emissive = forceEmission || emission.maxColorComponent > 0f || emissionMap != null;
                if (m.HasProperty("_EmissionColor"))
                {
                    m.SetColor("_EmissionColor", emission);
                    if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", emissionMap);
                    if (emissive)
                    {
                        m.EnableKeyword("_EMISSION");
                        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    }
                    else
                    {
                        m.DisableKeyword("_EMISSION");
                        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                    }
                }
                m.enableInstancing = true;
            }
            EditorUtility.SetDirty(m);
            _mats[name] = m;
            return m;
        }

        static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder(parent))
            {
                int slash = parent.LastIndexOf('/');
                EnsureFolder(parent.Substring(0, slash), parent.Substring(slash + 1));
            }
            if (!AssetDatabase.IsValidFolder(parent + "/" + child)) AssetDatabase.CreateFolder(parent, child);
        }

        static void AddToBuildSettings(string path)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path == path);
            list.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
