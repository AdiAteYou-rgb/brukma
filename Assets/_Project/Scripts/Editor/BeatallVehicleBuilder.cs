using System.Collections.Generic;
using System.IO;
using RoadTrip.Core;
using RoadTrip.Interaction;
using RoadTrip.Vehicle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RoadTrip.Editor
{
    /// <summary>
    /// Idempotent Editor builder for Beatall_Diesel (Classic Beetle foundation crafted in Sculta 0.4.6
    /// + multi-material Blender 4.1 interior, Diesel RWD + swappable front Radiator/Cooler).
    /// </summary>
    public static class BeatallVehicleBuilder
    {
        private const string BeatallModelsDir = "Assets/_Project/Art/Models/Vehicles/Beatall";
        private const string LightsModelsDir = "Assets/_Project/Art/Models/ModularParts/Lights";
        private const string ModularModelsDir = "Assets/_Project/Art/Models/ModularParts";
        private const string EnginesModelsDir = "Assets/_Project/Art/Models/Engines";
        private const string PropsModelsDir = "Assets/_Project/Art/Models/Props";
        private const string RefinedMeshesDir = "Assets/_Project/Art/Meshes/Refined";
        private const string TexturesGenDir = "Assets/_Project/Textures/Generated";

        private const string MaterialsDir = "Assets/_Project/Materials";
        private const string PartsPrefabsDir = "Assets/_Project/Prefabs/Parts";
        private const string EnginePrefabsDir = "Assets/_Project/Prefabs/Engines";
        private const string VehiclePrefabsDir = "Assets/_Project/Prefabs/Vehicles";
        private const string VehiclesDataDir = "Assets/_Project/Data/Vehicles";
        private const string ScenePath = "Assets/_Project/Scenes/TestTrack.unity";

        private const string BeatallPrefabPath = VehiclePrefabsDir + "/Beatall_Diesel.prefab";
        private const string BeatallEnginePrefabPath = EnginePrefabsDir + "/Engine_Beatall_Diesel.prefab";
        private const string BeatallRadiatorPrefabPath = PartsPrefabsDir + "/Radiator_Beatall.prefab";
        private const string BeatallHlPrefabPath = PartsPrefabsDir + "/Headlight_Beatall.prefab";
        private const string BeatallTlPrefabPath = PartsPrefabsDir + "/Taillight_Beatall.prefab";
        private const string BeatallRimPrefabPath = PartsPrefabsDir + "/WheelRim_Beatall.prefab";
        private const string BeatallTirePrefabPath = PartsPrefabsDir + "/WheelTire_Beatall.prefab";
        private const string BeatallCapPrefabPath = PartsPrefabsDir + "/Hubcap_Beatall.prefab";
        private const string BeatallEngineSpecPath = VehiclesDataDir + "/Beatall_Diesel_EngineSpec.asset";
        private const string BeatallPhysicsConfigPath = VehiclesDataDir + "/Beatall_PhysicsConfig.asset";

        // Exact Sculta hinge & pocket coordinates: Unity (X, Y, Z) = Sculta (X, Z, Y)
        private static readonly Vector3 DoorHingeL = new Vector3(-0.620f, 0.340f, 0.575f);
        private static readonly Vector3 DoorHingeR = new Vector3( 0.620f, 0.340f, 0.575f);
        private static readonly Vector3 HoodPivot = new Vector3(0f, 0.620f, 0.800f);
        private static readonly Vector3 RearLidPivot = new Vector3(0f, 0.580f, -1.180f);
        private static readonly Vector3 HlPosR = new Vector3(0.560f, 0.285f, 1.720f);
        private static readonly Vector3 TlPosR = new Vector3(0.575f, 0.265f, -1.810f);

        private sealed class Palette
        {
            public Material Paint, Chrome, GrilleBlack, RubberBlack, Amber, Glass, HeadlightLens, TaillightRed;
            public Material DashBlack, SeatFabric, SeatVinyl, DoorCard, DoorLower, Carpet, Headliner, Bakelite;
            public Material TireRubber, RimSilver, BayMetal, BayDetails, TrunkLiner, IronDrum;
            public Material RadiatorCore, EngineDiesel, NeedleOrange, Speedo120, FuelDial, RpmDial, TrimDark;
            public Dictionary<string, Material> InteriorMats;
        }

        [MenuItem("Tools/RoadTrip/Build Beatall Diesel")]
        public static void BuildAll()
        {
            EnsureDir(MaterialsDir);
            EnsureDir(PartsPrefabsDir);
            EnsureDir(EnginePrefabsDir);
            EnsureDir(VehiclePrefabsDir);
            EnsureDir(VehiclesDataDir);

            Palette pal = BuildMaterials();
            EngineSpecConfig engSpec = GetOrCreateDieselEngineSpec();
            VehiclePhysicsConfig physCfg = GetOrCreatePhysicsConfig();

            GameObject engPrefab = BuildDieselEnginePrefab(engSpec, pal);
            GameObject radPrefab = BuildRadiatorPrefab(pal);
            GameObject hlPrefab = BuildHeadlightPrefab(pal);
            GameObject tlPrefab = BuildTaillightPrefab(pal);
            GameObject rimPrefab = BuildRimPrefab(pal);
            GameObject tirePrefab = BuildTirePrefab(pal);
            GameObject capPrefab = BuildHubcapPrefab(pal);

            GameObject beatallPrefab = BuildBeatallPrefab(
                physCfg, engSpec, engPrefab, radPrefab, hlPrefab, tlPrefab, rimPrefab, tirePrefab, capPrefab, pal);

            PlaceInTestTrack(beatallPrefab, radPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BeatallVehicleBuilder] Built Sculta+Blender Beatall_Diesel.prefab, flush light/wheel/radiator/engine prefabs, and updated TestTrack.unity!");
        }

        private static void EnsureDir(string dir)
        {
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        }

        private static Material LoadExistingOrCreateMat(string name, Color col, float metallic, float smooth)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            return CreateOrUpdateLit(name, col, metallic, smooth);
        }

        private static Material CreateOrUpdateLit(string name, Color col, float metallic, float smooth)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material GetOrCreateCarPaintPbr(string name, Color baseCol, float metallic, float smooth)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader weathered = Shader.Find("RoadTrip/URP_WeatheredPBR");
            Shader targetShader = weathered ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (m == null)
            {
                m = new Material(targetShader);
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != targetShader)
            {
                m.shader = targetShader;
            }

            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (weathered != null)
            {
                Texture2D alb = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesGenDir}/T_CarPaint_A.png");
                Texture2D nrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesGenDir}/T_CarPaint_N.png");
                Texture2D rgh = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesGenDir}/T_CarPaint_R.png");
                if (alb != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", alb);
                if (nrm != null && m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", nrm);
                if (rgh != null && m.HasProperty("_RoughnessMap")) m.SetTexture("_RoughnessMap", rgh);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 0.18f);
                if (m.HasProperty("_UVScale")) m.SetFloat("_UVScale", 0.65f);
                if (m.HasProperty("_DustAmount")) m.SetFloat("_DustAmount", 0.14f);
                if (m.HasProperty("_WearAmount")) m.SetFloat("_WearAmount", 0.10f);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material CreateEmissiveMat(string name, Color baseCol, Color emCol, float smooth = 0.85f)
        {
            Material m = CreateOrUpdateLit(name, baseCol, 0.05f, smooth);
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emCol);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Palette BuildMaterials()
        {
            // Glossy classic Beetle orange using the game's RoadTrip/URP_WeatheredPBR shader!
            Material paint = GetOrCreateCarPaintPbr("M_Beatall_PaintPBR", new Color(0.86f, 0.36f, 0.09f), 0.10f, 0.78f);
            Material chrome = LoadExistingOrCreateMat("M_Chrome", new Color(0.90f, 0.92f, 0.94f), 0.95f, 0.90f);
            Material grille = CreateOrUpdateLit("M_Beatall_GrilleBlack", new Color(0.06f, 0.06f, 0.07f), 0.12f, 0.30f);
            Material rubber = LoadExistingOrCreateMat("M_RubberTrim", new Color(0.09f, 0.09f, 0.10f), 0.02f, 0.24f);
            Material amber = LoadExistingOrCreateMat("M_TurnSignalAmber", new Color(0.96f, 0.48f, 0.06f), 0.04f, 0.80f);
            Material glass = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_Glass.mat")
                ?? CreateOrUpdateLit("M_Beatall_Glass", new Color(0.62f, 0.78f, 0.86f, 0.34f), 0.05f, 0.92f);
            Material hlLens = CreateEmissiveMat("M_Beatall_HeadlightLens", new Color(1.0f, 0.92f, 0.74f), Color.black, 0.90f);
            Material tlRed = CreateEmissiveMat("M_Beatall_TaillightRed", new Color(0.88f, 0.10f, 0.05f), Color.black, 0.84f);

            Material dashBlack = LoadExistingOrCreateMat("M_DashBlackVinyl", new Color(0.06f, 0.06f, 0.065f), 0.02f, 0.42f);
            Material bakelite = CreateOrUpdateLit("M_Beatall_Bakelite", new Color(0.04f, 0.04f, 0.045f), 0.05f, 0.68f);
            Material seatFabric = CreateOrUpdateLit("M_Beatall_SeatFabric", new Color(0.48f, 0.36f, 0.24f), 0.0f, 0.14f);
            Material seatVinyl = CreateOrUpdateLit("M_Beatall_SeatVinyl", new Color(0.38f, 0.28f, 0.18f), 0.02f, 0.44f);
            Material doorCard = CreateOrUpdateLit("M_Beatall_DoorCard", new Color(0.44f, 0.32f, 0.21f), 0.02f, 0.40f);
            Material doorLower = CreateOrUpdateLit("M_Beatall_DoorLower", new Color(0.24f, 0.17f, 0.12f), 0.02f, 0.34f);
            Material carpet = CreateOrUpdateLit("M_Beatall_Carpet", new Color(0.14f, 0.13f, 0.12f), 0.0f, 0.08f);
            Material headliner = CreateOrUpdateLit("M_Beatall_Headliner", new Color(0.82f, 0.80f, 0.75f), 0.0f, 0.14f);

            var intMats = new Dictionary<string, Material>
            {
                ["M_DashBlackVinyl"] = dashBlack,
                ["M_TrimChrome"] = chrome,
                ["M_BakeliteBlack"] = bakelite,
                ["M_RubberPedal"] = rubber,
                ["M_SeatFabric"] = seatFabric,
                ["M_SeatVinyl"] = seatVinyl,
                ["M_DoorCard"] = doorCard,
                ["M_DoorLower"] = doorLower,
                ["M_CarpetDark"] = carpet,
                ["M_Headliner"] = headliner,
                ["M_BodyPaint"] = paint
            };

            return new Palette
            {
                Paint = paint,
                Chrome = chrome,
                GrilleBlack = grille,
                RubberBlack = rubber,
                Amber = amber,
                Glass = glass,
                HeadlightLens = hlLens,
                TaillightRed = tlRed,
                DashBlack = dashBlack,
                Bakelite = bakelite,
                SeatFabric = seatFabric,
                SeatVinyl = seatVinyl,
                DoorCard = doorCard,
                DoorLower = doorLower,
                Carpet = carpet,
                Headliner = headliner,
                TireRubber = CreateOrUpdateLit("M_Beatall_TireRubber", new Color(0.09f, 0.095f, 0.105f), 0.0f, 0.18f),
                RimSilver = CreateOrUpdateLit("M_Beatall_RimSilver", new Color(0.82f, 0.84f, 0.86f), 0.72f, 0.72f),
                BayMetal = CreateOrUpdateLit("M_Beatall_BayMetal", new Color(0.14f, 0.15f, 0.16f), 0.25f, 0.36f),
                BayDetails = CreateOrUpdateLit("M_Beatall_BayDetails", new Color(0.26f, 0.28f, 0.31f), 0.45f, 0.56f),
                TrunkLiner = CreateOrUpdateLit("M_Beatall_TrunkLiner", new Color(0.16f, 0.16f, 0.17f), 0.08f, 0.24f),
                IronDrum = LoadExistingOrCreateMat("M_IronDrum", new Color(0.24f, 0.20f, 0.18f), 0.65f, 0.32f),
                RadiatorCore = LoadExistingOrCreateMat("M_RadiatorCore", new Color(0.28f, 0.30f, 0.32f), 0.80f, 0.48f),
                EngineDiesel = CreateOrUpdateLit("M_Beatall_DieselEngine", new Color(0.18f, 0.28f, 0.36f), 0.72f, 0.38f),
                NeedleOrange = LoadExistingOrCreateMat("M_GaugeNeedle", new Color(0.95f, 0.34f, 0.10f), 0.05f, 0.55f),
                Speedo120 = LoadExistingOrCreateMat("M_SpeedoDial_120", new Color(0.14f, 0.14f, 0.15f), 0.0f, 0.4f),
                FuelDial = LoadExistingOrCreateMat("M_FuelDial", new Color(0.14f, 0.14f, 0.15f), 0.0f, 0.4f),
                RpmDial = LoadExistingOrCreateMat("M_RpmDial", new Color(0.14f, 0.14f, 0.15f), 0.0f, 0.4f),
                TrimDark = LoadExistingOrCreateMat("M_TrimDark", new Color(0.11f, 0.11f, 0.12f), 0.12f, 0.34f),
                InteriorMats = intMats
            };
        }

        private static EngineSpecConfig GetOrCreateDieselEngineSpec()
        {
            EngineSpecConfig spec = AssetDatabase.LoadAssetAtPath<EngineSpecConfig>(BeatallEngineSpecPath);
            if (spec == null)
            {
                spec = ScriptableObject.CreateInstance<EngineSpecConfig>();
                AssetDatabase.CreateAsset(spec, BeatallEngineSpecPath);
            }

            AnimationCurve dieselCurve = new AnimationCurve(
                new Keyframe(0.00f, 0.55f, 0f, 1.5f),
                new Keyframe(0.25f, 0.92f, 0.9f, 0.4f),
                new Keyframe(0.50f, 1.00f, 0.0f, -0.2f),
                new Keyframe(0.80f, 0.82f, -0.7f, -0.9f),
                new Keyframe(1.00f, 0.52f, -1.2f, 0f));

            spec.Configure(
                "Beatall 1.6D Diesel",
                EngineFuelType.Diesel,
                EngineCoolingType.WaterCooled,
                displacementL: 1.6f,
                hp: 54f,
                torqueNm: 112f,
                idle: 800f,
                redline: 4600f,
                upshift: 3900f,
                downshift: 1400f,
                fuelL100Km: 5.8f,
                oilL: 4.2f,
                weightKg: 112f,
                engineBrakeNm: 28f,
                curve: dieselCurve);

            SerializedObject so = new SerializedObject(spec);
            so.FindProperty("driveType").enumValueIndex = (int)RoadTrip.Vehicle.DriveType.RearWheelDrive;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(spec);
            return spec;
        }

        private static VehiclePhysicsConfig GetOrCreatePhysicsConfig()
        {
            VehiclePhysicsConfig cfg = AssetDatabase.LoadAssetAtPath<VehiclePhysicsConfig>(BeatallPhysicsConfigPath);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<VehiclePhysicsConfig>();
                AssetDatabase.CreateAsset(cfg, BeatallPhysicsConfigPath);
            }

            cfg.ConfigureChassisAndSuspension(
                massKg: 760f,
                comOffset: new Vector3(0f, 0.14f, -0.06f),
                spring: 25500f,
                damper: 2350f,
                antiRoll: 6400f,
                maxForce: 25000f,
                restLen: 0.30f,
                travel: 0.22f,
                radius: 0.305f,
                width: 0.19f);
            cfg.ConfigureTransmission(
                ratios: new[] { 3.80f, 2.06f, 1.32f, 0.89f },
                reverseRatio: -3.88f,
                finalDrive: 3.875f,
                efficiency: 0.88f);
            cfg.ConfigureBrakesAndGrip(1150f, 1650f, 1.06f, 34f);
            cfg.ConfigureHandlingProfile(1.0f, 1.12f, 1.8f, 0.28f, 0.16f, 0.88f, 0.40f, 6.5f, 0.30f, 0.12f);
            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        private static GameObject BuildDieselEnginePrefab(EngineSpecConfig spec, Palette pal)
        {
            GameObject root = new GameObject("Engine_Beatall_Diesel");
            GameObject meshGo = CreateObjMeshChild("EngineMesh", root.transform, $"{EnginesModelsDir}/Engine_Golf1800_I4.obj", pal.EngineDiesel);
            // Scaled compactly so it sits cleanly inside the rear engine bay beneath the decklid!
            meshGo.transform.localScale = Vector3.one * 0.72f;

            BoxCollider col = root.AddComponent<BoxCollider>();
            MeshFilter mf = meshGo.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                col.center = mf.sharedMesh.bounds.center * 0.72f;
                col.size = mf.sharedMesh.bounds.size * 0.72f;
            }
            else
            {
                col.size = new Vector3(0.42f, 0.34f, 0.40f);
            }

            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = spec.EngineWeightKg;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            root.AddComponent<EnginePart>().ConfigureEngine(spec);
            root.AddComponent<GrabbableProp>().Configure(spec.EngineName, spec.EngineWeightKg);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, BeatallEnginePrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildRadiatorPrefab(Palette pal)
        {
            GameObject root = new GameObject("Radiator_Beatall");
            Mesh radMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{RefinedMeshesDir}/DetailedRadiator.asset");

            GameObject vis = new GameObject("RadiatorMesh");
            vis.transform.SetParent(root.transform, false);
            vis.transform.localScale = Vector3.one * 0.85f;
            if (radMesh != null)
            {
                vis.AddComponent<MeshFilter>().sharedMesh = radMesh;
                vis.AddComponent<MeshRenderer>().sharedMaterial = pal.RadiatorCore;
            }

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.size = new Vector3(0.50f, 0.26f, 0.08f);

            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = 8.5f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            root.AddComponent<RadiatorPart>().ConfigureRadiator("Beatall Diesel Cooler (Radiator)", 8.5f, 1.0f, 6.5f);
            root.AddComponent<GrabbableProp>().Configure("Beatall Diesel Cooler (Radiator)", 8.5f);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, BeatallRadiatorPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildHeadlightPrefab(Palette pal)
        {
            GameObject root = new GameObject("Headlight_Beatall");
            CreateObjMeshChild("BodyMesh", root.transform, $"{LightsModelsDir}/Headlight_Beatall.obj", pal.Chrome);
            GameObject lensGo = CreateObjMeshChild("LensMesh", root.transform, $"{LightsModelsDir}/Headlight_Lens_Beatall.obj", pal.HeadlightLens);
            MeshRenderer lensMr = lensGo.GetComponentInChildren<MeshRenderer>(true);

            GameObject lightGo = new GameObject("SpotLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0f, 0.06f);
            lightGo.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
            Light spot = lightGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.enabled = false;
            spot.shadows = LightShadows.None;
            spot.range = 42f;
            spot.spotAngle = 68f;
            spot.intensity = 52f;
            spot.color = new Color(1.0f, 0.94f, 0.80f);

            SphereCollider col = root.AddComponent<SphereCollider>();
            col.center = new Vector3(0f, 0f, 0.02f);
            col.radius = 0.10f;

            root.AddComponent<HeadlightPart>().ConfigureHeadlightProfile(
                "Beatall Round Headlamp", 2.0f, spot, lensMr, "Classic · Warm Round",
                42f, 68f, 52f, new Color(1.0f, 0.94f, 0.80f), 2.1f,
                105f, 76f, 138f, new Color(1.0f, 0.97f, 0.88f), 4.8f);

            root.AddComponent<Rigidbody>().mass = 2.0f;
            root.AddComponent<GrabbableProp>().Configure("Beatall Round Headlamp", 2.0f);
            root.AddComponent<SalvageableItem>().Configure("Beatall Round Headlamp", 45, "Headlight");

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, BeatallHlPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildTaillightPrefab(Palette pal)
        {
            GameObject root = new GameObject("Taillight_Beatall");
            CreateObjMeshChild("BodyMesh", root.transform, $"{LightsModelsDir}/Taillight_Beatall.obj", pal.Chrome);
            GameObject lensGo = CreateObjMeshChild("LensMesh", root.transform, $"{LightsModelsDir}/Taillight_Lens_Beatall.obj", pal.TaillightRed);
            MeshRenderer lensMr = lensGo.GetComponentInChildren<MeshRenderer>(true);

            GameObject lightGo = new GameObject("TailPointLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0f, -0.06f);
            Light pt = lightGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.enabled = false;
            pt.shadows = LightShadows.None;
            pt.range = 7.0f;
            pt.intensity = 2.0f;
            pt.color = new Color(0.95f, 0.10f, 0.06f);

            BoxCollider bc = root.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.14f, 0.14f, 0.08f);

            root.AddComponent<TaillightPart>().ConfigureTaillightProfile(
                "Beatall Round Taillight", 0.8f, pt, lensMr, "Classic",
                2.0f, 4.8f, 7.0f, new Color(0.95f, 0.10f, 0.06f), 1.9f, 4.8f);

            root.AddComponent<Rigidbody>().mass = 0.8f;
            root.AddComponent<GrabbableProp>().Configure("Beatall Round Taillight", 0.8f);
            root.AddComponent<SalvageableItem>().Configure("Beatall Round Taillight", 28, "Taillight");

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, BeatallTlPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildTirePrefab(Palette pal)
        {
            GameObject root = new GameObject("WheelTire_Beatall");
            CreateObjMeshChild("TireMesh", root.transform, $"{BeatallModelsDir}/Beatall_WheelTire.obj", pal.TireRubber);
            BoxCollider col = root.AddComponent<BoxCollider>();
            col.size = new Vector3(0.19f, 0.61f, 0.61f);
            root.AddComponent<WheelTirePart>().ConfigureTire("Beatall Tire (15\")", 6.8f, 1.0f, 1.0f, 0.305f);
            root.AddComponent<Rigidbody>().mass = 6.8f;
            root.AddComponent<GrabbableProp>().Configure("Beatall Tire (15\")", 6.8f);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, BeatallTirePrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildHubcapPrefab(Palette pal)
        {
            GameObject root = new GameObject("Hubcap_Beatall");
            CreateObjMeshChild("HubcapMesh", root.transform, $"{BeatallModelsDir}/Beatall_WheelHubcap.obj", pal.Chrome);
            SphereCollider col = root.AddComponent<SphereCollider>();
            col.center = new Vector3(0.055f, 0f, 0f);
            col.radius = 0.095f;
            root.AddComponent<HubcapPart>().ConfigureHubcap("Beatall Chrome Hubcap", 0.9f);
            root.AddComponent<Rigidbody>().mass = 0.9f;
            root.AddComponent<GrabbableProp>().Configure("Beatall Chrome Hubcap", 0.9f);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, BeatallCapPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildRimPrefab(Palette pal)
        {
            GameObject root = new GameObject("WheelRim_Beatall");
            CreateObjMeshChild("RimMesh", root.transform, $"{BeatallModelsDir}/Beatall_WheelRim.obj", pal.RimSilver);
            BoxCollider col = root.AddComponent<BoxCollider>();
            col.size = new Vector3(0.14f, 0.32f, 0.32f);

            GameObject tireSlotGo = new GameObject("TireSlot");
            tireSlotGo.transform.SetParent(root.transform, false);
            SphereCollider tireTrig = tireSlotGo.AddComponent<SphereCollider>();
            tireTrig.isTrigger = true;
            tireTrig.radius = 0.34f;
            VehiclePartSlot tireSlot = tireSlotGo.AddComponent<VehiclePartSlot>();
            tireSlot.ConfigureSlot("Tire Mount", VehiclePartType.Tire, tireSlotGo.transform, null, 0.45f, new Vector3(0.32f, 0f, 0f), null);

            GameObject capSlotGo = new GameObject("HubcapSlot");
            capSlotGo.transform.SetParent(root.transform, false);
            SphereCollider capTrig = capSlotGo.AddComponent<SphereCollider>();
            capTrig.isTrigger = true;
            capTrig.radius = 0.16f;
            VehiclePartSlot capSlot = capSlotGo.AddComponent<VehiclePartSlot>();
            capSlot.ConfigureSlot("Hubcap Mount", VehiclePartType.Hubcap, capSlotGo.transform, null, 0.30f, new Vector3(0.22f, 0f, 0f), null);

            root.AddComponent<WheelRimPart>().ConfigureRim("Beatall 15\" Steel Rim", 6.2f, 0.172f, tireSlot, capSlot);
            root.AddComponent<Rigidbody>().mass = 6.2f;
            root.AddComponent<GrabbableProp>().Configure("Beatall 15\" Steel Rim", 6.2f);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, BeatallRimPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildBeatallPrefab(
            VehiclePhysicsConfig physCfg,
            EngineSpecConfig engSpec,
            GameObject engPrefab,
            GameObject radPrefab,
            GameObject hlPrefab,
            GameObject tlPrefab,
            GameObject rimPrefab,
            GameObject tirePrefab,
            GameObject capPrefab,
            Palette pal)
        {
            GameObject mirrorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PartsPrefabsDir}/SideMirror_Trabant.prefab");
            GameObject swPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PartsPrefabsDir}/SteeringWheel_Trabant.prefab");
            GameObject radioPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PartsPrefabsDir}/Radio_Trabant.prefab");

            GameObject root = new GameObject("Beatall_Diesel");
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = physCfg.ChassisMassKg;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            // Compound hollow chassis colliders (leaves cabin, door portals, cooler bay & rear engine bay hollow!)
            AddBox(root, new Vector3(0f, -0.06f, 0.0f), new Vector3(1.18f, 0.08f, 3.60f));     // Underbody floor pan
            AddBox(root, new Vector3(0f, 0.24f, 0.72f), new Vector3(1.16f, 0.54f, 0.10f));     // Front firewall
            AddBox(root, new Vector3(0f, 0.18f, 1.80f), new Vector3(1.16f, 0.36f, 0.14f));     // Front nose apron
            AddBox(root, new Vector3(-0.56f, 0.20f, 1.30f), new Vector3(0.24f, 0.38f, 0.96f)); // Front fender L
            AddBox(root, new Vector3( 0.56f, 0.20f, 1.30f), new Vector3(0.24f, 0.38f, 0.96f)); // Front fender R
            AddBox(root, new Vector3(0f, 0.24f, -1.04f), new Vector3(1.16f, 0.54f, 0.10f));    // Rear bulkhead
            AddBox(root, new Vector3(0f, 0.14f, -1.86f), new Vector3(1.16f, 0.30f, 0.14f));    // Rear tail apron
            AddBox(root, new Vector3(-0.56f, 0.22f, -1.48f), new Vector3(0.24f, 0.36f, 0.72f));// Rear fender L
            AddBox(root, new Vector3( 0.56f, 0.22f, -1.48f), new Vector3(0.24f, 0.36f, 0.72f));// Rear fender R
            AddBox(root, new Vector3(0f, 1.04f, -0.18f), new Vector3(0.84f, 0.08f, 1.06f));    // Roof

            GameObject body = new GameObject("BodyVisuals");
            body.transform.SetParent(root.transform, false);

            // 1. Sculta exterior multi-part assembly + Blender multi-material interior!
            CreateObjMeshChild("ChassisShell", body.transform, $"{BeatallModelsDir}/Beatall_ChassisShell.obj", pal.Paint);
            CreateObjMeshChild("Bumper_Front", body.transform, $"{BeatallModelsDir}/Beatall_BumperFront.obj", pal.Chrome);
            CreateObjMeshChild("Bumper_Rear", body.transform, $"{BeatallModelsDir}/Beatall_BumperRear.obj", pal.Chrome);
            CreateObjMeshChild("GrilleBlack", body.transform, $"{BeatallModelsDir}/Beatall_GrilleBlack.obj", pal.GrilleBlack);
            CreateObjMeshChild("ChromeTrim", body.transform, $"{BeatallModelsDir}/Beatall_ChromeTrim.obj", pal.Chrome);
            CreateObjMeshChild("RubberTrim", body.transform, $"{BeatallModelsDir}/Beatall_RubberTrim.obj", pal.RubberBlack);
            CreateObjMeshChild("FrontSignals", body.transform, $"{BeatallModelsDir}/Beatall_FrontSignals.obj", pal.Amber);
            CreateObjMeshChild("Glass_Fixed", body.transform, $"{BeatallModelsDir}/Beatall_Glass.obj", pal.Glass);
            CreateObjMeshChild("EngineBay", body.transform, $"{BeatallModelsDir}/Beatall_EngineBay.obj", pal.BayMetal);
            CreateObjMeshChild("EngineBayDetails", body.transform, $"{BeatallModelsDir}/Beatall_EngineBayDetails.obj", pal.BayDetails);
            CreateObjMeshChild("TrunkBay", body.transform, $"{BeatallModelsDir}/Beatall_TrunkBay.obj", pal.TrunkLiner);

            InstantiateBlenderFbxPart("InteriorCabin", body.transform, $"{BeatallModelsDir}/Beatall_InteriorCabin.fbx", Vector3.zero, pal.InteriorMats, pal.DashBlack);

            var allSlots = new List<VehiclePartSlot>(20);

            // 2. Opening Front Hood covering swappable RADIATOR / COOLER bay
            VehicleHingedPart hoodHinge = BuildHingedLid(
                body.transform, "Hood_Hinge", "Hood_Mesh", $"{BeatallModelsDir}/Beatall_Hood.obj",
                HoodPivot, pal.Paint, "Front Hood", HingedPanelKind.Hood, -68f,
                new Vector3(0f, -0.06f, 0.48f), new Vector3(0.84f, 0.09f, 0.94f), 11f);

            VehiclePartSlot radSlot = CreateMountedSlot(root.transform, "RadiatorSlot", "Cooler / Radiator Bay",
                VehiclePartType.Radiator, new Vector3(0f, 0.16f, 1.32f), Quaternion.identity,
                new Vector3(0.56f, 0.30f, 0.18f), 0.72f, new Vector3(0f, 0.40f, 0.25f), hoodHinge, radPrefab, false);
            allSlots.Add(radSlot);

            // 3. Opening Rear Engine Lid covering swappable DIESEL ENGINE bay (hidden strictly below rear window!)
            VehicleHingedPart rearHinge = BuildHingedLid(
                body.transform, "EngineLid_Hinge", "EngineLid_Mesh", $"{BeatallModelsDir}/Beatall_TrunkLid.obj",
                RearLidPivot, pal.Paint, "Rear Engine Lid", HingedPanelKind.Trunk, 65f,
                new Vector3(0f, -0.08f, -0.34f), new Vector3(0.76f, 0.09f, 0.64f), 10f);

            VehiclePartSlot engineSlot = CreateMountedSlot(root.transform, "EngineSlot", "Rear Engine Bay",
                VehiclePartType.Engine, new Vector3(0f, 0.14f, -1.52f), Quaternion.identity,
                new Vector3(0.50f, 0.40f, 0.50f), 0.85f, new Vector3(0f, 0.40f, -0.45f), rearHinge, engPrefab, false);
            allSlots.Add(engineSlot);

            // 4. Opening & Dismountable Doors (0.0mm shutlines using -hingeLocalPos child offset!)
            allSlots.Add(BuildInteractiveDoor(body.transform, "DoorSlot_L", "Driver Door", true, DoorHingeL,
                $"{BeatallModelsDir}/Beatall_DoorLeft.obj", $"{BeatallModelsDir}/Beatall_DoorLeftChrome.obj",
                $"{BeatallModelsDir}/Beatall_DoorLeftGlass.obj", $"{BeatallModelsDir}/Beatall_DoorLeftInterior.fbx",
                pal, mirrorPrefab));
            allSlots.Add(BuildInteractiveDoor(body.transform, "DoorSlot_R", "Passenger Door", false, DoorHingeR,
                $"{BeatallModelsDir}/Beatall_DoorRight.obj", $"{BeatallModelsDir}/Beatall_DoorRightChrome.obj",
                $"{BeatallModelsDir}/Beatall_DoorRightGlass.obj", $"{BeatallModelsDir}/Beatall_DoorRightInterior.fbx",
                pal, mirrorPrefab));

            // 5. Flush Recessed Custom Beetle Headlights & Teardrop Taillights
            GameObject modRoot = new GameObject("ModularParts");
            modRoot.transform.SetParent(root.transform, false);

            VehiclePartSlot hlL = CreateMountedSlot(modRoot.transform, "HeadlightSlot_L", "Left Headlight", VehiclePartType.Headlight,
                new Vector3(-HlPosR.x, HlPosR.y, HlPosR.z), Quaternion.identity, new Vector3(0.22f, 0.22f, 0.16f), 0.42f,
                new Vector3(-0.18f, 0.10f, 0.22f), null, hlPrefab, true);
            VehiclePartSlot hlR = CreateMountedSlot(modRoot.transform, "HeadlightSlot_R", "Right Headlight", VehiclePartType.Headlight,
                HlPosR, Quaternion.identity, new Vector3(0.22f, 0.22f, 0.16f), 0.42f,
                new Vector3(0.18f, 0.10f, 0.22f), null, hlPrefab, false);
            VehiclePartSlot tlL = CreateMountedSlot(modRoot.transform, "TaillightSlot_L", "Left Taillight", VehiclePartType.Taillight,
                new Vector3(-TlPosR.x, TlPosR.y, TlPosR.z), Quaternion.identity, new Vector3(0.18f, 0.18f, 0.14f), 0.42f,
                new Vector3(-0.18f, 0.08f, -0.22f), null, tlPrefab, true);
            VehiclePartSlot tlR = CreateMountedSlot(modRoot.transform, "TaillightSlot_R", "Right Taillight", VehiclePartType.Taillight,
                TlPosR, Quaternion.identity, new Vector3(0.18f, 0.18f, 0.14f), 0.42f,
                new Vector3(0.18f, 0.08f, -0.22f), null, tlPrefab, false);
            allSlots.Add(hlL); allSlots.Add(hlR); allSlots.Add(tlL); allSlots.Add(tlR);

            // 6. Steering Wheel & Radio Slots
            VehiclePartSlot swSlot = CreateMountedSlot(modRoot.transform, "SteeringWheelSlot", "Steering Wheel", VehiclePartType.SteeringWheel,
                new Vector3(-0.30f, 0.52f, 0.32f), Quaternion.Euler(22f, 0f, 0f), new Vector3(0.38f, 0.38f, 0.12f), 0.42f,
                new Vector3(0f, 0f, -0.22f), null, swPrefab, false);
            VehiclePartSlot radioSlot = CreateMountedSlot(modRoot.transform, "RadioSlot", "Radio Bay", VehiclePartType.Radio,
                new Vector3(0.05f, 0.44f, 0.44f), Quaternion.identity, new Vector3(0.20f, 0.08f, 0.16f), 0.34f,
                new Vector3(0f, 0f, -0.22f), null, radioPrefab, false);
            allSlots.Add(swSlot);
            allSlots.Add(radioSlot);

            // 7. 4 Modular RWD Wheels synced to exact Sculta hub Z = -0.02!
            float staticRide = -0.21f; // socket Y=0.19 -> hub rest Y=-0.02
            WheelSuspensionModule[] wheels = new WheelSuspensionModule[4];
            wheels[0] = CreateModularWheel(root.transform, "Wheel_FL", new Vector3(-0.625f, 0.19f, 1.22f), true, true, false, true, staticRide, rimPrefab, tirePrefab, capPrefab, pal.IronDrum, out var h0);
            wheels[1] = CreateModularWheel(root.transform, "Wheel_FR", new Vector3( 0.625f, 0.19f, 1.22f), true, true, false, false, staticRide, rimPrefab, tirePrefab, capPrefab, pal.IronDrum, out var h1);
            wheels[2] = CreateModularWheel(root.transform, "Wheel_RL", new Vector3(-0.625f, 0.19f, -1.20f), false, false, true, true, staticRide, rimPrefab, tirePrefab, capPrefab, pal.IronDrum, out var h2);
            wheels[3] = CreateModularWheel(root.transform, "Wheel_RR", new Vector3( 0.625f, 0.19f, -1.20f), false, false, true, false, staticRide, rimPrefab, tirePrefab, capPrefab, pal.IronDrum, out var h3);
            allSlots.AddRange(new[] { h0, h1, h2, h3 });

            // 8. Animated Pedals, Floor Shifter & Handbrake
            GameObject pedalClutch = CreateLever(body.transform, "Pedal_Clutch", new Vector3(-0.42f, 0.18f, 0.56f), new Vector3(0.05f, 0.14f, 0.02f), new Vector3(0f, -0.07f, 0f), pal.BayDetails);
            GameObject pedalBrake = CreateLever(body.transform, "Pedal_Brake", new Vector3(-0.30f, 0.18f, 0.56f), new Vector3(0.06f, 0.14f, 0.02f), new Vector3(0f, -0.07f, 0f), pal.BayDetails);
            GameObject pedalGas = CreateLever(body.transform, "Pedal_Gas", new Vector3(-0.18f, 0.04f, 0.56f), new Vector3(0.045f, 0.14f, 0.02f), new Vector3(0f, 0.07f, 0f), pal.BayDetails);

            GameObject gs = CreateLever(body.transform, "GearShifter", new Vector3(0.0f, 0.08f, 0.24f), new Vector3(0.022f, 0.34f, 0.022f), new Vector3(0f, 0.17f, 0f), pal.Chrome);
            Transform shiftKnobGrip = CreateAnchor(gs.transform, "ShiftKnobGrip", new Vector3(0f, 0.35f, 0f));
            BoxCollider gsCol = gs.AddComponent<BoxCollider>();
            gsCol.center = new Vector3(0f, 0.18f, 0f);
            gsCol.size = new Vector3(0.09f, 0.38f, 0.09f);

            GameObject hb = CreateLever(body.transform, "Handbrake_Lever", new Vector3(0.0f, 0.10f, -0.08f), new Vector3(0.028f, 0.036f, 0.26f), new Vector3(0f, 0.018f, 0.11f), pal.Bakelite);
            BoxCollider hbCol = hb.AddComponent<BoxCollider>();
            hbCol.center = new Vector3(0f, 0.05f, 0.11f);
            hbCol.size = new Vector3(0.08f, 0.12f, 0.28f);

            // 9. Anchors & Seats
            Transform driverAnchor = CreateAnchor(root.transform, "DriverSeatAnchor", new Vector3(-0.28f, 0.72f, -0.06f));
            Transform passAnchor = CreateAnchor(root.transform, "PassengerSeatAnchor", new Vector3(0.28f, 0.72f, -0.06f));
            Transform exitAnchor = CreateAnchor(root.transform, "ExitDoorAnchor", new Vector3(-1.55f, 0.0f, 0.06f));
            Transform chasePivot = CreateAnchor(root.transform, "ChaseCameraPivot", new Vector3(0f, 0.60f, 0f));

            ModularVehicle vehicle = root.AddComponent<ModularVehicle>();
            vehicle.ConfigureReferences(physCfg, engSpec, wheels, driverAnchor, exitAnchor, chasePivot,
                engineSlot, allSlots.ToArray(), hoodHinge, "Beatall Diesel", 22f);

            VehicleLightingController lighting = root.AddComponent<VehicleLightingController>();
            lighting.Configure(new[] { hlL, hlR }, null, null, new[] { tlL, tlR });
            vehicle.ConfigureModularRefs(passAnchor, swSlot, lighting);
            vehicle.ConfigureRadiatorSlot(radSlot);

            // Clickable Driver & Passenger seat spots
            GameObject drvSeatSpot = CreateSeatSpot(root.transform, "DriverSeatSpot", SeatRole.Driver, vehicle, driverAnchor, new Vector3(-0.28f, 0.22f, -0.02f));
            CreateSeatSpot(root.transform, "PassengerSeatSpot", SeatRole.Passenger, vehicle, passAnchor, new Vector3(0.28f, 0.22f, -0.02f));

            DriverSeatController seatCtrl = root.AddComponent<DriverSeatController>();
            seatCtrl.Configure(drvSeatSpot.transform, driverAnchor, -0.14f, 0.12f, -0.06f, 0.09f);

            // Interactive cockpit controls
            hb.AddComponent<VehicleInteractiveControl>().ConfigureVehicleControl(VehicleControlKind.Handbrake, vehicle);
            gs.AddComponent<VehicleInteractiveControl>().ConfigureVehicleControl(VehicleControlKind.GearShiftUp, vehicle);
            CreateDashSwitch(body.transform, "IgnitionSwitch", new Vector3(-0.14f, 0.46f, 0.44f), VehicleControlKind.Ignition, vehicle, pal.Chrome);
            CreateDashSwitch(body.transform, "HeadlightSwitch", new Vector3(-0.46f, 0.46f, 0.44f), VehicleControlKind.HeadlightSwitch, vehicle, pal.Amber);
            CreateDashSwitch(swSlot.MountPoint, "HornButton", new Vector3(0f, 0f, -0.036f), VehicleControlKind.Horn, vehicle, pal.TrimDark, 0.07f, hideVisual: true);

            VehicleCockpitAnimator anim = root.AddComponent<VehicleCockpitAnimator>();
            anim.Configure(vehicle, pedalGas.transform, pedalBrake.transform, pedalClutch.transform, gs.transform, shiftKnobGrip, hb.transform, floorShifter: true);

            // 10. Diesel Fuel System (40L tank, 26L Diesel)
            VehicleFuelSystem fuelSys = BuildDieselFuelPort(root, body.transform, "Beatall Diesel Tank", 40f, 26f,
                new Vector3(0.61f, 0.40f, 1.02f), new Vector3(0f, 90f, 0f), pal);

            // 11. Live Dashboard Gauge Cluster inside Beetle binnacle
            BuildSimpleGaugeCluster(body.transform, vehicle, fuelSys, new Vector3(-0.30f, 0.54f, 0.415f), 140f, pal);

            // 12. Wire procedural audio clips
            RoadTripAudioWiringTool.WireSingleVehiclePrefab(root);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, BeatallPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static VehiclePartSlot BuildInteractiveDoor(
            Transform body, string slotName, string label, bool isLeft, Vector3 hingeLocalPos,
            string doorObj, string chromeObj, string glassObj, string intFbx,
            Palette pal, GameObject mirrorPrefab)
        {
            float dLen = 0.99f;
            GameObject slotGo = new GameObject(slotName);
            slotGo.transform.SetParent(body, false);
            slotGo.transform.localPosition = hingeLocalPos;
            BoxCollider trig = slotGo.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0f, 0.16f, -dLen * 0.5f);
            trig.size = new Vector3(0.24f, 0.96f, dLen + 0.08f);

            GameObject hingeGo = new GameObject(isLeft ? "DoorLeft_Hinge" : "DoorRight_Hinge");
            hingeGo.transform.SetParent(slotGo.transform, false);
            hingeGo.transform.localPosition = Vector3.zero;

            // Exact -hingeLocalPos offset keeps car-origin Sculta & Blender meshes at 0.0mm shutlines!
            CreateObjMeshChild(isLeft ? "DoorLeft_Mesh" : "DoorRight_Mesh", hingeGo.transform, doorObj, pal.Paint, Quaternion.identity, -hingeLocalPos);
            CreateObjMeshChild(isLeft ? "DoorLeft_Chrome" : "DoorRight_Chrome", hingeGo.transform, chromeObj, pal.Chrome, Quaternion.identity, -hingeLocalPos);
            GameObject glassGo = CreateObjMeshChild(isLeft ? "DoorLeft_Glass" : "DoorRight_Glass", hingeGo.transform, glassObj, pal.Glass, Quaternion.identity, -hingeLocalPos);
            InstantiateBlenderFbxPart(isLeft ? "DoorLeft_Interior" : "DoorRight_Interior", hingeGo.transform, intFbx, -hingeLocalPos, pal.InteriorMats, pal.DoorCard);

            // Trigger-only window controller for roll-down
            BoxCollider glassCol = glassGo.AddComponent<BoxCollider>();
            glassCol.isTrigger = true;
            MeshFilter gmf = glassGo.GetComponentInChildren<MeshFilter>(true);
            if (gmf != null && gmf.sharedMesh != null)
            {
                glassCol.center = gmf.sharedMesh.bounds.center;
                glassCol.size = Vector3.Max(gmf.sharedMesh.bounds.size, new Vector3(0.05f, 0.18f, 0.30f));
            }
            glassGo.AddComponent<VehicleWindowController>().Configure(
                isLeft ? "Left Crank Window" : "Right Crank Window",
                WindowMechanismMode.CrankVertical,
                glassGo.transform, null, new Vector3(0f, -0.32f, 0f), 1080f, Vector3.right);

            // Solid lower door collider leaving window opening unobstructed
            GameObject colGo = new GameObject("DoorLowerCollider");
            colGo.transform.SetParent(hingeGo.transform, false);
            colGo.transform.localPosition = new Vector3(0f, -0.04f, -dLen * 0.5f);
            colGo.AddComponent<BoxCollider>().size = new Vector3(0.12f, 0.52f, dLen * 0.94f);

            // Single clean SideMirrorSlot bolted onto painted outer door skin (no duplicate baked mirror!)
            if (mirrorPrefab != null)
            {
                Vector3 mOff = new Vector3(isLeft ? -0.025f : 0.025f, 0.23f, -0.16f);
                CreateMountedSlot(hingeGo.transform, isLeft ? "SideMirrorSlot_L" : "SideMirrorSlot_R",
                    isLeft ? "Left Side Mirror" : "Right Side Mirror", VehiclePartType.SideMirror,
                    mOff, Quaternion.identity, new Vector3(0.20f, 0.22f, 0.16f), 0.36f,
                    new Vector3(isLeft ? -0.22f : 0.22f, 0f, 0f), null, mirrorPrefab, isLeft);
            }

            VehicleHingedPart vh = hingeGo.AddComponent<VehicleHingedPart>();
            vh.Configure(label, HingedPanelKind.Door, Vector3.up, isLeft ? 72f : -72f, new Vector3(0f, 0f, -dLen * 0.48f), 15f, 2.6f);

            DoorPart dp = hingeGo.AddComponent<DoorPart>();
            dp.ConfigureDoor(isLeft ? VehiclePartType.DoorLeft : VehiclePartType.DoorRight, label, 15f);
            hingeGo.AddComponent<GrabbableProp>().Configure(label, 15f);

            VehiclePartSlot slot = slotGo.AddComponent<VehiclePartSlot>();
            slot.ConfigureSlot(label, isLeft ? VehiclePartType.DoorLeft : VehiclePartType.DoorRight,
                slotGo.transform, null, 0.72f, new Vector3(isLeft ? -0.35f : 0.35f, 0f, 0f), dp, isLeft);
            return slot;
        }

        private static VehicleHingedPart BuildHingedLid(
            Transform body, string hingeName, string meshName, string objPath,
            Vector3 pivotLocalPos, Material mat, string displayName, HingedPanelKind kind,
            float openAngleDeg, Vector3 comLocal, Vector3 colSize, float massKg)
        {
            GameObject hingeGo = new GameObject(hingeName);
            hingeGo.transform.SetParent(body, false);
            hingeGo.transform.localPosition = pivotLocalPos;

            CreateObjMeshChild(meshName, hingeGo.transform, objPath, mat, Quaternion.identity, -pivotLocalPos);

            BoxCollider bc = hingeGo.AddComponent<BoxCollider>();
            bc.center = comLocal;
            bc.size = colSize;

            VehicleHingedPart vh = hingeGo.AddComponent<VehicleHingedPart>();
            vh.Configure(displayName, kind, Vector3.right, openAngleDeg, comLocal, massKg, 1.8f);
            return vh;
        }

        private static WheelSuspensionModule CreateModularWheel(
            Transform parent, string socketName, Vector3 localPos,
            bool isFront, bool isSteer, bool isDriven, bool isLeft, float pivotY,
            GameObject rimPrefab, GameObject tirePrefab, GameObject hubcapPrefab, Material drumMat,
            out VehiclePartSlot hubSlotOut)
        {
            GameObject socket = new GameObject(socketName);
            socket.transform.SetParent(parent, false);
            socket.transform.localPosition = localPos;

            GameObject steerPivot = new GameObject("SteerPivot");
            steerPivot.transform.SetParent(socket.transform, false);
            steerPivot.transform.localPosition = new Vector3(0f, pivotY, 0f);

            GameObject spinPivot = new GameObject("SpinPivot");
            spinPivot.transform.SetParent(steerPivot.transform, false);

            CreateObjMeshChild("BrakeDrum_Hub", spinPivot.transform, $"{ModularModelsDir}/BrakeDrum_Hub.obj", drumMat,
                isLeft ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity);

            GameObject hubSlotGo = new GameObject("WheelHubSlot");
            hubSlotGo.transform.SetParent(spinPivot.transform, false);
            SphereCollider trig = hubSlotGo.AddComponent<SphereCollider>();
            trig.isTrigger = true;
            trig.radius = 0.34f;

            GameObject rimInst = InstantiateNestedPrefab(rimPrefab, hubSlotGo.transform);
            if (isLeft) rimInst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            WheelRimPart rimPart = rimInst.GetComponent<WheelRimPart>();

            if (rimPart != null && rimPart.TireSlot != null && tirePrefab != null)
            {
                GameObject tireInst = InstantiateNestedPrefab(tirePrefab, rimPart.TireSlot.MountPoint);
                rimPart.TireSlot.ConfigureSlot("Tire Mount", VehiclePartType.Tire, rimPart.TireSlot.MountPoint, null, 0.45f, new Vector3(0.32f, 0f, 0f), tireInst.GetComponent<VehiclePart>());
            }
            if (rimPart != null && rimPart.HubcapSlot != null && hubcapPrefab != null)
            {
                GameObject capInst = InstantiateNestedPrefab(hubcapPrefab, rimPart.HubcapSlot.MountPoint);
                rimPart.HubcapSlot.ConfigureSlot("Hubcap Mount", VehiclePartType.Hubcap, rimPart.HubcapSlot.MountPoint, null, 0.30f, new Vector3(0.22f, 0f, 0f), capInst.GetComponent<VehiclePart>());
            }

            VehiclePartSlot hubSlot = hubSlotGo.AddComponent<VehiclePartSlot>();
            hubSlot.ConfigureSlot($"Wheel Hub ({socketName.Replace("Wheel_", "")})", VehiclePartType.WheelRim,
                hubSlotGo.transform, null, 0.55f, new Vector3(isLeft ? -0.35f : 0.35f, 0f, 0f), rimPart, isLeft);
            hubSlotOut = hubSlot;

            WheelSuspensionModule mod = socket.AddComponent<WheelSuspensionModule>();
            mod.ConfigureRole(isFront, isSteer, isDriven, isLeft, steerPivot.transform, spinPivot.transform, hubSlot);
            return mod;
        }

        private static VehicleFuelSystem BuildDieselFuelPort(
            GameObject vehicleRoot, Transform bodyParent, string tankName, float capL, float dieselL,
            Vector3 portPos, Vector3 portEuler, Palette pal)
        {
            FluidContainer tank = vehicleRoot.AddComponent<FluidContainer>();
            tank.Configure(tankName, capL, 0f, dieselL, 0f, 0f, 1.5f);

            GameObject portGo = new GameObject("FuelPort");
            portGo.transform.SetParent(bodyParent, false);
            portGo.transform.localPosition = portPos;
            portGo.transform.localRotation = Quaternion.Euler(portEuler);
            SphereCollider trig = portGo.AddComponent<SphereCollider>();
            trig.isTrigger = true;
            trig.radius = 0.24f;

            Transform neck = CreateAnchor(portGo.transform, "FillerNeckAnchor", new Vector3(0f, 0f, 0.01f));

            GameObject flapPivot = new GameObject("FuelFlap_Pivot");
            flapPivot.transform.SetParent(portGo.transform, false);
            flapPivot.transform.localPosition = new Vector3(-0.06f, 0f, 0.014f);
            GameObject flapMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            flapMesh.name = "FuelFlap_Mesh";
            flapMesh.transform.SetParent(flapPivot.transform, false);
            flapMesh.transform.localPosition = new Vector3(0.06f, 0f, 0f);
            flapMesh.transform.localScale = new Vector3(0.12f, 0.11f, 0.012f);
            flapMesh.GetComponent<Renderer>().sharedMaterial = pal.Paint;

            GameObject capGo = CreateObjMeshChild("FuelCap_Mesh", portGo.transform, $"{PropsModelsDir}/Prop_FuelCap.obj", pal.TrimDark);
            capGo.transform.localPosition = new Vector3(0f, 0f, -0.014f);
            capGo.AddComponent<SphereCollider>().radius = 0.05f;

            FuelCapController capCtrl = portGo.AddComponent<FuelCapController>();
            capCtrl.Configure(tank, flapPivot.transform, flapMesh.GetComponent<Collider>(), capGo.transform, capGo.GetComponent<Collider>(), neck, Vector3.up, -100f);

            VehicleFuelSystem fs = vehicleRoot.AddComponent<VehicleFuelSystem>();
            fs.Configure(tank, capCtrl, null);
            return fs;
        }

        private static void BuildSimpleGaugeCluster(
            Transform parent, ModularVehicle vehicle, VehicleFuelSystem fuelSys,
            Vector3 localPos, float maxKmh, Palette pal)
        {
            GameObject clusterGo = new GameObject("DashboardGaugeCluster");
            clusterGo.transform.SetParent(parent, false);
            clusterGo.transform.localPosition = localPos;

            GameObject backing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            backing.name = "BackingPlate";
            backing.transform.SetParent(clusterGo.transform, false);
            backing.transform.localPosition = new Vector3(0f, 0f, 0.012f);
            backing.transform.localScale = new Vector3(0.32f, 0.10f, 0.014f);
            backing.GetComponent<Renderer>().sharedMaterial = pal.TrimDark;
            Object.DestroyImmediate(backing.GetComponent<Collider>());

            Transform sp = CreateDialNeedle(clusterGo.transform, "Speedo", new Vector3(0f, 0.002f, 0f), 0.082f, pal.Speedo120, pal.Chrome, pal.NeedleOrange);
            Transform fu = CreateDialNeedle(clusterGo.transform, "Fuel", new Vector3(-0.095f, -0.004f, 0f), 0.054f, pal.FuelDial, pal.Chrome, pal.NeedleOrange);
            Transform rp = CreateDialNeedle(clusterGo.transform, "Rpm", new Vector3(0.095f, -0.004f, 0f), 0.054f, pal.RpmDial, pal.Chrome, pal.NeedleOrange);

            MeshRenderer lFuel = CreateLamp(clusterGo.transform, "Lamp_Fuel", new Vector3(-0.064f, -0.038f, 0.002f), pal.TrimDark);
            MeshRenderer lMix = CreateLamp(clusterGo.transform, "Lamp_Mix", new Vector3(-0.032f, -0.038f, 0.002f), pal.TrimDark);
            MeshRenderer lIgn = CreateLamp(clusterGo.transform, "Lamp_Ign", new Vector3(0f, -0.038f, 0.002f), pal.TrimDark);
            MeshRenderer lLow = CreateLamp(clusterGo.transform, "Lamp_LowBeam", new Vector3(0.032f, -0.038f, 0.002f), pal.TrimDark);
            MeshRenderer lHigh = CreateLamp(clusterGo.transform, "Lamp_HighBeam", new Vector3(0.064f, -0.038f, 0.002f), pal.TrimDark);

            DashboardGaugeCluster gc = clusterGo.AddComponent<DashboardGaugeCluster>();
            gc.Configure(vehicle, fuelSys, sp, fu, rp, maxKmh, lFuel, lMix, lIgn);
            gc.ConfigureLightLamps(lLow, lHigh);
        }

        private static Transform CreateDialNeedle(Transform parent, string name, Vector3 pos, float dia, Material faceMat, Material chromeMat, Material needleMat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;

            GameObject bezel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bezel.transform.SetParent(go.transform, false);
            bezel.transform.localPosition = new Vector3(0f, 0f, 0.004f);
            bezel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            bezel.transform.localScale = new Vector3(dia + 0.008f, 0.005f, dia + 0.008f);
            bezel.GetComponent<Renderer>().sharedMaterial = chromeMat;
            Object.DestroyImmediate(bezel.GetComponent<Collider>());

            GameObject face = GameObject.CreatePrimitive(PrimitiveType.Quad);
            face.transform.SetParent(go.transform, false);
            face.transform.localPosition = new Vector3(0f, 0f, -0.002f);
            face.transform.localScale = new Vector3(dia, dia, 1f);
            if (faceMat != null) face.GetComponent<Renderer>().sharedMaterial = faceMat;
            Object.DestroyImmediate(face.GetComponent<Collider>());

            GameObject pivot = new GameObject("Needle");
            pivot.transform.SetParent(go.transform, false);
            pivot.transform.localPosition = new Vector3(0f, 0f, -0.0055f);
            GameObject blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blade.transform.SetParent(pivot.transform, false);
            blade.transform.localPosition = new Vector3(0f, dia * 0.2f, 0f);
            blade.transform.localScale = new Vector3(0.004f, dia * 0.42f, 0.002f);
            blade.GetComponent<Renderer>().sharedMaterial = needleMat;
            Object.DestroyImmediate(blade.GetComponent<Collider>());

            return pivot.transform;
        }

        private static MeshRenderer CreateLamp(Transform parent, string name, Vector3 pos, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = Vector3.one * 0.011f;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return mr;
        }

        private static GameObject CreateSeatSpot(Transform parent, string name, SeatRole role, ModularVehicle mv, Transform anchor, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.14f, -0.04f);
            bc.size = new Vector3(0.40f, 0.56f, 0.42f);
            go.AddComponent<VehicleSeatSpot>().Configure(role, mv, anchor);
            return go;
        }

        private static void PlaceInTestTrack(GameObject beatallPrefab, GameObject radPrefab)
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.path != ScenePath)
            {
                active = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            GameObject existingCar = GameObject.Find("Beatall_Diesel");
            if (existingCar != null) Object.DestroyImmediate(existingCar);

            GameObject carInst = (GameObject)PrefabUtility.InstantiatePrefab(beatallPrefab);
            carInst.name = "Beatall_Diesel";
            carInst.transform.position = new Vector3(4.4f, 0.36f, 7.2f);
            carInst.transform.rotation = Quaternion.Euler(0f, -14f, 0f);

            GameObject existingRad = GameObject.Find("Radiator_Beatall_Spare");
            if (existingRad != null) Object.DestroyImmediate(existingRad);

            GameObject radInst = (GameObject)PrefabUtility.InstantiatePrefab(radPrefab);
            radInst.name = "Radiator_Beatall_Spare";
            radInst.transform.position = new Vector3(3.4f, 0.95f, 2.2f);
            radInst.transform.rotation = Quaternion.Euler(0f, 35f, 0f);

            EditorSceneManager.MarkSceneDirty(active);
            EditorSceneManager.SaveScene(active);
        }

        private static GameObject InstantiateBlenderFbxPart(
            string name, Transform parent, string fbxPath, Vector3 localPos,
            Dictionary<string, Material> materialMap, Material fallbackMat)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (asset == null)
            {
                Debug.LogWarning($"[BeatallVehicleBuilder] Missing Blender FBX at '{fbxPath}'");
                return null;
            }
            MeshFilter srcMf = asset.GetComponentInChildren<MeshFilter>(true);
            MeshRenderer srcMr = asset.GetComponentInChildren<MeshRenderer>(true);
            if (srcMf == null || srcMf.sharedMesh == null) return null;

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = srcMf.sharedMesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();

            Material[] srcMats = srcMr != null ? srcMr.sharedMaterials : new Material[0];
            Material[] mapped = new Material[Mathf.Max(1, mf.sharedMesh.subMeshCount)];
            for (int i = 0; i < mapped.Length; i++)
            {
                string slotName = (i < srcMats.Length && srcMats[i] != null) ? srcMats[i].name : string.Empty;
                Material resolved = fallbackMat;
                if (!string.IsNullOrEmpty(slotName) && materialMap != null)
                {
                    if (materialMap.TryGetValue(slotName, out Material exact)) resolved = exact;
                    else
                    {
                        foreach (var kv in materialMap)
                        {
                            if (slotName.StartsWith(kv.Key)) { resolved = kv.Value; break; }
                        }
                    }
                }
                mapped[i] = resolved;
            }
            mr.sharedMaterials = mapped;
            return go;
        }

        private static VehiclePartSlot CreateMountedSlot(
            Transform parent, string goName, string slotName, VehiclePartType type,
            Vector3 localPos, Quaternion localRot, Vector3 triggerSize, float snapRadius,
            Vector3 detachOffset, VehicleHingedPart reqPanel, GameObject partPrefab, bool isLeft)
        {
            GameObject slotGo = new GameObject(goName);
            slotGo.transform.SetParent(parent, false);
            slotGo.transform.localPosition = localPos;
            slotGo.transform.localRotation = localRot;
            BoxCollider trig = slotGo.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.size = triggerSize;

            VehiclePart initialPart = null;
            if (partPrefab != null)
            {
                GameObject inst = InstantiateNestedPrefab(partPrefab, slotGo.transform);
                initialPart = inst.GetComponent<VehiclePart>();
            }

            VehiclePartSlot slot = slotGo.AddComponent<VehiclePartSlot>();
            slot.ConfigureSlot(slotName, type, slotGo.transform, reqPanel, snapRadius, detachOffset, initialPart, isLeft);
            if (isLeft && initialPart is SideMirrorPart)
            {
                Transform arm = initialPart.transform.Find("ArmPivot");
                if (arm != null)
                {
                    arm.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    Transform head = arm.Find("HeadPivot");
                    if (head != null) head.localRotation = Quaternion.Euler(0f, 180f, 0f);
                }
            }
            return slot;
        }

        private static GameObject InstantiateNestedPrefab(GameObject prefab, Transform parent)
        {
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            if (inst.TryGetComponent<Rigidbody>(out var rb))
            {
                Object.DestroyImmediate(rb);
            }
            return inst;
        }

        private static GameObject CreateObjMeshChild(string name, Transform parent, string objPath, Material mat, Quaternion localRot = default, Vector3 localPos = default)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot == default ? Quaternion.identity : localRot;

            Mesh mesh = null;
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(objPath);
            foreach (var a in assets)
            {
                if (a is Mesh m) { mesh = m; break; }
            }
            if (mesh != null)
            {
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
            else
            {
                Debug.LogWarning($"[BeatallVehicleBuilder] Mesh not found at '{objPath}'");
            }
            return go;
        }

        private static GameObject CreateLever(Transform parent, string name, Vector3 pivotPos, Vector3 scale, Vector3 offset, Material mat)
        {
            GameObject pivot = new GameObject(name);
            pivot.transform.SetParent(parent, false);
            pivot.transform.localPosition = pivotPos;
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Bar";
            go.transform.SetParent(pivot.transform, false);
            go.transform.localPosition = offset;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return pivot;
        }

        private static void CreateDashSwitch(
            Transform parent, string name, Vector3 localPos, VehicleControlKind kind,
            ModularVehicle vehicle, Material mat, float scale = 0.030f, bool hideVisual = false)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(scale, 0.014f, scale);
            var mr = go.GetComponent<Renderer>();
            mr.sharedMaterial = mat;
            if (hideVisual) mr.enabled = false;
            go.AddComponent<VehicleInteractiveControl>().ConfigureVehicleControl(kind, vehicle);
        }

        private static void AddBox(GameObject root, Vector3 center, Vector3 size)
        {
            BoxCollider bc = root.AddComponent<BoxCollider>();
            bc.center = center;
            bc.size = size;
        }

        private static Transform CreateAnchor(Transform parent, string name, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }
    }
}
