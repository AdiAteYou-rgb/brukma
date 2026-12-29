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
    /// Vehicle/Engine ScriptableObjects (The Long Drive specs), 5 swappable Sculta Engine prefabs,
    /// the modular Trabant601 prefab with an EngineSlot, and the TestTrack.unity scene.
    /// </summary>
    public static class Milestone0SceneBuilder
    {
        private const string VehiclesDataDir = "Assets/_Project/Data/Vehicles";
        private const string MaterialsDir = "Assets/_Project/Materials";
        private const string GaugesTexDir = "Assets/_Project/Art/Textures/Gauges";
        private const string VehiclePrefabsDir = "Assets/_Project/Prefabs/Vehicles";
        private const string EnginePrefabsDir = "Assets/_Project/Prefabs/Engines";
        private const string ScenesDir = "Assets/_Project/Scenes";
        private const string TrabantModelsDir = "Assets/_Project/Art/Models/Vehicles/Trabant601";
        private const string WartburgModelsDir = "Assets/_Project/Art/Models/Vehicles/Wartburg353";
        private const string EnginesModelsDir = "Assets/_Project/Art/Models/Engines";
        private const string PropsModelsDir = "Assets/_Project/Art/Models/Props";
        private const string InputActionsPath = "Assets/_Project/Data/Input/RoadTrip_InputActions.inputactions";
        private const string ScenePath = ScenesDir + "/TestTrack.unity";
        private const string PrefabPath = VehiclePrefabsDir + "/Trabant601.prefab";
        private const string WartburgPrefabPath = VehiclePrefabsDir + "/Wartburg353_1972.prefab";

        [MenuItem("Tools/RoadTrip/Build Milestone 0 TestTrack")]
        public static void BuildMilestone0()
        {
            EnsureFolders();

            VehiclePhysicsConfig physicsConfig = GetOrCreatePhysicsConfig();
            VehiclePhysicsConfig wartburgPhysicsConfig = GetOrCreateWartburgPhysicsConfig();

            // Author 5 distinct EngineSpecConfig assets (including 1972 Wartburg-353 I3 2-Stroke!).
            EngineSpecConfig specWartburg = GetOrCreateEngineSpecAsset(
                "Wartburg353_EngineSpec.asset",
                "Wartburg-353 2-Stroke I3 (1.0L)",
                EngineFuelType.TwoStrokeMix,
                EngineCoolingType.WaterCooled,
                displacementL: 0.992f,
                hp: 50f,
                torqueNm: 98f,
                idleRpm: 900f,
                redlineRpm: 5200f,
                upshiftRpm: 4450f,
                downshiftRpm: 1750f,
                fuelL100Km: 9.0f,
                oilL: 0f,
                weightKg: 70f,
                engineBrakeNm: 24f,
                BuildTwoStrokeTorqueCurve());
            EngineSpecConfig spec2Stroke = GetOrCreateEngineSpecAsset(
                "Trabant601_EngineSpec.asset",
                "Trabant 601 2-Stroke Twin (0.6L)",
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
            Material matPaint = GetOrCreateLitMaterial("M_TrabantPaint", new Color(0.56f, 0.74f, 0.83f), 0.06f, 0.80f);
            Material matTrabantGrilleAlu = GetOrCreateLitMaterial("M_TrabantGrilleAlu", new Color(0.82f, 0.84f, 0.86f), 0.78f, 0.62f);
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
            Material matEngineWartburgTeal = GetOrCreateLitMaterial("M_EngineWartburgTeal", new Color(0.24f, 0.44f, 0.42f), 0.45f, 0.56f);
            Material matWorkbenchWood = GetOrCreateLitMaterial("M_WorkbenchWood", new Color(0.46f, 0.32f, 0.20f), 0.0f, 0.22f);

            Material matWartburgPaint = GetOrCreateLitMaterial("M_WartburgPaint", new Color(0.83f, 0.76f, 0.50f), 0.06f, 0.78f);
            Material matWartburgDash = GetOrCreateLitMaterial("M_WartburgDash", new Color(0.14f, 0.14f, 0.15f), 0.05f, 0.30f);
            Material matDashLowerCream = GetOrCreateLitMaterial("M_DashLowerCream", new Color(0.82f, 0.80f, 0.72f), 0.08f, 0.55f);
            Material matSteeringIvory = GetOrCreateLitMaterial("M_SteeringIvory", new Color(0.84f, 0.83f, 0.78f), 0.06f, 0.64f);
            Material matSeatBeige = GetOrCreateLitMaterial("M_SeatBeige", new Color(0.64f, 0.55f, 0.41f), 0.02f, 0.32f);
            Material matSeatVinyl = GetOrCreateLitMaterial("M_SeatVinyl", new Color(0.38f, 0.26f, 0.17f), 0.04f, 0.40f);
            Material matGrilleBlack = GetOrCreateLitMaterial("M_GrilleBlack", new Color(0.07f, 0.07f, 0.08f), 0.12f, 0.35f);
            Material matRubberBlack = GetOrCreateLitMaterial("M_RubberTrim", new Color(0.09f, 0.09f, 0.10f), 0.0f, 0.22f);
            Material matTurnSignalAmber = GetOrCreateLitMaterial("M_TurnSignalAmber", new Color(0.94f, 0.46f, 0.06f), 0.04f, 0.80f);
            Material matTaillightRed = GetOrCreateLitMaterial("M_TaillightRed", new Color(0.82f, 0.09f, 0.09f), 0.05f, 0.80f);
            Material matReverseWhite = GetOrCreateLitMaterial("M_ReverseWhite", new Color(0.90f, 0.91f, 0.88f), 0.05f, 0.76f);
            Material matOilBottleYellow = GetOrCreateLitMaterial("M_OilBottleYellow", new Color(0.86f, 0.70f, 0.14f), 0.05f, 0.58f);
            Material matDieselCanGreen = GetOrCreateLitMaterial("M_DieselCanGreen", new Color(0.22f, 0.36f, 0.20f), 0.15f, 0.48f);
            Material matMixCanBlue = GetOrCreateLitMaterial("M_MixCanBlue", new Color(0.22f, 0.44f, 0.66f), 0.18f, 0.54f);
            Material matNeedleOrange = GetOrCreateEmissiveMaterial("M_GaugeNeedle", new Color(1.0f, 0.36f, 0.10f), new Color(1.0f, 0.32f, 0.08f) * 0.65f);

            // Generate crisp procedural 1972 analog dial textures.
            Material matSpeedo140 = BuildDialMaterial("M_SpeedoDial_140", $"{GaugesTexDir}/T_SpeedoDial_140.png", 140, DialKind.Speed);
            Material matSpeedo120 = BuildDialMaterial("M_SpeedoDial_120", $"{GaugesTexDir}/T_SpeedoDial_120.png", 120, DialKind.Speed);
            Material matFuelDial = BuildDialMaterial("M_FuelDial", $"{GaugesTexDir}/T_FuelDial.png", 100, DialKind.Fuel);
            Material matRpmDial = BuildDialMaterial("M_RpmDial", $"{GaugesTexDir}/T_RpmDial.png", 6, DialKind.Rpm);

            // Authentic 1972 Wartburg 353 Blender 5.3 interior materials (100% URP Lit).
            var interiorMats = new System.Collections.Generic.Dictionary<string, Material>
            {
                { "M_DashBlackVinyl", GetOrCreateLitMaterial("M_DashBlackVinyl", new Color(0.08f, 0.08f, 0.09f), 0.02f, 0.34f) },
                { "M_DashLowerCream", matDashLowerCream },
                { "M_DoorUpperCream", GetOrCreateLitMaterial("M_DoorUpperCream", new Color(0.89f, 0.88f, 0.82f), 0.08f, 0.64f) },
                { "M_TrimChrome", matChrome },
                { "M_BakeliteBlack", GetOrCreateLitMaterial("M_BakeliteBlack", new Color(0.06f, 0.06f, 0.07f), 0.05f, 0.66f) },
                { "M_ParcelTrayBlack", GetOrCreateLitMaterial("M_ParcelTrayBlack", new Color(0.10f, 0.10f, 0.11f), 0.03f, 0.26f) },
                { "M_SteeringIvory", matSteeringIvory },
                { "M_SeatFabricBeige", matSeatBeige },
                { "M_SeatVinylTan", GetOrCreateLitMaterial("M_SeatVinylTan", new Color(0.66f, 0.54f, 0.41f), 0.02f, 0.42f) },
                { "M_DoorCardTan", GetOrCreateLitMaterial("M_DoorCardTan", new Color(0.65f, 0.53f, 0.40f), 0.02f, 0.38f) },
                { "M_CarpetTan", GetOrCreateLitMaterial("M_CarpetTan", new Color(0.46f, 0.39f, 0.30f), 0.0f, 0.12f) },
                { "M_RubberPedal", GetOrCreateLitMaterial("M_RubberPedal", new Color(0.08f, 0.08f, 0.09f), 0.0f, 0.24f) },
                { "M_HeadlinerCream", GetOrCreateLitMaterial("M_HeadlinerCream", new Color(0.82f, 0.80f, 0.74f), 0.0f, 0.18f) },
                { "M_MirrorGlass", GetOrCreateLitMaterial("M_MirrorGlass", new Color(0.88f, 0.92f, 0.94f), 0.95f, 0.96f) },
                { "M_RadioFace", GetOrCreateLitMaterial("M_RadioFace", new Color(0.18f, 0.18f, 0.20f), 0.35f, 0.58f) },
                { "M_RadioDialScale", GetOrCreateLitMaterial("M_RadioDialScale", new Color(0.84f, 0.78f, 0.56f), 0.05f, 0.62f) },
                { "M_AccentRed", GetOrCreateLitMaterial("M_AccentRed", new Color(0.68f, 0.14f, 0.11f), 0.05f, 0.56f) }
            };

            // Authentic Trabant 601 Blender 4.1 interior materials (100% URP Lit).
            var trabantInteriorMats = new System.Collections.Generic.Dictionary<string, Material>
            {
                { "M_DashBlackVinyl", interiorMats["M_DashBlackVinyl"] },
                { "M_TrabantPaint", matPaint },
                { "M_TrimChrome", matChrome },
                { "M_BakeliteBlack", interiorMats["M_BakeliteBlack"] },
                { "M_ParcelTrayBlack", interiorMats["M_ParcelTrayBlack"] },
                { "M_SteeringIvory", matSteeringIvory },
                { "M_TrabantSeatFabric", GetOrCreateLitMaterial("M_TrabantSeatFabric", new Color(0.28f, 0.29f, 0.31f), 0.0f, 0.16f) },
                { "M_TrabantSeatVinyl", GetOrCreateLitMaterial("M_TrabantSeatVinyl", new Color(0.14f, 0.145f, 0.155f), 0.02f, 0.42f) },
                { "M_TrabantDoorCard", GetOrCreateLitMaterial("M_TrabantDoorCard", new Color(0.52f, 0.53f, 0.54f), 0.02f, 0.38f) },
                { "M_TrabantDoorLower", GetOrCreateLitMaterial("M_TrabantDoorLower", new Color(0.18f, 0.19f, 0.20f), 0.02f, 0.36f) },
                { "M_RubberPedal", interiorMats["M_RubberPedal"] },
                { "M_TrabantHeadliner", GetOrCreateLitMaterial("M_TrabantHeadliner", new Color(0.78f, 0.79f, 0.76f), 0.0f, 0.18f) },
                { "M_MirrorGlass", interiorMats["M_MirrorGlass"] },
                { "M_AccentRed", interiorMats["M_AccentRed"] }
            };

            // Build 5 reusable swappable engine prefabs.
            GameObject prefab2Stroke = BuildEnginePrefab("Engine_Trabant601_2Stroke", $"{EnginesModelsDir}/Engine_Volks601_2Stroke.obj", matEngineAlu, spec2Stroke);
            GameObject prefabWartburgI3 = BuildEnginePrefab("Engine_Wartburg353_2StrokeI3", $"{EnginesModelsDir}/Engine_Wartburg353_2StrokeI3.obj", matEngineWartburgTeal, specWartburg);
            GameObject prefabGolf = BuildEnginePrefab("Engine_Golf1800_I4", $"{EnginesModelsDir}/Engine_Golf1800_I4.obj", matEngineSteel, specGolf);
            GameObject prefabV8 = BuildEnginePrefab("Engine_Fury5700_V8", $"{EnginesModelsDir}/Engine_Fury5700_V8.obj", matEngineV8Red, specV8);
            GameObject prefabDiesel = BuildEnginePrefab("Engine_Ikarus10300_Diesel", $"{EnginesModelsDir}/Engine_Ikarus10300_Diesel.obj", matEngineDieselOlive, specDiesel);

            GameObject vehiclePrefab = BuildTrabant601Prefab(
                physicsConfig,
                spec2Stroke,
                prefab2Stroke,
                matPaint,
                matTrabantGrilleAlu,
                matTrim,
                matChrome,
                matRubber,
                matRubberBlack,
                matHubcap,
                matGlass,
                matHeadlight,
                matGrilleBlack,
                matTurnSignalAmber,
                matTaillightRed,
                matReverseWhite,
                matSeatVinyl,
                matSpeedo120,
                matFuelDial,
                matRpmDial,
                matNeedleOrange,
                trabantInteriorMats);

            GameObject wartburgPrefab = BuildWartburg353Prefab(
                wartburgPhysicsConfig,
                specWartburg,
                prefabWartburgI3,
                matWartburgPaint,
                matTrim,
                matChrome,
                matRubber,
                matRubberBlack,
                matHubcap,
                matGlass,
                matHeadlight,
                matGrilleBlack,
                matTurnSignalAmber,
                matTaillightRed,
                matReverseWhite,
                matWartburgDash,
                matDashLowerCream,
                matSteeringIvory,
                matSeatBeige,
                matSpeedo140,
                matFuelDial,
                matRpmDial,
                matNeedleOrange,
                interiorMats);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Lighting & warm late-afternoon road-trip atmosphere.
            SetupEnvironmentLighting();

            // World geometry & surface tests.
            BuildTestTrackWorld(matDesert, matAsphalt, matRoadLine, matMud, matGarage, matBrick, matPost);

            // Spawn Trabant 601 at origin facing +Z (exact planted stance!).
            GameObject vehicleInstance = (GameObject)PrefabUtility.InstantiatePrefab(vehiclePrefab, scene);
            vehicleInstance.name = "Trabant601";
            vehicleInstance.transform.SetPositionAndRotation(new Vector3(0f, 0.36f, 0f), Quaternion.identity);
            ModularVehicle vehicle = vehicleInstance.GetComponent<ModularVehicle>();

            // Spawn 1972 Wartburg 353 nearby on the roadside shoulder — exact planted ride height!
            GameObject wartburgInstance = (GameObject)PrefabUtility.InstantiatePrefab(wartburgPrefab, scene);
            wartburgInstance.name = "Wartburg353_1972";
            wartburgInstance.transform.SetPositionAndRotation(new Vector3(-4.4f, 0.38f, 7.2f), Quaternion.Euler(0f, 14f, 0f));

            // Build mechanic's swap workbench right beside the front-right fender with 3 upgrade engines.
            BuildEngineSwapWorkbench(scene, matWorkbenchWood, matTrim, prefabGolf, prefabV8, prefabDiesel);

            // Garage & roadside fuel/2-stroke oil mixing props modeled in Sculta.
            CreateGarageProps(scene, matPropRed, matOilBottleYellow, matMixCanBlue, matDieselCanGreen, matRubber, matHubcap, matCrate, prefab2Stroke);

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

            Debug.Log("[Milestone0] Built TestTrack.unity, 5 Sculta Engine prefabs, Trabant601.prefab, and Wartburg353_1972.prefab successfully.");
        }

        private static void EnsureFolders()
        {
            string[] dirs =
            {
                VehiclesDataDir,
                MaterialsDir,
                GaugesTexDir,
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
            string path = VehiclesDataDir + "/Trabant601_PhysicsConfig.asset";
            VehiclePhysicsConfig cfg = AssetDatabase.LoadAssetAtPath<VehiclePhysicsConfig>(path);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<VehiclePhysicsConfig>();
                cfg.ResetDefaults();
                AssetDatabase.CreateAsset(cfg, path);
            }

            cfg.ConfigureTransmission(new[] { 4.08f, 2.32f, 1.52f, 1.03f }, -3.8f, 3.95f, 0.88f);
            cfg.ConfigureChassisAndSuspension(
                massKg: 615f,
                comOffset: new Vector3(0f, 0.24f, 0.08f),
                spring: 18500f,
                damper: 1800f,
                antiRoll: 5200f,
                maxForce: 18000f,
                restLen: 0.30f,
                travel: 0.20f,
                radius: 0.29f,
                width: 0.17f);
            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        private static VehiclePhysicsConfig GetOrCreateWartburgPhysicsConfig()
        {
            string path = VehiclesDataDir + "/Wartburg353_PhysicsConfig.asset";
            VehiclePhysicsConfig cfg = AssetDatabase.LoadAssetAtPath<VehiclePhysicsConfig>(path);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<VehiclePhysicsConfig>();
                cfg.ResetDefaults();
                AssetDatabase.CreateAsset(cfg, path);
            }

            cfg.ConfigureTransmission(new[] { 3.77f, 2.16f, 1.35f, 0.91f }, -4.44f, 4.10f, 0.89f);
            cfg.ConfigureChassisAndSuspension(
                massKg: 850f,
                comOffset: new Vector3(0f, 0.28f, 0.10f),
                spring: 22500f,
                damper: 2150f,
                antiRoll: 6800f,
                maxForce: 22000f,
                restLen: 0.34f,
                travel: 0.22f,
                radius: 0.31f,
                width: 0.20f);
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

        private static Material GetOrCreateParticleMaterial(string name, Color baseColor)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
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

        private static GameObject BuildTrabant601Prefab(
            VehiclePhysicsConfig physicsConfig,
            EngineSpecConfig stockEngineSpec,
            GameObject stockEnginePrefab,
            Material matPaint,
            Material matGrilleAlu,
            Material matTrim,
            Material matChrome,
            Material matRubber,
            Material matRubberBlack,
            Material matHubcap,
            Material matGlass,
            Material matHeadlight,
            Material matGrilleBlack,
            Material matTurnSignalAmber,
            Material matTaillightRed,
            Material matReverseWhite,
            Material matSeatVinyl,
            Material matSpeedoDial,
            Material matFuelDial,
            Material matRpmDial,
            Material matNeedleOrange,
            System.Collections.Generic.Dictionary<string, Material> interiorMats)
        {
            GameObject root = new GameObject("Trabant601");
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = physicsConfig.ChassisMassKg;

            // Compound chassis colliders aligned to photo-faithful Trabant 601 stance (Y=-0.10..+1.15, Z=-1.78..+1.76),
            // leaving wide 2-door portals, engine bay, trunk cavity, and rear-right fuel port open.
            AddBoxCollider(root, new Vector3(0f, -0.05f, -0.02f), new Vector3(1.38f, 0.10f, 3.36f));       // FloorPan
            AddBoxCollider(root, new Vector3(0f, 0.24f, 1.66f), new Vector3(1.42f, 0.42f, 0.18f));         // FrontNose
            AddBoxCollider(root, new Vector3(0f, 0.26f, -1.70f), new Vector3(1.42f, 0.42f, 0.14f));        // RearTail
            AddBoxCollider(root, new Vector3(0f, 0.26f, 0.64f), new Vector3(1.38f, 0.50f, 0.16f));         // Firewall
            AddBoxCollider(root, new Vector3(0f, 0.28f, -1.10f), new Vector3(1.38f, 0.48f, 0.18f));        // RearBulkhead
            AddBoxCollider(root, new Vector3(-0.66f, 0.24f, 1.15f), new Vector3(0.16f, 0.44f, 0.86f));     // FrontFender_L
            AddBoxCollider(root, new Vector3(0.66f, 0.24f, 1.15f), new Vector3(0.16f, 0.44f, 0.86f));      // FrontFender_R
            AddBoxCollider(root, new Vector3(-0.66f, 0.24f, -1.42f), new Vector3(0.16f, 0.44f, 0.64f));    // RearFender_L
            AddBoxCollider(root, new Vector3(0.66f, 0.12f, -1.42f), new Vector3(0.16f, 0.20f, 0.64f));     // RearFender_R_Lower (fuel port clear!)
            AddBoxCollider(root, new Vector3(-0.68f, 0.28f, -0.60f), new Vector3(0.12f, 0.52f, 0.72f));    // RearQuarter_L
            AddBoxCollider(root, new Vector3(0.68f, 0.28f, -0.60f), new Vector3(0.12f, 0.52f, 0.72f));     // RearQuarter_R
            AddBoxCollider(root, new Vector3(0f, 1.10f, -0.26f), new Vector3(1.18f, 0.08f, 1.32f));        // Roof

            GameObject bodyGroup = new GameObject("BodyVisuals");
            bodyGroup.transform.SetParent(root.transform, false);

            CreateScultaMeshPart("ChassisShell", bodyGroup.transform, $"{TrabantModelsDir}/Trabant601_ChassisShell.obj", Vector3.zero, Quaternion.identity, matPaint);

            // Hinged 2-door sedan front doors with exterior black handles/seals & multi-material Blender door cards!
            VehicleHingedPart doorLeftHinge = CreateHingedPanel(
                "DoorLeft_Hinge",
                "DoorLeft_Mesh",
                bodyGroup.transform,
                $"{TrabantModelsDir}/Trabant601_DoorLeft.obj",
                new Vector3(-0.74f, 0.26f, 0.56f),
                matPaint,
                "Driver Door",
                HingedPanelKind.Door,
                Vector3.up,
                74f,
                new Vector3(0f, 0f, -0.39f),
                massKg: 14f,
                inertia: 2.5f);
            CreateScultaMeshPart("DoorLeft_Trim", doorLeftHinge.transform, $"{TrabantModelsDir}/Trabant601_DoorLeftTrim.obj", new Vector3(0.74f, -0.26f, -0.56f), Quaternion.identity, matRubberBlack);
            InstantiateBlenderFbxPart("DoorLeft_Interior", doorLeftHinge.transform, $"{TrabantModelsDir}/Trabant601_DoorLeftInterior.fbx", new Vector3(0.74f, -0.26f, -0.56f), Quaternion.identity, interiorMats, matTrim);

            VehicleHingedPart doorRightHinge = CreateHingedPanel(
                "DoorRight_Hinge",
                "DoorRight_Mesh",
                bodyGroup.transform,
                $"{TrabantModelsDir}/Trabant601_DoorRight.obj",
                new Vector3(0.74f, 0.26f, 0.56f),
                matPaint,
                "Passenger Door",
                HingedPanelKind.Door,
                Vector3.up,
                -74f,
                new Vector3(0f, 0f, -0.39f),
                massKg: 14f,
                inertia: 2.5f);
            CreateScultaMeshPart("DoorRight_Trim", doorRightHinge.transform, $"{TrabantModelsDir}/Trabant601_DoorRightTrim.obj", new Vector3(-0.74f, -0.26f, -0.56f), Quaternion.identity, matRubberBlack);
            InstantiateBlenderFbxPart("DoorRight_Interior", doorRightHinge.transform, $"{TrabantModelsDir}/Trabant601_DoorRightInterior.fbx", new Vector3(-0.74f, -0.26f, -0.56f), Quaternion.identity, interiorMats, matTrim);

            VehicleHingedPart hoodHinge = CreateHingedPanel(
                "Hood_Hinge",
                "Hood_Mesh",
                bodyGroup.transform,
                $"{TrabantModelsDir}/Trabant601_Hood.obj",
                new Vector3(0f, 0.57f, 0.64f),
                matPaint,
                "Hood",
                HingedPanelKind.Hood,
                Vector3.right,
                -62f,
                new Vector3(0f, -0.04f, 0.48f),
                massKg: 10f,
                inertia: 1.9f);
            CreateScultaMeshPart("Hood_Emblem", hoodHinge.transform, $"{TrabantModelsDir}/Trabant601_HoodEmblem.obj", new Vector3(0f, -0.57f, -0.64f), Quaternion.identity, matChrome);

            CreateHingedPanel(
                "TrunkLid_Hinge",
                "TrunkLid_Mesh",
                bodyGroup.transform,
                $"{TrabantModelsDir}/Trabant601_TrunkLid.obj",
                new Vector3(0f, 0.58f, -1.16f),
                matPaint,
                "Trunk Lid",
                HingedPanelKind.Trunk,
                Vector3.right,
                68f,
                new Vector3(0f, -0.04f, -0.28f),
                massKg: 9f,
                inertia: 1.5f);

            // Small front shroud inside engine bay; engines mount dynamically in EngineSlot.
            CreateBox("EngineRadiator", bodyGroup.transform, new Vector3(0f, 0.28f, 1.50f), new Vector3(0.50f, 0.24f, 0.06f), matTrim);

            GameObject engineSlotGo = new GameObject("EngineSlot");
            engineSlotGo.transform.SetParent(root.transform, false);
            engineSlotGo.transform.localPosition = new Vector3(0f, 0.04f, 1.14f);
            BoxCollider slotTrigger = engineSlotGo.AddComponent<BoxCollider>();
            slotTrigger.isTrigger = true;
            slotTrigger.center = new Vector3(0f, 0.22f, 0f);
            slotTrigger.size = new Vector3(0.72f, 0.46f, 0.60f);

            GameObject stockEngineInstance = (GameObject)PrefabUtility.InstantiatePrefab(stockEnginePrefab);
            stockEngineInstance.name = "Engine_Trabant601_2Stroke";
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

            // Photo-faithful multi-material Trabant 601 exterior layers!
            CreateScultaMeshPart("Bumper_Front", bodyGroup.transform, $"{TrabantModelsDir}/Trabant601_BumperFront.obj", Vector3.zero, Quaternion.identity, matPaint);
            CreateScultaMeshPart("Bumper_Rear", bodyGroup.transform, $"{TrabantModelsDir}/Trabant601_BumperRear.obj", Vector3.zero, Quaternion.identity, matPaint);
            CreateScultaMeshPart("GrilleBlack", bodyGroup.transform, $"{TrabantModelsDir}/Trabant601_GrilleBlack.obj", Vector3.zero, Quaternion.identity, matGrilleBlack);
            CreateScultaMeshPart("GrilleMesh", bodyGroup.transform, $"{TrabantModelsDir}/Trabant601_GrilleMesh.obj", Vector3.zero, Quaternion.identity, matGrilleAlu);
            CreateScultaMeshPart("ChromeTrim", bodyGroup.transform, $"{TrabantModelsDir}/Trabant601_ChromeTrim.obj", Vector3.zero, Quaternion.identity, matChrome);
            CreateScultaMeshPart("RubberTrim", bodyGroup.transform, $"{TrabantModelsDir}/Trabant601_RubberTrim.obj", Vector3.zero, Quaternion.identity, matRubberBlack);
            CreateScultaMeshPart("FrontSignals", bodyGroup.transform, $"{TrabantModelsDir}/Trabant601_FrontSignals.obj", Vector3.zero, Quaternion.identity, matTurnSignalAmber);
            CreateScultaMeshPart("TaillightsAmber", bodyGroup.transform, $"{TrabantModelsDir}/Trabant601_TaillightsAmber.obj", Vector3.zero, Quaternion.identity, matTurnSignalAmber);
            CreateScultaMeshPart("TaillightsRed", bodyGroup.transform, $"{TrabantModelsDir}/Trabant601_TaillightsRed.obj", Vector3.zero, Quaternion.identity, matTaillightRed);
            CreateScultaMeshPart("TaillightsWhite", bodyGroup.transform, $"{TrabantModelsDir}/Trabant601_TaillightsWhite.obj", Vector3.zero, Quaternion.identity, matReverseWhite);
            CreateScultaMeshPart("GlassPanes", bodyGroup.transform, $"{TrabantModelsDir}/Trabant601_Glass.obj", Vector3.zero, Quaternion.identity, matGlass);

            // Wartburg-grade multi-material Trabant 601 interior modeled in Blender 4.1!
            InstantiateBlenderFbxPart("InteriorCabin", bodyGroup.transform, $"{TrabantModelsDir}/Trabant601_InteriorCabin.fbx", Vector3.zero, Quaternion.identity, interiorMats, matTrim);
            InstantiateBlenderFbxPart("SteeringWheel", bodyGroup.transform, $"{TrabantModelsDir}/Trabant601_SteeringWheel.fbx", new Vector3(-0.340f, 0.596f, 0.268f), Quaternion.Euler(28f, 0f, 0f), interiorMats, matTrim);

            // 5 individually pivot-origined animated mechanical controls (including Krückstock shifter!)
            GameObject pedalClutch = InstantiateBlenderFbxPart("Pedal_Clutch", bodyGroup.transform, $"{TrabantModelsDir}/Trabant601_PedalClutch.fbx", new Vector3(-0.46f, 0.24f, 0.58f), Quaternion.identity, interiorMats, matTrim);
            GameObject pedalBrake = InstantiateBlenderFbxPart("Pedal_Brake", bodyGroup.transform, $"{TrabantModelsDir}/Trabant601_PedalBrake.fbx", new Vector3(-0.34f, 0.24f, 0.58f), Quaternion.identity, interiorMats, matTrim);
            GameObject pedalGas = InstantiateBlenderFbxPart("Pedal_Gas", bodyGroup.transform, $"{TrabantModelsDir}/Trabant601_PedalGas.fbx", new Vector3(-0.21f, -0.05f, 0.46f), Quaternion.identity, interiorMats, matTrim);
            GameObject gearShifter = InstantiateBlenderFbxPart("GearShifter_Column", bodyGroup.transform, $"{TrabantModelsDir}/Trabant601_GearShifterColumn.fbx", new Vector3(-0.27f, 0.55f, 0.34f), Quaternion.identity, interiorMats, matChrome);
            Transform shiftKnobGrip = CreateAnchor(gearShifter.transform, "ShiftKnobGrip", new Vector3(0.13f, -0.02f, -0.16f));
            GameObject handbrakeLever = InstantiateBlenderFbxPart("Handbrake_Lever", bodyGroup.transform, $"{TrabantModelsDir}/Trabant601_HandbrakeLever.fbx", new Vector3(0.00f, -0.04f, -0.08f), Quaternion.identity, interiorMats, matTrim);

            // Anchors (aligned to Trabant 601 low cabin height!).
            Transform seatAnchor = CreateAnchor(root.transform, "DriverSeatAnchor", new Vector3(-0.34f, 0.86f, -0.18f));
            Transform exitAnchor = CreateAnchor(root.transform, "ExitDoorAnchor", new Vector3(-1.72f, 0.08f, -0.08f));
            Transform chasePivot = CreateAnchor(root.transform, "ChaseCameraPivot", new Vector3(0f, 0.72f, 0f));

            BuildAdjustableDriverSeat(
                root,
                bodyGroup.transform,
                seatAnchor,
                new Vector3(-0.34f, -0.05f, -0.16f),
                new Vector3(0.34f, -0.05f, -0.16f),
                matSeatVinyl,
                matTrim,
                $"{TrabantModelsDir}/Trabant601_DriverSeat.fbx",
                interiorMats);

            // 4 modular SphereCast wheels (R = 0.29m, skinny 13" radial tires + 8-slot silver rims + black center caps!)
            WheelSuspensionModule[] wheelModules = new WheelSuspensionModule[4];
            wheelModules[0] = CreateWheelWithMeshes(root.transform, "Wheel_FL", new Vector3(-0.665f, 0.24f, 1.08f), true, true, true, true, $"{TrabantModelsDir}/Trabant601_WheelTire.obj", $"{TrabantModelsDir}/Trabant601_WheelRim.obj", matRubber, matHubcap, null, matChrome, -0.24f);
            wheelModules[1] = CreateWheelWithMeshes(root.transform, "Wheel_FR", new Vector3(0.665f, 0.24f, 1.08f), true, true, true, false, $"{TrabantModelsDir}/Trabant601_WheelTire.obj", $"{TrabantModelsDir}/Trabant601_WheelRim.obj", matRubber, matHubcap, null, matChrome, -0.24f);
            wheelModules[2] = CreateWheelWithMeshes(root.transform, "Wheel_RL", new Vector3(-0.665f, 0.24f, -1.04f), false, false, false, true, $"{TrabantModelsDir}/Trabant601_WheelTire.obj", $"{TrabantModelsDir}/Trabant601_WheelRim.obj", matRubber, matHubcap, null, matChrome, -0.24f);
            wheelModules[3] = CreateWheelWithMeshes(root.transform, "Wheel_RR", new Vector3(0.665f, 0.24f, -1.04f), false, false, false, false, $"{TrabantModelsDir}/Trabant601_WheelTire.obj", $"{TrabantModelsDir}/Trabant601_WheelRim.obj", matRubber, matHubcap, null, matChrome, -0.24f);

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
                hoodHinge,
                displayName: "Trabant 601",
                columnTiltDeg: 28f);

            // Rear-right quarter-panel fuel tank + animated flap & helical twist-off fuel cap (26 L, optimal 2-stroke mix).
            VehicleFuelSystem fuelSys = BuildVehicleFuelSystem(
                root,
                bodyGroup.transform,
                "Trabant 601 Fuel Tank",
                capacityLiters: 26f,
                initialGasLiters: 14.0f,
                initialOil2TLiters: 0.42f,
                portLocalPos: new Vector3(0.745f, 0.34f, -1.42f),
                portLocalEuler: new Vector3(0f, 90f, 0f),
                exhaustLocalPos: new Vector3(-0.44f, -0.085f, -1.90f),
                flapMeshPath: $"{WartburgModelsDir}/Wartburg353_FuelFlap.obj",
                flapUsesDirectMesh: false,
                matPaint: matPaint,
                matTrim: matTrim,
                matChrome: matChrome,
                flapWidth: 0.140f,
                flapHeight: 0.100f);

            // Live 3D dashboard speedometer, fuel gauge, RPM dial & warning lamps inside binnacle opening!
            BuildDashboardGaugeCluster(
                bodyGroup.transform,
                vehicle,
                fuelSys,
                clusterLocalPos: new Vector3(-0.34f, 0.606f, 0.445f),
                maxSpeedKmh: 120f,
                matSpeedoDial,
                matFuelDial,
                matRpmDial,
                matTrim,
                matChrome,
                matNeedleOrange);

            // Wire live pedal pressing, handbrake & Krückstock shifter animations!
            VehicleCockpitAnimator cockpitAnimator = root.AddComponent<VehicleCockpitAnimator>();
            cockpitAnimator.Configure(
                vehicle,
                pedalGas.transform,
                pedalBrake.transform,
                pedalClutch.transform,
                gearShifter.transform,
                shiftKnobGrip,
                handbrakeLever.transform,
                floorShifter: false);

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return savedPrefab;
        }

        private static GameObject BuildWartburg353Prefab(
            VehiclePhysicsConfig physicsConfig,
            EngineSpecConfig stockEngineSpec,
            GameObject stockEnginePrefab,
            Material matPaint,
            Material matTrim,
            Material matChrome,
            Material matRubber,
            Material matRubberBlack,
            Material matHubcap,
            Material matGlass,
            Material matHeadlight,
            Material matGrilleBlack,
            Material matTurnSignalAmber,
            Material matTaillightRed,
            Material matReverseWhite,
            Material matDashUpper,
            Material matDashLower,
            Material matSteeringIvory,
            Material matSeatBeige,
            Material matSpeedoDial,
            Material matFuelDial,
            Material matRpmDial,
            Material matNeedleOrange,
            System.Collections.Generic.Dictionary<string, Material> interiorMats)
        {
            GameObject root = new GameObject("Wartburg353_1972");
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = physicsConfig.ChassisMassKg;

            // Compound chassis colliders aligned to exact real-world stance (rocker Y = -0.15, roof Y = +1.16),
            // leaving doorways, engine bay, trunk, and rear-right fuel port clear.
            AddBoxCollider(root, new Vector3(0f, -0.09f, 0f), new Vector3(1.48f, 0.12f, 3.82f));          // FloorPan
            AddBoxCollider(root, new Vector3(0f, 0.22f, 1.96f), new Vector3(1.56f, 0.42f, 0.18f));       // FrontNose
            AddBoxCollider(root, new Vector3(0f, 0.22f, -2.00f), new Vector3(1.56f, 0.42f, 0.16f));      // RearTail
            AddBoxCollider(root, new Vector3(0f, 0.24f, 0.80f), new Vector3(1.50f, 0.54f, 0.20f));       // Firewall
            AddBoxCollider(root, new Vector3(0f, 0.24f, -1.20f), new Vector3(1.50f, 0.52f, 0.20f));      // RearBulkhead
            AddBoxCollider(root, new Vector3(-0.71f, 0.22f, 1.38f), new Vector3(0.18f, 0.44f, 0.96f));   // FrontFender_L
            AddBoxCollider(root, new Vector3(0.71f, 0.22f, 1.38f), new Vector3(0.18f, 0.44f, 0.96f));    // FrontFender_R
            AddBoxCollider(root, new Vector3(-0.71f, 0.22f, -1.62f), new Vector3(0.18f, 0.44f, 0.72f));  // RearFender_L
            AddBoxCollider(root, new Vector3(0.71f, 0.10f, -1.62f), new Vector3(0.18f, 0.20f, 0.72f));   // RearFender_R_Lower (leaves fuel port unobstructed!)
            AddBoxCollider(root, new Vector3(-0.73f, 0.26f, -0.58f), new Vector3(0.14f, 0.54f, 1.06f));  // RearQuarter_L
            AddBoxCollider(root, new Vector3(0.73f, 0.26f, -0.58f), new Vector3(0.14f, 0.54f, 1.06f));   // RearQuarter_R
            AddBoxCollider(root, new Vector3(0f, 1.12f, -0.22f), new Vector3(1.16f, 0.08f, 1.18f));      // Roof

            GameObject bodyGroup = new GameObject("BodyVisuals");
            bodyGroup.transform.SetParent(root.transform, false);

            CreateScultaMeshPart("ChassisShell", bodyGroup.transform, $"{WartburgModelsDir}/Wartburg353_ChassisShell.obj", Vector3.zero, Quaternion.identity, matPaint);

            // Hinged compound-curved front doors with chrome handles & driver wing mirror swinging WITH the doors!
            VehicleHingedPart doorLeftHinge = CreateHingedPanel(
                "DoorLeft_Hinge",
                "DoorLeft_Mesh",
                bodyGroup.transform,
                $"{WartburgModelsDir}/Wartburg353_DoorLeft.obj",
                new Vector3(-0.78f, 0.30f, 0.70f),
                matPaint,
                "Driver Door",
                HingedPanelKind.Door,
                Vector3.up,
                72f,
                new Vector3(0f, 0f, -0.36f),
                massKg: 18f,
                inertia: 3.1f);
            CreateScultaMeshPart("DoorLeft_Chrome", doorLeftHinge.transform, $"{WartburgModelsDir}/Wartburg353_DoorLeftChrome.obj", new Vector3(0.78f, -0.30f, -0.70f), Quaternion.identity, matChrome);
            InstantiateBlenderFbxPart("DoorLeft_Interior", doorLeftHinge.transform, $"{WartburgModelsDir}/Wartburg353_DoorLeftInterior.fbx", new Vector3(0.78f, -0.30f, -0.70f), Quaternion.identity, interiorMats, matDashLower);

            VehicleHingedPart doorRightHinge = CreateHingedPanel(
                "DoorRight_Hinge",
                "DoorRight_Mesh",
                bodyGroup.transform,
                $"{WartburgModelsDir}/Wartburg353_DoorRight.obj",
                new Vector3(0.78f, 0.30f, 0.70f),
                matPaint,
                "Passenger Door",
                HingedPanelKind.Door,
                Vector3.up,
                -72f,
                new Vector3(0f, 0f, -0.36f),
                massKg: 18f,
                inertia: 3.1f);
            CreateScultaMeshPart("DoorRight_Chrome", doorRightHinge.transform, $"{WartburgModelsDir}/Wartburg353_DoorRightChrome.obj", new Vector3(-0.78f, -0.30f, -0.70f), Quaternion.identity, matChrome);
            InstantiateBlenderFbxPart("DoorRight_Interior", doorRightHinge.transform, $"{WartburgModelsDir}/Wartburg353_DoorRightInterior.fbx", new Vector3(-0.78f, -0.30f, -0.70f), Quaternion.identity, interiorMats, matDashLower);

            VehicleHingedPart hoodHinge = CreateHingedPanel(
                "Hood_Hinge",
                "Hood_Mesh",
                bodyGroup.transform,
                $"{WartburgModelsDir}/Wartburg353_Hood.obj",
                new Vector3(0f, 0.55f, 0.77f),
                matPaint,
                "Hood",
                HingedPanelKind.Hood,
                Vector3.right,
                -60f,
                new Vector3(0f, -0.04f, 0.56f),
                massKg: 16f,
                inertia: 2.9f);

            CreateHingedPanel(
                "TrunkLid_Hinge",
                "TrunkLid_Mesh",
                bodyGroup.transform,
                $"{WartburgModelsDir}/Wartburg353_TrunkLid.obj",
                new Vector3(0f, 0.53f, -1.17f),
                matPaint,
                "Trunk Lid",
                HingedPanelKind.Trunk,
                Vector3.right,
                68f,
                new Vector3(0f, -0.04f, -0.36f),
                massKg: 13f,
                inertia: 2.2f);

            // Radiator inside front bay.
            CreateBox("EngineRadiator", bodyGroup.transform, new Vector3(0f, 0.24f, 1.82f), new Vector3(0.58f, 0.26f, 0.06f), matTrim);

            // Engine mount slot pre-loaded with authentic 992cc Inline-3 Water-Cooled 2-Stroke engine!
            GameObject engineSlotGo = new GameObject("EngineSlot");
            engineSlotGo.transform.SetParent(root.transform, false);
            engineSlotGo.transform.localPosition = new Vector3(0f, 0.02f, 1.38f);
            BoxCollider slotTrigger = engineSlotGo.AddComponent<BoxCollider>();
            slotTrigger.isTrigger = true;
            slotTrigger.center = new Vector3(0f, 0.22f, 0f);
            slotTrigger.size = new Vector3(0.78f, 0.50f, 0.68f);

            GameObject stockEngineInstance = (GameObject)PrefabUtility.InstantiatePrefab(stockEnginePrefab);
            stockEngineInstance.name = "Engine_Wartburg353_2StrokeI3";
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
                0.88f,
                new Vector3(0f, 0.26f, 0f),
                stockEnginePart);

            // Authentic 1972 multi-material exterior & interior details!
            CreateScultaMeshPart("Bumper_Front", bodyGroup.transform, $"{WartburgModelsDir}/Wartburg353_Bumper.obj", new Vector3(0f, 0.055f, 2.08f), Quaternion.identity, matChrome);
            CreateScultaMeshPart("Bumper_Rear", bodyGroup.transform, $"{WartburgModelsDir}/Wartburg353_Bumper.obj", new Vector3(0f, 0.055f, -2.10f), Quaternion.Euler(0f, 180f, 0f), matChrome);
            CreateScultaMeshPart("GrilleBlack", bodyGroup.transform, $"{WartburgModelsDir}/Wartburg353_GrilleBlack.obj", Vector3.zero, Quaternion.identity, matGrilleBlack);
            CreateScultaMeshPart("ChromeTrim", bodyGroup.transform, $"{WartburgModelsDir}/Wartburg353_ChromeTrim.obj", Vector3.zero, Quaternion.identity, matChrome);
            CreateScultaMeshPart("RubberTrim", bodyGroup.transform, $"{WartburgModelsDir}/Wartburg353_RubberTrim.obj", Vector3.zero, Quaternion.identity, matRubberBlack);
            CreateScultaMeshPart("Headlights", bodyGroup.transform, $"{WartburgModelsDir}/Wartburg353_Headlights.obj", Vector3.zero, Quaternion.identity, matHeadlight);
            CreateScultaMeshPart("FrontSignals", bodyGroup.transform, $"{WartburgModelsDir}/Wartburg353_FrontSignals.obj", Vector3.zero, Quaternion.identity, matTurnSignalAmber);
            CreateScultaMeshPart("TaillightsRed", bodyGroup.transform, $"{WartburgModelsDir}/Wartburg353_TaillightsRed.obj", Vector3.zero, Quaternion.identity, matTaillightRed);
            CreateScultaMeshPart("TaillightsAmber", bodyGroup.transform, $"{WartburgModelsDir}/Wartburg353_TaillightsAmber.obj", Vector3.zero, Quaternion.identity, matTurnSignalAmber);
            CreateScultaMeshPart("TaillightsWhite", bodyGroup.transform, $"{WartburgModelsDir}/Wartburg353_TaillightsWhite.obj", Vector3.zero, Quaternion.identity, matReverseWhite);
            CreateScultaMeshPart("GlassPanes", bodyGroup.transform, $"{WartburgModelsDir}/Wartburg353_Glass.obj", Vector3.zero, Quaternion.identity, matGlass);

            // Museum-exact 1972 Wartburg 353 interior modeled in local Blender 5.3.1!
            InstantiateBlenderFbxPart("InteriorCabin", bodyGroup.transform, $"{WartburgModelsDir}/Wartburg353_InteriorCabin.fbx", Vector3.zero, Quaternion.identity, interiorMats, matDashUpper);
            InstantiateBlenderFbxPart("SteeringWheel", bodyGroup.transform, $"{WartburgModelsDir}/Wartburg353_BlenderSteeringWheel.fbx", Vector3.zero, Quaternion.identity, interiorMats, matSteeringIvory);

            // 5 individually pivot-origined animated mechanical controls!
            GameObject pedalClutch = InstantiateBlenderFbxPart("Pedal_Clutch", bodyGroup.transform, $"{WartburgModelsDir}/Wartburg353_PedalClutch.fbx", new Vector3(-0.48f, 0.26f, 0.66f), Quaternion.identity, interiorMats, matTrim);
            GameObject pedalBrake = InstantiateBlenderFbxPart("Pedal_Brake", bodyGroup.transform, $"{WartburgModelsDir}/Wartburg353_PedalBrake.fbx", new Vector3(-0.36f, 0.26f, 0.66f), Quaternion.identity, interiorMats, matTrim);
            GameObject pedalGas = InstantiateBlenderFbxPart("Pedal_Gas", bodyGroup.transform, $"{WartburgModelsDir}/Wartburg353_PedalGas.fbx", new Vector3(-0.22f, -0.036f, 0.50f), Quaternion.identity, interiorMats, matTrim);
            GameObject gearShifter = InstantiateBlenderFbxPart("GearShifter_Column", bodyGroup.transform, $"{WartburgModelsDir}/Wartburg353_GearShifterColumn.fbx", new Vector3(-0.31f, 0.58f, 0.33f), Quaternion.identity, interiorMats, matChrome);
            Transform shiftKnobGrip = CreateAnchor(gearShifter.transform, "ShiftKnobGrip", new Vector3(0.20f, 0.03f, -0.03f));
            GameObject handbrakeLever = InstantiateBlenderFbxPart("Handbrake_Lever", bodyGroup.transform, $"{WartburgModelsDir}/Wartburg353_HandbrakeLever.fbx", new Vector3(0.00f, 0.00f, -0.02f), Quaternion.identity, interiorMats, matTrim);

            // Anchors (aligned cleanly to real-world low cabin height!).
            Transform seatAnchor = CreateAnchor(root.transform, "DriverSeatAnchor", new Vector3(-0.36f, 0.85f, -0.10f));
            Transform exitAnchor = CreateAnchor(root.transform, "ExitDoorAnchor", new Vector3(-1.82f, 0.08f, -0.05f));
            Transform chasePivot = CreateAnchor(root.transform, "ChaseCameraPivot", new Vector3(0f, 0.72f, 0f));

            // Adjustable driver horizontally-pleated bucket seat on floor rails + matching passenger bucket seat.
            BuildAdjustableDriverSeat(
                root,
                bodyGroup.transform,
                seatAnchor,
                new Vector3(-0.36f, -0.04f, -0.08f),
                new Vector3(0.36f, -0.04f, -0.08f),
                matSeatBeige,
                matTrim,
                $"{WartburgModelsDir}/Wartburg353_BlenderDriverSeat.fbx",
                interiorMats);

            // 4 modular SphereCast wheels (R = 0.31m, 24-slot radial rims + domed chrome hubcaps, planted stance!).
            WheelSuspensionModule[] wheelModules = new WheelSuspensionModule[4];
            wheelModules[0] = CreateWheelWithMeshes(root.transform, "Wheel_FL", new Vector3(-0.73f, 0.22f, 1.24f), true, true, true, true, $"{WartburgModelsDir}/Wartburg353_WheelTire.obj", $"{WartburgModelsDir}/Wartburg353_WheelRim.obj", matRubber, matHubcap, $"{WartburgModelsDir}/Wartburg353_WheelHubcap.obj", matChrome, -0.24f);
            wheelModules[1] = CreateWheelWithMeshes(root.transform, "Wheel_FR", new Vector3(0.73f, 0.22f, 1.24f), true, true, true, false, $"{WartburgModelsDir}/Wartburg353_WheelTire.obj", $"{WartburgModelsDir}/Wartburg353_WheelRim.obj", matRubber, matHubcap, $"{WartburgModelsDir}/Wartburg353_WheelHubcap.obj", matChrome, -0.24f);
            wheelModules[2] = CreateWheelWithMeshes(root.transform, "Wheel_RL", new Vector3(-0.73f, 0.22f, -1.21f), false, false, false, true, $"{WartburgModelsDir}/Wartburg353_WheelTire.obj", $"{WartburgModelsDir}/Wartburg353_WheelRim.obj", matRubber, matHubcap, $"{WartburgModelsDir}/Wartburg353_WheelHubcap.obj", matChrome, -0.24f);
            wheelModules[3] = CreateWheelWithMeshes(root.transform, "Wheel_RR", new Vector3(0.73f, 0.22f, -1.21f), false, false, false, false, $"{WartburgModelsDir}/Wartburg353_WheelTire.obj", $"{WartburgModelsDir}/Wartburg353_WheelRim.obj", matRubber, matHubcap, $"{WartburgModelsDir}/Wartburg353_WheelHubcap.obj", matChrome, -0.24f);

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
                hoodHinge,
                displayName: "Wartburg 353 (1972)",
                columnTiltDeg: 22f);

            // Rear-right horizontal rounded-rect fuel flap & twist-off cap (43 L, starts with 10.0L gas + 0.30L 2T oil = 2.9% optimal mix!).
            VehicleFuelSystem fuelSys = BuildVehicleFuelSystem(
                root,
                bodyGroup.transform,
                "Wartburg 353 Fuel Tank",
                capacityLiters: 43f,
                initialGasLiters: 10.0f,
                initialOil2TLiters: 0.30f,
                portLocalPos: new Vector3(0.812f, 0.36f, -1.62f),
                portLocalEuler: new Vector3(0f, 90f, 0f),
                exhaustLocalPos: new Vector3(-0.46f, -0.11f, -2.14f),
                flapMeshPath: $"{WartburgModelsDir}/Wartburg353_FuelFlap.obj",
                flapUsesDirectMesh: false,
                matPaint: matPaint,
                matTrim: matTrim,
                matChrome: matChrome,
                flapWidth: 0.172f,
                flapHeight: 0.112f);

            // Live 3D dashboard speedometer (0-140 km/h), fuel gauge, RPM dial & warning lamps.
            BuildDashboardGaugeCluster(
                bodyGroup.transform,
                vehicle,
                fuelSys,
                clusterLocalPos: new Vector3(-0.36f, 0.625f, 0.485f),
                maxSpeedKmh: 140f,
                matSpeedoDial,
                matFuelDial,
                matRpmDial,
                matTrim,
                matChrome,
                matNeedleOrange);

            // Wire live pedal pressing, handbrake & 3-stage Lenkradschaltung column gearshift animations!
            VehicleCockpitAnimator cockpitAnimator = root.AddComponent<VehicleCockpitAnimator>();
            cockpitAnimator.Configure(
                vehicle,
                pedalGas.transform,
                pedalBrake.transform,
                pedalClutch.transform,
                gearShifter.transform,
                shiftKnobGrip,
                handbrakeLever.transform);

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, WartburgPrefabPath);
            Object.DestroyImmediate(root);
            return savedPrefab;
        }

        private static DriverSeatController BuildAdjustableDriverSeat(
            GameObject vehicleRoot,
            Transform bodyParent,
            Transform seatAnchor,
            Vector3 driverSeatBasePos,
            Vector3 passengerSeatBasePos,
            Material matSeatVinyl,
            Material matTrim,
            string blenderSeatFbxPath = null,
            System.Collections.Generic.Dictionary<string, Material> interiorMats = null)
        {
            // Fixed floor slide rails beneath driver seat so fore/aft adjustment reads clearly.
            CreateBox("DriverRail_L", bodyParent, driverSeatBasePos + new Vector3(-0.16f, 0.01f, 0f), new Vector3(0.032f, 0.025f, 0.62f), matTrim);
            CreateBox("DriverRail_R", bodyParent, driverSeatBasePos + new Vector3(0.16f, 0.01f, 0f), new Vector3(0.032f, 0.025f, 0.62f), matTrim);

            GameObject driverSeatGo;
            if (!string.IsNullOrEmpty(blenderSeatFbxPath) && interiorMats != null)
            {
                driverSeatGo = InstantiateBlenderFbxPart("DriverSeat", bodyParent, blenderSeatFbxPath, driverSeatBasePos, Quaternion.identity, interiorMats, matSeatVinyl);
                InstantiateBlenderFbxPart("PassengerSeat", bodyParent, blenderSeatFbxPath, passengerSeatBasePos, Quaternion.identity, interiorMats, matSeatVinyl);
            }
            else
            {
                driverSeatGo = CreateScultaMeshPart(
                    "DriverSeat",
                    bodyParent,
                    $"{WartburgModelsDir}/Wartburg353_DriverSeat.obj",
                    driverSeatBasePos,
                    Quaternion.identity,
                    matSeatVinyl);

                CreateScultaMeshPart(
                    "PassengerSeat",
                    bodyParent,
                    $"{WartburgModelsDir}/Wartburg353_DriverSeat.obj",
                    passengerSeatBasePos,
                    Quaternion.identity,
                    matSeatVinyl);
            }

            DriverSeatController ctrl = vehicleRoot.AddComponent<DriverSeatController>();
            ctrl.Configure(driverSeatGo.transform, seatAnchor, -0.16f, 0.14f, -0.07f, 0.10f);
            return ctrl;
        }

        private static VehicleFuelSystem BuildVehicleFuelSystem(
            GameObject vehicleRoot,
            Transform bodyParent,
            string tankName,
            float capacityLiters,
            float initialGasLiters,
            float initialOil2TLiters,
            Vector3 portLocalPos,
            Vector3 portLocalEuler,
            Vector3 exhaustLocalPos,
            string flapMeshPath,
            bool flapUsesDirectMesh,
            Material matPaint,
            Material matTrim,
            Material matChrome,
            float flapWidth = 0.165f,
            float flapHeight = 0.165f)
        {
            FluidContainer tank = vehicleRoot.AddComponent<FluidContainer>();
            tank.Configure(tankName, capacityLiters, initialGasLiters, 0f, initialOil2TLiters, 0f, 1.5f);

            // Fuel port root oriented so local +Z points OUTWARD from the quarter panel (for helical cap unscrewing!).
            GameObject portGo = new GameObject("FuelPort");
            portGo.transform.SetParent(bodyParent, false);
            portGo.transform.localPosition = portLocalPos;
            portGo.transform.localRotation = Quaternion.Euler(portLocalEuler);

            // Trigger collider so held cans detect open fuel port smoothly during aiming/pouring.
            SphereCollider trigger = portGo.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 0.24f;

            Transform neckAnchor = CreateAnchor(portGo.transform, "FillerNeckAnchor", new Vector3(0f, 0f, 0.01f));

            // Recessed dark metal collar + outer hinged fuel flap.
            GameObject neckRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            neckRing.name = "FillerNeckCollar";
            neckRing.transform.SetParent(portGo.transform, false);
            neckRing.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            neckRing.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            neckRing.transform.localScale = new Vector3(0.068f, 0.025f, 0.068f);
            neckRing.GetComponent<Renderer>().sharedMaterial = matChrome;
            Object.DestroyImmediate(neckRing.GetComponent<Collider>());

            // Hinged flap pivot at the forward edge of the pocket (local -X when +Z faces right out of car).
            GameObject flapPivot = new GameObject("FuelFlap_Pivot");
            flapPivot.transform.SetParent(portGo.transform, false);
            flapPivot.transform.localPosition = new Vector3(-flapWidth * 0.5f, 0f, 0.018f);

            GameObject flapMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            flapMesh.name = "FuelFlap_Mesh";
            flapMesh.transform.SetParent(flapPivot.transform, false);
            flapMesh.transform.localPosition = new Vector3(flapWidth * 0.5f, 0f, 0f);
            flapMesh.transform.localScale = new Vector3(flapWidth, flapHeight, 0.016f);
            flapMesh.GetComponent<Renderer>().sharedMaterial = matPaint;
            Collider flapCol = flapMesh.GetComponent<Collider>();

            // Twist-off fuel cap tucked cleanly behind the closed flap, spinning & unscrewing outward along +Z!
            GameObject capGo = CreateScultaMeshPart(
                "FuelCap_Mesh",
                portGo.transform,
                $"{PropsModelsDir}/Prop_FuelCap.obj",
                new Vector3(0f, 0f, -0.018f),
                Quaternion.identity,
                matTrim);
            SphereCollider capCol = capGo.AddComponent<SphereCollider>();
            capCol.radius = 0.055f;

            FuelCapController capCtrl = portGo.AddComponent<FuelCapController>();
            capCtrl.Configure(tank, flapPivot.transform, flapCol, capGo.transform, capCol, neckAnchor, Vector3.up, -100f);

            // Subtle exhaust smoke ParticleSystem at rear tailpipe (blue-grey 2-stroke smoke scaled by oil ratio).
            GameObject exhaustGo = new GameObject("ExhaustSmoke");
            exhaustGo.transform.SetParent(bodyParent, false);
            exhaustGo.transform.localPosition = exhaustLocalPos;
            exhaustGo.transform.localRotation = Quaternion.Euler(10f, 180f, 0f);
            ParticleSystem ps = exhaustGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 1.6f;
            main.startSpeed = 1.6f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.42f);
            main.startColor = new Color(0.75f, 0.78f, 0.82f, 0.35f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 90;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.03f;
            var psRenderer = ps.GetComponent<ParticleSystemRenderer>();
            psRenderer.sharedMaterial = GetOrCreateParticleMaterial("M_ExhaustSmoke", new Color(0.76f, 0.78f, 0.82f, 0.38f));

            VehicleFuelSystem fuelSys = vehicleRoot.AddComponent<VehicleFuelSystem>();
            fuelSys.Configure(tank, capCtrl, ps);
            return fuelSys;
        }

        private enum DialKind { Speed, Fuel, Rpm }

        private static void BuildDashboardGaugeCluster(
            Transform bodyParent,
            ModularVehicle vehicle,
            VehicleFuelSystem fuelSys,
            Vector3 clusterLocalPos,
            float maxSpeedKmh,
            Material matSpeedoDial,
            Material matFuelDial,
            Material matRpmDial,
            Material matBezel,
            Material matChrome,
            Material matNeedleOrange)
        {
            GameObject clusterGo = new GameObject("DashboardGaugeCluster");
            clusterGo.transform.SetParent(bodyParent, false);
            clusterGo.transform.localPosition = clusterLocalPos;
            clusterGo.transform.localRotation = Quaternion.identity;

            // Dark backing panel facing the driver (-Z).
            CreateBox("BackingPlate", clusterGo.transform, new Vector3(0f, 0f, 0.014f), new Vector3(0.39f, 0.115f, 0.016f), matBezel);

            Transform speedNeedle = CreateSingleDial("Speedometer", clusterGo.transform, new Vector3(0f, 0.002f, 0f), 0.095f, 0.038f, matSpeedoDial, matChrome, matNeedleOrange);
            Transform fuelNeedle = CreateSingleDial("FuelGauge", clusterGo.transform, new Vector3(-0.118f, -0.004f, 0f), 0.064f, 0.025f, matFuelDial, matChrome, matNeedleOrange);
            Transform rpmNeedle = CreateSingleDial("RpmGauge", clusterGo.transform, new Vector3(0.118f, -0.004f, 0f), 0.064f, 0.025f, matRpmDial, matChrome, matNeedleOrange);

            // 5 indicator lamp domes across bottom edge of cluster (incl. low/high beam lamps!).
            MeshRenderer lowFuelLamp = CreateLampDome("Lamp_LowFuel", clusterGo.transform, new Vector3(-0.08f, -0.044f, 0.002f), matBezel);
            MeshRenderer mixWarnLamp = CreateLampDome("Lamp_MixWarn", clusterGo.transform, new Vector3(-0.04f, -0.044f, 0.002f), matBezel);
            MeshRenderer ignLamp = CreateLampDome("Lamp_Ignition", clusterGo.transform, new Vector3(0f, -0.044f, 0.002f), matBezel);
            MeshRenderer lowBeamLamp = CreateLampDome("Lamp_LowBeam", clusterGo.transform, new Vector3(0.04f, -0.044f, 0.002f), matBezel);
            MeshRenderer highBeamLamp = CreateLampDome("Lamp_HighBeam", clusterGo.transform, new Vector3(0.08f, -0.044f, 0.002f), matBezel);

            DashboardGaugeCluster cluster = clusterGo.AddComponent<DashboardGaugeCluster>();
            cluster.Configure(vehicle, fuelSys, speedNeedle, fuelNeedle, rpmNeedle, maxSpeedKmh, lowFuelLamp, mixWarnLamp, ignLamp);
            cluster.ConfigureLightLamps(lowBeamLamp, highBeamLamp);
        }

        private static Transform CreateSingleDial(
            string dialName,
            Transform parent,
            Vector3 localPos,
            float diameter,
            float needleLength,
            Material faceMat,
            Material chromeMat,
            Material needleMat)
        {
            GameObject dialGo = new GameObject(dialName);
            dialGo.transform.SetParent(parent, false);
            dialGo.transform.localPosition = localPos;

            // Chrome ring bezel.
            GameObject bezel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bezel.name = "Bezel";
            bezel.transform.SetParent(dialGo.transform, false);
            bezel.transform.localPosition = new Vector3(0f, 0f, 0.004f);
            bezel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            bezel.transform.localScale = new Vector3(diameter + 0.008f, 0.005f, diameter + 0.008f);
            bezel.GetComponent<Renderer>().sharedMaterial = chromeMat;
            Object.DestroyImmediate(bezel.GetComponent<Collider>());

            // Textured dial quad facing -Z (toward driver!).
            GameObject face = GameObject.CreatePrimitive(PrimitiveType.Quad);
            face.name = "Face";
            face.transform.SetParent(dialGo.transform, false);
            face.transform.localPosition = new Vector3(0f, 0f, -0.002f);
            face.transform.localRotation = Quaternion.identity;
            face.transform.localScale = new Vector3(diameter, diameter, 1f);
            face.GetComponent<Renderer>().sharedMaterial = faceMat;
            Object.DestroyImmediate(face.GetComponent<Collider>());

            // Needle pivot at dial center, needle blade extends along +Y and rotates around local Z.
            GameObject pivot = new GameObject("NeedlePivot");
            pivot.transform.SetParent(dialGo.transform, false);
            pivot.transform.localPosition = new Vector3(0f, 0f, -0.0055f);

            GameObject blade = CreateBox("Needle", pivot.transform, new Vector3(0f, needleLength * 0.42f, 0f), new Vector3(0.0038f, needleLength, 0.0018f), needleMat);
            blade.name = "NeedleBlade";

            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cap.name = "NeedleCap";
            cap.transform.SetParent(pivot.transform, false);
            cap.transform.localPosition = new Vector3(0f, 0f, -0.001f);
            cap.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            cap.transform.localScale = new Vector3(0.011f, 0.0025f, 0.011f);
            cap.GetComponent<Renderer>().sharedMaterial = chromeMat;
            Object.DestroyImmediate(cap.GetComponent<Collider>());

            return pivot.transform;
        }

        private static MeshRenderer CreateLampDome(string name, Transform parent, Vector3 localPos, Material baseMat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * 0.013f;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = baseMat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return mr;
        }

        private static Material BuildDialMaterial(string matName, string pngPath, int maxValue, DialKind kind)
        {
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32 bg = new Color32(18, 20, 22, 255);
            Color32 ring = new Color32(215, 212, 198, 255);
            Color32 redZone = new Color32(215, 58, 42, 255);
            Color32 greenZone = new Color32(72, 198, 102, 255);

            float cx = (size - 1) * 0.5f;
            float cy = (size - 1) * 0.5f;
            float outerR = size * 0.48f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r > outerR)
                    {
                        tex.SetPixel(x, y, new Color32(10, 10, 12, 255));
                    }
                    else if (r > outerR - 5f)
                    {
                        tex.SetPixel(x, y, new Color32(95, 98, 102, 255));
                    }
                    else
                    {
                        tex.SetPixel(x, y, bg);
                    }
                }
            }

            float zeroDeg = kind == DialKind.Fuel ? 65f : (kind == DialKind.Rpm ? 110f : 125f);
            float maxDeg = -zeroDeg;
            int ticks = kind == DialKind.Fuel ? 8 : (kind == DialKind.Rpm ? 12 : 14);

            for (int i = 0; i <= ticks; i++)
            {
                float t = i / (float)ticks;
                // Map clockwise from +zeroDeg (left/bottom-left) to -zeroDeg (right/bottom-right) when viewed facing -Z!
                float angleRad = (90f + Mathf.Lerp(zeroDeg, maxDeg, t)) * Mathf.Deg2Rad;
                bool major = (i % 2 == 0);
                float r0 = major ? outerR - 36f : outerR - 22f;
                float r1 = outerR - 10f;
                Color32 col = ring;
                if (kind == DialKind.Rpm && t >= 0.78f) col = redZone;
                if (kind == DialKind.Speed && t >= 0.85f) col = redZone;
                if (kind == DialKind.Fuel) col = t <= 0.16f ? redZone : (t >= 0.75f ? greenZone : ring);
                DrawThickLine(tex, cx + Mathf.Cos(angleRad) * r0, cy + Mathf.Sin(angleRad) * r0, cx + Mathf.Cos(angleRad) * r1, cy + Mathf.Sin(angleRad) * r1, major ? 3 : 2, col);
            }

            tex.Apply();
            File.WriteAllBytes(pngPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceUpdate);

            Texture2D imported = AssetDatabase.LoadAssetAtPath<Texture2D>(pngPath);
            string matPath = $"{MaterialsDir}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }

            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", imported);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void DrawThickLine(Texture2D tex, float x0, float y0, float x1, float y1, int thickness, Color32 col)
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(new Vector2(x0, y0), new Vector2(x1, y1)) * 2f);
            for (int s = 0; s <= steps; s++)
            {
                float t = steps > 0 ? s / (float)steps : 0f;
                int px = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t));
                int py = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
                for (int oy = -thickness / 2; oy <= thickness / 2; oy++)
                {
                    for (int ox = -thickness / 2; ox <= thickness / 2; ox++)
                    {
                        int tx = Mathf.Clamp(px + ox, 0, tex.width - 1);
                        int ty = Mathf.Clamp(py + oy, 0, tex.height - 1);
                        tex.SetPixel(tx, ty, col);
                    }
                }
            }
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
            return CreateWheelWithMeshes(
                parent, name, localPos, isFront, isSteerable, isDriven, isLeft,
                $"{TrabantModelsDir}/Trabant601_WheelTire.obj",
                $"{TrabantModelsDir}/Trabant601_WheelRim.obj",
                matRubber, matHubcap);
        }

        private static WheelSuspensionModule CreateWheelWithMeshes(
            Transform parent,
            string name,
            Vector3 localPos,
            bool isFront,
            bool isSteerable,
            bool isDriven,
            bool isLeft,
            string tireMeshPath,
            string rimMeshPath,
            Material matRubber,
            Material matHubcap,
            string hubcapMeshPath = null,
            Material matChromeCap = null,
            float initialPivotY = -0.34f)
        {
            GameObject socket = new GameObject(name);
            socket.transform.SetParent(parent, false);
            socket.transform.localPosition = localPos;

            GameObject steerPivot = new GameObject("SteerPivot");
            steerPivot.transform.SetParent(socket.transform, false);
            steerPivot.transform.localPosition = new Vector3(0f, initialPivotY, 0f);

            GameObject spinPivot = new GameObject("SpinPivot");
            spinPivot.transform.SetParent(steerPivot.transform, false);

            CreateScultaMeshPart("TireMesh", spinPivot.transform, tireMeshPath, Vector3.zero, Quaternion.identity, matRubber);
            Quaternion rimRot = isLeft ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            CreateScultaMeshPart("RimMesh", spinPivot.transform, rimMeshPath, Vector3.zero, rimRot, matHubcap);
            if (!string.IsNullOrEmpty(hubcapMeshPath) && matChromeCap != null)
            {
                CreateScultaMeshPart("HubcapMesh", spinPivot.transform, hubcapMeshPath, Vector3.zero, rimRot, matChromeCap);
            }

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
            Material matOilBottleYellow,
            Material matMixCanBlue,
            Material matDieselCanGreen,
            Material matRubber,
            Material matHubcap,
            Material matCrate,
            GameObject prefab2Stroke)
        {
            // Roadside fuel & 2-stroke oil mixing station right between the Trabant 601 and 1972 Wartburg 353!
            CreateFuelContainerProp("Prop_GasolineCan", $"{PropsModelsDir}/Prop_Jerrycan.obj", new Vector3(-2.1f, 0.25f, 4.3f), Quaternion.Euler(0f, 22f, 0f), matPropRed, "Gasoline Can (20L)", 2.2f, 20f, 16.0f, 0f, 0f, 1.8f);
            CreateFuelContainerProp("Prop_TwoStrokeOilBottle", $"{PropsModelsDir}/Prop_OilBottle_2Stroke.obj", new Vector3(-1.55f, 0.16f, 4.55f), Quaternion.Euler(0f, -15f, 0f), matOilBottleYellow, "2-Stroke Oil Bottle (2L)", 0.35f, 2.0f, 0f, 0f, 2.0f, 0.35f);
            CreateFuelContainerProp("Prop_EmptyMixingCan", $"{PropsModelsDir}/Prop_Jerrycan.obj", new Vector3(-2.65f, 0.25f, 4.55f), Quaternion.Euler(0f, 8f, 0f), matMixCanBlue, "Mixing Can (10L Empty)", 1.6f, 10f, 0f, 0f, 0f, 1.4f);
            CreateFuelContainerProp("Prop_DieselCan", $"{PropsModelsDir}/Prop_Jerrycan.obj", new Vector3(-2.6f, 0.35f, -9.2f), Quaternion.identity, matDieselCanGreen, "Diesel Can (20L)", 2.2f, 20f, 0f, 15.0f, 0f, 1.8f);

            CreateGrabbableScultaProp("Prop_SupplyCrate", $"{PropsModelsDir}/Prop_SupplyCrate.obj", new Vector3(2.5f, 0.30f, -9.5f), Quaternion.identity, matCrate, "Supply Crate", 10f);

            // Spare swappable 2-stroke engine inside the starter garage.
            InstantiateEngineOnSurface(scene, prefab2Stroke, "Engine_Trabant601_Spare", new Vector3(2.4f, 0.16f, -11.4f), Quaternion.Euler(0f, -35f, 0f));

            // Spare wheel composed of Sculta tire + rim lying flat on garage floor.
            Mesh tireMesh = LoadObjMesh($"{TrabantModelsDir}/Trabant601_WheelTire.obj");
            GameObject spare = new GameObject("Prop_SpareTire");
            spare.transform.SetPositionAndRotation(new Vector3(-2.5f, 0.22f, -11.5f), Quaternion.Euler(0f, 0f, 90f));
            CreateScultaMeshPart("TireMesh", spare.transform, $"{TrabantModelsDir}/Trabant601_WheelTire.obj", Vector3.zero, Quaternion.identity, matRubber);
            CreateScultaMeshPart("RimMesh", spare.transform, $"{TrabantModelsDir}/Trabant601_WheelRim.obj", Vector3.zero, Quaternion.identity, matHubcap);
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

        private static GameObject CreateFuelContainerProp(
            string name,
            string assetPath,
            Vector3 worldPos,
            Quaternion worldRot,
            Material mat,
            string displayName,
            float emptyMassKg,
            float capacityL,
            float gasL,
            float dieselL,
            float oil2TL,
            float pourRateLPS)
        {
            GameObject go = CreateGrabbableScultaProp(name, assetPath, worldPos, worldRot, mat, displayName, emptyMassKg);
            Transform spout = CreateAnchor(go.transform, "PourSpout", new Vector3(0.08f, 0.24f, 0f));
            FluidContainer fc = go.AddComponent<FluidContainer>();
            fc.Configure(displayName, capacityL, gasL, dieselL, oil2TL, 0f, pourRateLPS, spout, syncRigidbodyMass: true, dryMassKg: emptyMassKg);
            return go;
        }

        private static GameObject InstantiateBlenderFbxPart(
            string name,
            Transform parent,
            string fbxAssetPath,
            Vector3 localPos,
            Quaternion localRot,
            System.Collections.Generic.Dictionary<string, Material> materialMap,
            Material fallbackMat)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxAssetPath);
            if (asset == null)
            {
                Debug.LogError($"[Milestone0] Failed to load Blender FBX at '{fbxAssetPath}'. Falling back to cube.");
                return CreateBox(name, parent, localPos, Vector3.one * 0.15f, fallbackMat, localRot);
            }

            MeshFilter srcMf = asset.GetComponentInChildren<MeshFilter>(true);
            MeshRenderer srcMr = asset.GetComponentInChildren<MeshRenderer>(true);
            if (srcMf == null || srcMf.sharedMesh == null)
            {
                Debug.LogError($"[Milestone0] Blender FBX '{fbxAssetPath}' contains no MeshFilter.");
                return CreateBox(name, parent, localPos, Vector3.one * 0.15f, fallbackMat, localRot);
            }

            GameObject go = new GameObject(name);
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }

            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;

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
                    if (materialMap.TryGetValue(slotName, out Material exact))
                    {
                        resolved = exact;
                    }
                    else
                    {
                        foreach (var kv in materialMap)
                        {
                            if (slotName.StartsWith(kv.Key))
                            {
                                resolved = kv.Value;
                                break;
                            }
                        }
                    }
                }

                mapped[i] = resolved;
            }

            mr.sharedMaterials = mapped;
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
