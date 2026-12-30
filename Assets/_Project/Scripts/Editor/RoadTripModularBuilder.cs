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
    /// Idempotent Editor builder that creates:
    ///   - All 21 cross-compatible modular vehicle part prefabs (3 variants each for SideMirror,
    ///     Headlight, WheelRim, WheelTire, Hubcap, Radio, SteeringWheel) + Barkas B1000 Engine prefab
    ///   - BarkasB1000_Truck.prefab (Sculta cab-over truck with sliding windows, hinged/dismountable
    ///     wooden flatbed drop-sides, engine doghouse hatch, fuel cap, live gauges, all modular slots)
    ///   - Upgrades Trabant601.prefab and Wartburg353_1972.prefab with ALL modular systems
    ///     (rotating working mirrors, crank-handle windows, replaceable 3-state headlights, separate
    ///     rims/tires-with-wear/hubcaps, working radios, interactive non-driving controls, passenger seats)
    ///   - Populates TestTrack.unity with BarkasB1000_Truck in StarterGarage, garage wall light switch
    ///     & swinging door, and spare fresh/worn parts for immediate mix-and-match testing!
    /// </summary>
    public static class RoadTripModularBuilder
    {
        private const string PartsPrefabsDir = "Assets/_Project/Prefabs/Parts";
        private const string VehiclePrefabsDir = "Assets/_Project/Prefabs/Vehicles";
        private const string EnginePrefabsDir = "Assets/_Project/Prefabs/Engines";
        private const string VehiclesDataDir = "Assets/_Project/Data/Vehicles";
        private const string MaterialsDir = "Assets/_Project/Materials";
        private const string ScenePath = "Assets/_Project/Scenes/TestTrack.unity";

        private const string BarkasModelsDir = "Assets/_Project/Art/Models/Vehicles/BarkasB1000";
        private const string ModularModelsDir = "Assets/_Project/Art/Models/ModularParts";
        private const string TrabantModelsDir = "Assets/_Project/Art/Models/Vehicles/Trabant601";
        private const string WartburgModelsDir = "Assets/_Project/Art/Models/Vehicles/Wartburg353";
        private const string EnginesModelsDir = "Assets/_Project/Art/Models/Engines";
        private const string PropsModelsDir = "Assets/_Project/Art/Models/Props";

        private const string BarkasPrefabPath = VehiclePrefabsDir + "/BarkasB1000_Truck.prefab";
        private const string TrabantPrefabPath = VehiclePrefabsDir + "/Trabant601.prefab";
        private const string WartburgPrefabPath = VehiclePrefabsDir + "/Wartburg353_1972.prefab";

        private sealed class PartPrefabSet
        {
            public GameObject MirrorBarkas, MirrorWartburg, MirrorTrabant;
            public GameObject HeadlightBarkas, HeadlightWartburg, HeadlightTrabant;
            public GameObject TireBarkas, TireWartburg, TireTrabant;
            public GameObject HubcapBarkas, HubcapWartburg, HubcapTrabant;
            public GameObject RimBarkas, RimWartburg, RimTrabant;
            public GameObject RadioBarkas, RadioWartburg, RadioTrabant;
            public GameObject SteeringBarkas, SteeringWartburg, SteeringTrabant;
            public GameObject EngineBarkas;
        }

        private sealed class MatPalette
        {
            public Material BarkasPaint, BarkasWood, BarkasWoodDark, BarkasMaroon, BarkasSeat, DarkSteel, IronDrum;
            public Material Chrome, Trim, TireRubber, Hubcap, Glass, HeadlightLens, GrilleBlack, Amber, TaillightRed, ReverseWhite;
            public Material DashBlack, SteeringIvory, RadioDark, RadioChrome, RadioBakelite, RadioAmberDial, SwitchWhite;
            public Material TrabantPaint, WartburgPaint, EngineBarkas, NeedleOrange, Speedo120, FuelDial, RpmDial, OilRed;
            public Dictionary<string, Material> InteriorMats;
        }

        [MenuItem("Tools/RoadTrip/Build Barkas & Modular Systems")]
        public static void BuildAll()
        {
            EnsureDir(PartsPrefabsDir);
            EnsureDir(VehiclePrefabsDir);
            EnsureDir(EnginePrefabsDir);
            EnsureDir(VehiclesDataDir);
            EnsureDir(MaterialsDir);

            MatPalette mats = BuildMaterials();
            EngineSpecConfig barkasEngSpec = GetOrCreateBarkasEngineSpec();
            VehiclePhysicsConfig barkasPhys = GetOrCreateBarkasPhysicsConfig();

            PartPrefabSet parts = BuildAllPartPrefabs(mats, barkasEngSpec);
            GameObject barkasPrefab = BuildBarkasPrefab(barkasPhys, barkasEngSpec, parts, mats);

            UpgradeTrabantPrefab(parts, mats);
            UpgradeWartburgPrefab(parts, mats);

            UpdateTestTrackScene(barkasPrefab, parts, mats);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[RoadTripModularBuilder] Built all 21 modular part prefabs, upgraded BarkasB1000_Truck, Trabant601 & Wartburg353, and updated TestTrack.unity!");
        }

        private static void EnsureDir(string dir)
        {
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        }

        private static Material GetOrCreateMat(string name, Color col, float metallic, float smooth)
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

        private static Material GetOrCreateEmissiveMat(string name, Color baseCol, Color emCol, float smooth = 0.82f)
        {
            Material m = GetOrCreateMat(name, baseCol, 0.05f, smooth);
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emCol);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static MatPalette BuildMaterials()
        {
            var pal = new MatPalette
            {
                BarkasPaint = GetOrCreateMat("M_BarkasPaint", new Color(0.56f, 0.52f, 0.49f), 0.06f, 0.46f),
                BarkasWood = GetOrCreateMat("M_BarkasWood", new Color(0.35f, 0.22f, 0.13f), 0.0f, 0.24f),
                BarkasWoodDark = GetOrCreateMat("M_BarkasWoodDark", new Color(0.27f, 0.17f, 0.10f), 0.0f, 0.20f),
                BarkasMaroon = GetOrCreateMat("M_BarkasMaroon", new Color(0.38f, 0.11f, 0.10f), 0.02f, 0.30f),
                BarkasSeat = GetOrCreateMat("M_BarkasSeat", new Color(0.74f, 0.38f, 0.22f), 0.0f, 0.18f),
                DarkSteel = GetOrCreateMat("M_DarkSteel", new Color(0.14f, 0.14f, 0.16f), 0.62f, 0.46f),
                IronDrum = GetOrCreateMat("M_IronDrum", new Color(0.24f, 0.20f, 0.18f), 0.72f, 0.32f),
                Chrome = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_Chrome.mat") ?? GetOrCreateMat("M_Chrome", new Color(0.86f, 0.88f, 0.90f), 0.88f, 0.88f),
                Trim = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_TrimDark.mat") ?? GetOrCreateMat("M_TrimDark", new Color(0.15f, 0.16f, 0.18f), 0.12f, 0.28f),
                TireRubber = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_TireRubber.mat") ?? GetOrCreateMat("M_TireRubber", new Color(0.11f, 0.12f, 0.13f), 0f, 0.15f),
                Hubcap = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_Hubcap.mat") ?? GetOrCreateMat("M_Hubcap", new Color(0.71f, 0.74f, 0.77f), 0.65f, 0.74f),
                Glass = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_Glass.mat") ?? GetOrCreateMat("M_Glass", new Color(0.62f, 0.78f, 0.86f, 0.36f), 0f, 0.92f),
                HeadlightLens = GetOrCreateEmissiveMat("M_HeadlightLens_Mod", new Color(0.95f, 0.96f, 0.92f), new Color(0.08f, 0.08f, 0.07f), 0.96f),
                GrilleBlack = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_GrilleBlack.mat") ?? GetOrCreateMat("M_GrilleBlack", new Color(0.08f, 0.08f, 0.09f), 0.14f, 0.35f),
                Amber = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_TurnSignalAmber.mat") ?? GetOrCreateMat("M_TurnSignalAmber", new Color(0.95f, 0.48f, 0.05f), 0.04f, 0.80f),
                TaillightRed = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_TaillightRed.mat") ?? GetOrCreateMat("M_TaillightRed", new Color(0.82f, 0.09f, 0.09f), 0.05f, 0.80f),
                ReverseWhite = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_ReverseWhite.mat") ?? GetOrCreateMat("M_ReverseWhite", new Color(0.90f, 0.91f, 0.88f), 0.05f, 0.76f),
                DashBlack = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_DashBlackVinyl.mat") ?? GetOrCreateMat("M_DashBlackVinyl", new Color(0.09f, 0.09f, 0.10f), 0.04f, 0.34f),
                SteeringIvory = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_SteeringIvory.mat") ?? GetOrCreateMat("M_SteeringIvory", new Color(0.84f, 0.83f, 0.78f), 0.06f, 0.64f),
                RadioDark = GetOrCreateMat("M_RadioDark", new Color(0.14f, 0.14f, 0.16f), 0.38f, 0.50f),
                RadioChrome = GetOrCreateMat("M_RadioChrome", new Color(0.32f, 0.33f, 0.36f), 0.62f, 0.66f),
                RadioBakelite = GetOrCreateMat("M_RadioBakelite", new Color(0.20f, 0.16f, 0.12f), 0.10f, 0.58f),
                RadioAmberDial = GetOrCreateEmissiveMat("M_RadioAmberDial", new Color(0.26f, 0.20f, 0.10f), Color.black, 0.70f),
                SwitchWhite = GetOrCreateMat("M_SwitchWhite", new Color(0.86f, 0.85f, 0.82f), 0f, 0.45f),
                TrabantPaint = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_TrabantPaint.mat") ?? GetOrCreateMat("M_TrabantPaint", new Color(0.56f, 0.74f, 0.83f), 0.06f, 0.80f),
                WartburgPaint = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_WartburgPaint.mat"),
                EngineBarkas = GetOrCreateMat("M_EngineBarkasTeal", new Color(0.28f, 0.40f, 0.38f), 0.52f, 0.52f),
                NeedleOrange = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_GaugeNeedle.mat") ?? GetOrCreateEmissiveMat("M_GaugeNeedle", new Color(1f, 0.35f, 0.1f), new Color(1f, 0.3f, 0.08f) * 0.65f),
                Speedo120 = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_SpeedoDial_120.mat"),
                FuelDial = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_FuelDial.mat"),
                RpmDial = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_RpmDial.mat"),
                OilRed = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_PropRed.mat") ?? GetOrCreateMat("M_PropRed", new Color(0.72f, 0.20f, 0.15f), 0.15f, 0.52f)
            };
            pal.InteriorMats = new Dictionary<string, Material>
            {
                { "M_DashBlackVinyl", pal.DashBlack },
                { "M_BarkasPaint", pal.BarkasPaint },
                { "M_BarkasMaroon", pal.BarkasMaroon },
                { "M_BarkasMaroonDark", GetOrCreateMat("M_BarkasMaroonDark", new Color(0.24f, 0.07f, 0.07f), 0.02f, 0.32f) },
                { "M_BarkasSeat", pal.BarkasSeat },
                { "M_BarkasDoghouse", GetOrCreateMat("M_BarkasDoghouse", new Color(0.14f, 0.13f, 0.12f), 0.02f, 0.34f) },
                { "M_BarkasHeadliner", GetOrCreateMat("M_BarkasHeadliner", new Color(0.74f, 0.72f, 0.68f), 0.0f, 0.18f) },
                { "M_TrabantPaint", pal.TrabantPaint },
                { "M_TrabantSeatFabric", AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_TrabantSeatFabric.mat") ?? GetOrCreateMat("M_TrabantSeatFabric", new Color(0.28f, 0.29f, 0.31f), 0.0f, 0.16f) },
                { "M_TrabantSeatVinyl", AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_TrabantSeatVinyl.mat") ?? GetOrCreateMat("M_TrabantSeatVinyl", new Color(0.14f, 0.145f, 0.155f), 0.02f, 0.42f) },
                { "M_TrabantDoorCard", AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_TrabantDoorCard.mat") ?? GetOrCreateMat("M_TrabantDoorCard", new Color(0.52f, 0.53f, 0.54f), 0.02f, 0.38f) },
                { "M_TrabantDoorLower", AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_TrabantDoorLower.mat") ?? GetOrCreateMat("M_TrabantDoorLower", new Color(0.18f, 0.19f, 0.20f), 0.02f, 0.36f) },
                { "M_TrabantHeadliner", AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_TrabantHeadliner.mat") ?? GetOrCreateMat("M_TrabantHeadliner", new Color(0.78f, 0.79f, 0.76f), 0.0f, 0.18f) },
                { "M_TrimChrome", pal.Chrome },
                { "M_BakeliteBlack", AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_BakeliteBlack.mat") ?? GetOrCreateMat("M_BakeliteBlack", new Color(0.06f, 0.06f, 0.07f), 0.05f, 0.66f) },
                { "M_ParcelTrayBlack", AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_ParcelTrayBlack.mat") ?? GetOrCreateMat("M_ParcelTrayBlack", new Color(0.10f, 0.10f, 0.11f), 0.03f, 0.26f) },
                { "M_SteeringIvory", pal.SteeringIvory },
                { "M_RubberPedal", AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_RubberPedal.mat") ?? GetOrCreateMat("M_RubberPedal", new Color(0.08f, 0.08f, 0.09f), 0.0f, 0.24f) },
                { "M_MirrorGlass", AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_MirrorGlass.mat") ?? GetOrCreateMat("M_MirrorGlass", new Color(0.88f, 0.92f, 0.94f), 0.95f, 0.96f) },
                { "M_AccentRed", AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_AccentRed.mat") ?? GetOrCreateMat("M_AccentRed", new Color(0.68f, 0.14f, 0.11f), 0.05f, 0.56f) }
            };
            return pal;
        }

        private static EngineSpecConfig GetOrCreateBarkasEngineSpec()
        {
            string path = $"{VehiclesDataDir}/BarkasB1000_EngineSpec.asset";
            EngineSpecConfig spec = AssetDatabase.LoadAssetAtPath<EngineSpecConfig>(path);
            if (spec == null)
            {
                spec = ScriptableObject.CreateInstance<EngineSpecConfig>();
                AssetDatabase.CreateAsset(spec, path);
            }
            var curve = new AnimationCurve(
                new Keyframe(0.0f, 0.36f, 0f, 1.1f),
                new Keyframe(0.32f, 0.72f, 1.0f, 0.9f),
                new Keyframe(0.58f, 1.00f, 0.0f, -0.35f),
                new Keyframe(0.86f, 0.76f, -0.9f, -1.2f),
                new Keyframe(1.0f, 0.45f, -1.4f, 0f));
            spec.Configure(
                "Barkas B1000 2-Stroke I3 (1.0L)",
                EngineFuelType.TwoStrokeMix,
                EngineCoolingType.WaterCooled,
                displacementL: 0.992f,
                hp: 45f,
                torqueNm: 92f,
                idle: 850f,
                redline: 4900f,
                upshift: 4200f,
                downshift: 1650f,
                fuelL100Km: 11.2f,
                oilL: 0f,
                weightKg: 74f,
                engineBrakeNm: 26f,
                curve: curve);
            EditorUtility.SetDirty(spec);
            return spec;
        }

        private static VehiclePhysicsConfig GetOrCreateBarkasPhysicsConfig()
        {
            string path = $"{VehiclesDataDir}/BarkasB1000_PhysicsConfig.asset";
            VehiclePhysicsConfig cfg = AssetDatabase.LoadAssetAtPath<VehiclePhysicsConfig>(path);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<VehiclePhysicsConfig>();
                cfg.ResetDefaults();
                AssetDatabase.CreateAsset(cfg, path);
            }
            cfg.ConfigureTransmission(new[] { 4.10f, 2.38f, 1.48f, 0.96f }, -4.20f, 4.63f, 0.87f);
            cfg.ConfigureChassisAndSuspension(
                massKg: 1240f,
                comOffset: new Vector3(0f, 0.34f, 0.14f),
                spring: 28500f,
                damper: 2750f,
                antiRoll: 8200f,
                maxForce: 30000f,
                restLen: 0.34f,
                travel: 0.24f,
                radius: 0.34f,
                width: 0.21f);
            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        private static PartPrefabSet BuildAllPartPrefabs(MatPalette m, EngineSpecConfig barkasSpec)
        {
            var s = new PartPrefabSet();

            // 1. Side Mirrors (3 variants: Barkas, Wartburg, Trabant 601) with exact shaped Sculta glass inserts!
            s.MirrorBarkas = SaveMirrorPrefab("SideMirror_Barkas", "Barkas Truck Mirror", 1.8f,
                $"{ModularModelsDir}/SideMirror_Barkas_Arm.obj", $"{ModularModelsDir}/SideMirror_Barkas_Head.obj",
                $"{ModularModelsDir}/SideMirror_Barkas_Glass.obj",
                new Vector3(0.20f, 0.20f, 0.01f), new Vector2(0.125f, 0.215f), m.DarkSteel, m.DarkSteel, 256);
            s.MirrorWartburg = SaveMirrorPrefab("SideMirror_Wartburg", "Wartburg Wing Mirror", 1.1f,
                $"{ModularModelsDir}/SideMirror_Wartburg_Arm.obj", $"{ModularModelsDir}/SideMirror_Wartburg_Head.obj",
                $"{ModularModelsDir}/SideMirror_Wartburg_Glass.obj",
                new Vector3(0.135f, 0.075f, -0.01f), new Vector2(0.120f, 0.068f), m.Chrome, m.Chrome, 256);
            s.MirrorTrabant = SaveMirrorPrefab("SideMirror_Trabant", "Trabant 601 Side Mirror", 0.9f,
                $"{ModularModelsDir}/SideMirror_Trabant_Arm.obj", $"{ModularModelsDir}/SideMirror_Trabant_Head.obj",
                $"{ModularModelsDir}/SideMirror_Trabant_Glass.obj",
                new Vector3(0.10f, 0.014f, -0.008f), new Vector2(0.116f, 0.080f), m.DashBlack, m.DashBlack, 256);

            // 2. Headlights (3 variants)
            s.HeadlightBarkas = SaveHeadlightPrefab("Headlight_Barkas", "Barkas Round Headlight", 2.2f,
                $"{ModularModelsDir}/Headlight_Barkas.obj", $"{ModularModelsDir}/Headlight_Lens_Barkas.obj", m.Chrome, m.HeadlightLens);
            s.HeadlightWartburg = SaveHeadlightPrefab("Headlight_Wartburg", "Wartburg Rectangular Headlight", 2.4f,
                $"{ModularModelsDir}/Headlight_Wartburg.obj", $"{ModularModelsDir}/Headlight_Lens_Wartburg.obj", m.Chrome, m.HeadlightLens);
            s.HeadlightTrabant = SaveHeadlightPrefab("Headlight_Trabant", "Trabant 601 Round Headlight", 1.8f,
                $"{ModularModelsDir}/Headlight_Trabant.obj", $"{ModularModelsDir}/Headlight_Lens_Trabant.obj", m.Chrome, m.HeadlightLens);

            // 3. Tires (3 variants with ring colliders leaving inner rim opening clear!)
            s.TireBarkas = SaveTirePrefab("WheelTire_Barkas", "Barkas 14\" Truck Tire", 9.5f, 0.34f, 0.21f, 1.02f, 0.85f,
                $"{ModularModelsDir}/BarkasB1000_WheelTire.obj", m.TireRubber);
            s.TireWartburg = SaveTirePrefab("WheelTire_Wartburg", "Wartburg 165 R13 Tire", 7.2f, 0.31f, 0.18f, 1.06f, 1.0f,
                $"{WartburgModelsDir}/Wartburg353_WheelTire.obj", m.TireRubber);
            s.TireTrabant = SaveTirePrefab("WheelTire_Trabant", "Trabant 13\" Radial Tire", 5.8f, 0.29f, 0.165f, 1.04f, 1.08f,
                $"{TrabantModelsDir}/Trabant601_WheelTire.obj", m.TireRubber);

            // 4. Hubcaps (3 variants — Trabant uses authentic matte-black center hubcap matching photo!)
            s.HubcapBarkas = SaveHubcapPrefab("Hubcap_Barkas", "Barkas Truck Hubcap", 1.1f,
                $"{ModularModelsDir}/BarkasB1000_WheelHubcap.obj", m.Chrome);
            s.HubcapWartburg = SaveHubcapPrefab("Hubcap_Wartburg", "Wartburg Domed Hubcap", 0.9f,
                $"{WartburgModelsDir}/Wartburg353_WheelHubcap.obj", m.Chrome);
            s.HubcapTrabant = SaveHubcapPrefab("Hubcap_Trabant", "Trabant Center Hub Cap", 0.5f,
                $"{ModularModelsDir}/Trabant601_WheelHubcap.obj", m.DashBlack);

            // 5. Wheel Rims (3 variants, each housing nested TireSlot & HubcapSlot!)
            s.RimBarkas = SaveRimPrefab("WheelRim_Barkas", "Barkas 14\" Steel Rim", 8.8f, 0.19f,
                $"{ModularModelsDir}/BarkasB1000_WheelRim.obj", m.Hubcap);
            s.RimWartburg = SaveRimPrefab("WheelRim_Wartburg", "Wartburg 24-Slot Rim", 6.8f, 0.185f,
                $"{WartburgModelsDir}/Wartburg353_WheelRim.obj", m.Hubcap);
            s.RimTrabant = SaveRimPrefab("WheelRim_Trabant", "Trabant 8-Slot Steel Rim", 5.6f, 0.175f,
                $"{TrabantModelsDir}/Trabant601_WheelRim.obj", m.Hubcap);

            // 6. Car Radios (3 variants)
            s.RadioBarkas = SaveRadioPrefab("Radio_Barkas", "Barkas Truck Radio", 1.8f,
                $"{ModularModelsDir}/Radio_Barkas.obj", m.RadioDark, m.RadioAmberDial);
            s.RadioWartburg = SaveRadioPrefab("Radio_Wartburg", "Wartburg RFT Tournee Radio", 1.6f,
                $"{ModularModelsDir}/Radio_Wartburg.obj", m.RadioChrome, m.RadioAmberDial);
            s.RadioTrabant = SaveRadioPrefab("Radio_Trabant", "Trabant RFT Radio", 1.3f,
                $"{ModularModelsDir}/Radio_Trabant.obj", m.RadioDark, m.RadioAmberDial);

            // 7. Steering Wheels (3 variants, origin-centered multi-material Blender FBXs for Barkas & Trabant!)
            s.SteeringBarkas = SaveSteeringFbxPrefab("SteeringWheel_Barkas", "Barkas Truck Steering Wheel", 2.4f, 0.205f,
                $"{BarkasModelsDir}/BarkasB1000_SteeringWheel.fbx", m.InteriorMats, m.DashBlack, -0.032f);
            s.SteeringWartburg = SaveSteeringPrefab("SteeringWheel_Wartburg", "Wartburg Ivory Steering Wheel", 1.8f, 0.180f,
                $"{ModularModelsDir}/SteeringWheel_Wartburg.obj", m.SteeringIvory);
            s.SteeringTrabant = SaveSteeringFbxPrefab("SteeringWheel_Trabant", "Trabant 601 Steering Wheel", 1.6f, 0.172f,
                $"{TrabantModelsDir}/Trabant601_SteeringWheel.fbx", m.InteriorMats, m.DashBlack, -0.028f);

            // 8. Barkas Engine Prefab
            s.EngineBarkas = SaveBarkasEnginePrefab(barkasSpec, m.EngineBarkas);
            return s;
        }

        private static GameObject SaveMirrorPrefab(
            string fileName, string displayName, float mass,
            string armPath, string headPath, string glassPath, Vector3 headLocalOffset,
            Vector2 glassSize, Material armMat, Material headMat, int rtSize)
        {
            GameObject root = new GameObject(fileName);
            GameObject armPivot = CreateMeshChild("ArmPivot", root.transform, armPath, Vector3.zero, Quaternion.identity, armMat);
            BoxCollider armCol = armPivot.AddComponent<BoxCollider>();
            armCol.center = new Vector3(headLocalOffset.x * 0.5f, headLocalOffset.y * 0.5f, 0f);
            armCol.size = new Vector3(Mathf.Max(0.06f, Mathf.Abs(headLocalOffset.x)), Mathf.Max(0.06f, Mathf.Abs(headLocalOffset.y)), 0.06f);

            GameObject headPivot = CreateMeshChild("HeadPivot", armPivot.transform, headPath, headLocalOffset, Quaternion.identity, headMat);
            BoxCollider headCol = headPivot.AddComponent<BoxCollider>();
            headCol.center = new Vector3(0f, 0f, 0.008f);
            headCol.size = new Vector3(glassSize.x + 0.025f, glassSize.y + 0.025f, 0.045f);

            // Shaped Sculta mirror glass insert seated cleanly INSIDE the housing bezel cavity (NO square quad!).
            GameObject glassGo = CreateMeshChild("MirrorGlass", headPivot.transform, glassPath, Vector3.zero, Quaternion.identity, headMat);
            MeshRenderer glassMr = glassGo.GetComponent<MeshRenderer>();

            SideMirrorPart smp = root.AddComponent<SideMirrorPart>();
            smp.ConfigureMirror(displayName, mass, armPivot.transform, headPivot.transform, glassMr, rtSize);

            root.AddComponent<Rigidbody>().mass = mass;
            root.AddComponent<GrabbableProp>().Configure(displayName, mass);

            string path = $"{PartsPrefabsDir}/{fileName}.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject SaveHeadlightPrefab(
            string fileName, string displayName, float mass,
            string bodyPath, string lensPath, Material bodyMat, Material lensMat)
        {
            GameObject root = new GameObject(fileName);
            CreateMeshChild("BodyMesh", root.transform, bodyPath, Vector3.zero, Quaternion.identity, bodyMat);
            GameObject lensGo = CreateMeshChild("LensMesh", root.transform, lensPath, Vector3.zero, Quaternion.identity, lensMat);
            MeshRenderer lensMr = lensGo.GetComponent<MeshRenderer>();

            GameObject lightGo = new GameObject("SpotLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0f, 0.08f);
            lightGo.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
            Light spot = lightGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.enabled = false;
            spot.shadows = LightShadows.None;
            spot.range = 34f;
            spot.spotAngle = 60f;
            spot.intensity = 38f;
            spot.color = new Color(1.0f, 0.94f, 0.80f);

            SphereCollider col = root.AddComponent<SphereCollider>();
            col.center = new Vector3(0f, 0f, 0.03f);
            col.radius = 0.105f;

            HeadlightPart hlp = root.AddComponent<HeadlightPart>();
            hlp.ConfigureHeadlight(displayName, mass, spot, lensMr);

            root.AddComponent<Rigidbody>().mass = mass;
            root.AddComponent<GrabbableProp>().Configure(displayName, mass);

            string path = $"{PartsPrefabsDir}/{fileName}.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject SaveTirePrefab(
            string fileName, string displayName, float mass,
            float outerRadius, float width, float gripMult, float wearRate,
            string meshPath, Material matRubber)
        {
            GameObject root = new GameObject(fileName);
            GameObject meshGo = CreateMeshChild("TireMesh", root.transform, meshPath, Vector3.zero, Quaternion.identity, matRubber);
            MeshRenderer mr = meshGo.GetComponent<MeshRenderer>();

            // 6 ring-arranged BoxColliders around rubber tread so the inner rim/hubcap remains directly clickable!
            float midR = Mathf.Lerp(0.195f, outerRadius, 0.56f);
            float radialThick = Mathf.Max(0.06f, outerRadius - 0.195f);
            float segLen = 2f * midR * Mathf.Sin(Mathf.PI / 6f) * 1.02f;
            for (int i = 0; i < 6; i++)
            {
                float ang = i * 60f;
                float rad = ang * Mathf.Deg2Rad;
                GameObject colGo = new GameObject($"TreadCol_{i}");
                colGo.transform.SetParent(root.transform, false);
                colGo.transform.localPosition = new Vector3(0f, Mathf.Sin(rad) * midR, Mathf.Cos(rad) * midR);
                colGo.transform.localRotation = Quaternion.Euler(-ang, 0f, 0f);
                BoxCollider bc = colGo.AddComponent<BoxCollider>();
                bc.size = new Vector3(width, segLen, radialThick);
            }

            WheelTirePart tp = root.AddComponent<WheelTirePart>();
            tp.ConfigureTire(displayName, mass, outerRadius, width, gripMult, wearRate, 0f, mr);

            root.AddComponent<Rigidbody>().mass = mass;
            root.AddComponent<GrabbableProp>().Configure(displayName, mass);

            string path = $"{PartsPrefabsDir}/{fileName}.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject SaveHubcapPrefab(string fileName, string displayName, float mass, string meshPath, Material matChrome)
        {
            GameObject root = new GameObject(fileName);
            CreateMeshChild("HubcapMesh", root.transform, meshPath, Vector3.zero, Quaternion.identity, matChrome);
            SphereCollider col = root.AddComponent<SphereCollider>();
            col.center = new Vector3(0.062f, 0f, 0f);
            col.radius = 0.088f;

            HubcapPart hp = root.AddComponent<HubcapPart>();
            hp.ConfigureHubcap(displayName, mass);

            root.AddComponent<Rigidbody>().mass = mass;
            root.AddComponent<GrabbableProp>().Configure(displayName, mass);

            string path = $"{PartsPrefabsDir}/{fileName}.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject SaveRimPrefab(string fileName, string displayName, float mass, float rimRadius, string meshPath, Material matRim)
        {
            GameObject root = new GameObject(fileName);
            CreateMeshChild("RimMesh", root.transform, meshPath, Vector3.zero, Quaternion.identity, matRim);

            // Compact rim barrel collider strictly inside the tire annulus (never steals tire hits!).
            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0f, 0f);
            col.size = new Vector3(0.15f, 0.30f, 0.30f);

            // Nested TireSlot (trigger sphere r=0.33m)
            GameObject tireSlotGo = new GameObject("TireSlot");
            tireSlotGo.transform.SetParent(root.transform, false);
            SphereCollider tireTrig = tireSlotGo.AddComponent<SphereCollider>();
            tireTrig.isTrigger = true;
            tireTrig.radius = 0.34f;
            VehiclePartSlot tireSlot = tireSlotGo.AddComponent<VehiclePartSlot>();
            tireSlot.ConfigureSlot("Tire Mount", VehiclePartType.Tire, tireSlotGo.transform, null, 0.45f, new Vector3(0.32f, 0f, 0f), null);

            // Nested HubcapSlot
            GameObject capSlotGo = new GameObject("HubcapSlot");
            capSlotGo.transform.SetParent(root.transform, false);
            SphereCollider capTrig = capSlotGo.AddComponent<SphereCollider>();
            capTrig.isTrigger = true;
            capTrig.radius = 0.16f;
            VehiclePartSlot capSlot = capSlotGo.AddComponent<VehiclePartSlot>();
            capSlot.ConfigureSlot("Hubcap Mount", VehiclePartType.Hubcap, capSlotGo.transform, null, 0.30f, new Vector3(0.22f, 0f, 0f), null);

            WheelRimPart rim = root.AddComponent<WheelRimPart>();
            rim.ConfigureRim(displayName, mass, rimRadius, tireSlot, capSlot);

            root.AddComponent<Rigidbody>().mass = mass;
            root.AddComponent<GrabbableProp>().Configure(displayName, mass);

            string path = $"{PartsPrefabsDir}/{fileName}.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject SaveRadioPrefab(string fileName, string displayName, float mass, string meshPath, Material bodyMat, Material dialMat)
        {
            GameObject root = new GameObject(fileName);
            CreateMeshChild("RadioMesh", root.transform, meshPath, Vector3.zero, Quaternion.identity, bodyMat);
            BoxCollider mainCol = root.AddComponent<BoxCollider>();
            mainCol.size = new Vector3(0.186f, 0.056f, 0.145f);

            // Amber dial backlight quad facing -Z (toward driver!)
            GameObject dial = GameObject.CreatePrimitive(PrimitiveType.Quad);
            dial.name = "DialBacklight";
            dial.transform.SetParent(root.transform, false);
            dial.transform.localPosition = new Vector3(0f, 0.008f, -0.075f);
            dial.transform.localScale = new Vector3(0.088f, 0.020f, 1f);
            Object.DestroyImmediate(dial.GetComponent<Collider>());
            MeshRenderer dialMr = dial.GetComponent<MeshRenderer>();
            dialMr.sharedMaterial = dialMat;

            Collider volCol = CreateSubTriggerBox("Knob_Volume", root.transform, new Vector3(-0.068f, 0f, -0.082f), new Vector3(0.032f, 0.032f, 0.032f));
            Collider tuneCol = CreateSubTriggerBox("Knob_Tune", root.transform, new Vector3(0.068f, 0f, -0.082f), new Vector3(0.032f, 0.032f, 0.032f));
            Collider bandCol = CreateSubTriggerBox("Button_Band", root.transform, new Vector3(0f, -0.015f, -0.082f), new Vector3(0.066f, 0.022f, 0.024f));

            CarRadioPart radio = root.AddComponent<CarRadioPart>();
            radio.ConfigureRadio(displayName, mass, volCol, tuneCol, bandCol, dialMr);

            root.AddComponent<Rigidbody>().mass = mass;
            root.AddComponent<GrabbableProp>().Configure(displayName, mass);

            string path = $"{PartsPrefabsDir}/{fileName}.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject SaveSteeringPrefab(string fileName, string displayName, float mass, float rimRadius, string meshPath, Material mat)
        {
            GameObject root = new GameObject(fileName);
            CreateMeshChild("WheelMesh", root.transform, meshPath, Vector3.zero, Quaternion.identity, mat);
            BoxCollider col = root.AddComponent<BoxCollider>();
            col.size = new Vector3(rimRadius * 2f, rimRadius * 2f, 0.06f);

            SteeringWheelPart swp = root.AddComponent<SteeringWheelPart>();
            swp.ConfigureSteeringWheel(displayName, mass, rimRadius);

            root.AddComponent<Rigidbody>().mass = mass;
            root.AddComponent<GrabbableProp>().Configure(displayName, mass);

            string path = $"{PartsPrefabsDir}/{fileName}.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject SaveBarkasEnginePrefab(EngineSpecConfig spec, Material mat)
        {
            string fileName = "Engine_BarkasB1000_I3";
            GameObject root = CreateMeshChild(fileName, null, $"{EnginesModelsDir}/{fileName}.obj", Vector3.zero, Quaternion.identity, mat);
            MeshFilter mf = root.GetComponent<MeshFilter>();
            BoxCollider col = root.AddComponent<BoxCollider>();
            if (mf != null && mf.sharedMesh != null)
            {
                col.center = mf.sharedMesh.bounds.center;
                col.size = mf.sharedMesh.bounds.size;
            }
            else
            {
                col.size = new Vector3(0.32f, 0.44f, 0.48f);
            }

            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = spec.EngineWeightKg;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            root.AddComponent<EnginePart>().ConfigureEngine(spec);
            root.AddComponent<GrabbableProp>().Configure(spec.EngineName, spec.EngineWeightKg);

            string path = $"{EnginePrefabsDir}/{fileName}.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildBarkasPrefab(
            VehiclePhysicsConfig physicsConfig, EngineSpecConfig engSpec, PartPrefabSet parts, MatPalette m)
        {
            GameObject root = new GameObject("BarkasB1000_Truck");
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = physicsConfig.ChassisMassKg;

            // Compound colliders leaving cab doors, doghouse, and flatbed genuinely open!
            AddBoxCollider(root, new Vector3(0f, 0.02f, 1.18f), new Vector3(1.66f, 0.08f, 1.62f));     // Cab floor
            AddBoxCollider(root, new Vector3(0f, 0.34f, 2.04f), new Vector3(1.74f, 0.72f, 0.22f));     // Front nose
            AddBoxCollider(root, new Vector3(0f, 0.76f, 0.35f), new Vector3(1.70f, 1.44f, 0.10f));     // Cab rear wall
            AddBoxCollider(root, new Vector3(0f, 1.50f, 1.12f), new Vector3(1.56f, 0.10f, 1.54f));     // Cab roof
            AddBoxCollider(root, new Vector3(-0.78f, 1.05f, 1.85f), new Vector3(0.14f, 0.72f, 0.22f)); // Front A-pillar L
            AddBoxCollider(root, new Vector3(0.78f, 1.05f, 1.85f), new Vector3(0.14f, 0.72f, 0.22f));  // Front A-pillar R
            AddBoxCollider(root, new Vector3(0f, 0.34f, -0.99f), new Vector3(1.76f, 0.18f, 2.52f));    // Flatbed deck
            AddBoxCollider(root, new Vector3(0f, 0.64f, 0.26f), new Vector3(1.80f, 0.44f, 0.06f));     // Flatbed headboard

            GameObject body = new GameObject("BodyVisuals");
            body.transform.SetParent(root.transform, false);

            CreateMeshChild("CabShell", body.transform, $"{BarkasModelsDir}/BarkasB1000_CabShell.obj", Vector3.zero, Quaternion.identity, m.BarkasPaint);
            CreateMeshChild("GrilleBlack", body.transform, $"{BarkasModelsDir}/BarkasB1000_GrilleBlack.obj", Vector3.zero, Quaternion.identity, m.GrilleBlack);
            CreateMeshChild("FrontBumper", body.transform, $"{BarkasModelsDir}/BarkasB1000_FrontBumper.obj", Vector3.zero, Quaternion.identity, m.DarkSteel);
            CreateMeshChild("RearBumper", body.transform, $"{BarkasModelsDir}/BarkasB1000_RearBumper.obj", Vector3.zero, Quaternion.identity, m.DarkSteel);
            CreateMeshChild("FrontSignals", body.transform, $"{BarkasModelsDir}/BarkasB1000_FrontSignals.obj", Vector3.zero, Quaternion.identity, m.Amber);
            MeshRenderer tlRed = CreateMeshChild("TaillightsRed", body.transform, $"{BarkasModelsDir}/BarkasB1000_TaillightsRed.obj", Vector3.zero, Quaternion.identity, m.TaillightRed).GetComponent<MeshRenderer>();
            CreateMeshChild("TaillightsAmber", body.transform, $"{BarkasModelsDir}/BarkasB1000_TaillightsAmber.obj", Vector3.zero, Quaternion.identity, m.Amber);
            CreateMeshChild("CabGlass", body.transform, $"{BarkasModelsDir}/BarkasB1000_CabGlass.obj", Vector3.zero, Quaternion.identity, m.Glass);
            CreateMeshChild("FlatbedFrame", body.transform, $"{BarkasModelsDir}/BarkasB1000_FlatbedFrame.obj", Vector3.zero, Quaternion.identity, m.DarkSteel);
            CreateMeshChild("FlatbedFloor", body.transform, $"{BarkasModelsDir}/BarkasB1000_FlatbedFloor.obj", Vector3.zero, Quaternion.identity, m.BarkasWoodDark);
            CreateMeshChild("ChromeTrim", body.transform, $"{BarkasModelsDir}/BarkasB1000_ChromeTrim.obj", Vector3.zero, Quaternion.identity, m.Chrome);
            CreateMeshChild("RubberTrim", body.transform, $"{BarkasModelsDir}/BarkasB1000_RubberTrim.obj", Vector3.zero, Quaternion.identity, m.Trim);

            // Wartburg-grade multi-material Barkas B1000 cab interior modeled in Blender 4.1!
            CreateFbxChild("InteriorCabin", body.transform, $"{BarkasModelsDir}/BarkasB1000_InteriorCabin.fbx", Vector3.zero, Quaternion.identity, m.InteriorMats, m.DashBlack);

            var allSlots = new List<VehiclePartSlot>(20);

            // Hinged quilted cab engine doghouse hatch covering EngineSlot
            GameObject hatch = CreateFbxChild("EngineHatch_Hinge", body.transform, $"{BarkasModelsDir}/BarkasB1000_EngineHatch.fbx", new Vector3(0f, 0.32f, 0.88f), Quaternion.identity, m.InteriorMats, m.DashBlack);
            BoxCollider hatchCol = hatch.AddComponent<BoxCollider>();
            hatchCol.center = new Vector3(0f, 0.09f, 0.34f);
            hatchCol.size = new Vector3(0.46f, 0.18f, 0.68f);
            VehicleHingedPart hatchHinge = hatch.AddComponent<VehicleHingedPart>();
            hatchHinge.Configure("Engine Hatch", HingedPanelKind.Hood, Vector3.right, -72f, new Vector3(0f, 0.05f, 0.34f), 8f, 1.2f);

            VehiclePartSlot engineSlot = CreateMountedSlot(root.transform, "EngineSlot", "Engine Bay", VehiclePartType.Engine,
                new Vector3(0f, -0.04f, 1.24f), Quaternion.identity, new Vector3(0.44f, 0.48f, 0.64f), 0.75f,
                new Vector3(0f, 0.45f, 0f), hatchHinge, parts.EngineBarkas, false);
            allSlots.Add(engineSlot);

            // Sculpted multi-material commercial seats (Driver & Passenger)
            GameObject seatL = CreateFbxChild("DriverSeat", body.transform, $"{BarkasModelsDir}/BarkasB1000_DriverSeat.fbx", new Vector3(-0.46f, 0.06f, 1.04f), Quaternion.identity, m.InteriorMats, m.BarkasSeat);
            BoxCollider seatLCol = seatL.AddComponent<BoxCollider>();
            seatLCol.center = new Vector3(0f, 0.44f, -0.04f);
            seatLCol.size = new Vector3(0.48f, 0.78f, 0.48f);

            GameObject seatR = CreateFbxChild("PassengerSeat", body.transform, $"{BarkasModelsDir}/BarkasB1000_DriverSeat.fbx", new Vector3(0.46f, 0.06f, 1.04f), Quaternion.identity, m.InteriorMats, m.BarkasSeat);
            BoxCollider seatRCol = seatR.AddComponent<BoxCollider>();
            seatRCol.center = new Vector3(0f, 0.44f, -0.04f);
            seatRCol.size = new Vector3(0.48f, 0.78f, 0.48f);

            Transform driverAnchor = CreateAnchor(root.transform, "DriverSeatAnchor", new Vector3(-0.46f, 1.12f, 1.02f), Quaternion.identity);
            Transform passAnchor = CreateAnchor(root.transform, "PassengerSeatAnchor", new Vector3(0.46f, 1.12f, 1.02f), Quaternion.identity);
            Transform exitAnchor = CreateAnchor(root.transform, "ExitDoorAnchor", new Vector3(-1.85f, 0.12f, 1.10f), Quaternion.identity);
            Transform chasePivot = CreateAnchor(root.transform, "ChaseCameraPivot", new Vector3(0f, 0.95f, 0f), Quaternion.identity);

            // Dismountable Hinged Cab Doors with Sliding Split Windows & Side Mirrors!
            var doorSlotL = CreateBarkasDoorSlot(body.transform, "DoorSlot_L", "Left Cab Door", VehiclePartType.DoorLeft,
                new Vector3(-0.86f, 0.44f, 1.76f), true, 75f, parts.MirrorBarkas, m);
            var doorSlotR = CreateBarkasDoorSlot(body.transform, "DoorSlot_R", "Right Cab Door", VehiclePartType.DoorRight,
                new Vector3(0.86f, 0.44f, 1.76f), false, -75f, parts.MirrorBarkas, m);
            allSlots.Add(doorSlotL);
            allSlots.Add(doorSlotR);

            // Dismountable Hinged Wooden Flatbed Drop-Sides (Left, Right, Rear Tailgate)!
            allSlots.Add(CreateBedSideSlot(body.transform, "BedSideSlot_L", "Left Flatbed Side",
                new Vector3(-0.88f, 0.43f, -0.99f), Vector3.forward, 115f,
                $"{BarkasModelsDir}/BarkasB1000_BedSideLeft.obj", new Vector3(0.06f, 0.44f, 2.50f), new Vector3(0f, 0.22f, 0f), m.BarkasWood));
            allSlots.Add(CreateBedSideSlot(body.transform, "BedSideSlot_R", "Right Flatbed Side",
                new Vector3(0.88f, 0.43f, -0.99f), Vector3.forward, -115f,
                $"{BarkasModelsDir}/BarkasB1000_BedSideRight.obj", new Vector3(0.06f, 0.44f, 2.50f), new Vector3(0f, 0.22f, 0f), m.BarkasWood));
            allSlots.Add(CreateBedSideSlot(body.transform, "BedTailgateSlot", "Rear Tailgate",
                new Vector3(0f, 0.43f, -2.24f), Vector3.right, -105f,
                $"{BarkasModelsDir}/BarkasB1000_BedTailgate.obj", new Vector3(1.76f, 0.44f, 0.06f), new Vector3(0f, 0.22f, 0f), m.BarkasWood));

            // Replaceable 3-state Headlights + recessed dark socket rings
            CreateMeshChild("SocketRing_L", body.transform, $"{ModularModelsDir}/Headlight_SocketRing.obj", new Vector3(-0.62f, 0.34f, 2.13f), Quaternion.identity, m.DarkSteel);
            CreateMeshChild("SocketRing_R", body.transform, $"{ModularModelsDir}/Headlight_SocketRing.obj", new Vector3(0.62f, 0.34f, 2.13f), Quaternion.identity, m.DarkSteel);
            VehiclePartSlot hlL = CreateMountedSlot(body.transform, "HeadlightSlot_L", "Left Headlight", VehiclePartType.Headlight,
                new Vector3(-0.62f, 0.34f, 2.13f), Quaternion.identity, new Vector3(0.24f, 0.24f, 0.16f), 0.38f,
                new Vector3(0f, 0f, 0.22f), null, parts.HeadlightBarkas, true);
            VehiclePartSlot hlR = CreateMountedSlot(body.transform, "HeadlightSlot_R", "Right Headlight", VehiclePartType.Headlight,
                new Vector3(0.62f, 0.34f, 2.13f), Quaternion.identity, new Vector3(0.24f, 0.24f, 0.16f), 0.38f,
                new Vector3(0f, 0f, 0.22f), null, parts.HeadlightBarkas, false);
            allSlots.Add(hlL);
            allSlots.Add(hlR);

            // Steering wheel slot & Radio slot (positive X Euler tilts top forward to match steering column shaft!)
            VehiclePartSlot swSlot = CreateMountedSlot(body.transform, "SteeringWheelSlot", "Steering Wheel", VehiclePartType.SteeringWheel,
                new Vector3(-0.460f, 0.766f, 1.565f), Quaternion.Euler(30f, 0f, 0f), new Vector3(0.42f, 0.42f, 0.12f), 0.42f,
                new Vector3(0f, 0f, -0.25f), null, parts.SteeringBarkas, false);
            VehiclePartSlot radioSlot = CreateMountedSlot(body.transform, "RadioSlot", "Radio Bay", VehiclePartType.Radio,
                new Vector3(0f, 0.56f, 1.72f), Quaternion.identity, new Vector3(0.22f, 0.08f, 0.18f), 0.34f,
                new Vector3(0f, 0f, -0.25f), null, parts.RadioBarkas, false);
            allSlots.Add(swSlot);
            allSlots.Add(radioSlot);

            // 4 Modular Wheels (Barkas 14" Rim -> Barkas Tire + Barkas Hubcap)
            WheelSuspensionModule[] wheels = new WheelSuspensionModule[4];
            wheels[0] = CreateModularWheel(root.transform, "Wheel_FL", new Vector3(-0.78f, 0.24f, 1.22f), true, true, true, true, -0.34f, parts.RimBarkas, parts.TireBarkas, parts.HubcapBarkas, m.IronDrum, out var h0);
            wheels[1] = CreateModularWheel(root.transform, "Wheel_FR", new Vector3(0.78f, 0.24f, 1.22f), true, true, true, false, -0.34f, parts.RimBarkas, parts.TireBarkas, parts.HubcapBarkas, m.IronDrum, out var h1);
            wheels[2] = CreateModularWheel(root.transform, "Wheel_RL", new Vector3(-0.78f, 0.24f, -1.18f), false, false, false, true, -0.34f, parts.RimBarkas, parts.TireBarkas, parts.HubcapBarkas, m.IronDrum, out var h2);
            wheels[3] = CreateModularWheel(root.transform, "Wheel_RR", new Vector3(0.78f, 0.24f, -1.18f), false, false, false, false, -0.34f, parts.RimBarkas, parts.TireBarkas, parts.HubcapBarkas, m.IronDrum, out var h3);
            allSlots.AddRange(new[] { h0, h1, h2, h3 });

            // 5 individually pivot-origined animated mechanical controls (pedals, floor shifter, handbrake!)
            GameObject pedalClutch = CreateFbxChild("Pedal_Clutch", body.transform, $"{BarkasModelsDir}/BarkasB1000_PedalClutch.fbx", new Vector3(-0.58f, 0.42f, 1.84f), Quaternion.identity, m.InteriorMats, m.DarkSteel);
            GameObject pedalBrake = CreateFbxChild("Pedal_Brake", body.transform, $"{BarkasModelsDir}/BarkasB1000_PedalBrake.fbx", new Vector3(-0.45f, 0.42f, 1.84f), Quaternion.identity, m.InteriorMats, m.DarkSteel);
            GameObject pedalGas = CreateFbxChild("Pedal_Gas", body.transform, $"{BarkasModelsDir}/BarkasB1000_PedalGas.fbx", new Vector3(-0.31f, 0.06f, 1.66f), Quaternion.identity, m.InteriorMats, m.DarkSteel);

            GameObject hb = CreateFbxChild("Handbrake_Lever", body.transform, $"{BarkasModelsDir}/BarkasB1000_HandbrakeLever.fbx", new Vector3(-0.20f, 0.08f, 1.28f), Quaternion.identity, m.InteriorMats, m.DarkSteel);
            BoxCollider hbCol = hb.AddComponent<BoxCollider>();
            hbCol.center = new Vector3(0f, 0.16f, 0.18f);
            hbCol.size = new Vector3(0.08f, 0.24f, 0.36f);

            GameObject gs = CreateFbxChild("GearShifter", body.transform, $"{BarkasModelsDir}/BarkasB1000_GearShifter.fbx", new Vector3(0.06f, 0.06f, 1.64f), Quaternion.identity, m.InteriorMats, m.Chrome);
            Transform shiftKnobGrip = CreateAnchor(gs.transform, "ShiftKnobGrip", new Vector3(-0.048f, 0.62f, -0.135f), Quaternion.identity);
            BoxCollider gsCol = gs.AddComponent<BoxCollider>();
            gsCol.center = new Vector3(-0.02f, 0.34f, -0.06f);
            gsCol.size = new Vector3(0.09f, 0.56f, 0.16f);

            ModularVehicle vehicle = root.AddComponent<ModularVehicle>();
            vehicle.ConfigureReferences(physicsConfig, engSpec, wheels, driverAnchor, exitAnchor, chasePivot,
                engineSlot, allSlots.ToArray(), hatchHinge, "Barkas B1000 Truck", 30f);

            VehicleLightingController lighting = root.AddComponent<VehicleLightingController>();
            lighting.Configure(new[] { hlL, hlR }, new[] { tlRed });
            vehicle.ConfigureModularRefs(passAnchor, swSlot, lighting);

            // Wire Interactive Controls (works without driving!)
            hb.AddComponent<VehicleInteractiveControl>().ConfigureVehicleControl(VehicleControlKind.Handbrake, vehicle);
            gs.AddComponent<VehicleInteractiveControl>().ConfigureVehicleControl(VehicleControlKind.GearShiftUp, vehicle);
            CreateDashSwitch(body.transform, "IgnitionSwitch", new Vector3(-0.26f, 0.65f, 1.64f), VehicleControlKind.Ignition, vehicle, m.Chrome);
            CreateDashSwitch(body.transform, "HeadlightSwitch", new Vector3(-0.66f, 0.65f, 1.64f), VehicleControlKind.HeadlightSwitch, vehicle, m.Amber);
            CreateDashSwitch(swSlot.MountPoint, "HornButton", new Vector3(0f, 0f, -0.036f), VehicleControlKind.Horn, vehicle, m.Trim, 0.07f, hideVisual: true);

            // Non-colliding dark rubber door jamb weatherstrip seals for Barkas cab openings.
            GameObject seamRoot = new GameObject("SeamWeatherstrips");
            seamRoot.transform.SetParent(body.transform, false);
            AddBarkasSeamSeals(seamRoot.transform, m.DashBlack);

            seatL.AddComponent<VehicleSeatSpot>().Configure(SeatRole.Driver, vehicle, driverAnchor);
            seatR.AddComponent<VehicleSeatSpot>().Configure(SeatRole.Passenger, vehicle, passAnchor);

            DriverSeatController seatCtrl = root.AddComponent<DriverSeatController>();
            seatCtrl.Configure(seatL.transform, driverAnchor, -0.14f, 0.12f, -0.06f, 0.09f);

            VehicleCockpitAnimator anim = root.AddComponent<VehicleCockpitAnimator>();
            anim.Configure(vehicle, pedalGas.transform, pedalBrake.transform, pedalClutch.transform, gs.transform, shiftKnobGrip, hb.transform, floorShifter: true);

            // Fuel system (42L tank on right frame rail!)
            VehicleFuelSystem fuelSys = BuildFuelPort(root, body.transform, "Barkas B1000 Fuel Tank", 42f, 16f, 0.48f,
                new Vector3(0.84f, 0.18f, -0.32f), new Vector3(0f, 90f, 0f), m.DarkSteel, m.Trim, m.Chrome);

            // Live 3D Gauge Cluster with chrome bezels & high/low beam lamps seated inside the open Barkas binnacle!
            BuildSimpleGaugeCluster(body.transform, vehicle, fuelSys, new Vector3(-0.46f, 0.78f, 1.675f), 120f, m);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, BarkasPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static VehiclePartSlot CreateBarkasDoorSlot(
            Transform parent, string slotName, string displayName, VehiclePartType type,
            Vector3 hingePos, bool isLeft, float openAngle, GameObject mirrorPrefab, MatPalette m)
        {
            GameObject slotGo = new GameObject(slotName);
            slotGo.transform.SetParent(parent, false);
            slotGo.transform.localPosition = hingePos;
            BoxCollider trig = slotGo.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0f, 0.25f, -0.52f);
            trig.size = new Vector3(0.26f, 1.25f, 1.04f);

            string doorMeshPath = isLeft ? $"{BarkasModelsDir}/BarkasB1000_DoorLeft.obj" : $"{BarkasModelsDir}/BarkasB1000_DoorRight.obj";
            string doorIntFbxPath = isLeft ? $"{BarkasModelsDir}/BarkasB1000_DoorLeftInterior.fbx" : $"{BarkasModelsDir}/BarkasB1000_DoorRightInterior.fbx";

            GameObject doorGo = CreateMeshChild(isLeft ? "Barkas_DoorLeft" : "Barkas_DoorRight", slotGo.transform, doorMeshPath, Vector3.zero, Quaternion.identity, m.BarkasPaint);
            // Multi-material Blender interior door card (maroon embossed vinyl, grey upper rail, armrest, pocket, chrome latch & lock pin).
            CreateFbxChild("DoorInterior", doorGo.transform, doorIntFbxPath, Vector3.zero, Quaternion.identity, m.InteriorMats, m.BarkasMaroon);

            // Compound perimeter door colliders leaving the window opening completely unobstructed!
            BoxCollider col = doorGo.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, -0.08f, -0.51f);
            col.size = new Vector3(0.10f, 0.72f, 1.04f);

            float s = isLeft ? 1f : -1f;
            GameObject frameCols = new GameObject("DoorFrameColliders");
            frameCols.transform.SetParent(doorGo.transform, false);
            AddFrameBox(frameCols.transform, "Col_RearPost",
                new Vector3(s * 0.035f, 0.625f, -0.998f), Quaternion.identity, new Vector3(0.09f, 0.66f, 0.076f));
            AddFrameBox(frameCols.transform, "Col_TopHeader",
                new Vector3(s * 0.085f, 0.918f, -0.55f), Quaternion.identity, new Vector3(0.09f, 0.076f, 0.97f));
            AddFrameBox(frameCols.transform, "Col_FrontPillar",
                new Vector3(s * 0.018f, 0.595f, -0.08f),
                Quaternion.LookRotation(new Vector3(s * 0.085f, 0.61f, -0.06f)),
                new Vector3(0.08f, 0.08f, 0.64f));

            // Split horizontal sliding window panes tilted to match cab tumblehome (trigger-only collider so windows have ZERO physical collision!)
            string fixedGlassPath = isLeft ? $"{BarkasModelsDir}/BarkasB1000_DoorGlassFixed_L.obj" : $"{BarkasModelsDir}/BarkasB1000_DoorGlassFixed_R.obj";
            string slideGlassPath = isLeft ? $"{BarkasModelsDir}/BarkasB1000_DoorGlassSliding_L.obj" : $"{BarkasModelsDir}/BarkasB1000_DoorGlassSliding_R.obj";
            CreateMeshChild("GlassFixed", doorGo.transform, fixedGlassPath, Vector3.zero, Quaternion.identity, m.Glass);
            GameObject slideGlass = CreateMeshChild("GlassSliding", doorGo.transform, slideGlassPath, Vector3.zero, Quaternion.identity, m.Glass);
            BoxCollider slideCol = slideGlass.AddComponent<BoxCollider>();
            slideCol.isTrigger = true;
            slideCol.center = new Vector3(isLeft ? 0.048f : -0.048f, 0.585f, -0.34f);
            slideCol.size = new Vector3(0.06f, 0.52f, 0.42f);
            slideGlass.AddComponent<VehicleWindowController>().Configure(
                isLeft ? "Left Sliding Window" : "Right Sliding Window",
                WindowMechanismMode.SlidingHorizontal,
                slideGlass.transform, null, new Vector3(0f, 0f, -0.38f));

            // Nested SideMirrorSlot bolted flush onto solid painted door metal below the window beltline!
            Vector3 mirrorPos = new Vector3(isLeft ? -0.036f : 0.036f, 0.21f, -0.14f);
            CreateMountedSlot(doorGo.transform, isLeft ? "SideMirrorSlot_L" : "SideMirrorSlot_R",
                isLeft ? "Left Side Mirror" : "Right Side Mirror", VehiclePartType.SideMirror,
                mirrorPos, Quaternion.identity, new Vector3(0.22f, 0.24f, 0.16f), 0.36f,
                new Vector3(isLeft ? -0.22f : 0.22f, 0f, 0f), null, mirrorPrefab, isLeft);

            VehicleHingedPart hinge = doorGo.AddComponent<VehicleHingedPart>();
            hinge.Configure(isLeft ? "Driver Door" : "Passenger Door", HingedPanelKind.Door, Vector3.up, openAngle, new Vector3(0f, 0f, -0.50f), 18f, 3.2f);
            doorGo.AddComponent<DoorPart>().ConfigureDoor(type, displayName, 18f);
            doorGo.AddComponent<GrabbableProp>().Configure(displayName, 18f);

            VehiclePartSlot slot = slotGo.AddComponent<VehiclePartSlot>();
            slot.ConfigureSlot(displayName, type, slotGo.transform, null, 0.72f, new Vector3(isLeft ? -0.35f : 0.35f, 0f, 0f), doorGo.GetComponent<DoorPart>(), isLeft);
            return slot;
        }

        private static VehiclePartSlot CreateBedSideSlot(
            Transform parent, string slotName, string displayName,
            Vector3 hingePos, Vector3 axis, float openAngle,
            string meshPath, Vector3 colSize, Vector3 colCenter, Material mat)
        {
            GameObject slotGo = new GameObject(slotName);
            slotGo.transform.SetParent(parent, false);
            slotGo.transform.localPosition = hingePos;
            BoxCollider trig = slotGo.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.center = colCenter;
            trig.size = colSize + new Vector3(0.18f, 0.18f, 0.18f);

            GameObject sideGo = CreateMeshChild(slotName.Replace("Slot", ""), slotGo.transform, meshPath, Vector3.zero, Quaternion.identity, mat);
            BoxCollider col = sideGo.AddComponent<BoxCollider>();
            col.center = colCenter;
            col.size = colSize;

            VehicleHingedPart hinge = sideGo.AddComponent<VehicleHingedPart>();
            hinge.Configure(displayName, HingedPanelKind.Trunk, axis, openAngle, colCenter, 14f, 2.2f);
            sideGo.AddComponent<DoorPart>().ConfigureDoor(VehiclePartType.BedSide, displayName, 14f);
            sideGo.AddComponent<GrabbableProp>().Configure(displayName, 14f);

            VehiclePartSlot slot = slotGo.AddComponent<VehiclePartSlot>();
            slot.ConfigureSlot(displayName, VehiclePartType.BedSide, slotGo.transform, null, 0.85f, new Vector3(0f, 0.35f, 0f), sideGo.GetComponent<DoorPart>());
            return slot;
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

            // Permanent iron brake drum visible when wheel rim is removed!
            CreateMeshChild("BrakeDrum_Hub", spinPivot.transform, $"{ModularModelsDir}/BrakeDrum_Hub.obj",
                Vector3.zero, isLeft ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity, drumMat);

            // WheelHubSlot accepts any WheelRimPart!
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
                // Pre-orient left-side mirror arm & head so Edit Mode matches Play Mode OnAttachedToSlot!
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

        private static void UpgradeTrabantPrefab(PartPrefabSet parts, MatPalette m)
        {
            UpgradeExistingVehiclePrefab(
                TrabantPrefabPath,
                parts.RimTrabant, parts.TireTrabant, parts.HubcapTrabant,
                parts.HeadlightTrabant, parts.MirrorTrabant, parts.RadioTrabant, parts.SteeringTrabant,
                new Vector3(-0.58f, 0.44f, 1.74f), new Vector3(0.58f, 0.44f, 1.74f),
                new Vector3(-0.025f, 0.255f, -0.16f), new Vector3(0.025f, 0.255f, -0.16f),
                $"{ModularModelsDir}/Trabant601_DoorGlass_L.obj", $"{ModularModelsDir}/Trabant601_DoorGlass_R.obj",
                new Vector3(-0.064f, -0.40f, 0f), new Vector3(0.115f, 0.16f, -0.28f),
                new Vector3(-0.340f, 0.596f, 0.268f), 28f, new Vector3(0.04f, 0.518f, 0.44f),
                new Vector3(0.34f, 0.86f, -0.18f),
                new Vector3(0f, -0.04f, -0.08f), new Vector3(-0.26f, 0.54f, 0.40f), new Vector3(-0.55f, 0.50f, 0.41f),
                VehiclePartType.DoorLeft, m, false, false);
        }

        private static void UpgradeWartburgPrefab(PartPrefabSet parts, MatPalette m)
        {
            UpgradeExistingVehiclePrefab(
                WartburgPrefabPath,
                parts.RimWartburg, parts.TireWartburg, parts.HubcapWartburg,
                parts.HeadlightWartburg, parts.MirrorWartburg, parts.RadioWartburg, parts.SteeringWartburg,
                new Vector3(-0.58f, 0.29f, 2.01f), new Vector3(0.58f, 0.29f, 2.01f),
                new Vector3(0.010f, 0.23f, -0.16f), new Vector3(-0.010f, 0.23f, -0.16f),
                $"{ModularModelsDir}/Wartburg353_DoorGlass_L.obj", $"{ModularModelsDir}/Wartburg353_DoorGlass_R.obj",
                new Vector3(-0.075f, -0.455f, 0f), new Vector3(0.06f, 0.06f, -0.24f),
                new Vector3(-0.360f, 0.600f, 0.296f), 26f, new Vector3(0f, 0.48f, 0.48f),
                new Vector3(0.36f, 0.85f, -0.10f),
                new Vector3(0f, 0.00f, -0.02f), new Vector3(-0.20f, 0.56f, 0.44f), new Vector3(-0.54f, 0.56f, 0.44f),
                VehiclePartType.DoorLeft, m, false, true);
        }

        private static void UpgradeExistingVehiclePrefab(
            string prefabPath,
            GameObject rimPrefab, GameObject tirePrefab, GameObject hubcapPrefab,
            GameObject headlightPrefab, GameObject mirrorPrefab, GameObject radioPrefab, GameObject steeringPrefab,
            Vector3 hlPosL, Vector3 hlPosR,
            Vector3 mirrorOffsetL, Vector3 mirrorOffsetR,
            string doorGlassPathL, string doorGlassPathR, Vector3 glassOpenOffsetL, Vector3 crankOffset,
            Vector3 steeringPos, float steeringTiltDeg, Vector3 radioPos,
            Vector3 passAnchorPos,
            Vector3 handbrakePos, Vector3 ignPos, Vector3 hlSwitchPos,
            VehiclePartType unused, MatPalette m, bool addPhysicalHandbrake, bool isWartburg)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                ModularVehicle vehicle = root.GetComponent<ModularVehicle>();
                Transform body = root.transform.Find("BodyVisuals");
                if (vehicle == null || body == null) return;

                // Idempotency guard: remove previous ModularUpgrade container objects if re-running!
                Transform oldMod = body.Find("ModularUpgrades");
                if (oldMod != null) Object.DestroyImmediate(oldMod.gameObject);
                GameObject modRoot = new GameObject("ModularUpgrades");
                modRoot.transform.SetParent(body, false);

                var slotList = new List<VehiclePartSlot>();
                if (vehicle.EngineSlot != null) slotList.Add(vehicle.EngineSlot);

                // 1. Replace static wheel visuals with modular BrakeDrum + WheelHubSlot -> Rim -> (Tire + Hubcap)
                foreach (var w in vehicle.Wheels)
                {
                    if (w == null) continue;
                    Transform spin = w.transform.Find("SteerPivot/SpinPivot");
                    if (spin == null) continue;
                    for (int i = spin.childCount - 1; i >= 0; i--) Object.DestroyImmediate(spin.GetChild(i).gameObject);

                    CreateMeshChild("BrakeDrum_Hub", spin, $"{ModularModelsDir}/BrakeDrum_Hub.obj",
                        Vector3.zero, w.IsLeftSide ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity, m.IronDrum);

                    GameObject hubSlotGo = new GameObject("WheelHubSlot");
                    hubSlotGo.transform.SetParent(spin, false);
                    SphereCollider trig = hubSlotGo.AddComponent<SphereCollider>();
                    trig.isTrigger = true;
                    trig.radius = 0.34f;

                    GameObject rimInst = InstantiateNestedPrefab(rimPrefab, hubSlotGo.transform);
                    if (w.IsLeftSide) rimInst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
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
                    hubSlot.ConfigureSlot($"Wheel Hub ({w.name.Replace("Wheel_", "")})", VehiclePartType.WheelRim,
                        hubSlotGo.transform, null, 0.55f, new Vector3(w.IsLeftSide ? -0.35f : 0.35f, 0f, 0f), rimPart, w.IsLeftSide);
                    w.ConfigureHubSlot(hubSlot);
                    slotList.Add(hubSlot);
                }

                // 2. Hide static Headlights & static RealismDetails mirrors; mount modular headlights!
                Transform oldHl = body.Find("Headlights");
                if (oldHl != null) oldHl.gameObject.SetActive(false);
                Transform oldRealism = body.Find("RealismDetails");
                if (oldRealism != null)
                {
                    Transform smL = oldRealism.Find("SideMirror_L"); if (smL != null) Object.DestroyImmediate(smL.gameObject);
                    Transform smR = oldRealism.Find("SideMirror_R"); if (smR != null) Object.DestroyImmediate(smR.gameObject);
                }

                CreateMeshChild("SocketRing_L", modRoot.transform, $"{ModularModelsDir}/Headlight_SocketRing.obj", hlPosL, Quaternion.identity, m.DarkSteel);
                CreateMeshChild("SocketRing_R", modRoot.transform, $"{ModularModelsDir}/Headlight_SocketRing.obj", hlPosR, Quaternion.identity, m.DarkSteel);
                VehiclePartSlot hlSlotL = CreateMountedSlot(modRoot.transform, "HeadlightSlot_L", "Left Headlight", VehiclePartType.Headlight,
                    hlPosL, Quaternion.identity, new Vector3(0.24f, 0.24f, 0.16f), 0.38f, new Vector3(0f, 0f, 0.22f), null, headlightPrefab, true);
                VehiclePartSlot hlSlotR = CreateMountedSlot(modRoot.transform, "HeadlightSlot_R", "Right Headlight", VehiclePartType.Headlight,
                    hlPosR, Quaternion.identity, new Vector3(0.24f, 0.24f, 0.16f), 0.38f, new Vector3(0f, 0f, 0.22f), null, headlightPrefab, false);
                slotList.Add(hlSlotL);
                slotList.Add(hlSlotR);

                // Collect taillight renderers for emissive glow
                var tlList = new List<MeshRenderer>();
                foreach (var mr in body.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr.name == "Taillights" || mr.name == "TaillightsRed") tlList.Add(mr);
                }
                VehicleLightingController lighting = root.GetComponent<VehicleLightingController>() ?? root.AddComponent<VehicleLightingController>();
                lighting.Configure(new[] { hlSlotL, hlSlotR }, tlList.ToArray());

                // 3. Doors: wrap in DoorSlot_L/R + DoorPart + SideMirrorSlot + rotating Crank Window Handle + shaped rolling Glass!
                VehiclePartSlot doorSlotL = UpgradeDoor(body, "DoorLeft_Hinge", true, isWartburg, mirrorOffsetL, mirrorPrefab, doorGlassPathL, glassOpenOffsetL, crankOffset, m);
                VehiclePartSlot doorSlotR = UpgradeDoor(body, "DoorRight_Hinge", false, isWartburg, mirrorOffsetR, mirrorPrefab, doorGlassPathR, new Vector3(-glassOpenOffsetL.x, glassOpenOffsetL.y, glassOpenOffsetL.z), crankOffset, m);
                if (doorSlotL != null) slotList.Add(doorSlotL);
                if (doorSlotR != null) slotList.Add(doorSlotR);

                // 4. Replace static SteeringWheel with SteeringWheelSlot (positive X Euler tilts top forward to match column!)
                Transform oldSw = body.Find("SteeringWheel");
                if (oldSw != null) oldSw.gameObject.SetActive(false);
                VehiclePartSlot swSlot = CreateMountedSlot(modRoot.transform, "SteeringWheelSlot", "Steering Wheel", VehiclePartType.SteeringWheel,
                    steeringPos, Quaternion.Euler(steeringTiltDeg, 0f, 0f), new Vector3(0.38f, 0.38f, 0.12f), 0.40f, new Vector3(0f, 0f, -0.22f), null, steeringPrefab, false);
                slotList.Add(swSlot);

                // 5. RadioSlot
                VehiclePartSlot radioSlot = CreateMountedSlot(modRoot.transform, "RadioSlot", "Radio Bay", VehiclePartType.Radio,
                    radioPos, Quaternion.identity, new Vector3(0.22f, 0.08f, 0.18f), 0.34f, new Vector3(0f, 0f, -0.25f), null, radioPrefab, false);
                slotList.Add(radioSlot);

                // 6. PassengerSeatAnchor & SeatSpots
                Transform passAnchor = root.transform.Find("PassengerSeatAnchor") ?? CreateAnchor(root.transform, "PassengerSeatAnchor", passAnchorPos, Quaternion.identity);
                Transform drvSeat = body.Find("DriverSeat");
                if (drvSeat != null)
                {
                    if (drvSeat.GetComponent<Collider>() == null) { var bc = drvSeat.gameObject.AddComponent<BoxCollider>(); bc.center = new Vector3(0f, 0.25f, 0f); bc.size = new Vector3(0.46f, 0.48f, 0.46f); }
                    (drvSeat.GetComponent<VehicleSeatSpot>() ?? drvSeat.gameObject.AddComponent<VehicleSeatSpot>()).Configure(SeatRole.Driver, vehicle, vehicle.DriverSeatAnchor);
                }
                Transform passSeat = body.Find("PassengerSeat");
                if (passSeat != null)
                {
                    if (passSeat.GetComponent<Collider>() == null) { var bc = passSeat.gameObject.AddComponent<BoxCollider>(); bc.center = new Vector3(0f, 0.25f, 0f); bc.size = new Vector3(0.46f, 0.48f, 0.46f); }
                    (passSeat.GetComponent<VehicleSeatSpot>() ?? passSeat.gameObject.AddComponent<VehicleSeatSpot>()).Configure(SeatRole.Passenger, vehicle, passAnchor);
                }

                // 7. Interactive non-driving controls (Handbrake, Ignition, HeadlightSwitch, Horn, GearShifter)
                Transform hb = body.Find("Handbrake_Lever");
                if (hb == null && addPhysicalHandbrake)
                {
                    hb = CreateMeshChild("Handbrake_Lever", modRoot.transform, $"{BarkasModelsDir}/BarkasB1000_HandbrakeLever.obj", handbrakePos, Quaternion.identity, m.DarkSteel).transform;
                }
                if (hb != null)
                {
                    if (hb.GetComponent<Collider>() == null) { var bc = hb.gameObject.AddComponent<BoxCollider>(); bc.center = new Vector3(0f, 0.14f, 0.14f); bc.size = new Vector3(0.08f, 0.20f, 0.30f); }
                    (hb.GetComponent<VehicleInteractiveControl>() ?? hb.gameObject.AddComponent<VehicleInteractiveControl>()).ConfigureVehicleControl(VehicleControlKind.Handbrake, vehicle);
                    if (addPhysicalHandbrake && root.GetComponent<VehicleCockpitAnimator>() == null)
                    {
                        root.AddComponent<VehicleCockpitAnimator>().Configure(vehicle, null, null, null, null, null, hb);
                    }
                }

                Transform gs = body.Find("GearShifter_Column");
                if (gs != null)
                {
                    if (gs.GetComponent<Collider>() == null) { var bc = gs.gameObject.AddComponent<BoxCollider>(); bc.center = new Vector3(0.14f, 0.02f, -0.02f); bc.size = new Vector3(0.24f, 0.09f, 0.09f); }
                    (gs.GetComponent<VehicleInteractiveControl>() ?? gs.gameObject.AddComponent<VehicleInteractiveControl>()).ConfigureVehicleControl(VehicleControlKind.GearShiftUp, vehicle);
                }

                CreateDashSwitch(modRoot.transform, "IgnitionSwitch", ignPos, VehicleControlKind.Ignition, vehicle, m.Chrome);
                CreateDashSwitch(modRoot.transform, "HeadlightSwitch", hlSwitchPos, VehicleControlKind.HeadlightSwitch, vehicle, m.Amber);
                CreateDashSwitch(swSlot.MountPoint, "HornButton", new Vector3(0f, 0f, -0.036f), VehicleControlKind.Horn, vehicle, m.Trim, 0.06f, hideVisual: !isWartburg);

                // 8. Non-colliding dark rubber door-jamb weatherstrip seals, pillar bars, dash corner baffles & hood lip seals
                AddVehicleSeamSeals(modRoot.transform, isWartburg, m.DashBlack);

                vehicle.ConfigureReferences(vehicle.PhysicsConfig, vehicle.Drivetrain.Spec, vehicle.Wheels,
                    vehicle.DriverSeatAnchor, vehicle.ExitDoorAnchor, vehicle.ChaseCameraPivot,
                    vehicle.EngineSlot, slotList.ToArray(), vehicle.HoodPanel, vehicle.DisplayName, steeringTiltDeg);
                vehicle.ConfigureModularRefs(passAnchor, swSlot, lighting);

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static VehiclePartSlot UpgradeDoor(
            Transform body, string doorHingeName, bool isLeft, bool isWartburg, Vector3 mirrorOffset, GameObject mirrorPrefab,
            string glassPath, Vector3 glassOpenOffset, Vector3 crankOffset, MatPalette m)
        {
            string slotName = isLeft ? "DoorSlot_L" : "DoorSlot_R";
            Transform slotT = body.Find(slotName);
            Transform doorHinge = slotT != null ? slotT.Find(doorHingeName) : body.Find(doorHingeName);
            if (doorHinge == null) return null;

            if (slotT == null)
            {
                GameObject slotGo = new GameObject(slotName);
                slotGo.transform.SetParent(body, false);
                slotGo.transform.localPosition = doorHinge.localPosition;
                slotGo.transform.localRotation = doorHinge.localRotation;
                BoxCollider trig = slotGo.AddComponent<BoxCollider>();
                trig.isTrigger = true;
                trig.center = new Vector3(0f, 0.20f, -0.36f);
                trig.size = new Vector3(0.24f, 1.00f, 0.80f);

                doorHinge.SetParent(slotGo.transform, false);
                doorHinge.localPosition = Vector3.zero;
                doorHinge.localRotation = Quaternion.identity;
                slotT = slotGo.transform;
            }

            Transform oldM = doorHinge.Find(isLeft ? "SideMirrorSlot_L" : "SideMirrorSlot_R");
            if (oldM != null) Object.DestroyImmediate(oldM.gameObject);
            Transform oldW = doorHinge.Find("WindowAssembly");
            if (oldW != null) Object.DestroyImmediate(oldW.gameObject);

            // Side Mirror Slot
            CreateMountedSlot(doorHinge, isLeft ? "SideMirrorSlot_L" : "SideMirrorSlot_R",
                isLeft ? "Left Side Mirror" : "Right Side Mirror", VehiclePartType.SideMirror,
                mirrorOffset, Quaternion.identity, new Vector3(0.22f, 0.22f, 0.16f), 0.36f,
                new Vector3(isLeft ? -0.22f : 0.22f, 0f, 0f), null, mirrorPrefab, isLeft);

            // Rotating Crank Handle + Shaped Sculta Door Glass (ZERO physical collision on glass!)
            GameObject winRoot = new GameObject("WindowAssembly");
            winRoot.transform.SetParent(doorHinge, false);

            GameObject glassGo = CreateMeshChild("DoorGlass", winRoot.transform, glassPath,
                Vector3.zero, Quaternion.identity, m.Glass);
            // Intentionally NO collider on DoorGlass — window rolls purely via crank handle with zero collision!

            Vector3 crankLocal = new Vector3(isLeft ? crankOffset.x : -crankOffset.x, crankOffset.y, crankOffset.z);
            GameObject crankGo = CreateMeshChild("WindowCrank", winRoot.transform, $"{ModularModelsDir}/WindowCrank_Handle.obj",
                crankLocal, isLeft ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f), m.Chrome);
            SphereCollider crankCol = crankGo.AddComponent<SphereCollider>();
            crankCol.isTrigger = true;
            crankCol.radius = 0.085f;

            winRoot.AddComponent<VehicleWindowController>().Configure(
                isLeft ? "Left Crank Window" : "Right Crank Window",
                WindowMechanismMode.CrankVertical,
                glassGo.transform, crankGo.transform, glassOpenOffset, 1080f, Vector3.right);

            // Replace full-bounds non-complex door BoxCollider with compound frame colliders leaving the window open!
            ApplyCompoundDoorColliders(doorHinge, isLeft, isWartburg);

            VehiclePartType doorType = isLeft ? VehiclePartType.DoorLeft : VehiclePartType.DoorRight;
            string doorLabel = isLeft ? "Driver Door" : "Passenger Door";
            DoorPart dp = doorHinge.GetComponent<DoorPart>() ?? doorHinge.gameObject.AddComponent<DoorPart>();
            dp.ConfigureDoor(doorType, doorLabel, 17f);
            GrabbableProp gp = doorHinge.GetComponent<GrabbableProp>() ?? doorHinge.gameObject.AddComponent<GrabbableProp>();
            gp.Configure(doorLabel, 17f);

            VehiclePartSlot slot = slotT.GetComponent<VehiclePartSlot>() ?? slotT.gameObject.AddComponent<VehiclePartSlot>();
            slot.ConfigureSlot(doorLabel, doorType, slotT, null, 0.72f, new Vector3(isLeft ? -0.35f : 0.35f, 0f, 0f), dp, isLeft);
            return slot;
        }

        private static void ApplyCompoundDoorColliders(Transform doorHinge, bool isLeft, bool isWartburg)
        {
            string meshName = isLeft ? "DoorLeft_Mesh" : "DoorRight_Mesh";
            Transform doorMesh = doorHinge.Find(meshName);
            if (doorMesh != null)
            {
                foreach (var oldCol in doorMesh.GetComponents<BoxCollider>())
                {
                    Object.DestroyImmediate(oldCol);
                }
            }

            Transform oldFrame = doorHinge.Find("DoorFrameColliders");
            if (oldFrame != null)
            {
                Object.DestroyImmediate(oldFrame.gameObject);
            }

            GameObject frame = new GameObject("DoorFrameColliders");
            frame.transform.SetParent(doorHinge, false);
            float s = isLeft ? 1f : -1f;

            if (isWartburg)
            {
                AddFrameBox(frame.transform, "Col_LowerPanel",
                    new Vector3(s * 0.075f, -0.052f, -0.355f), Quaternion.identity, new Vector3(0.22f, 0.675f, 0.705f));
                AddFrameBox(frame.transform, "Col_RearPost",
                    new Vector3(s * 0.140f, 0.522f, -0.684f), Quaternion.identity, new Vector3(0.14f, 0.470f, 0.052f));
                AddFrameBox(frame.transform, "Col_TopHeader",
                    new Vector3(s * 0.200f, 0.741f, -0.506f), Quaternion.identity, new Vector3(0.095f, 0.038f, 0.408f));
                AddFrameBox(frame.transform, "Col_FrontPillar",
                    new Vector3(s * 0.140f, 0.515f, -0.185f),
                    Quaternion.LookRotation(new Vector3(s * 0.120f, 0.450f, -0.270f)),
                    new Vector3(0.065f, 0.065f, 0.540f));
            }
            else
            {
                // Trabant 601 door bounds relative to hinge (+/-0.74, 0.26, 0.56): Z=-0.80..0, Y=-0.32..+0.78
                AddFrameBox(frame.transform, "Col_LowerPanel",
                    new Vector3(s * 0.04f, -0.01f, -0.40f), Quaternion.identity, new Vector3(0.14f, 0.62f, 0.79f));
                AddFrameBox(frame.transform, "Col_RearPost",
                    new Vector3(s * 0.08f, 0.54f, -0.77f), Quaternion.identity, new Vector3(0.09f, 0.44f, 0.06f));
                AddFrameBox(frame.transform, "Col_TopHeader",
                    new Vector3(s * 0.11f, 0.74f, -0.52f), Quaternion.identity, new Vector3(0.09f, 0.04f, 0.50f));
                AddFrameBox(frame.transform, "Col_FrontPillar",
                    new Vector3(s * 0.08f, 0.53f, -0.15f),
                    Quaternion.LookRotation(new Vector3(s * 0.08f, 0.44f, -0.22f)),
                    new Vector3(0.065f, 0.065f, 0.50f));
            }
        }

        private static void AddFrameBox(Transform parent, string name, Vector3 localPos, Quaternion localRot, Vector3 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = size;
            bc.isTrigger = false;
        }

        private static void CreateDashSwitch(
            Transform parent, string name, Vector3 localPos, VehicleControlKind kind,
            ModularVehicle vehicle, Material mat, float scale = 0.032f, bool hideVisual = false)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(scale, 0.016f, scale);
            var mr = go.GetComponent<Renderer>();
            mr.sharedMaterial = mat;
            if (hideVisual) mr.enabled = false;
            go.AddComponent<VehicleInteractiveControl>().ConfigureVehicleControl(kind, vehicle);
        }

        private static VehicleFuelSystem BuildFuelPort(
            GameObject vehicleRoot, Transform bodyParent, string tankName, float capL, float gasL, float oilL,
            Vector3 portPos, Vector3 portEuler, Material matPaint, Material matTrim, Material matChrome)
        {
            FluidContainer tank = vehicleRoot.AddComponent<FluidContainer>();
            tank.Configure(tankName, capL, gasL, 0f, oilL, 0f, 1.5f);

            GameObject portGo = new GameObject("FuelPort");
            portGo.transform.SetParent(bodyParent, false);
            portGo.transform.localPosition = portPos;
            portGo.transform.localRotation = Quaternion.Euler(portEuler);
            portGo.AddComponent<SphereCollider>().isTrigger = true;
            portGo.GetComponent<SphereCollider>().radius = 0.24f;
            Transform neck = CreateAnchor(portGo.transform, "FillerNeckAnchor", new Vector3(0f, 0f, 0.01f), Quaternion.identity);

            GameObject flapPivot = new GameObject("FuelFlap_Pivot");
            flapPivot.transform.SetParent(portGo.transform, false);
            flapPivot.transform.localPosition = new Vector3(-0.08f, 0f, 0.018f);
            GameObject flapMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            flapMesh.name = "FuelFlap_Mesh";
            flapMesh.transform.SetParent(flapPivot.transform, false);
            flapMesh.transform.localPosition = new Vector3(0.08f, 0f, 0f);
            flapMesh.transform.localScale = new Vector3(0.16f, 0.14f, 0.016f);
            flapMesh.GetComponent<Renderer>().sharedMaterial = matPaint;

            GameObject capGo = CreateMeshChild("FuelCap_Mesh", portGo.transform, $"{PropsModelsDir}/Prop_FuelCap.obj",
                new Vector3(0f, 0f, -0.018f), Quaternion.identity, matTrim);
            capGo.AddComponent<SphereCollider>().radius = 0.055f;

            FuelCapController capCtrl = portGo.AddComponent<FuelCapController>();
            capCtrl.Configure(tank, flapPivot.transform, flapMesh.GetComponent<Collider>(), capGo.transform, capGo.GetComponent<Collider>(), neck, Vector3.up, -100f);

            VehicleFuelSystem fs = vehicleRoot.AddComponent<VehicleFuelSystem>();
            fs.Configure(tank, capCtrl, null);
            return fs;
        }

        private static void BuildSimpleGaugeCluster(
            Transform parent, ModularVehicle vehicle, VehicleFuelSystem fuelSys,
            Vector3 localPos, float maxKmh, MatPalette m)
        {
            GameObject clusterGo = new GameObject("DashboardGaugeCluster");
            clusterGo.transform.SetParent(parent, false);
            clusterGo.transform.localPosition = localPos;

            // Dark backing plate matching Wartburg 353 gauge cluster quality!
            GameObject backing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            backing.name = "BackingPlate";
            backing.transform.SetParent(clusterGo.transform, false);
            backing.transform.localPosition = new Vector3(0f, 0f, 0.014f);
            backing.transform.localScale = new Vector3(0.39f, 0.115f, 0.016f);
            backing.GetComponent<Renderer>().sharedMaterial = m.Trim;
            Object.DestroyImmediate(backing.GetComponent<Collider>());

            Transform sp = CreateDialNeedle(clusterGo.transform, "Speedo", new Vector3(0f, 0.002f, 0f), 0.095f, m.Speedo120, m.Chrome, m.NeedleOrange);
            Transform fu = CreateDialNeedle(clusterGo.transform, "Fuel", new Vector3(-0.118f, -0.004f, 0f), 0.064f, m.FuelDial, m.Chrome, m.NeedleOrange);
            Transform rp = CreateDialNeedle(clusterGo.transform, "Rpm", new Vector3(0.118f, -0.004f, 0f), 0.064f, m.RpmDial, m.Chrome, m.NeedleOrange);

            MeshRenderer lFuel = CreateLamp(clusterGo.transform, "Lamp_Fuel", new Vector3(-0.08f, -0.044f, 0.002f), m.Trim);
            MeshRenderer lMix = CreateLamp(clusterGo.transform, "Lamp_Mix", new Vector3(-0.04f, -0.044f, 0.002f), m.Trim);
            MeshRenderer lIgn = CreateLamp(clusterGo.transform, "Lamp_Ign", new Vector3(0f, -0.044f, 0.002f), m.Trim);
            MeshRenderer lLow = CreateLamp(clusterGo.transform, "Lamp_LowBeam", new Vector3(0.04f, -0.044f, 0.002f), m.Trim);
            MeshRenderer lHigh = CreateLamp(clusterGo.transform, "Lamp_HighBeam", new Vector3(0.08f, -0.044f, 0.002f), m.Trim);

            DashboardGaugeCluster gc = clusterGo.AddComponent<DashboardGaugeCluster>();
            gc.Configure(vehicle, fuelSys, sp, fu, rp, maxKmh, lFuel, lMix, lIgn);
            gc.ConfigureLightLamps(lLow, lHigh);
        }

        private static Transform CreateDialNeedle(Transform parent, string name, Vector3 pos, float dia, Material faceMat, Material chromeMat, Material needleMat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;

            // Chrome ring bezel.
            GameObject bezel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bezel.name = "Bezel";
            bezel.transform.SetParent(go.transform, false);
            bezel.transform.localPosition = new Vector3(0f, 0f, 0.004f);
            bezel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            bezel.transform.localScale = new Vector3(dia + 0.008f, 0.005f, diameterClamp(dia + 0.008f));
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

        private static float diameterClamp(float v) => v;

        private static MeshRenderer CreateLamp(Transform parent, string name, Vector3 pos, Material baseMat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = Vector3.one * 0.013f;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = baseMat;
            return mr;
        }

        private static void UpdateTestTrackScene(GameObject barkasPrefab, PartPrefabSet parts, MatPalette m)
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // Replace old Barkas instance idempotently
            GameObject oldBarkas = GameObject.Find("BarkasB1000_Truck");
            if (oldBarkas != null) Object.DestroyImmediate(oldBarkas);

            GameObject barkas = (GameObject)PrefabUtility.InstantiatePrefab(barkasPrefab, scene);
            barkas.name = "BarkasB1000_Truck";
            barkas.transform.SetPositionAndRotation(new Vector3(0f, 0.44f, -11.6f), Quaternion.identity);

            // Garage Light + Interactive Wall Switch + Swinging Wooden Door!
            GameObject garage = GameObject.Find("StarterGarage");
            if (garage != null)
            {
                Transform oldExtras = garage.transform.Find("GarageInteractiveExtras");
                if (oldExtras != null) Object.DestroyImmediate(oldExtras.gameObject);
                GameObject extras = new GameObject("GarageInteractiveExtras");
                extras.transform.SetParent(garage.transform, false);

                GameObject lampBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                lampBar.name = "GarageFluorescentBar";
                lampBar.transform.SetParent(extras.transform, false);
                lampBar.transform.localPosition = new Vector3(0f, 3.88f, 0.8f);
                lampBar.transform.localScale = new Vector3(2.2f, 0.08f, 0.16f);
                Material lampMat = GetOrCreateEmissiveMat("M_GarageFluorescent", Color.white, new Color(1.0f, 0.96f, 0.88f) * 2.2f);
                lampBar.GetComponent<Renderer>().sharedMaterial = lampMat;
                Object.DestroyImmediate(lampBar.GetComponent<Collider>());

                GameObject lightGo = new GameObject("GarageCeilingLight");
                lightGo.transform.SetParent(extras.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 3.65f, 0.8f);
                Light gl = lightGo.AddComponent<Light>();
                gl.type = LightType.Point;
                gl.range = 16f;
                gl.intensity = 14f;
                gl.color = new Color(1.0f, 0.95f, 0.86f);

                GameObject sw = CreateMeshChild("GarageLightSwitch", extras.transform, $"{ModularModelsDir}/Garage_LightSwitch.obj",
                    new Vector3(-4.06f, 1.38f, 3.2f), Quaternion.Euler(0f, -90f, 0f), m.SwitchWhite);
                sw.AddComponent<BoxCollider>().size = new Vector3(0.14f, 0.20f, 0.08f);
                sw.AddComponent<VehicleInteractiveControl>().ConfigureGarageLightSwitch(new[] { gl }, lampBar.GetComponent<MeshRenderer>());

                GameObject door = CreateMeshChild("GarageSwingDoor", extras.transform, $"{ModularModelsDir}/Garage_SwingDoor.obj",
                    new Vector3(4.06f, 0.08f, 2.0f), Quaternion.Euler(0f, 90f, 0f), m.BarkasWood);
                BoxCollider dCol = door.AddComponent<BoxCollider>();
                dCol.center = new Vector3(0.48f, 1.04f, 0f);
                dCol.size = new Vector3(0.96f, 2.08f, 0.08f);
                door.AddComponent<VehicleHingedPart>().Configure("Garage Door", HingedPanelKind.Door, Vector3.up, -95f, new Vector3(0.48f, 1.04f, 0f), 22f, 3.5f);
            }

            // Spawn a fresh Spare Parts Showcase inside StarterGarage + a Worn Spare Tire in the Barkas flatbed!
            GameObject oldSpares = GameObject.Find("ModularSpareParts");
            if (oldSpares != null) Object.DestroyImmediate(oldSpares);
            GameObject spares = new GameObject("ModularSpareParts");

            // Worn spare tire inside Barkas flatbed (wear01 = 0.78!)
            GameObject bedTire = SpawnLoosePart(parts.TireBarkas, spares.transform, new Vector3(-0.35f, 1.08f, -12.6f), Quaternion.Euler(0f, 0f, 90f), "SpareWornTire_Barkas");
            if (bedTire.TryGetComponent<WheelTirePart>(out var bt)) bt.SetWear(0.78f);

            // Loose cross-swap parts neatly arranged along left side of StarterGarage (for instant testing!)
            SpawnLoosePart(parts.MirrorWartburg, spares.transform, new Vector3(-3.3f, 0.85f, -12.8f), Quaternion.identity, "Spare_SideMirror_Wartburg");
            SpawnLoosePart(parts.MirrorTrabant, spares.transform, new Vector3(-3.3f, 0.85f, -12.2f), Quaternion.identity, "Spare_SideMirror_Trabant");
            SpawnLoosePart(parts.HeadlightWartburg, spares.transform, new Vector3(-3.3f, 0.85f, -11.5f), Quaternion.identity, "Spare_Headlight_Wartburg");
            SpawnLoosePart(parts.HeadlightTrabant, spares.transform, new Vector3(-3.3f, 0.85f, -10.9f), Quaternion.identity, "Spare_Headlight_Trabant");
            SpawnLoosePart(parts.RadioWartburg, spares.transform, new Vector3(-3.3f, 0.85f, -10.3f), Quaternion.identity, "Spare_Radio_Wartburg");
            SpawnLoosePart(parts.RimWartburg, spares.transform, new Vector3(3.0f, 0.45f, -12.8f), Quaternion.Euler(0f, 0f, 90f), "Spare_Rim_Wartburg");
            GameObject spareTrabantTire = SpawnLoosePart(parts.TireTrabant, spares.transform, new Vector3(3.0f, 0.45f, -13.6f), Quaternion.Euler(0f, 0f, 90f), "Spare_Tire_Trabant");
            if (spareTrabantTire.TryGetComponent<WheelTirePart>(out var vt)) vt.SetWear(0.15f);
            SpawnLoosePart(parts.HubcapBarkas, spares.transform, new Vector3(3.0f, 0.25f, -10.5f), Quaternion.identity, "Spare_Hubcap_Barkas");

            // Ensure EngineSwapWorkbench tabletop & legs have exact non-trigger collision bounds!
            GameObject bench = GameObject.Find("EngineSwapWorkbench");
            if (bench != null)
            {
                Transform top = bench.transform.Find("TableTop");
                if (top != null)
                {
                    BoxCollider tbc = top.GetComponent<BoxCollider>() ?? top.gameObject.AddComponent<BoxCollider>();
                    if (top.TryGetComponent<MeshFilter>(out var tmf) && tmf.sharedMesh != null)
                    {
                        tbc.center = tmf.sharedMesh.bounds.center;
                        tbc.size = tmf.sharedMesh.bounds.size;
                    }
                    else
                    {
                        tbc.center = Vector3.zero;
                        tbc.size = new Vector3(1.0f, 0.08f, 3.2f);
                    }
                    tbc.isTrigger = false;
                    tbc.enabled = true;
                    EditorUtility.SetDirty(tbc);
                }
                foreach (BoxCollider bc in bench.GetComponentsInChildren<BoxCollider>(true))
                {
                    bc.isTrigger = false;
                    bc.enabled = true;
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static GameObject SpawnLoosePart(GameObject prefab, Transform parent, Vector3 worldPos, Quaternion worldRot, string name)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.SetPositionAndRotation(worldPos, worldRot);
            return go;
        }

        private static GameObject SaveSteeringFbxPrefab(
            string fileName, string displayName, float mass, float rimRadius,
            string fbxPath, Dictionary<string, Material> matMap, Material fallbackMat, float rimLocalZ = 0f)
        {
            GameObject root = new GameObject(fileName);
            CreateFbxChild("WheelMesh", root.transform, fbxPath, Vector3.zero, Quaternion.identity, matMap, fallbackMat);
            BoxCollider col = root.AddComponent<BoxCollider>();
            col.size = new Vector3(rimRadius * 2f, rimRadius * 2f, 0.06f);

            SteeringWheelPart swp = root.AddComponent<SteeringWheelPart>();
            swp.ConfigureSteeringWheel(displayName, mass, rimRadius, rimLocalZ);

            root.AddComponent<Rigidbody>().mass = mass;
            root.AddComponent<GrabbableProp>().Configure(displayName, mass);

            string path = $"{PartsPrefabsDir}/{fileName}.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject CreateFbxChild(
            string name, Transform parent, string fbxAssetPath, Vector3 localPos, Quaternion localRot,
            Dictionary<string, Material> matMap, Material fallbackMat)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxAssetPath);
            MeshFilter srcMf = asset != null ? asset.GetComponentInChildren<MeshFilter>(true) : null;
            MeshRenderer srcMr = asset != null ? asset.GetComponentInChildren<MeshRenderer>(true) : null;

            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;

            if (srcMf == null || srcMf.sharedMesh == null)
            {
                Debug.LogWarning($"[RoadTripModularBuilder] Missing FBX mesh at '{fbxAssetPath}'");
                return go;
            }

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = srcMf.sharedMesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();

            Material[] srcMats = srcMr != null ? srcMr.sharedMaterials : new Material[0];
            Material[] mapped = new Material[Mathf.Max(1, mf.sharedMesh.subMeshCount)];
            for (int i = 0; i < mapped.Length; i++)
            {
                string slotName = (i < srcMats.Length && srcMats[i] != null) ? srcMats[i].name : string.Empty;
                Material resolved = fallbackMat;
                if (!string.IsNullOrEmpty(slotName) && matMap != null)
                {
                    if (matMap.TryGetValue(slotName, out Material exact))
                    {
                        resolved = exact;
                    }
                    else
                    {
                        foreach (var kv in matMap)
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

        private static GameObject CreateMeshChild(string name, Transform parent, string assetPath, Vector3 localPos, Quaternion localRot, Material mat)
        {
            Mesh mesh = null;
            Object[] subs = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < subs.Length; i++)
            {
                if (subs[i] is Mesh found) { mesh = found; break; }
            }

            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;

            if (mesh != null)
            {
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
            else
            {
                Debug.LogWarning($"[RoadTripModularBuilder] Missing mesh at '{assetPath}'");
            }
            return go;
        }

        private static Collider CreateSubTriggerBox(string name, Transform parent, Vector3 localPos, Vector3 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = size;
            return bc;
        }

        private static BoxCollider AddBoxCollider(GameObject target, Vector3 center, Vector3 size)
        {
            BoxCollider c = target.AddComponent<BoxCollider>();
            c.center = center;
            c.size = size;
            return c;
        }

        private static void CreateSealStrip(Transform parent, string name, Vector3 start, Vector3 end, Vector3 thickness, Material mat)
        {
            Vector3 mid = (start + end) * 0.5f;
            Vector3 span = end - start;
            float len = span.magnitude;
            if (len < 0.001f) return;

            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = mid;
            go.transform.localRotation = Quaternion.LookRotation(span / len, Vector3.up);
            go.transform.localScale = new Vector3(thickness.x, thickness.y, len);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static void CreateSealBox(Transform parent, string name, Vector3 center, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = size;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static void AddVehicleSeamSeals(Transform modRoot, bool isWartburg, Material matRubber)
        {
            // Disabled: primitive box weatherstrips protruded through the sculpted Sculta A-pillar/roof seams.
            return;
#pragma warning disable CS0162
            GameObject root = new GameObject("SeamWeatherstrips");
            root.transform.SetParent(modRoot, false);

            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? "L" : "R";
                float s = side;

                if (isWartburg)
                {
                    // Wartburg 353 door portal: Z=-0.015..0.700, Y=-0.09..1.06 (kept strictly inboard of outer skin!)
                    CreateSealStrip(root.transform, $"Seal_FrontLower_{tag}",
                        new Vector3(s * 0.720f, -0.07f, 0.698f), new Vector3(s * 0.690f, 0.56f, 0.692f),
                        new Vector3(0.026f, 0.028f, 1f), matRubber);
                    CreateSealStrip(root.transform, $"Seal_APillar_{tag}",
                        new Vector3(s * 0.695f, 0.56f, 0.678f), new Vector3(s * 0.595f, 1.050f, 0.398f),
                        new Vector3(0.034f, 0.034f, 1f), matRubber);
                    CreateSealStrip(root.transform, $"Seal_BPillar_{tag}",
                        new Vector3(s * 0.725f, -0.07f, -0.012f), new Vector3(s * 0.600f, 1.050f, -0.012f),
                        new Vector3(0.026f, 0.026f, 1f), matRubber);
                    CreateSealStrip(root.transform, $"Seal_RoofRail_{tag}",
                        new Vector3(s * 0.596f, 1.046f, -0.012f), new Vector3(s * 0.596f, 1.046f, 0.398f),
                        new Vector3(0.028f, 0.026f, 1f), matRubber);
                    CreateSealStrip(root.transform, $"Seal_Sill_{tag}",
                        new Vector3(s * 0.715f, -0.082f, -0.012f), new Vector3(s * 0.715f, -0.082f, 0.698f),
                        new Vector3(0.028f, 0.022f, 1f), matRubber);
                    CreateSealBox(root.transform, $"Seal_DashCorner_{tag}",
                        new Vector3(s * 0.655f, 0.48f, 0.56f), new Vector3(0.08f, 0.22f, 0.24f), matRubber);
                }
                else
                {
                    // Trabant 601 door portal: Z=-0.240..0.560, Y=-0.06..1.045 (kept strictly inboard of outer skin ±0.74!)
                    CreateSealStrip(root.transform, $"Seal_FrontLower_{tag}",
                        new Vector3(s * 0.675f, -0.05f, 0.556f), new Vector3(s * 0.655f, 0.56f, 0.554f),
                        new Vector3(0.024f, 0.026f, 1f), matRubber);
                    CreateSealStrip(root.transform, $"Seal_APillar_{tag}",
                        new Vector3(s * 0.650f, 0.56f, 0.542f), new Vector3(s * 0.578f, 1.035f, 0.338f),
                        new Vector3(0.036f, 0.034f, 1f), matRubber);
                    CreateSealStrip(root.transform, $"Seal_BPillar_{tag}",
                        new Vector3(s * 0.675f, -0.05f, -0.238f), new Vector3(s * 0.582f, 1.035f, -0.238f),
                        new Vector3(0.024f, 0.024f, 1f), matRubber);
                    CreateSealStrip(root.transform, $"Seal_RoofRail_{tag}",
                        new Vector3(s * 0.582f, 1.030f, -0.238f), new Vector3(s * 0.582f, 1.030f, 0.338f),
                        new Vector3(0.028f, 0.026f, 1f), matRubber);
                    CreateSealStrip(root.transform, $"Seal_Sill_{tag}",
                        new Vector3(s * 0.672f, -0.052f, -0.238f), new Vector3(s * 0.672f, -0.052f, 0.556f),
                        new Vector3(0.026f, 0.020f, 1f), matRubber);
                    // Close the gap between InteriorCabin dash (±0.637) and inner door jamb (±0.670) without poking through outer skin (±0.755).
                    CreateSealBox(root.transform, $"Seal_DashCorner_{tag}",
                        new Vector3(s * 0.625f, 0.47f, 0.49f), new Vector3(0.09f, 0.20f, 0.26f), matRubber);
                    // Under-hood side fender lip baffles seated tucked beneath hood seam.
                    CreateSealBox(root.transform, $"Seal_HoodFenderLip_{tag}",
                        new Vector3(s * 0.520f, 0.505f, 1.15f), new Vector3(0.030f, 0.045f, 1.00f), matRubber);
                }
            }

            if (!isWartburg)
            {
                // Under-hood rear cowl lip baffle on Trabant 601 (tucked under hood plane).
                CreateSealBox(root.transform, "Seal_HoodCowlLip",
                    new Vector3(0f, 0.515f, 0.642f), new Vector3(1.04f, 0.045f, 0.030f), matRubber);
            }
        }

        private static void AddBarkasSeamSeals(Transform parent, Material matRubber)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? "L" : "R";
                float s = side;
                // Barkas B1000 cab door portal: Z=0.720..1.780, Y=-0.015..1.400 (kept strictly inboard of outer skin ±0.90!)
                CreateSealStrip(parent, $"Seal_Front_{tag}",
                    new Vector3(s * 0.840f, -0.010f, 1.776f), new Vector3(s * 0.840f, 0.86f, 1.776f),
                    new Vector3(0.026f, 0.028f, 1f), matRubber);
                CreateSealStrip(parent, $"Seal_APillar_{tag}",
                    new Vector3(s * 0.840f, 0.86f, 1.776f), new Vector3(s * 0.760f, 1.390f, 1.660f),
                    new Vector3(0.030f, 0.032f, 1f), matRubber);
                CreateSealStrip(parent, $"Seal_Rear_{tag}",
                    new Vector3(s * 0.840f, -0.010f, 0.722f), new Vector3(s * 0.765f, 1.390f, 0.722f),
                    new Vector3(0.026f, 0.026f, 1f), matRubber);
                CreateSealStrip(parent, $"Seal_RoofRail_{tag}",
                    new Vector3(s * 0.765f, 1.390f, 0.722f), new Vector3(s * 0.765f, 1.390f, 1.660f),
                    new Vector3(0.028f, 0.024f, 1f), matRubber);
            }
        }

        private static Transform CreateAnchor(Transform parent, string name, Vector3 pos, Quaternion rot)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            return go.transform;
        }
    }
}
