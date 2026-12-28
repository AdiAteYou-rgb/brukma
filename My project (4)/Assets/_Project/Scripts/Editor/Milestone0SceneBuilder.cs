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
    /// Idempotent builder for Milestone 0: creates stylized URP materials, Vehicle/Engine
    /// ScriptableObjects, the modular Volks601_Prototype prefab, and the TestTrack.unity scene.
    /// </summary>
    public static class Milestone0SceneBuilder
    {
        private const string VehiclesDataDir = "Assets/_Project/Data/Vehicles";
        private const string MaterialsDir = "Assets/_Project/Materials";
        private const string VehiclePrefabsDir = "Assets/_Project/Prefabs/Vehicles";
        private const string ScenesDir = "Assets/_Project/Scenes";
        private const string VolksModelsDir = "Assets/_Project/Art/Models/Vehicles/Volks601";
        private const string PropsModelsDir = "Assets/_Project/Art/Models/Props";
        private const string InputActionsPath = "Assets/_Project/Data/Input/RoadTrip_InputActions.inputactions";
        private const string ScenePath = ScenesDir + "/TestTrack.unity";
        private const string PrefabPath = VehiclePrefabsDir + "/Volks601_Prototype.prefab";

        [MenuItem("Tools/RoadTrip/Build Milestone 0 TestTrack")]
        public static void BuildMilestone0()
        {
            EnsureFolders();

            VehiclePhysicsConfig physicsConfig = GetOrCreatePhysicsConfig();
            EngineSpecConfig engineSpec = GetOrCreateEngineSpec();

            // Create cohesive Jalopy-inspired low-poly palette + crisp car paint materials.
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
            Material matEngineAlu = GetOrCreateLitMaterial("M_EngineAlu", new Color(0.56f, 0.58f, 0.60f), 0.68f, 0.58f);
            Material matPost = GetOrCreateLitMaterial("M_MarkerPost", new Color(0.86f, 0.52f, 0.18f), 0.0f, 0.20f);

            GameObject vehiclePrefab = BuildVehiclePrefab(
                physicsConfig,
                engineSpec,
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

            // Garage grabbable props modeled in Sculta (The Long Drive-style 3D manipulation test).
            CreateGarageProps(matPropRed, matRubber, matHubcap, matCrate, matEngineAlu);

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

            Debug.Log("[Milestone0] Built TestTrack.unity and Volks601_Prototype.prefab successfully.");
        }

        private static void EnsureFolders()
        {
            string[] dirs =
            {
                VehiclesDataDir,
                MaterialsDir,
                VehiclePrefabsDir,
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

            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        private static EngineSpecConfig GetOrCreateEngineSpec()
        {
            string path = VehiclesDataDir + "/Volks601_EngineSpec.asset";
            EngineSpecConfig spec = AssetDatabase.LoadAssetAtPath<EngineSpecConfig>(path);
            if (spec == null)
            {
                spec = ScriptableObject.CreateInstance<EngineSpecConfig>();
                spec.ResetDefaults();
                AssetDatabase.CreateAsset(spec, path);
            }

            EditorUtility.SetDirty(spec);
            return spec;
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

        private static GameObject BuildVehiclePrefab(
            VehiclePhysicsConfig physicsConfig,
            EngineSpecConfig engineSpec,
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

            // Main chassis compound collider (elevated for full bump clearance).
            BoxCollider chassisCol = root.AddComponent<BoxCollider>();
            chassisCol.center = new Vector3(0f, 0.42f, 0f);
            chassisCol.size = new Vector3(1.48f, 0.50f, 3.65f);

            // Watertight Sculta-modeled Eastern-Bloc sedan (Volks-601 / Laika 601 inspired).
            GameObject bodyGroup = new GameObject("BodyVisuals");
            bodyGroup.transform.SetParent(root.transform, false);

            CreateScultaMeshPart("ChassisShell", bodyGroup.transform, $"{VolksModelsDir}/Volks601_ChassisShell.obj", Vector3.zero, Quaternion.identity, matPaint);
            CreateScultaMeshPart("Hood", bodyGroup.transform, $"{VolksModelsDir}/Volks601_Hood.obj", Vector3.zero, Quaternion.identity, matPaint);
            CreateScultaMeshPart("TrunkLid", bodyGroup.transform, $"{VolksModelsDir}/Volks601_TrunkLid.obj", Vector3.zero, Quaternion.identity, matPaint);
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
            vehicle.ConfigureReferences(physicsConfig, engineSpec, wheelModules, seatAnchor, exitAnchor, chasePivot);

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return savedPrefab;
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
                GameObject bump = CreateSolidBox($"SpeedBump_{i}", bumps.transform, new Vector3(-3.2f, 0.03f, z), new Vector3(4.5f, 0.16f, 1.1f), matConcreteFallback(matGarage));
                bump.AddComponent<RoadSurface>().Configure(SurfaceType.Asphalt, 0.9f, 0.02f, 0.4f);
            }

            for (int i = 0; i < 8; i++)
            {
                float z = 125f + i * 6.5f;
                float sideX = (i % 2 == 0) ? -4.2f : -1.8f;
                GameObject wb = CreateSolidBox($"Washboard_{i}", bumps.transform, new Vector3(sideX, 0.035f, z), new Vector3(2.2f, 0.15f, 1.2f), matConcreteFallback(matGarage));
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

        private static Material matConcreteFallback(Material m) => m;

        private static void CreateGarageProps(
            Material matPropRed,
            Material matRubber,
            Material matHubcap,
            Material matCrate,
            Material matEngineAlu)
        {
            CreateGrabbableScultaProp("Prop_Jerrycan", $"{PropsModelsDir}/Prop_Jerrycan.obj", new Vector3(-2.6f, 0.35f, -9.2f), Quaternion.identity, matPropRed, "Fuel Jerrycan (20L)", 8f);
            CreateGrabbableScultaProp("Prop_SupplyCrate", $"{PropsModelsDir}/Prop_SupplyCrate.obj", new Vector3(2.5f, 0.30f, -9.5f), Quaternion.identity, matCrate, "Supply Crate", 10f);
            CreateGrabbableScultaProp("Prop_Engine2Stroke", $"{PropsModelsDir}/Prop_Engine2Stroke.obj", new Vector3(2.4f, 0.30f, -11.4f), Quaternion.Euler(0f, -35f, 0f), matEngineAlu, "2-Stroke Engine Block", 28f);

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

        private static GameObject CreateCylinder(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, Quaternion? localRot = null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }
    }
}
