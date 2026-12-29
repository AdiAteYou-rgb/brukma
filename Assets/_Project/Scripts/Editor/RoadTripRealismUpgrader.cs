using System.Collections.Generic;
using System.IO;
using RoadTrip.Core;
using RoadTrip.Interaction;
using RoadTrip.Vehicle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace RoadTrip.Editor
{
    /// <summary>
    /// Idempotent visual realism upgrader implementing all 16 graphics techniques from the
    /// Prompting Atlas Reel in place on TestTrack.unity, Volks601_Prototype.prefab, all 4 Engine
    /// prefabs, loose props, player hands, and URP assets — preserving all physics, colliders,
    /// hinged panels, engine-swapping, floating origin, and audio wiring.
    /// </summary>
    public static class RoadTripRealismUpgrader
    {
        private const string MaterialsDir = "Assets/_Project/Materials";
        private const string SettingsDir = "Assets/_Project/Settings";
        private const string VehiclePrefabPath = "Assets/_Project/Prefabs/Vehicles/Volks601_Prototype.prefab";
        private const string EnginePrefabsDir = "Assets/_Project/Prefabs/Engines";
        private const string VolksModelsDir = "Assets/_Project/Art/Models/Vehicles/Volks601";
        private const string EnginesModelsDir = "Assets/_Project/Art/Models/Engines";
        private const string PropsModelsDir = "Assets/_Project/Art/Models/Props";
        private const string ScenePath = "Assets/_Project/Scenes/TestTrack.unity";
        private const string VolumeProfilePath = SettingsDir + "/TestTrackVolumeProfile.asset";
        private const string PC_RPAssetPath = "Assets/Settings/PC_RPAsset.asset";
        private const string PC_RendererPath = "Assets/Settings/PC_Renderer.asset";

        private static readonly Color HexSandBounce = new Color(0.55f, 0.43f, 0.30f);
        private static readonly Color HexRustWear = new Color(0.54f, 0.34f, 0.22f);
        private static readonly Color HexGrime = new Color(0.14f, 0.11f, 0.08f);
        private static readonly Color HexDust = new Color(0.72f, 0.58f, 0.40f);
        private static readonly Color HexSun = new Color(1.00f, 0.91f, 0.78f);

        [MenuItem("Tools/RoadTrip/Apply Realism Visual Upgrade")]
        public static void ApplyRealismUpgrade()
        {
            if (!Directory.Exists(SettingsDir))
            {
                Directory.CreateDirectory(SettingsDir);
            }

            // 1. Procedural textures (reuse already-generated maps on re-runs for fast iteration).
            var tex = RoadTripProceduralTextures.GenerateAll(forceOverwrite: false);

            // 2. Bake refined OBJ meshes (UVs + smooth normals + vertex Curvature/AO/Dust) & procedural assets.
            var refinedMeshes = BakeAllMeshes();

            // 3. Upgrade existing materials & create new PBR/foliage/water/sky/volumetric materials.
            var mats = BuildAndUpgradeMaterials(tex);

            // 4. Upgrade all 4 engine prefabs & Volks601_Prototype prefab in place (preserving audio/physics).
            UpgradeEnginePrefabs(refinedMeshes);
            UpgradeVehiclePrefab(refinedMeshes, mats);

            // 5. Upgrade URP PC Asset (4096 soft shadows, 140m distance, 4 cascades) & Renderer SSAO.
            UpgradeUrpAssets();

            // 6. Upgrade active TestTrack scene idempotently.
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != ScenePath)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            UpgradeSceneLightingAndSky(mats.Sky);
            UpgradeCameraAndVolume();
            UpgradeWorldGeometry(scene, refinedMeshes, mats, tex);
            UpgradeScenePropsAndHands(refinedMeshes, mats);
            SetupReflectionProbes(scene);

            DynamicGI.UpdateEnvironment();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[RoadTripRealismUpgrader] Applied full 16-technique realism upgrade to TestTrack.unity, Volks601_Prototype, 4 Engine prefabs, props, hands, and URP settings.");
        }

        private sealed class RefinedMeshSet
        {
            public Dictionary<string, Mesh> Obj = new Dictionary<string, Mesh>();
            public Mesh Terrain;
            public Mesh[] Boulders;
            public Mesh[] Trees;
            public Mesh[] Ferns;
            public Mesh CarSeat;
            public Mesh Radiator;
            public Mesh WorkbenchTop;
            public Mesh SideMirror;
            public Mesh ExhaustPipe;
            public Mesh WiperBlade;
            public Mesh LicensePlate;
            public Mesh GaugeCluster;
            public Mesh ShaftCone;
        }

        private static RefinedMeshSet BakeAllMeshes()
        {
            var set = new RefinedMeshSet();

            string[] volksParts =
            {
                "Volks601_ChassisShell", "Volks601_DoorLeft", "Volks601_DoorRight",
                "Volks601_Hood", "Volks601_TrunkLid", "Volks601_Bumper",
                "Volks601_Grille", "Volks601_Headlights", "Volks601_Taillights",
                "Volks601_Glass", "Volks601_Dashboard", "Volks601_SteeringWheel",
                "Volks601_WheelRim", "Volks601_WheelTire"
            };
            foreach (var p in volksParts)
            {
                float crease = (p.Contains("Tire") || p.Contains("Rim") || p.Contains("Steering") || p.Contains("Headlights")) ? 58f : 42f;
                set.Obj[p] = MeshDetailBaker.RefineObjMesh($"{VolksModelsDir}/{p}.obj", $"{p}_Refined", crease);
            }

            string[] engineParts =
            {
                "Engine_Volks601_2Stroke", "Engine_Golf1800_I4",
                "Engine_Fury5700_V8", "Engine_Ikarus10300_Diesel"
            };
            foreach (var e in engineParts)
            {
                set.Obj[e] = MeshDetailBaker.RefineObjMesh($"{EnginesModelsDir}/{e}.obj", $"{e}_Refined", 40f);
            }

            string[] propParts = { "Prop_Jerrycan", "Prop_SupplyCrate" };
            foreach (var pr in propParts)
            {
                set.Obj[pr] = MeshDetailBaker.RefineObjMesh($"{PropsModelsDir}/{pr}.obj", $"{pr}_Refined", 38f);
            }

            set.Terrain = MeshDetailBaker.BakeDisplacedDesertTerrain();
            set.Boulders = new[]
            {
                MeshDetailBaker.BakeDisplacedBoulder(0),
                MeshDetailBaker.BakeDisplacedBoulder(1),
                MeshDetailBaker.BakeDisplacedBoulder(2)
            };
            set.Trees = new[]
            {
                MeshDetailBaker.BakeFractalDesertTree(0),
                MeshDetailBaker.BakeFractalDesertTree(1),
                MeshDetailBaker.BakeFractalDesertTree(2)
            };
            set.Ferns = new[]
            {
                MeshDetailBaker.BakeDesertFernCluster(0),
                MeshDetailBaker.BakeDesertFernCluster(1)
            };

            set.CarSeat = MeshDetailBaker.BakeSculptedCarSeat();
            set.Radiator = MeshDetailBaker.BakeDetailedRadiator();
            set.WorkbenchTop = MeshDetailBaker.BakeBeveledWorkbenchTop();
            set.SideMirror = MeshDetailBaker.BakeCarDetailMesh("SideMirror");
            set.ExhaustPipe = MeshDetailBaker.BakeCarDetailMesh("ExhaustPipe");
            set.WiperBlade = MeshDetailBaker.BakeCarDetailMesh("WiperBlade");
            set.LicensePlate = MeshDetailBaker.BakeCarDetailMesh("LicensePlate");
            set.GaugeCluster = MeshDetailBaker.BakeCarDetailMesh("GaugeCluster");
            set.ShaftCone = MeshDetailBaker.BakeVolumetricShaftCone();

            return set;
        }

        private sealed class MaterialSet
        {
            public Material Paint, Trim, Chrome, Rubber, Hubcap, Glass, Headlight, Taillight, Interior;
            public Material Asphalt, RoadLine, Mud, Concrete, Brick, PropRed, Crate, MarkerPost;
            public Material EngineAlu, EngineSteel, EngineV8Red, EngineDieselOlive, WorkbenchWood;
            public Material TerrainSplat, Water, FoliageCanopy, FoliageFern, TreeBark, SandstoneRock;
            public Material RadiatorCore, Sunbeam, Sky, DustParticle, SleeveRed, HandSkin, GarageLampEmissive;
            public Material LicensePlate, GaugeFace;
        }

        private static MaterialSet BuildAndUpgradeMaterials(RoadTripProceduralTextures.TextureSet t)
        {
            var m = new MaterialSet();
            Shader sPbr = Shader.Find("RoadTrip/URP_WeatheredPBR");
            Shader sSplat = Shader.Find("RoadTrip/URP_DesertSplat");
            Shader sFoliage = Shader.Find("RoadTrip/URP_FoliageSSS");
            Shader sWater = Shader.Find("RoadTrip/URP_WaterFlowReflection");
            Shader sGlass = Shader.Find("RoadTrip/URP_AutomotiveGlass");
            Shader sShaft = Shader.Find("RoadTrip/URP_VolumetricShaft");
            Shader sSky = Shader.Find("RoadTrip/ProceduralDesertSky");

            // Hero car materials.
            m.Paint = ConfigurePBR("M_VolksPaint", sPbr, new Color(0.42f, 0.56f, 0.65f),
                t.CarPaintA, t.CarPaintN, t.CarPaintR, t.TurbulenceRGBA,
                metallic: 0.14f, smoothness: 0.68f, bump: 0.28f,
                triplanar: true, worldSpace: false, scale: 1.0f,
                wearCol: HexRustWear, wearStr: 0.34f, wearThresh: 0.45f, wearMet: 0.12f, wearSmooth: 0.22f,
                grimeStr: 0.62f, dirtStr: 0.30f, dirtH: 0.90f, clearCoat: 0.55f, clearSmooth: 0.78f);

            m.Trim = ConfigurePBR("M_TrimDark", sPbr, new Color(0.20f, 0.21f, 0.23f),
                t.CarPaintA, t.CarPaintN, t.CarPaintR, t.TurbulenceRGBA,
                0.22f, 0.34f, 0.35f, true, false, 2.0f,
                new Color(0.38f, 0.39f, 0.41f), 0.32f, 0.46f, 0.45f, 0.45f, 0.62f, 0.22f, 0.9f);

            m.Chrome = ConfigurePBR("M_Chrome", sPbr, new Color(0.82f, 0.85f, 0.87f),
                t.CastMetalA, t.CastMetalN, t.CastMetalR, t.TurbulenceRGBA,
                0.92f, 0.86f, 0.25f, true, false, 2.0f,
                new Color(0.55f, 0.40f, 0.28f), 0.22f, 0.55f, 0.35f, 0.25f, 0.60f, 0.22f, 0.8f);

            m.Rubber = ConfigurePBR("M_TireRubber", sPbr, new Color(0.12f, 0.13f, 0.14f),
                t.TireTreadA, t.TireTreadN, t.TireTreadR, t.TurbulenceRGBA,
                0.0f, 0.16f, 1.35f, true, false, 4.0f,
                new Color(0.28f, 0.25f, 0.21f), 0.28f, 0.40f, 0f, 0.12f, 0.72f, 0.52f, 0.7f);

            m.Hubcap = ConfigurePBR("M_Hubcap", sPbr, new Color(0.68f, 0.71f, 0.74f),
                t.CastMetalA, t.CastMetalN, t.CastMetalR, t.TurbulenceRGBA,
                0.72f, 0.54f, 0.40f, true, false, 4.0f,
                HexRustWear, 0.34f, 0.44f, 0.15f, 0.22f, 0.75f, 0.45f, 0.7f);

            m.Headlight = ConfigurePBR("M_Headlight", sPbr, new Color(0.95f, 0.92f, 0.82f),
                t.CarPaintA, t.CarPaintN, t.CarPaintR, t.TurbulenceRGBA,
                0.15f, 0.92f, 0.2f, true, false, 4.0f,
                new Color(0.7f, 0.68f, 0.62f), 0.1f, 0.6f, 0f, 0.5f, 0.4f, 0.12f, 0.8f);
            m.Headlight.SetColor("_EmissionColor", new Color(1.0f, 0.93f, 0.72f));
            m.Headlight.SetFloat("_EmissionStrength", 2.1f);

            m.Taillight = ConfigurePBR("M_Taillight", sPbr, new Color(0.72f, 0.11f, 0.10f),
                t.CarPaintA, t.CarPaintN, t.CarPaintR, t.TurbulenceRGBA,
                0.05f, 0.82f, 0.25f, true, false, 4.0f,
                new Color(0.86f, 0.35f, 0.22f), 0.18f, 0.5f, 0f, 0.4f, 0.45f, 0.15f, 0.9f);
            m.Taillight.SetColor("_SubsurfaceColor", new Color(1.0f, 0.20f, 0.12f));
            m.Taillight.SetFloat("_SubsurfaceStrength", 0.55f);

            m.Interior = ConfigurePBR("M_InteriorTan", sPbr, new Color(0.38f, 0.29f, 0.21f),
                t.LeatherA, t.LeatherN, t.LeatherR, t.TurbulenceRGBA,
                0.0f, 0.26f, 0.38f, true, false, 4.0f,
                new Color(0.56f, 0.44f, 0.32f), 0.28f, 0.46f, 0f, 0.18f, 0.60f, 0.16f, 0.7f);

            // Automotive Fresnel Glass.
            m.Glass = GetOrCreateMat("M_Glass", sGlass);
            m.Glass.SetColor("_TintColor", new Color(0.52f, 0.68f, 0.76f, 0.16f));
            m.Glass.SetColor("_EdgeDustColor", HexDust);
            m.Glass.SetColor("_ReflectColor", new Color(0.92f, 0.95f, 1.0f, 1f));
            m.Glass.SetFloat("_FresnelPower", 3.0f);
            m.Glass.SetFloat("_ReflectStrength", 0.92f);
            m.Glass.SetFloat("_Roughness", 0.04f);
            m.Glass.SetFloat("_DustAmount", 0.18f);

            // World materials (world-space power-of-2 scales matching FloatingOriginManager gridSnap=64!).
            m.Asphalt = ConfigurePBR("M_RoadAsphalt", sPbr, new Color(0.24f, 0.25f, 0.27f),
                t.AsphaltA, t.AsphaltN, t.AsphaltR, t.TurbulenceRGBA,
                0.0f, 0.22f, 0.36f, true, true, 0.5f,
                new Color(0.45f, 0.43f, 0.40f), 0.0f, 0.8f, 0f, 0.2f, 0.45f, 0.24f, 0.6f);

            m.RoadLine = ConfigurePBR("M_RoadLine", sPbr, new Color(0.84f, 0.80f, 0.70f),
                t.RoadLineA, t.AsphaltN, t.AsphaltR, t.TurbulenceRGBA,
                0.0f, 0.16f, 0.75f, true, true, 0.5f,
                new Color(0.32f, 0.31f, 0.29f), 0.25f, 0.5f, 0f, 0.12f, 0.30f, 0.35f, 0.5f);

            m.Mud = ConfigurePBR("M_MudPatch", sPbr, new Color(0.34f, 0.25f, 0.16f),
                t.MudA, t.MudN, t.AsphaltR, t.TurbulenceRGBA,
                0.0f, 0.58f, 1.4f, true, true, 0.25f,
                new Color(0.45f, 0.36f, 0.25f), 0.0f, 0.8f, 0f, 0.25f, 0.65f, 0.15f, 0.5f);

            m.Concrete = ConfigurePBR("M_ConcreteGarage", sPbr, new Color(0.56f, 0.53f, 0.49f),
                t.ConcreteA, t.ConcreteN, t.ConcreteR, t.TurbulenceRGBA,
                0.0f, 0.18f, 1.15f, true, true, 0.25f,
                new Color(0.72f, 0.69f, 0.64f), 0.22f, 0.5f, 0f, 0.12f, 0.65f, 0.32f, 0.9f);

            m.Brick = ConfigurePBR("M_GarageBrick", sPbr, new Color(0.60f, 0.36f, 0.26f),
                t.BrickA, t.BrickN, t.BrickR, t.TurbulenceRGBA,
                0.0f, 0.14f, 1.45f, true, true, 0.5f,
                new Color(0.74f, 0.60f, 0.48f), 0.24f, 0.52f, 0f, 0.1f, 0.72f, 0.36f, 1.3f);

            m.WorkbenchWood = ConfigurePBR("M_WorkbenchWood", sPbr, new Color(0.52f, 0.37f, 0.24f),
                t.WoodA, t.WoodN, t.WoodR, t.TurbulenceRGBA,
                0.0f, 0.26f, 0.58f, true, false, 1.0f,
                new Color(0.72f, 0.58f, 0.40f), 0.42f, 0.40f, 0f, 0.18f, 0.68f, 0.20f, 0.9f);

            m.PropRed = ConfigurePBR("M_PropRed", sPbr, new Color(0.68f, 0.19f, 0.14f),
                t.CarPaintA, t.CastMetalN, t.CastMetalR, t.TurbulenceRGBA,
                0.22f, 0.48f, 0.75f, true, false, 2.0f,
                new Color(0.64f, 0.62f, 0.58f), 0.55f, 0.36f, 0.85f, 0.65f, 0.72f, 0.30f, 0.6f);

            m.Crate = ConfigurePBR("M_PropCrate", sPbr, new Color(0.56f, 0.41f, 0.26f),
                t.WoodA, t.WoodN, t.WoodR, t.TurbulenceRGBA,
                0.0f, 0.16f, 1.3f, true, false, 2.0f,
                new Color(0.76f, 0.63f, 0.45f), 0.52f, 0.34f, 0f, 0.12f, 0.75f, 0.32f, 0.6f);

            m.MarkerPost = ConfigurePBR("M_MarkerPost", sPbr, new Color(0.84f, 0.49f, 0.17f),
                t.ConcreteA, t.ConcreteN, t.ConcreteR, t.TurbulenceRGBA,
                0.0f, 0.22f, 0.9f, true, true, 0.5f,
                HexDust, 0.25f, 0.5f, 0f, 0.12f, 0.60f, 0.45f, 0.9f);

            // 4 Engine cast-metal materials.
            m.EngineAlu = ConfigurePBR("M_EngineAlu", sPbr, new Color(0.62f, 0.64f, 0.67f),
                t.CastMetalA, t.CastMetalN, t.CastMetalR, t.TurbulenceRGBA,
                0.82f, 0.54f, 1.15f, true, false, 4.0f,
                new Color(0.84f, 0.86f, 0.88f), 0.48f, 0.36f, 0.95f, 0.72f, 0.80f, 0.18f, 1.2f);

            m.EngineSteel = ConfigurePBR("M_EngineSteel", sPbr, new Color(0.35f, 0.39f, 0.44f),
                t.CastMetalA, t.CastMetalN, t.CastMetalR, t.TurbulenceRGBA,
                0.84f, 0.50f, 1.25f, true, false, 4.0f,
                new Color(0.74f, 0.76f, 0.78f), 0.52f, 0.36f, 0.95f, 0.70f, 0.82f, 0.18f, 1.2f);

            m.EngineV8Red = ConfigurePBR("M_EngineV8Red", sPbr, new Color(0.70f, 0.18f, 0.12f),
                t.CastMetalA, t.CastMetalN, t.CastMetalR, t.TurbulenceRGBA,
                0.35f, 0.58f, 1.05f, true, false, 4.0f,
                new Color(0.72f, 0.68f, 0.64f), 0.56f, 0.34f, 0.88f, 0.72f, 0.80f, 0.16f, 1.2f);

            m.EngineDieselOlive = ConfigurePBR("M_EngineDieselOlive", sPbr, new Color(0.25f, 0.38f, 0.30f),
                t.CastMetalA, t.CastMetalN, t.CastMetalR, t.TurbulenceRGBA,
                0.42f, 0.46f, 1.20f, true, false, 4.0f,
                new Color(0.68f, 0.64f, 0.58f), 0.52f, 0.36f, 0.80f, 0.64f, 0.84f, 0.22f, 1.2f);

            // Radiator finned core.
            m.RadiatorCore = ConfigurePBR("M_RadiatorCore", sPbr, new Color(0.28f, 0.30f, 0.32f),
                t.RadiatorFinsA, t.RadiatorFinsN, t.CastMetalR, t.TurbulenceRGBA,
                0.76f, 0.46f, 1.6f, true, false, 4.0f,
                new Color(0.65f, 0.66f, 0.68f), 0.38f, 0.42f, 0.9f, 0.65f, 0.78f, 0.22f, 0.8f);

            // Terrain splat material (4-layer world-space texture splatting).
            m.TerrainSplat = GetOrCreateMat("M_DesertTerrainSplat", sSplat);
            m.TerrainSplat.SetTexture("_SandMap", t.SandA);
            m.TerrainSplat.SetTexture("_SandNormal", t.SandN);
            m.TerrainSplat.SetTexture("_RockMap", t.SandstoneA);
            m.TerrainSplat.SetTexture("_RockNormal", t.SandstoneN);
            m.TerrainSplat.SetTexture("_MossMap", t.DesertMossA);
            m.TerrainSplat.SetTexture("_MossNormal", t.DesertMossN);
            m.TerrainSplat.SetTexture("_MudMap", t.MudA);
            m.TerrainSplat.SetTexture("_MudNormal", t.MudN);
            m.TerrainSplat.SetTexture("_TurbulenceMap", t.TurbulenceRGBA);
            m.TerrainSplat.SetFloat("_TileScale", 0.125f);
            m.TerrainSplat.SetFloat("_SlopeThreshold", 0.82f);
            m.TerrainSplat.SetFloat("_SlopeSoftness", 0.14f);
            m.TerrainSplat.SetFloat("_BumpScale", 0.52f);

            // Rocks & Bark.
            m.SandstoneRock = ConfigurePBR("M_SandstoneRock", sPbr, new Color(0.64f, 0.48f, 0.33f),
                t.SandstoneA, t.SandstoneN, t.ConcreteR, t.TurbulenceRGBA,
                0.0f, 0.14f, 1.5f, true, false, 0.5f,
                new Color(0.80f, 0.66f, 0.49f), 0.34f, 0.45f, 0f, 0.12f, 0.72f, 0.38f, 1.6f);

            m.TreeBark = ConfigurePBR("M_TreeBark", sPbr, new Color(0.38f, 0.29f, 0.21f),
                t.BarkA, t.BarkN, t.WoodR, t.TurbulenceRGBA,
                0.0f, 0.12f, 1.6f, true, false, 1.0f,
                new Color(0.58f, 0.48f, 0.36f), 0.22f, 0.5f, 0f, 0.1f, 0.75f, 0.28f, 1.2f);

            // Alpha-masked SSS foliage.
            m.FoliageCanopy = GetOrCreateMat("M_FoliageCanopy", sFoliage);
            m.FoliageCanopy.SetTexture("_BaseMap", t.DesertFoliageAlpha);
            m.FoliageCanopy.SetColor("_BaseColor", new Color(0.68f, 0.74f, 0.46f));
            m.FoliageCanopy.SetColor("_SSSColor", new Color(0.84f, 0.90f, 0.36f));
            m.FoliageCanopy.SetFloat("_SSSStrength", 1.1f);
            m.FoliageCanopy.SetFloat("_Cutoff", 0.38f);
            m.FoliageCanopy.SetFloat("_WindStrength", 0.055f);

            m.FoliageFern = GetOrCreateMat("M_FoliageFern", sFoliage);
            m.FoliageFern.SetTexture("_BaseMap", t.DesertFernAlpha);
            m.FoliageFern.SetColor("_BaseColor", new Color(0.70f, 0.70f, 0.42f));
            m.FoliageFern.SetColor("_SSSColor", new Color(0.88f, 0.84f, 0.34f));
            m.FoliageFern.SetFloat("_SSSStrength", 1.0f);
            m.FoliageFern.SetFloat("_Cutoff", 0.36f);
            m.FoliageFern.SetFloat("_WindStrength", 0.045f);

            // Planar-reflected flow-map water.
            m.Water = GetOrCreateMat("M_DesertWater", sWater);
            m.Water.SetTexture("_FlowMap", t.WaterFlowMap);
            m.Water.SetTexture("_WaterNormal", t.WaterRipplesN);
            m.Water.SetTexture("_TurbulenceMap", t.TurbulenceRGBA);
            m.Water.SetColor("_ShallowColor", new Color(0.30f, 0.28f, 0.21f, 0.84f));
            m.Water.SetColor("_DeepColor", new Color(0.13f, 0.16f, 0.14f, 0.94f));
            m.Water.SetFloat("_TileScale", 0.25f);
            m.Water.SetFloat("_FlowStrength", 0.12f);
            m.Water.SetFloat("_FlowSpeed", 0.18f);
            m.Water.SetFloat("_ReflectionStrength", 0.94f);
            m.Water.SetFloat("_FresnelPower", 3.4f);

            // Volumetric sunbeam.
            m.Sunbeam = GetOrCreateMat("M_VolumetricSunbeam", sShaft);
            m.Sunbeam.SetTexture("_TurbulenceMap", t.TurbulenceRGBA);
            m.Sunbeam.SetColor("_ShaftColor", new Color(1.0f, 0.89f, 0.66f, 1.0f));
            m.Sunbeam.SetFloat("_Intensity", 0.16f);
            m.Sunbeam.SetFloat("_ScrollSpeed", 0.03f);
            m.Sunbeam.SetFloat("_EdgeFade", 2.0f);
            m.Sunbeam.SetFloat("_SoftDepthFade", 1.4f);

            // Procedural desert skybox.
            m.Sky = GetOrCreateMat("M_DesertSkybox", sSky);
            m.Sky.SetTexture("_CloudMap", t.TurbulenceRGBA);
            Quaternion sunRot = Quaternion.Euler(28f, -38f, 0f);
            Vector3 toSun = -(sunRot * Vector3.forward).normalized;
            m.Sky.SetVector("_SunDirection", new Vector4(toSun.x, toSun.y, toSun.z, 0f));
            m.Sky.SetFloat("_Exposure", 1.08f);
            m.Sky.SetFloat("_CloudOpacity", 0.30f);

            // Player hands & fabric sleeves.
            m.SleeveRed = ConfigurePBR("M_PlayerSleeveRed", sPbr, new Color(0.60f, 0.15f, 0.13f),
                t.FabricA, t.FabricN, t.LeatherR, t.TurbulenceRGBA,
                0.0f, 0.14f, 1.1f, true, false, 4.0f,
                new Color(0.76f, 0.38f, 0.32f), 0.18f, 0.5f, 0f, 0.1f, 0.55f, 0.12f, 2.0f);

            m.HandSkin = ConfigurePBR("M_PlayerHandSkin", sPbr, new Color(0.82f, 0.64f, 0.50f),
                t.LeatherA, t.LeatherN, t.LeatherR, t.TurbulenceRGBA,
                0.0f, 0.28f, 0.35f, true, false, 8.0f,
                new Color(0.88f, 0.72f, 0.58f), 0.0f, 0.8f, 0f, 0.2f, 0.45f, 0.08f, 2.0f);
            m.HandSkin.SetColor("_SubsurfaceColor", new Color(0.95f, 0.36f, 0.22f));
            m.HandSkin.SetFloat("_SubsurfaceStrength", 0.45f);

            // Garage work lamp & small details.
            m.GarageLampEmissive = ConfigurePBR("M_GarageLampEmissive", sPbr, new Color(1.0f, 0.90f, 0.70f),
                t.CarPaintA, t.CarPaintN, t.CarPaintR, t.TurbulenceRGBA,
                0f, 0.8f, 0f, false, false, 1f, Color.white, 0f, 0.9f, 0f, 0.5f, 0f, 0f, 1f);
            m.GarageLampEmissive.SetColor("_EmissionColor", new Color(1.0f, 0.84f, 0.56f));
            m.GarageLampEmissive.SetFloat("_EmissionStrength", 4.2f);

            m.LicensePlate = ConfigurePBR("M_LicensePlate", sPbr, new Color(0.82f, 0.79f, 0.70f),
                t.ConcreteA, t.ConcreteN, t.CastMetalR, t.TurbulenceRGBA,
                0.15f, 0.38f, 0.5f, true, false, 2.0f, HexRustWear, 0.45f, 0.38f, 0.2f, 0.22f, 0.65f, 0.30f, 0.8f);

            m.GaugeFace = ConfigurePBR("M_GaugeFace", sPbr, new Color(0.18f, 0.20f, 0.21f),
                t.CarPaintA, t.CarPaintN, t.CarPaintR, t.TurbulenceRGBA,
                0.2f, 0.75f, 0.2f, false, false, 1f, new Color(0.75f, 0.76f, 0.74f), 0.35f, 0.45f, 0.7f, 0.6f, 0.5f, 0.05f, 2f);
            m.GaugeFace.SetColor("_EmissionColor", new Color(0.95f, 0.72f, 0.38f));
            m.GaugeFace.SetFloat("_EmissionStrength", 0.35f);

            // Particle dust material.
            Shader sParticle = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            m.DustParticle = GetOrCreateMat("M_DustParticle", sParticle);
            m.DustParticle.SetTexture("_BaseMap", t.SoftParticle);
            m.DustParticle.SetColor("_BaseColor", new Color(1.0f, 0.90f, 0.72f, 0.32f));
            m.DustParticle.SetFloat("_Surface", 1f);
            m.DustParticle.SetFloat("_Blend", 0f);
            m.DustParticle.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.DustParticle.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.DustParticle.SetInt("_ZWrite", 0);
            m.DustParticle.renderQueue = (int)RenderQueue.Transparent + 20;

            return m;
        }

        private static Material GetOrCreateMat(string name, Shader shader)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader && shader != null)
            {
                mat.shader = shader;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material ConfigurePBR(
            string name, Shader shader, Color baseColor,
            Texture2D albedo, Texture2D normal, Texture2D rough, Texture2D turb,
            float metallic, float smoothness, float bump,
            bool triplanar, bool worldSpace, float scale,
            Color wearCol, float wearStr, float wearThresh, float wearMet, float wearSmooth,
            float grimeStr, float dirtStr, float dirtH,
            float clearCoat = 0f, float clearSmooth = 0.85f)
        {
            Material mat = GetOrCreateMat(name, shader);
            mat.SetColor("_BaseColor", baseColor);
            mat.SetTexture("_BaseMap", albedo);
            mat.SetTexture("_BumpMap", normal);
            mat.SetTexture("_RoughnessMap", rough);
            mat.SetTexture("_TurbulenceMap", turb);
            mat.SetFloat("_BumpScale", bump);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_RoughnessVariation", 0.28f);
            mat.SetFloat("_UseTriplanar", triplanar ? 1f : 0f);
            mat.SetFloat("_TriplanarWorldSpace", worldSpace ? 1f : 0f);
            mat.SetFloat("_TriplanarScale", scale);
            mat.SetColor("_EdgeWearColor", wearCol);
            mat.SetFloat("_EdgeWearStrength", wearStr);
            mat.SetFloat("_EdgeWearThreshold", wearThresh);
            mat.SetFloat("_EdgeWearMetallic", wearMet);
            mat.SetFloat("_EdgeWearSmoothness", wearSmooth);
            mat.SetColor("_GrimeColor", HexGrime);
            mat.SetFloat("_GrimeStrength", grimeStr);
            mat.SetColor("_DirtColor", HexDust);
            mat.SetFloat("_DirtStrength", dirtStr);
            mat.SetFloat("_DirtWorldHeight", dirtH);
            mat.SetColor("_GroundBounceColor", HexSandBounce);
            mat.SetFloat("_GroundBounceStrength", 0.28f);
            mat.SetFloat("_ClearCoatMask", clearCoat);
            mat.SetFloat("_ClearCoatSmoothness", clearSmooth);
            mat.SetFloat("_EmissionStrength", 0f);
            mat.SetFloat("_SubsurfaceStrength", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void UpgradeEnginePrefabs(RefinedMeshSet meshes)
        {
            string[] names =
            {
                "Engine_Volks601_2Stroke", "Engine_Golf1800_I4",
                "Engine_Fury5700_V8", "Engine_Ikarus10300_Diesel"
            };
            foreach (var name in names)
            {
                string path = $"{EnginePrefabsDir}/{name}.prefab";
                if (!File.Exists(path)) continue;
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (root.TryGetComponent<MeshFilter>(out var mf) && meshes.Obj.TryGetValue(name, out var refined))
                    {
                        mf.sharedMesh = refined;
                    }
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        private static void UpgradeVehiclePrefab(RefinedMeshSet meshes, MaterialSet mats)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(VehiclePrefabPath);
            try
            {
                var map = new Dictionary<string, string>
                {
                    { "ChassisShell", "Volks601_ChassisShell" },
                    { "DoorLeft_Mesh", "Volks601_DoorLeft" },
                    { "DoorRight_Mesh", "Volks601_DoorRight" },
                    { "Hood_Mesh", "Volks601_Hood" },
                    { "TrunkLid_Mesh", "Volks601_TrunkLid" },
                    { "Bumper_Front", "Volks601_Bumper" },
                    { "Bumper_Rear", "Volks601_Bumper" },
                    { "FrontGrille", "Volks601_Grille" },
                    { "Headlights", "Volks601_Headlights" },
                    { "Taillights", "Volks601_Taillights" },
                    { "GlassPanes", "Volks601_Glass" },
                    { "Dashboard", "Volks601_Dashboard" },
                    { "SteeringWheel", "Volks601_SteeringWheel" },
                    { "TireMesh", "Volks601_WheelTire" },
                    { "RimMesh", "Volks601_WheelRim" }
                };

                var mfs = root.GetComponentsInChildren<MeshFilter>(true);
                foreach (var mf in mfs)
                {
                    if (map.TryGetValue(mf.gameObject.name, out var key) && meshes.Obj.TryGetValue(key, out var refined))
                    {
                        mf.sharedMesh = refined;
                    }
                    else if (mf.gameObject.name == "DriverSeat" || mf.gameObject.name == "PassengerSeat")
                    {
                        mf.sharedMesh = meshes.CarSeat;
                        mf.transform.localScale = Vector3.one;
                        if (mf.TryGetComponent<MeshRenderer>(out var sr)) sr.sharedMaterial = mats.Interior;
                    }
                    else if (mf.gameObject.name == "EngineRadiator")
                    {
                        mf.sharedMesh = meshes.Radiator;
                        mf.transform.localScale = Vector3.one;
                        if (mf.TryGetComponent<MeshRenderer>(out var rr)) rr.sharedMaterial = mats.RadiatorCore;
                    }
                }

                // Add idempotent collider-free exterior & interior trim details under BodyVisuals.
                Transform bodyVisuals = root.transform.Find("BodyVisuals");
                if (bodyVisuals != null)
                {
                    Transform oldDetails = bodyVisuals.Find("RealismDetails");
                    if (oldDetails != null) Object.DestroyImmediate(oldDetails.gameObject);

                    var details = new GameObject("RealismDetails");
                    details.transform.SetParent(bodyVisuals, false);

                    // Chrome side mirrors (skip if vehicle already uses modular SideMirrorSlots).
                    if (root.GetComponentInChildren<SideMirrorPart>(true) == null)
                    {
                        AddDetail(details.transform, "SideMirror_L", meshes.SideMirror, mats.Chrome, new Vector3(-0.74f, 0.77f, 0.50f), Quaternion.Euler(0, 180, 0));
                        AddDetail(details.transform, "SideMirror_R", meshes.SideMirror, mats.Chrome, new Vector3(0.74f, 0.77f, 0.50f), Quaternion.identity);
                    }

                    // Windshield wipers.
                    AddDetail(details.transform, "Wiper_L", meshes.WiperBlade, mats.Trim, new Vector3(-0.34f, 0.78f, 0.79f), Quaternion.Euler(-38f, 8f, 0f));
                    AddDetail(details.transform, "Wiper_R", meshes.WiperBlade, mats.Trim, new Vector3(0.14f, 0.78f, 0.79f), Quaternion.Euler(-38f, 8f, 0f));

                    // Rear exhaust tailpipe.
                    AddDetail(details.transform, "ExhaustPipe", meshes.ExhaustPipe, mats.EngineSteel, new Vector3(-0.46f, 0.14f, -1.78f), Quaternion.identity);

                    // Front & rear weathered license plates.
                    AddDetail(details.transform, "LicensePlate_Front", meshes.LicensePlate, mats.LicensePlate, new Vector3(0f, 0.25f, 1.91f), Quaternion.identity);
                    AddDetail(details.transform, "LicensePlate_Rear", meshes.LicensePlate, mats.LicensePlate, new Vector3(0f, 0.48f, -1.83f), Quaternion.identity);

                    // Dashboard analog gauge cluster behind steering wheel (skip if prefab already has real 3D DashboardGaugeCluster).
                    bool hasRealGauges = false;
                    foreach (Transform tChild in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (tChild.name == "DashboardGaugeCluster") { hasRealGauges = true; break; }
                    }
                    if (!hasRealGauges)
                    {
                        AddDetail(details.transform, "GaugeCluster", meshes.GaugeCluster, mats.GaugeFace, new Vector3(-0.34f, 0.77f, 0.50f), Quaternion.Euler(-12f, 0f, 0f));
                    }
                }

                PrefabUtility.SaveAsPrefabAsset(root, VehiclePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void UpgradeUrpAssets()
        {
            var rpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PC_RPAssetPath);
            if (rpAsset != null)
            {
                var so = new SerializedObject(rpAsset);
                so.FindProperty("m_SupportsHDR").boolValue = true;
                so.FindProperty("m_MainLightShadowmapResolution").intValue = 4096;
                so.FindProperty("m_AdditionalLightsShadowmapResolution").intValue = 4096;
                so.FindProperty("m_ShadowDistance").floatValue = 140f;
                so.FindProperty("m_GPUResidentDrawerMode").intValue = 0;
                so.FindProperty("m_ShadowCascadeCount").intValue = 4;
                so.FindProperty("m_Cascade4Split").vector3Value = new Vector3(0.08f, 0.22f, 0.48f);
                so.FindProperty("m_ShadowDepthBias").floatValue = 0.05f;
                so.FindProperty("m_ShadowNormalBias").floatValue = 0.35f;
                so.FindProperty("m_SoftShadowsSupported").boolValue = true;
                so.FindProperty("m_SoftShadowQuality").intValue = 3;
                so.FindProperty("m_RequireDepthTexture").boolValue = true;
                so.FindProperty("m_RequireOpaqueTexture").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(rpAsset);
            }

            // Tune SSAO intensity & radius directly on PC_Renderer sub-asset.
            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(PC_RendererPath);
            foreach (var sub in subAssets)
            {
                if (sub != null && sub.GetType().Name.Contains("ScreenSpaceAmbientOcclusion"))
                {
                    var so = new SerializedObject(sub);
                    SerializedProperty settings = so.FindProperty("m_Settings");
                    if (settings != null)
                    {
                        SetFloatIfPresent(settings, "Intensity", 0.68f);
                        SetFloatIfPresent(settings, "DirectLightingStrength", 0.35f);
                        SetFloatIfPresent(settings, "Radius", 0.45f);
                        so.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(sub);
                    }
                }
            }
        }

        private static void UpgradeSceneLightingAndSky(Material skyMat)
        {
            RenderSettings.skybox = skyMat;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1.05f;
            RenderSettings.reflectionIntensity = 1.0f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.79f, 0.72f, 0.60f);
            RenderSettings.fogDensity = 0.00085f;

            GameObject sunGo = GameObject.Find("Directional Light");
            if (sunGo != null && sunGo.TryGetComponent<Light>(out var sun))
            {
                sun.color = HexSun;
                sun.intensity = 1.65f;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.88f;
                sunGo.transform.rotation = Quaternion.Euler(28f, -38f, 0f);
                RenderSettings.sun = sun;
                EditorUtility.SetDirty(sun);
            }
        }

        private static void UpgradeCameraAndVolume()
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                if (!cam.TryGetComponent<UniversalAdditionalCameraData>(out var camData))
                {
                    camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                }
                camData.renderPostProcessing = true;
                camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                camData.antialiasingQuality = AntialiasingQuality.High;
                camData.requiresDepthOption = CameraOverrideOption.On;
                camData.requiresColorOption = CameraOverrideOption.On;
                camData.volumeLayerMask = ~0;
                EditorUtility.SetDirty(camData);
            }

            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }

            // Strip any null/broken entries so serialized sub-assets stay clean.
            profile.components.RemoveAll(c => c == null);

            Tonemapping tone = EnsureVolumeComponent<Tonemapping>(profile);
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.ACES;

            Bloom bloom = EnsureVolumeComponent<Bloom>(profile);
            bloom.threshold.overrideState = true; bloom.threshold.value = 1.15f;
            bloom.intensity.overrideState = true; bloom.intensity.value = 0.24f;
            bloom.scatter.overrideState = true; bloom.scatter.value = 0.55f;
            bloom.clamp.overrideState = true; bloom.clamp.value = 3.5f;
            bloom.highQualityFiltering.overrideState = true; bloom.highQualityFiltering.value = true;

            ColorAdjustments colAdj = EnsureVolumeComponent<ColorAdjustments>(profile);
            colAdj.postExposure.overrideState = true; colAdj.postExposure.value = 0.05f;
            colAdj.contrast.overrideState = true; colAdj.contrast.value = 10f;
            colAdj.saturation.overrideState = true; colAdj.saturation.value = 8f;

            WhiteBalance wb = EnsureVolumeComponent<WhiteBalance>(profile);
            wb.temperature.overrideState = true; wb.temperature.value = 6f;

            SplitToning st = EnsureVolumeComponent<SplitToning>(profile);
            st.shadows.overrideState = true; st.shadows.value = new Color(0.37f, 0.45f, 0.57f);
            st.highlights.overrideState = true; st.highlights.value = new Color(1.0f, 0.94f, 0.83f);
            st.balance.overrideState = true; st.balance.value = 10f;

            Vignette vig = EnsureVolumeComponent<Vignette>(profile);
            vig.intensity.overrideState = true; vig.intensity.value = 0.20f;
            vig.smoothness.overrideState = true; vig.smoothness.value = 0.45f;

            FilmGrain grain = EnsureVolumeComponent<FilmGrain>(profile);
            grain.type.overrideState = true; grain.type.value = FilmGrainLookup.Thin1;
            grain.intensity.overrideState = true; grain.intensity.value = 0.10f;

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            GameObject volGo = GameObject.Find("PostProcessVolume");
            if (volGo == null)
            {
                volGo = new GameObject("PostProcessVolume");
            }
            volGo.layer = 0;
            if (!volGo.TryGetComponent<Volume>(out var vol)) vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.sharedProfile = profile;
            vol.enabled = true;
            EditorUtility.SetDirty(vol);
        }

        private static void UpgradeWorldGeometry(Scene scene, RefinedMeshSet meshes, MaterialSet mats, RoadTripProceduralTextures.TextureSet tex)
        {
            GameObject world = GameObject.Find("TestTrackWorld");
            if (world == null)
            {
                Debug.LogError("[RoadTripRealismUpgrader] TestTrackWorld not found!");
                return;
            }

            // 1) Replace flat DesertGround visual with displaced sandstone terrain (KEEP BoxCollider + RoadSurface intact!).
            Transform flatGround = world.transform.Find("DesertGround");
            if (flatGround != null && flatGround.TryGetComponent<MeshRenderer>(out var flatMr))
            {
                flatMr.enabled = false;
                EditorUtility.SetDirty(flatMr);
            }

            RecreateManagedChild(world.transform, "DesertTerrainVisual", parent =>
            {
                var mf = parent.AddComponent<MeshFilter>();
                mf.sharedMesh = meshes.Terrain;
                var mr = parent.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mats.TerrainSplat;
                mr.receiveShadows = true;
                mr.shadowCastingMode = ShadowCastingMode.On;
            });

            // 2) Garage structural trim & warm hanging work lamp.
            Transform garage = world.transform.Find("StarterGarage");
            if (garage != null)
            {
                RecreateManagedChild(garage, "GarageRealismTrim", trim =>
                {
                    // Concrete plinth base trim around walls.
                    AddDetailBox(trim.transform, "Plinth_Back", new Vector3(0f, 0.25f, -4.55f), new Vector3(8.6f, 0.36f, 0.16f), mats.Concrete);
                    AddDetailBox(trim.transform, "Plinth_L", new Vector3(-4.05f, 0.25f, 0f), new Vector3(0.16f, 0.36f, 9.6f), mats.Concrete);
                    AddDetailBox(trim.transform, "Plinth_R", new Vector3(4.05f, 0.25f, 0f), new Vector3(0.16f, 0.36f, 9.6f), mats.Concrete);
                    // Timber roof rafters.
                    for (int i = -2; i <= 2; i++)
                    {
                        AddDetailBox(trim.transform, $"Rafter_{i}", new Vector3(0f, 3.88f, i * 2.0f), new Vector3(8.6f, 0.18f, 0.18f), mats.WorkbenchWood);
                    }
                    // Steel front fascia & door pillars.
                    AddDetailBox(trim.transform, "FasciaFront", new Vector3(0f, 4.10f, 5.22f), new Vector3(9.55f, 0.34f, 0.14f), mats.Trim);
                    AddDetailBox(trim.transform, "Pillar_FL", new Vector3(-4.35f, 2.05f, 5.05f), new Vector3(0.28f, 4.1f, 0.28f), mats.Trim);
                    AddDetailBox(trim.transform, "Pillar_FR", new Vector3(4.35f, 2.05f, 5.05f), new Vector3(0.28f, 4.1f, 0.28f), mats.Trim);

                    // Hanging industrial work lamp + warm soft point light.
                    AddDetailBox(trim.transform, "LampCord", new Vector3(0f, 3.55f, 0f), new Vector3(0.03f, 0.9f, 0.03f), mats.Trim);
                    AddDetailBox(trim.transform, "LampShade", new Vector3(0f, 3.12f, 0f), new Vector3(0.62f, 0.14f, 0.62f), mats.Trim);
                    var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    bulb.name = "LampBulb";
                    bulb.transform.SetParent(trim.transform, false);
                    bulb.transform.localPosition = new Vector3(0f, 3.00f, 0f);
                    bulb.transform.localScale = Vector3.one * 0.18f;
                    Object.DestroyImmediate(bulb.GetComponent<Collider>());
                    bulb.GetComponent<MeshRenderer>().sharedMaterial = mats.GarageLampEmissive;

                    var lightGo = new GameObject("GarageWorkLight");
                    lightGo.transform.SetParent(trim.transform, false);
                    lightGo.transform.localPosition = new Vector3(0f, 2.86f, 0f);
                    var pt = lightGo.AddComponent<Light>();
                    pt.type = LightType.Point;
                    pt.color = new Color(1.0f, 0.80f, 0.52f);
                    pt.intensity = 18f;
                    pt.range = 16f;
                    pt.shadows = LightShadows.None;
                });
            }

            // 3) Planar-reflected flow-map water: MudPit oasis pool + glistening garage apron puddle.
            RecreateManagedChild(world.transform, "DesertOasisWater", waterRoot =>
            {
                waterRoot.layer = 4; // Water layer excluded from reflection camera.
                waterRoot.transform.position = new Vector3(11.5f, 0.036f, 170f);
                var refl = waterRoot.AddComponent<RoadTripPlanarReflection>();

                // Mud pit oasis pool (top of MudPit is Y = 0.030).
                CreateWaterQuad("MudOasisPool", waterRoot.transform, Vector3.zero, new Vector2(8.6f, 250f), mats.Water);
                // Smaller reflective puddle near garage apron (top of asphalt is Y = 0.020).
                CreateWaterQuad("GarageApronPuddle", waterRoot.transform, new Vector3(-14.2f, -0.008f, -172.0f), new Vector2(3.8f, 4.8f), mats.Water);

                EditorUtility.SetDirty(refl);
            });

            // 4) Poisson Disk Sampling: Fractal desert trees, alpha-masked backlit SSS ferns, displaced sandstone boulders.
            RecreateManagedChild(world.transform, "EnvironmentFoliageAndRocks", env =>
            {
                var rng = new System.Random(2026);
                bool IsAllowedSpawn(Vector2 xz, float roadPad)
                {
                    float x = xz.x, z = xz.y;
                    if (Mathf.Abs(x) < roadPad) return false; // Highway corridor clear.
                    if (Mathf.Abs(x) < 10.5f && z > -24f && z < 8f) return false; // Garage, car, workbench clear.
                    if (x > 6.5f && x < 16.5f && z > 35f && z < 306f) return false; // MudPit clear.
                    if (x > -15.5f && x < -7.5f && z > 196f && z < 224f) return false; // CrestRamp clear.
                    return true;
                }

                // A) Fractal Desert Trees (near & mid desert + garage backdrop + oasis banks).
                var treePts = PoissonDiskSampler.Sample(new Rect(-72f, -45f, 144f, 410f), 11.5f, 22, rng, pt => IsAllowedSpawn(pt, 12.2f));
                int treeCount = 0;
                foreach (var pt in treePts)
                {
                    if (treeCount >= 48) break;
                    float y = MeshDetailBaker.SampleTerrainHeight(pt.x, pt.y);
                    var go = new GameObject($"FractalTree_{treeCount:00}");
                    go.transform.SetParent(env.transform, false);
                    go.transform.position = new Vector3(pt.x, y - 0.12f, pt.y);
                    float s = 0.85f + (float)rng.NextDouble() * 0.55f;
                    go.transform.localScale = Vector3.one * s;
                    go.transform.rotation = Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 5f, (float)rng.NextDouble() * 360f, ((float)rng.NextDouble() - 0.5f) * 5f);
                    go.AddComponent<MeshFilter>().sharedMesh = meshes.Trees[rng.Next(meshes.Trees.Length)];
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = new[] { mats.TreeBark, mats.FoliageCanopy };
                    treeCount++;
                }

                // Curated hero framing trees flanking garage & oasis so spawn shot feels richly composed!
                Vector3[] heroTrees =
                {
                    new Vector3(11.8f, 0f, -8.5f),
                    new Vector3(13.2f, 0f, 14.5f),
                    new Vector3(-11.8f, 0f, -15.5f),
                    new Vector3(-12.5f, 0f, 24.0f),
                    new Vector3(17.8f, 0f, 38.0f),
                    new Vector3(17.2f, 0f, 64.0f)
                };
                for (int i = 0; i < heroTrees.Length; i++)
                {
                    var p = heroTrees[i];
                    float y = MeshDetailBaker.SampleTerrainHeight(p.x, p.z);
                    var go = new GameObject($"HeroFractalTree_{i:00}");
                    go.transform.SetParent(env.transform, false);
                    go.transform.position = new Vector3(p.x, y - 0.10f, p.z);
                    go.transform.localScale = Vector3.one * (1.05f + (i % 3) * 0.18f);
                    go.transform.rotation = Quaternion.Euler(0f, i * 67f, 0f);
                    go.AddComponent<MeshFilter>().sharedMesh = meshes.Trees[i % meshes.Trees.Length];
                    go.AddComponent<MeshRenderer>().sharedMaterials = new[] { mats.TreeBark, mats.FoliageCanopy };
                }

                // B) Alpha-masked backlit SSS Desert Ferns & Scrub (Poisson scattered!).
                var fernPts = PoissonDiskSampler.Sample(new Rect(-48f, -35f, 96f, 320f), 4.2f, 18, rng, pt => IsAllowedSpawn(pt, 8.2f));
                int fernCount = 0;
                foreach (var pt in fernPts)
                {
                    if (fernCount >= 180) break;
                    float y = MeshDetailBaker.SampleTerrainHeight(pt.x, pt.y);
                    var go = new GameObject($"DesertFern_{fernCount:000}");
                    go.transform.SetParent(env.transform, false);
                    go.transform.position = new Vector3(pt.x, y - 0.04f, pt.y);
                    float s = 0.72f + (float)rng.NextDouble() * 0.78f;
                    go.transform.localScale = Vector3.one * s;
                    go.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                    go.AddComponent<MeshFilter>().sharedMesh = meshes.Ferns[rng.Next(meshes.Ferns.Length)];
                    go.AddComponent<MeshRenderer>().sharedMaterial = mats.FoliageFern;
                    fernCount++;
                }

                // C) Displaced stratified sandstone boulders.
                var rockPts = PoissonDiskSampler.Sample(new Rect(-78f, -40f, 156f, 380f), 9.5f, 20, rng, pt => IsAllowedSpawn(pt, 9.8f));
                int rockCount = 0;
                foreach (var pt in rockPts)
                {
                    if (rockCount >= 95) break;
                    float y = MeshDetailBaker.SampleTerrainHeight(pt.x, pt.y);
                    var go = new GameObject($"SandstoneBoulder_{rockCount:00}");
                    go.transform.SetParent(env.transform, false);
                    float s = 0.75f + (float)rng.NextDouble() * 2.15f;
                    go.transform.position = new Vector3(pt.x, y - 0.10f * s, pt.y);
                    go.transform.localScale = new Vector3(s, s * (0.65f + (float)rng.NextDouble() * 0.55f), s * (0.8f + (float)rng.NextDouble() * 0.4f));
                    go.transform.rotation = Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 14f, (float)rng.NextDouble() * 360f, ((float)rng.NextDouble() - 0.5f) * 14f);
                    go.AddComponent<MeshFilter>().sharedMesh = meshes.Boulders[rng.Next(meshes.Boulders.Length)];
                    go.AddComponent<MeshRenderer>().sharedMaterial = mats.SandstoneRock;
                    rockCount++;
                }
            });

            // 5) Volumetric Lighting god-ray sunbeams slanting from sun direction.
            RecreateManagedChild(world.transform, "VolumetricSunbeams", beams =>
            {
                Quaternion sunRot = Quaternion.Euler(28f, -38f, 0f);
                // Shaft cone points down -Y, so rotate -Y onto sun forward vector.
                Quaternion beamRot = Quaternion.FromToRotation(Vector3.down, sunRot * Vector3.forward);
                Vector3[] origins =
                {
                    new Vector3(4.5f, 8.2f, -4.5f),   // Across garage doorway & car
                    new Vector3(6.0f, 8.6f, 2.2f),    // Over Volks601 & engine workbench
                    new Vector3(13.5f, 9.2f, 12.5f),  // Through hero tree canopy
                    new Vector3(18.0f, 9.5f, 44.0f)   // Over oasis entrance
                };
                for (int i = 0; i < origins.Length; i++)
                {
                    var go = new GameObject($"Sunbeam_{i}");
                    go.transform.SetParent(beams.transform, false);
                    go.transform.position = origins[i];
                    go.transform.rotation = beamRot;
                    go.transform.localScale = new Vector3(1.1f, 1.0f, 1.1f);
                    go.AddComponent<MeshFilter>().sharedMesh = meshes.ShaftCone;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = mats.Sunbeam;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            });

            // 6) Atmospheric Particle Systems (sunlit dust motes + desert ground wisps + oasis mist).
            RecreateManagedChild(world.transform, "DesertAtmosphereVFX", vfx =>
            {
                CreateParticleCloud(vfx.transform, "GarageDustMotes", new Vector3(0f, 2.0f, -6f), new Vector3(11f, 3.6f, 14f), 85, 0.035f, 0.075f, new Color(1f, 0.92f, 0.76f, 0.36f), mats.DustParticle, 0.12f);
                CreateParticleCloud(vfx.transform, "CarSunlitDust", new Vector3(1.5f, 1.6f, 1.0f), new Vector3(12f, 2.8f, 12f), 65, 0.03f, 0.065f, new Color(1f, 0.91f, 0.74f, 0.28f), mats.DustParticle, 0.16f);
                CreateParticleCloud(vfx.transform, "RoadWindWisps", new Vector3(0f, 0.35f, 28f), new Vector3(26f, 0.6f, 65f), 40, 1.4f, 2.8f, new Color(0.84f, 0.72f, 0.54f, 0.10f), mats.DustParticle, 0.65f);
                CreateParticleCloud(vfx.transform, "OasisWaterMist", new Vector3(11.5f, 0.32f, 80f), new Vector3(7.5f, 0.45f, 70f), 35, 1.2f, 2.4f, new Color(0.92f, 0.88f, 0.78f, 0.09f), mats.DustParticle, 0.15f);
            });

            _ = tex;
        }

        private static void UpgradeScenePropsAndHands(RefinedMeshSet meshes, MaterialSet mats)
        {
            // Upgrade beveled workbench tabletop keeping exact collider dimensions!
            GameObject bench = GameObject.Find("EngineSwapWorkbench");
            if (bench != null)
            {
                Transform top = bench.transform.Find("TableTop");
                if (top != null && top.TryGetComponent<MeshFilter>(out var tmf))
                {
                    tmf.sharedMesh = meshes.WorkbenchTop;
                    top.localScale = Vector3.one;
                    BoxCollider tbc = top.GetComponent<BoxCollider>() ?? top.gameObject.AddComponent<BoxCollider>();
                    if (meshes.WorkbenchTop != null)
                    {
                        tbc.center = meshes.WorkbenchTop.bounds.center;
                        tbc.size = meshes.WorkbenchTop.bounds.size;
                    }
                    tbc.isTrigger = false;
                    tbc.enabled = true;
                    EditorUtility.SetDirty(tmf);
                    EditorUtility.SetDirty(tbc);
                }
            }

            // Upgrade loose scene props.
            SwapSceneMesh("Prop_Jerrycan", meshes.Obj["Prop_Jerrycan"]);
            SwapSceneMesh("Prop_SupplyCrate", meshes.Obj["Prop_SupplyCrate"]);
            GameObject spareTire = GameObject.Find("Prop_SpareTire");
            if (spareTire != null)
            {
                Transform tm = spareTire.transform.Find("TireMesh");
                if (tm != null && tm.TryGetComponent<MeshFilter>(out var tmf)) tmf.sharedMesh = meshes.Obj["Volks601_WheelTire"];
                Transform rm = spareTire.transform.Find("RimMesh");
                if (rm != null && rm.TryGetComponent<MeshFilter>(out var rmf)) rmf.sharedMesh = meshes.Obj["Volks601_WheelRim"];
            }

            // Assign custom fabric & SSS skin materials to PlayerHandsController.
            PlayerHandsController hands = Object.FindAnyObjectByType<PlayerHandsController>(FindObjectsInactive.Include);
            if (hands != null)
            {
                var so = new SerializedObject(hands);
                SerializedProperty sm = so.FindProperty("sleeveMaterial");
                if (sm != null) sm.objectReferenceValue = mats.SleeveRed;
                SerializedProperty sk = so.FindProperty("skinMaterial");
                if (sk != null) sk.objectReferenceValue = mats.HandSkin;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(hands);
            }
        }

        private static void SetupReflectionProbes(Scene scene)
        {
            GameObject root = GameObject.Find("TestTrackWorld");
            if (root == null) return;
            RecreateManagedChild(root.transform, "ReflectionProbes", parent =>
            {
                var p1Go = new GameObject("Probe_GarageCar");
                p1Go.transform.SetParent(parent.transform, false);
                p1Go.transform.position = new Vector3(0.5f, 1.5f, -2.0f);
                var p1 = p1Go.AddComponent<ReflectionProbe>();
                p1.mode = ReflectionProbeMode.Realtime;
                p1.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                p1.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
                p1.resolution = 256;
                p1.size = new Vector3(32f, 12f, 34f);
                p1.boxProjection = true;
                p1.hdr = true;
                p1.RenderProbe();

                var p2Go = new GameObject("Probe_Highway");
                p2Go.transform.SetParent(parent.transform, false);
                p2Go.transform.position = new Vector3(0f, 3.0f, 95f);
                var p2 = p2Go.AddComponent<ReflectionProbe>();
                p2.mode = ReflectionProbeMode.Realtime;
                p2.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                p2.resolution = 128;
                p2.size = new Vector3(80f, 20f, 160f);
                p2.boxProjection = false;
                p2.hdr = true;
                p2.RenderProbe();
            });
            _ = scene;
        }

        private static void RecreateManagedChild(Transform parent, string name, System.Action<GameObject> populate)
        {
            Transform existing = parent.Find(name);
            if (existing != null) Object.DestroyImmediate(existing.gameObject);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            populate(go);
        }

        private static void AddDetail(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void AddDetailBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void CreateWaterQuad(string name, Transform parent, Vector3 localPos, Vector2 sizeXZ, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.layer = 4; // Water layer
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(sizeXZ.x, sizeXZ.y, 1f);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void CreateParticleCloud(
            Transform parent, string name, Vector3 pos, Vector3 boxSize, int maxParticles,
            float sizeMin, float sizeMax, Color tint, Material mat, float driftSpeed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = 8f;
            main.startSpeed = driftSpeed;
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = tint;
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = maxParticles / 8f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxSize;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = driftSpeed * 0.8f;
            vel.y = 0.03f;
            vel.z = driftSpeed * 0.35f;

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            colLife.color = grad;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = mat;
            pr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void SwapSceneMesh(string goName, Mesh mesh)
        {
            var go = GameObject.Find(goName);
            if (go != null && go.TryGetComponent<MeshFilter>(out var mf) && mesh != null)
            {
                mf.sharedMesh = mesh;
                EditorUtility.SetDirty(mf);
            }
        }

        private static T EnsureVolumeComponent<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet<T>(out var comp) || comp == null)
            {
                comp = profile.Add<T>(true);
            }
            comp.active = true;
            if (!AssetDatabase.Contains(comp))
            {
                AssetDatabase.AddObjectToAsset(comp, profile);
            }
            EditorUtility.SetDirty(comp);
            return comp;
        }

        private static void SetFloatIfPresent(SerializedProperty parent, string childName, float val)
        {
            var p = parent.FindPropertyRelative(childName);
            if (p != null) p.floatValue = val;
        }
    }
}
