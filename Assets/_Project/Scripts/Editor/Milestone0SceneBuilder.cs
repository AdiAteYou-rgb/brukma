using System.IO;
using RoadTrip.Core;
using RoadTrip.Interaction;
using RoadTrip.UI;
using RoadTrip.Vehicle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace RoadTrip.Editor
{
    /// <summary>
    /// Idempotent builder for Milestone 0 + Engine Slot Swapping: creates stylized URP materials,
    /// Vehicle/Engine ScriptableObjects (The Long Drive specs), 4 swappable Sculta Engine prefabs,
    /// the modular Volks601_Prototype prefab with an EngineSlot, and the TestTrack.unity scene.
    /// </summary>
    public static class Milestone0SceneBuilder
    {
        private const string VehiclesDataDir = "Assets/_Project/Data/Vehicles";
        private const string MaterialsDir = "Assets/_Project/Materials";
        private const string VehiclePrefabsDir = "Assets/_Project/Prefabs/Vehicles";
        private const string EnginePrefabsDir = "Assets/_Project/Prefabs/Engines";
        private const string ScenesDir = "Assets/_Project/Scenes";
        private const string VolksModelsDir = "Assets/_Project/Art/Models/Vehicles/Volks601";
        private const string EnginesModelsDir = "Assets/_Project/Art/Models/Engines";
        private const string PropsModelsDir = "Assets/_Project/Art/Models/Props";
        private const string InputActionsPath = "Assets/_Project/Data/Input/RoadTrip_InputActions.inputactions";
        private const string ScenePath = ScenesDir + "/TestTrack.unity";
        private const string PrefabPath = VehiclePrefabsDir + "/Volks601_Prototype.prefab";

        [MenuItem("Tools/RoadTrip/Build Milestone 0 TestTrack")]
        public static void BuildMilestone0()
        {
            EnsureFolders();

            VehiclePhysicsConfig physicsConfig = GetOrCreatePhysicsConfig();

            // Author 4 distinct EngineSpecConfig assets based on The Long Drive wiki specs.
            EngineSpecConfig spec2Stroke = GetOrCreateEngineSpecAsset(
                "Volks601_EngineSpec.asset",
                "Volks-601 2-Stroke Twin (0.6L)",
                EngineFuelType.TwoStrokeMix,
                EngineCoolingType.AirCooled,
                displacementL: 0.6f,
                hp: 23f,
                torqueNm: 58f,
                idleRpm: 950f,
                redlineRpm: 4800f,
                upshiftRpm: 4100f,
                downshiftRpm: 1600f,
                fuelL100Km: 7.5f,
                oilL: 0f,
                weightKg: 42f,
                engineBrakeNm: 20f,
                BuildTwoStrokeTorqueCurve());

            EngineSpecConfig specGolf = GetOrCreateEngineSpecAsset(
                "EngineSpec_Golf1800_I4.asset",
                "Golf-1800 Inline-4 (1.8L)",
                EngineFuelType.Gasoline,
                EngineCoolingType.WaterCooled,
                displacementL: 1.8f,
                hp: 88f,
                torqueNm: 145f,
                idleRpm: 850f,
                redlineRpm: 6500f,
                upshiftRpm: 5600f,
                downshiftRpm: 2000f,
                fuelL100Km: 6.3f,
                oilL: 4.0f,
                weightKg: 95f,
                engineBrakeNm: 32f,
                BuildInline4TorqueCurve());

            EngineSpecConfig specV8 = GetOrCreateEngineSpecAsset(
                "EngineSpec_Fury5700_V8.asset",
                "Fury-5700 Big-Block V8 (5.7L)",
                EngineFuelType.Gasoline,
                EngineCoolingType.WaterCooled,
                displacementL: 5.7f,
                hp: 288f,
                torqueNm: 444f,
                idleRpm: 750f,
                redlineRpm: 6700f,
                upshiftRpm: 5900f,
                downshiftRpm: 2100f,
                fuelL100Km: 18.9f,
                oilL: 6.0f,
                weightKg: 185f,
                engineBrakeNm: 48f,
                BuildV8TorqueCurve());

            EngineSpecConfig specDiesel = GetOrCreateEngineSpecAsset(
                "EngineSpec_Ikarus10300_Diesel.asset",
                "Ikarus-10300 Bus Diesel (10.3L)",
                EngineFuelType.Diesel,
                EngineCoolingType.WaterCooled,
                displacementL: 10.3f,
                hp: 208f,
                torqueNm: 699f,
                idleRpm: 650f,
                redlineRpm: 3900f,
                upshiftRpm: 3350f,
                downshiftRpm: 1300f,
                fuelL100Km: 73.5f,
                oilL: 12.0f,
                weightKg: 240f,
                engineBrakeNm: 65f,
                BuildDieselTorqueCurve());

            // Create cohesive Jalopy-inspired low-poly palette + crisp car paint & engine materials.
            Material matPaint = GetOrCreateLitMaterial("M_VolksPaint", new Color(0.47f, 0.62f, 0.72f), 0.08f, 0.78f);
            Material matTrim = GetOrCreateLitMaterial("M_TrimDark", new Color(0.15f, 0.16f, 0.18f), 0.1f, 0.28f);
            Material matChrome = GetOrCreateLitMaterial("M_Chrome", new Color(0.85f, 0.87f, 0.89f), 0.85f, 0.90f);
            Material matRubber = GetOrCreateLitMaterial("M_TireRubber", new Color(0.11f, 0.12f, 0.13f), 0.0f, 0.14f);
            Material matHubcap = GetOrCreateLitMaterial("M_Hubcap", new Color(0.71f, 0.74f, 0.77f), 0.65f, 0.76f);
            Material matGlass = GetOrCreateGlassMaterial("M_Glass", new Color(0.65f, 0.78f, 0.86f, 0.36f));
            Material matHeadlight = GetOrCreateEmissiveMaterial("M_Headlight", new Color(1.0f, 0.96f, 0.84f), new Color(1.0f, 0.92f, 0.70f) * 1.1f);
            Material matTaillight = GetOrCreateLitMaterial("M_Taillight", new Color(0.78f, 0.14f, 0.14f), 0.05f, 0.65f);
            Material matInterior = GetOrCreateLitMaterial("M_InteriorTan", new Color(0.36f, 0.29f, 0.22f), 0.0f, 0.15f);

            Material matDesert = GetOrCreateLitMaterial("M_GroundDesert", new Color(0.72f, 0.61f, 0.45f), 0.0f, 0.08f);
            Material matAsphalt = GetOrCreateLitMaterial("M_RoadAsphalt", new Color(0.20f, 0.22f, 0.24f), 0.0f, 0.22f);
            Material matRoadLine = GetOrCreateLitMaterial("M_RoadLine", new Color(0.87f, 0.85f, 0.78f), 0.0f, 0.12f);
            Material matMud = GetOrCreateLitMaterial("M_MudPatch", new Color(0.32f, 0.23f, 0.15f), 0.0f, 0.45f);
            Material matGarage = GetOrCreateLitMaterial("M_ConcreteGarage", new Color(0.56f, 0.54f, 0.51f), 0.0f, 0.10f);
            Material matBrick = GetOrCreateLitMaterial("M_GarageBrick", new Color(0.58f, 0.34f, 0.25f), 0.0f, 0.08f);
            Material matPropRed = GetOrCreateLitMaterial("M_PropRed", new Color(0.72f, 0.20f, 0.15f), 0.15f, 0.52f);
            Material matCrate = GetOrCreateLitMaterial("M_PropCrate", new Color(0.55f, 0.40f, 0.26f), 0.0f, 0.12f);
            Material matPost = GetOrCreateLitMaterial("M_MarkerPost", new Color(0.86f, 0.52f, 0.18f), 0.0f, 0.20f);

            Material matEngineAlu = GetOrCreateLitMaterial("M_EngineAlu", new Color(0.60f, 0.62f, 0.65f), 0.70f, 0.56f);
            Material matEngineSteel = GetOrCreateLitMaterial("M_EngineSteel", new Color(0.32f, 0.36f, 0.42f), 0.72f, 0.52f);
            Material matEngineV8Red = GetOrCreateLitMaterial("M_EngineV8Red", new Color(0.76f, 0.20f, 0.13f), 0.24f, 0.62f);
            Material matEngineDieselOlive = GetOrCreateLitMaterial("M_EngineDieselOlive", new Color(0.24f, 0.39f, 0.32f), 0.36f, 0.46f);
            Material matWorkbenchWood = GetOrCreateLitMaterial("M_WorkbenchWood", new Color(0.46f, 0.32f, 0.20f), 0.0f, 0.22f);

            // Build 4 reusable swappable engine prefabs.
            GameObject prefab2Stroke = BuildEnginePrefab("Engine_Volks601_2Stroke", $"{EnginesModelsDir}/Engine_Volks601_2Stroke.obj", matEngineAlu, spec2Stroke);
            GameObject prefabGolf = BuildEnginePrefab("Engine_Golf1800_I4", $"{EnginesModelsDir}/Engine_Golf1800_I4.obj", matEngineSteel, specGolf);
            GameObject prefabV8 = BuildEnginePrefab("Engine_Fury5700_V8", $"{EnginesModelsDir}/Engine_Fury5700_V8.obj", matEngineV8Red, specV8);
            GameObject prefabDiesel = BuildEnginePrefab("Engine_Ikarus10300_Diesel", $"{EnginesModelsDir}/Engine_Ikarus10300_Diesel.obj", matEngineDieselOlive, specDiesel);

            GameObject vehiclePrefab = BuildVehiclePrefab(
                physicsConfig,
                spec2Stroke,
                prefab2Stroke,
                matPaint,
                matTrim,
                matChrome,
                matRubber,
                matHubcap,
                matGlass,
                matHeadlight,
                matTaillight,
                matInterior);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Lighting & warm late-afternoon road-trip atmosphere.
            SetupEnvironmentLighting();

            // World geometry & surface tests.
            BuildTestTrackWorld(matDesert, matAsphalt, matRoadLine, matMud, matGarage, matBrick, matPost);

            // Spawn vehicle prefab facing +Z slightly above ground so it settles onto suspension cleanly.
            GameObject vehicleInstance = (GameObject)PrefabUtility.InstantiatePrefab(vehiclePrefab, scene);
            vehicleInstance.name = "Volks601_Prototype";
            vehicleInstance.transform.SetPositionAndRotation(new Vector3(0f, 0.45f, 0f), Quaternion.identity);
            ModularVehicle vehicle = vehicleInstance.GetComponent<ModularVehicle>();

            // Build mechanic's swap workbench right beside the front-right fender with 3 upgrade engines.
            BuildEngineSwapWorkbench(scene, matWorkbenchWood, matTrim, prefabGolf, prefabV8, prefabDiesel);

            // Garage grabbable props modeled in Sculta (including a spare swappable 2-stroke engine).
            CreateGarageProps(scene, matPropRed, matRubber, matHubcap, matCrate, prefab2Stroke);

            // Floating Origin Manager.
            GameObject originGo = new GameObject("FloatingOriginManager");
            FloatingOriginManager originManager = originGo.AddComponent<FloatingOriginManager>();
            originManager.TrackedTarget = vehicleInstance.transform;

            // Player rig (OnFoot + Driving + Grabbing + HUD).
            InputActionAsset inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            BuildPlayerRig(inputAsset, vehicle, originManager);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Milestone0] Built TestTrack.unity, 4 Sculta Engine prefabs, and Volks601_Prototype.prefab successfully.");
        }

        private static void EnsureFolders()
        {
            string[] dirs =
            {
                VehiclesDataDir,
                MaterialsDir,
                VehiclePrefabsDir,
                EnginePrefabsDir,
                ScenesDir
            };

            for (int i = 0; i < dirs.Length; i++)
            {
                if (!Directory.Exists(dirs[i]))
                {
                    Directory.CreateDirectory(dirs[i]);
                }
            }
        }

        private static VehiclePhysicsConfig GetOrCreatePhysicsConfig()
        {
            string path = VehiclesDataDir + "/Volks601_PhysicsConfig.asset";
            VehiclePhysicsConfig cfg = AssetDatabase.LoadAssetAtPath<VehiclePhysicsConfig>(path);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<VehiclePhysicsConfig>();
                cfg.ResetDefaults();
                AssetDatabase.CreateAsset(cfg, path);
            }

            cfg.ConfigureTransmission(new[] { 3.9f, 2.35f, 1.52f, 0.92f }, -3.6f, 3.7f, 0.88f);
            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        private static EngineSpecConfig GetOrCreateEngineSpecAsset(
            string fileName,
            string displayName,
            EngineFuelType fuel,
            EngineCoolingType cooling,
            float displacementL,
            float hp,
            float torqueNm,
            float idleRpm,
            float redlineRpm,
            float upshiftRpm,
            float downshiftRpm,
            float fuelL100Km,
            float oilL,
            float weightKg,
            float engineBrakeNm,
            AnimationCurve curve)
        {
            string path = $"{VehiclesDataDir}/{fileName}";
            EngineSpecConfig spec = AssetDatabase.LoadAssetAtPath<EngineSpecConfig>(path);
            if (spec == null)
            {
                spec = ScriptableObject.CreateInstance<EngineSpecConfig>();
                AssetDatabase.CreateAsset(spec, path);
            }

            spec.Configure(
                displayName,
                fuel,
                cooling,
                displacementL,
                hp,
                torqueNm,
                idleRpm,
                redlineRpm,
                upshiftRpm,
                downshiftRpm,
                fuelL100Km,
                oilL,
                weightKg,
                engineBrakeNm,
                curve);

            EditorUtility.SetDirty(spec);
            return spec;
        }

        private static AnimationCurve BuildTwoStrokeTorqueCurve()
        {
            return new AnimationCurve(
                new Keyframe(0.0f, 0.30f, 0f, 1.1f),
                new Keyframe(0.30f, 0.65f, 1.2f, 1.1f),
                new Keyframe(0.62f, 1.00f, 0.1f, -0.35f),
                new Keyframe(0.88f, 0.78f, -0.9f, -1.2f),
                new Keyframe(1.0f, 0.45f, -1.5f, 0f));
        }

        private static AnimationCurve BuildInline4TorqueCurve()
        {
            return new AnimationCurve(
                new Keyframe(0.0f, 0.42f, 0f, 1.1f),
                new Keyframe(0.25f, 0.78f, 0.9f, 0.6f),
                new Keyframe(0.55f, 1.00f, 0.1f, -0.1f),
                new Keyframe(0.85f, 0.88f, -0.45f, -0.8f),
                new Keyframe(1.0f, 0.64f, -1.0f, 0f));
        }

        private static AnimationCurve BuildV8TorqueCurve()
        {
            return new AnimationCurve(
                new Keyframe(0.0f, 0.62f, 0f, 1.0f),
                new Keyframe(0.22f, 0.88f, 0.6f, 0.35f),
                new Keyframe(0.52f, 1.00f, 0.05f, -0.12f),
                new Keyframe(0.84f, 0.90f, -0.35f, -0.65f),
                new Keyframe(1.0f, 0.72f, -0.9f, 0f));
        }

        private static AnimationCurve BuildDieselTorqueCurve()
        {
            return new AnimationCurve(
                new Keyframe(0.0f, 0.72f, 0f, 1.4f),
                new Keyframe(0.22f, 1.00f, 0.25f, 0.0f),
                new Keyframe(0.50f, 0.96f, -0.15f, -0.25f),
                new Keyframe(0.80f, 0.74f, -0.75f, -1.0f),
                new Keyframe(1.0f, 0.42f, -1.4f, 0f));
        }

        private static Material GetOrCreateLitMaterial(string name, Color baseColor, float metallic, float smoothness)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }

            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateEmissiveMaterial(string name, Color baseColor, Color emissionColor)
        {
            Material mat = GetOrCreateLitMaterial(name, baseColor, 0f, 0.85f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionColor);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateGlassMaterial(string name, Color baseColor)
        {
            Material mat = GetOrCreateLitMaterial(name, baseColor, 0f, 0.92f);
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", 0f);   // Alpha
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject BuildEnginePrefab(
            string prefabName,
            string objAssetPath,
            Material mat,
            EngineSpecConfig spec)
        {
            GameObject root = CreateScultaMeshPart(prefabName, null, objAssetPath, Vector3.zero, Quaternion.identity, mat);
            MeshFilter mf = root.GetComponent<MeshFilter>();
            BoxCollider col = root.AddComponent<BoxCollider>();
            if (mf != null && mf.sharedMesh != null)
            {
                col.center = mf.sharedMesh.bounds.center;
                col.size = mf.sharedMesh.bounds.size;
            }
            else
            {
                col.size = new Vector3(0.45f, 0.40f, 0.45f);
            }

            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = spec.EngineWeightKg;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            EnginePart enginePart = root.AddComponent<EnginePart>();
            enginePart.ConfigureEngine(spec);

            GrabbableProp grabbable = root.AddComponent<GrabbableProp>();
            grabbable.Configure(spec.EngineName, spec.EngineWeightKg);

            string path = $"{EnginePrefabsDir}/{prefabName}.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildVehiclePrefab(
            VehiclePhysicsConfig physicsConfig,
            EngineSpecConfig stockEngineSpec,
            GameObject stockEnginePrefab,
            Material matPaint,
            Material matTrim,
            Material matChrome,
            Material matRubber,
            Material matHubcap,
            Material matGlass,
            Material matHeadlight,
            Material matTaillight,
            Material matInterior)
        {
            GameObject root = new GameObject("Volks601_Prototype");
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = physicsConfig.ChassisMassKg;

            // Compound chassis colliders leave doorways, engine bay, and trunk cavity genuinely open.
            AddBoxCollider(root, new Vector3(0f, 0.16f, 0f), new Vector3(1.48f, 0.12f, 3.64f));          // FloorPan
            AddBoxCollider(root, new Vector3(0f, 0.44f, 1.74f), new Vector3(1.52f, 0.44f, 0.18f));       // FrontNose
            AddBoxCollider(root, new Vector3(0f, 0.44f, -1.76f), new Vector3(1.52f, 0.44f, 0.12f));      // RearTail
            AddBoxCollider(root, new Vector3(0f, 0.48f, 0.79f), new Vector3(1.48f, 0.56f, 0.24f));       // Firewall
            AddBoxCollider(root, new Vector3(0f, 0.48f, -1.035f), new Vector3(1.48f, 0.54f, 0.29f));     // RearBulkhead
            AddBoxCollider(root, new Vector3(-0.675f, 0.44f, 1.28f), new Vector3(0.17f, 0.44f, 0.80f));  // FrontFender_L
            AddBoxCollider(root, new Vector3(0.675f, 0.44f, 1.28f), new Vector3(0.17f, 0.44f, 0.80f));   // FrontFender_R
            AddBoxCollider(root, new Vector3(-0.67f, 0.46f, -1.44f), new Vector3(0.18f, 0.46f, 0.60f));  // RearFender_L
            AddBoxCollider(root, new Vector3(0.67f, 0.46f, -1.44f), new Vector3(0.18f, 0.46f, 0.60f));   // RearFender_R
            AddBoxCollider(root, new Vector3(-0.695f, 0.48f, -0.52f), new Vector3(0.13f, 0.54f, 0.76f)); // RearQuarter_L
            AddBoxCollider(root, new Vector3(0.695f, 0.48f, -0.52f), new Vector3(0.13f, 0.54f, 0.76f));  // RearQuarter_R
            AddBoxCollider(root, new Vector3(0f, 1.28f, -0.11f), new Vector3(1.46f, 0.08f, 1.38f));      // Roof

            // Watertight Sculta-modeled Eastern-Bloc sedan (Volks-601 / Laika 601 inspired).
            GameObject bodyGroup = new GameObject("BodyVisuals");
            bodyGroup.transform.SetParent(root.transform, false);

            CreateScultaMeshPart("ChassisShell", bodyGroup.transform, $"{VolksModelsDir}/Volks601_ChassisShell.obj", Vector3.zero, Quaternion.identity, matPaint);

            // Hinged doors, hood, and trunk lid (grab & drag with LMB just like loose props).
            CreateHingedPanel(
                "DoorLeft_Hinge",
                "DoorLeft_Mesh",
                bodyGroup.transform,
                $"{VolksModelsDir}/Volks601_DoorLeft.obj",
                new Vector3(-0.74f, 0.50f, 0.595f),
                matPaint,
                "Driver Door",
                HingedPanelKind.Door,
                Vector3.up,
                72f,
                new Vector3(0f, 0f, -0.36f),
                massKg: 16f,
                inertia: 2.8f);

            CreateHingedPanel(
                "DoorRight_Hinge",
                "DoorRight_Mesh",
                bodyGroup.transform,
                $"{VolksModelsDir}/Volks601_DoorRight.obj",
                new Vector3(0.74f, 0.50f, 0.595f),
                matPaint,
                "Passenger Door",
                HingedPanelKind.Door,
                Vector3.up,
                -72f,
                new Vector3(0f, 0f, -0.36f),
                massKg: 16f,
                inertia: 2.8f);

            VehicleHingedPart hoodHinge = CreateHingedPanel(
                "Hood_Hinge",
                "Hood_Mesh",
                bodyGroup.transform,
                $"{VolksModelsDir}/Volks601_Hood.obj",
                new Vector3(0f, 0.755f, 0.84f),
                matPaint,
                "Hood",
                HingedPanelKind.Hood,
                Vector3.right,
                -62f,
                new Vector3(0f, -0.05f, 0.44f),
                massKg: 13f,
                inertia: 2.4f);

            CreateHingedPanel(
                "TrunkLid_Hinge",
                "TrunkLid_Mesh",
                bodyGroup.transform,
                $"{VolksModelsDir}/Volks601_TrunkLid.obj",
                new Vector3(0f, 0.745f, -1.14f),
                matPaint,
                "Trunk Lid",
                HingedPanelKind.Trunk,
                Vector3.right,
                68f,
                new Vector3(0f, -0.04f, -0.31f),
                massKg: 11f,
                inertia: 1.9f);

            // Keep the front radiator inside the bay; engines mount dynamically in EngineSlot.
            CreateBox("EngineRadiator", bodyGroup.transform, new Vector3(0f, 0.42f, 1.56f), new Vector3(0.56f, 0.26f, 0.06f), matTrim);

            // Engine mount slot with trigger box so players can aim or drag engines into the open bay.
            GameObject engineSlotGo = new GameObject("EngineSlot");
            engineSlotGo.transform.SetParent(root.transform, false);
            engineSlotGo.transform.localPosition = new Vector3(0f, 0.24f, 1.22f);
            BoxCollider slotTrigger = engineSlotGo.AddComponent<BoxCollider>();
            slotTrigger.isTrigger = true;
            slotTrigger.center = new Vector3(0f, 0.22f, 0f);
            slotTrigger.size = new Vector3(0.76f, 0.48f, 0.62f);

            // Pre-mount the stock 2-stroke engine inside EngineSlot (strip Rigidbody for single compound body).
            GameObject stockEngineInstance = (GameObject)PrefabUtility.InstantiatePrefab(stockEnginePrefab);
            stockEngineInstance.name = "Engine_Volks601_2Stroke";
            stockEngineInstance.transform.SetParent(engineSlotGo.transform, false);
            stockEngineInstance.transform.localPosition = Vector3.zero;
            stockEngineInstance.transform.localRotation = Quaternion.identity;
            if (stockEngineInstance.TryGetComponent<Rigidbody>(out var stockRb))
            {
                Object.DestroyImmediate(stockRb);
            }

            EnginePart stockEnginePart = stockEngineInstance.GetComponent<EnginePart>();
            VehiclePartSlot engineSlot = engineSlotGo.AddComponent<VehiclePartSlot>();
            engineSlot.ConfigureSlot(
                "Engine Bay",
                VehiclePartType.Engine,
                engineSlotGo.transform,
                hoodHinge,
                0.85f,
                new Vector3(0f, 0.26f, 0f),
                stockEnginePart);

            CreateScultaMeshPart("Bumper_Front", bodyGroup.transform, $"{VolksModelsDir}/Volks601_Bumper.obj", new Vector3(0f, 0.23f, 1.87f), Quaternion.identity, matChrome);
            CreateScultaMeshPart("Bumper_Rear", bodyGroup.transform, $"{VolksModelsDir}/Volks601_Bumper.obj", new Vector3(0f, 0.23f, -1.87f), Quaternion.Euler(0f, 180f, 0f), matChrome);
            CreateScultaMeshPart("FrontGrille", bodyGroup.transform, $"{VolksModelsDir}/Volks601_Grille.obj", Vector3.zero, Quaternion.identity, matChrome);
            CreateScultaMeshPart("Headlights", bodyGroup.transform, $"{VolksModelsDir}/Volks601_Headlights.obj", Vector3.zero, Quaternion.identity, matHeadlight);
            CreateScultaMeshPart("Taillights", bodyGroup.transform, $"{VolksModelsDir}/Volks601_Taillights.obj", Vector3.zero, Quaternion.identity, matTaillight);
            CreateScultaMeshPart("GlassPanes", bodyGroup.transform, $"{VolksModelsDir}/Volks601_Glass.obj", Vector3.zero, Quaternion.identity, matGlass);
            CreateScultaMeshPart("Dashboard", bodyGroup.transform, $"{VolksModelsDir}/Volks601_Dashboard.obj", Vector3.zero, Quaternion.identity, matInterior);
            CreateScultaMeshPart("SteeringWheel", bodyGroup.transform, $"{VolksModelsDir}/Volks601_SteeringWheel.obj", Vector3.zero, Quaternion.identity, matTrim);

            // Simple seat silhouettes inside cabin.
            CreateBox("DriverSeat", bodyGroup.transform, new Vector3(-0.34f, 0.56f, -0.18f), new Vector3(0.46f, 0.48f, 0.12f), matInterior);
            CreateBox("PassengerSeat", bodyGroup.transform, new Vector3(0.34f, 0.56f, -0.18f), new Vector3(0.46f, 0.48f, 0.12f), matInterior);

            // Anchors.
            Transform seatAnchor = CreateAnchor(root.transform, "DriverSeatAnchor", new Vector3(-0.34f, 1.04f, -0.05f));
            Transform exitAnchor = CreateAnchor(root.transform, "ExitDoorAnchor", new Vector3(-1.75f, 0.15f, -0.05f));
            Transform chasePivot = CreateAnchor(root.transform, "ChaseCameraPivot", new Vector3(0f, 0.90f, 0f));

            // 4 modular SphereCast wheels (tucked inside Sculta wheel arches at X = +/-0.72m).
            WheelSuspensionModule[] wheelModules = new WheelSuspensionModule[4];
            wheelModules[0] = CreateWheel(root.transform, "Wheel_FL", new Vector3(-0.72f, 0.22f, 1.26f), true, true, true, true, matRubber, matHubcap);
            wheelModules[1] = CreateWheel(root.transform, "Wheel_FR", new Vector3(0.72f, 0.22f, 1.26f), true, true, true, false, matRubber, matHubcap);
            wheelModules[2] = CreateWheel(root.transform, "Wheel_RL", new Vector3(-0.72f, 0.22f, -1.24f), false, false, false, true, matRubber, matHubcap);
            wheelModules[3] = CreateWheel(root.transform, "Wheel_RR", new Vector3(0.72f, 0.22f, -1.24f), false, false, false, false, matRubber, matHubcap);

            ModularVehicle vehicle = root.AddComponent<ModularVehicle>();
            vehicle.ConfigureReferences(
                physicsConfig,
                stockEngineSpec,
                wheelModules,
                seatAnchor,
                exitAnchor,
                chasePivot,
                engineSlot,
                new[] { engineSlot },
                hoodHinge);

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return savedPrefab;
        }

        private static BoxCollider AddBoxCollider(GameObject target, Vector3 center, Vector3 size)
        {
            BoxCollider col = target.AddComponent<BoxCollider>();
            col.center = center;
            col.size = size;
            return col;
        }

        private static VehicleHingedPart CreateHingedPanel(
            string hingeName,
            string meshName,
            Transform parent,
            string objAssetPath,
            Vector3 hingeLocalPos,
            Material mat,
            string displayName,
            HingedPanelKind kind,
            Vector3 hingeAxis,
            float openAngleDeg,
            Vector3 localCom,
            float massKg,
            float inertia)
        {
            GameObject hingeGo = new GameObject(hingeName);
            hingeGo.transform.SetParent(parent, false);
            hingeGo.transform.localPosition = hingeLocalPos;
            hingeGo.transform.localRotation = Quaternion.identity;

            VehicleHingedPart part = hingeGo.AddComponent<VehicleHingedPart>();
            part.Configure(displayName, kind, hingeAxis, openAngleDeg, localCom, massKg, inertia);

            GameObject meshGo = CreateScultaMeshPart(meshName, hingeGo.transform, objAssetPath, -hingeLocalPos, Quaternion.identity, mat);
            MeshFilter mf = meshGo.GetComponent<MeshFilter>();
            BoxCollider col = meshGo.AddComponent<BoxCollider>();
            if (mf != null && mf.sharedMesh != null)
            {
                col.center = mf.sharedMesh.bounds.center;
                col.size = mf.sharedMesh.bounds.size;
            }
            else
            {
                col.size = Vector3.one * 0.25f;
            }

            return part;
        }

        private static WheelSuspensionModule CreateWheel(
            Transform parent,
            string name,
            Vector3 localPos,
            bool isFront,
            bool isSteerable,
            bool isDriven,
            bool isLeft,
            Material matRubber,
            Material matHubcap)
        {
            GameObject socket = new GameObject(name);
            socket.transform.SetParent(parent, false);
            socket.transform.localPosition = localPos;

            GameObject steerPivot = new GameObject("SteerPivot");
            steerPivot.transform.SetParent(socket.transform, false);
            steerPivot.transform.localPosition = new Vector3(0f, -0.34f, 0f);

            GameObject spinPivot = new GameObject("SpinPivot");
            spinPivot.transform.SetParent(steerPivot.transform, false);

            // Sculta-modeled tire & stamped rim already have axle aligned with Unity X.
            CreateScultaMeshPart("TireMesh", spinPivot.transform, $"{VolksModelsDir}/Volks601_WheelTire.obj", Vector3.zero, Quaternion.identity, matRubber);
            Quaternion rimRot = isLeft ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            CreateScultaMeshPart("RimMesh", spinPivot.transform, $"{VolksModelsDir}/Volks601_WheelRim.obj", Vector3.zero, rimRot, matHubcap);

            WheelSuspensionModule module = socket.AddComponent<WheelSuspensionModule>();
            module.ConfigureRole(isFront, isSteerable, isDriven, isLeft, steerPivot.transform, spinPivot.transform);
            return module;
        }

        private static void SetupEnvironmentLighting()
        {
            GameObject sunGo = new GameObject("Directional Light");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.93f, 0.80f);
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(36f, -35f, 0f);

            RenderSettings.sun = sun;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.79f, 0.72f, 0.60f);
            RenderSettings.fogDensity = 0.0012f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.70f, 0.80f);
            RenderSettings.ambientEquatorColor = new Color(0.74f, 0.66f, 0.54f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.35f, 0.27f);
        }

        private static void BuildTestTrackWorld(
            Material matDesert,
            Material matAsphalt,
            Material matRoadLine,
            Material matMud,
            Material matGarage,
            Material matBrick,
            Material matPost)
        {
            GameObject world = new GameObject("TestTrackWorld");

            // Huge desert floor.
            GameObject ground = CreateSolidBox("DesertGround", world.transform, new Vector3(0f, -0.5f, 1200f), new Vector3(600f, 1f, 3200f), matDesert);
            ground.AddComponent<RoadSurface>().Configure(SurfaceType.Dirt, 0.68f, 0.032f, 0.2f);

            // Long asphalt straightaway.
            GameObject road = CreateSolidBox("HighwayAsphalt", world.transform, new Vector3(0f, -0.02f, 1200f), new Vector3(12f, 0.08f, 3000f), matAsphalt);
            road.AddComponent<RoadSurface>().Configure(SurfaceType.Asphalt, 1.0f, 0.014f, 0f);

            // Dashed center lane lines.
            GameObject markings = new GameObject("RoadMarkings");
            markings.transform.SetParent(world.transform, false);
            for (int z = -20; z <= 2500; z += 14)
            {
                CreateBox($"Dash_{z}", markings.transform, new Vector3(0f, 0.025f, z), new Vector3(0.18f, 0.01f, 5.5f), matRoadLine);
            }

            // Suspension bump gauntlet (symmetric + alternating washboard).
            GameObject bumps = new GameObject("SuspensionGauntlet");
            bumps.transform.SetParent(world.transform, false);
            for (int i = 0; i < 6; i++)
            {
                float z = 45f + i * 10f;
                GameObject bump = CreateSolidBox($"SpeedBump_{i}", bumps.transform, new Vector3(-3.2f, 0.03f, z), new Vector3(4.5f, 0.16f, 1.1f), matGarage);
                bump.AddComponent<RoadSurface>().Configure(SurfaceType.Asphalt, 0.9f, 0.02f, 0.4f);
            }

            for (int i = 0; i < 8; i++)
            {
                float z = 125f + i * 6.5f;
                float sideX = (i % 2 == 0) ? -4.2f : -1.8f;
                GameObject wb = CreateSolidBox($"Washboard_{i}", bumps.transform, new Vector3(sideX, 0.035f, z), new Vector3(2.2f, 0.15f, 1.2f), matGarage);
                wb.AddComponent<RoadSurface>().Configure(SurfaceType.Gravel, 0.72f, 0.03f, 0.5f);
            }

            // Mud strip on the right shoulder.
            GameObject mud = CreateSolidBox("MudPit", world.transform, new Vector3(11.5f, -0.01f, 170f), new Vector3(8f, 0.08f, 260f), matMud);
            mud.AddComponent<RoadSurface>().Configure(SurfaceType.Mud, 0.38f, 0.068f, 0.45f);

            // Mild crest ramp on left side.
            GameObject ramp = CreateSolidBox("CrestRamp", world.transform, new Vector3(-11f, 0.28f, 210f), new Vector3(5f, 0.5f, 12f), matGarage);
            ramp.transform.localRotation = Quaternion.Euler(-10f, 0f, 0f);
            ramp.AddComponent<RoadSurface>().Configure(SurfaceType.Asphalt, 0.95f, 0.018f, 0f);

            // Distance marker posts every 100m along highway.
            GameObject posts = new GameObject("DistanceMarkers");
            posts.transform.SetParent(world.transform, false);
            for (int z = 0; z <= 2500; z += 100)
            {
                CreateBox($"Post_R_{z}", posts.transform, new Vector3(7.2f, 0.75f, z), new Vector3(0.24f, 1.5f, 0.24f), matPost);
                CreateBox($"Post_L_{z}", posts.transform, new Vector3(-7.2f, 0.75f, z), new Vector3(0.24f, 1.5f, 0.24f), matPost);
            }

            // Open starter brick/concrete garage behind spawn point.
            GameObject garage = new GameObject("StarterGarage");
            garage.transform.SetParent(world.transform, false);
            garage.transform.position = new Vector3(0f, 0f, -12f);

            CreateSolidBox("FloorSlab", garage.transform, new Vector3(0f, 0.02f, 0f), new Vector3(9f, 0.12f, 10f), matGarage);
            CreateSolidBox("WallBack", garage.transform, new Vector3(0f, 2.0f, -4.8f), new Vector3(9f, 4.0f, 0.4f), matBrick);
            CreateSolidBox("WallLeft", garage.transform, new Vector3(-4.3f, 2.0f, 0f), new Vector3(0.4f, 4.0f, 10f), matBrick);
            CreateSolidBox("WallRight", garage.transform, new Vector3(4.3f, 2.0f, 0f), new Vector3(0.4f, 4.0f, 10f), matBrick);
            CreateSolidBox("Roof", garage.transform, new Vector3(0f, 4.1f, 0f), new Vector3(9.4f, 0.25f, 10.4f), matGarage);
        }

        private static void BuildEngineSwapWorkbench(
            Scene scene,
            Material matWood,
            Material matSteel,
            GameObject prefabGolf,
            GameObject prefabV8,
            GameObject prefabDiesel)
        {
            GameObject bench = new GameObject("EngineSwapWorkbench");
            bench.transform.position = new Vector3(3.6f, 0f, 1.5f);

            // Solid timber tabletop (top surface at Y = 0.70m).
            CreateSolidBox("TableTop", bench.transform, new Vector3(0f, 0.66f, 0f), new Vector3(1.0f, 0.08f, 3.2f), matWood);

            // Four steel legs resting on asphalt surface (Y = 0.02m).
            Vector3 legSize = new Vector3(0.08f, 0.62f, 0.08f);
            CreateSolidBox("Leg_FL", bench.transform, new Vector3(-0.42f, 0.31f, 1.48f), legSize, matSteel);
            CreateSolidBox("Leg_FR", bench.transform, new Vector3(0.42f, 0.31f, 1.48f), legSize, matSteel);
            CreateSolidBox("Leg_RL", bench.transform, new Vector3(-0.42f, 0.31f, -1.48f), legSize, matSteel);
            CreateSolidBox("Leg_RR", bench.transform, new Vector3(0.42f, 0.31f, -1.48f), legSize, matSteel);
            CreateSolidBox("CrossBar_L", bench.transform, new Vector3(-0.42f, 0.22f, 0f), new Vector3(0.05f, 0.05f, 2.9f), matSteel);
            CreateSolidBox("CrossBar_R", bench.transform, new Vector3(0.42f, 0.22f, 0f), new Vector3(0.05f, 0.05f, 2.9f), matSteel);

            // Place the 3 upgrade engines neatly on top of the bench facing the car (-X).
            Quaternion faceCar = Quaternion.Euler(0f, -90f, 0f);
            InstantiateEngineOnSurface(scene, prefabGolf, "Engine_Golf1800_I4", new Vector3(3.6f, 0.76f, 0.55f), faceCar);
            InstantiateEngineOnSurface(scene, prefabV8, "Engine_Fury5700_V8", new Vector3(3.6f, 0.76f, 1.50f), faceCar);
            InstantiateEngineOnSurface(scene, prefabDiesel, "Engine_Ikarus10300_Diesel", new Vector3(3.6f, 0.76f, 2.50f), faceCar);
        }

        private static GameObject InstantiateEngineOnSurface(
            Scene scene,
            GameObject prefab,
            string instanceName,
            Vector3 worldPos,
            Quaternion worldRot)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            go.name = instanceName;
            go.transform.SetPositionAndRotation(worldPos, worldRot);
            return go;
        }

        private static void CreateGarageProps(
            Scene scene,
            Material matPropRed,
            Material matRubber,
            Material matHubcap,
            Material matCrate,
            GameObject prefab2Stroke)
        {
            CreateGrabbableScultaProp("Prop_Jerrycan", $"{PropsModelsDir}/Prop_Jerrycan.obj", new Vector3(-2.6f, 0.35f, -9.2f), Quaternion.identity, matPropRed, "Fuel Jerrycan (20L)", 8f);
            CreateGrabbableScultaProp("Prop_SupplyCrate", $"{PropsModelsDir}/Prop_SupplyCrate.obj", new Vector3(2.5f, 0.30f, -9.5f), Quaternion.identity, matCrate, "Supply Crate", 10f);

            // Spare swappable 2-stroke engine inside the starter garage.
            InstantiateEngineOnSurface(scene, prefab2Stroke, "Engine_Volks601_Spare", new Vector3(2.4f, 0.16f, -11.4f), Quaternion.Euler(0f, -35f, 0f));

            // Spare wheel composed of Sculta tire + rim lying flat on garage floor.
            Mesh tireMesh = LoadObjMesh($"{VolksModelsDir}/Volks601_WheelTire.obj");
            GameObject spare = new GameObject("Prop_SpareTire");
            spare.transform.SetPositionAndRotation(new Vector3(-2.5f, 0.22f, -11.5f), Quaternion.Euler(0f, 0f, 90f));
            CreateScultaMeshPart("TireMesh", spare.transform, $"{VolksModelsDir}/Volks601_WheelTire.obj", Vector3.zero, Quaternion.identity, matRubber);
            CreateScultaMeshPart("RimMesh", spare.transform, $"{VolksModelsDir}/Volks601_WheelRim.obj", Vector3.zero, Quaternion.identity, matHubcap);
            BoxCollider tireCol = spare.AddComponent<BoxCollider>();
            if (tireMesh != null)
            {
                tireCol.center = tireMesh.bounds.center;
                tireCol.size = tireMesh.bounds.size;
            }
            else
            {
                tireCol.size = new Vector3(0.22f, 0.60f, 0.60f);
            }

            spare.AddComponent<Rigidbody>();
            spare.AddComponent<GrabbableProp>().Configure("Spare Wheel (13\")", 11f);
        }

        private static GameObject CreateGrabbableScultaProp(
            string name,
            string assetPath,
            Vector3 worldPos,
            Quaternion worldRot,
            Material mat,
            string displayName,
            float weightKg)
        {
            GameObject go = CreateScultaMeshPart(name, null, assetPath, worldPos, worldRot, mat);
            MeshFilter mf = go.GetComponent<MeshFilter>();
            BoxCollider col = go.AddComponent<BoxCollider>();
            if (mf != null && mf.sharedMesh != null)
            {
                col.center = mf.sharedMesh.bounds.center;
                col.size = mf.sharedMesh.bounds.size;
            }

            go.AddComponent<Rigidbody>();
            go.AddComponent<GrabbableProp>().Configure(displayName, weightKg);
            return go;
        }

        private static GameObject CreateScultaMeshPart(
            string name,
            Transform parent,
            string assetPath,
            Vector3 localPos,
            Quaternion localRot,
            Material mat)
        {
            Mesh mesh = LoadObjMesh(assetPath);
            if (mesh == null)
            {
                Debug.LogError($"[Milestone0] Failed to load Sculta mesh at '{assetPath}'. Falling back to cube.");
                return CreateBox(name, parent, localPos, Vector3.one * 0.25f, mat, localRot);
            }

            GameObject go = new GameObject(name);
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }

            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }

        private static Mesh LoadObjMesh(string assetPath)
        {
            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is Mesh mesh)
                {
                    return mesh;
                }
            }

            return null;
        }

        private static void BuildPlayerRig(
            InputActionAsset inputAsset,
            ModularVehicle vehicle,
            FloatingOriginManager originManager)
        {
            GameObject player = new GameObject("PlayerRig");
            player.transform.SetPositionAndRotation(new Vector3(-2.3f, 0.05f, -0.4f), Quaternion.Euler(0f, 80f, 0f));

            CharacterController cc = player.AddComponent<CharacterController>();
            cc.height = 1.78f;
            cc.radius = 0.32f;
            cc.center = new Vector3(0f, 0.89f, 0f);

            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 1800f;
            cam.fieldOfView = 68f;
            camGo.AddComponent<AudioListener>();

            RoadTripInputReader inputReader = player.AddComponent<RoadTripInputReader>();
            SerializedObject inputSo = new SerializedObject(inputReader);
            inputSo.FindProperty("inputActions").objectReferenceValue = inputAsset;
            inputSo.ApplyModifiedPropertiesWithoutUndo();

            VehicleInputBridge bridge = player.AddComponent<VehicleInputBridge>();
            bridge.SetReferences(inputReader, vehicle);

            FirstPersonController fps = player.AddComponent<FirstPersonController>();
            fps.ConfigureReferences(inputReader, cam, vehicle, bridge, originManager);

            ObjectGrabController grabber = player.AddComponent<ObjectGrabController>();
            grabber.ConfigureReferences(inputReader, cam, fps);

            PlayerHandsController hands = player.AddComponent<PlayerHandsController>();
            hands.ConfigureReferences(fps, grabber, cam);

            Milestone0TelemetryHud hud = player.AddComponent<Milestone0TelemetryHud>();
            hud.ConfigureReferences(inputReader, fps, grabber, vehicle, originManager);
        }

        private static Transform CreateAnchor(Transform parent, string name, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, Quaternion? localRot = null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static GameObject CreateSolidBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }

            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }
    }
}
