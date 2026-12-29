using System.Collections.Generic;
using System.IO;
using RoadTrip.Core;
using RoadTrip.Interaction;
using RoadTrip.Vehicle;
using RoadTrip.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RoadTrip.Editor
{
    /// <summary>
    /// Idempotent Editor builder that builds all 7 photo-exact multi-part Sculta Eastern Bloc cars
    /// (~1970-1973) with opening/detachable doors, opening hoods &amp; trunks, compound hollow colliders,
    /// flush recessed swappable headlights &amp; taillights (distinct per-car brightness), swappable engines,
    /// Sculta wheels/tires/hubcaps, dashboards, seats, steering wheels, radios, Jalopy-style Minol Gas
    /// Stations, derelict encounter wrecks, roadside salvage loot, and the Day/Night Cycle.
    /// </summary>
    public static class EasternBlocContentBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/TestTrack.unity";
        private const string MaterialsDir = "Assets/_Project/Materials";
        private const string EBMaterialsDir = "Assets/_Project/Materials/EasternBloc";
        private const string PartsPrefabsDir = "Assets/_Project/Prefabs/Parts";
        private const string EnginePrefabsDir = "Assets/_Project/Prefabs/Engines";
        private const string VehiclePrefabsDir = "Assets/_Project/Prefabs/Vehicles";
        private const string EasternCarsPrefabsDir = "Assets/_Project/Prefabs/Vehicles/EasternBloc";
        private const string EncountersPrefabsDir = "Assets/_Project/Prefabs/Encounters";
        private const string WorldPrefabsDir = "Assets/_Project/Prefabs/World";
        private const string VehiclesDataDir = "Assets/_Project/Data/Vehicles/EasternBloc";
        private const string WorldDataDir = "Assets/_Project/Data/World";

        private const string VehiclesModelsRoot = "Assets/_Project/Art/Models/Vehicles";
        private const string LightsModelsDir = "Assets/_Project/Art/Models/ModularParts/Lights";
        private const string GasStationModelsDir = "Assets/_Project/Art/Models/GasStation";
        private const string LootModelsDir = "Assets/_Project/Art/Models/Props/Encounters";

        private const string ProfilePath = WorldDataDir + "/DesertHighwayProfile.asset";
        private const string EncounterDbPath = WorldDataDir + "/EncounterDatabase.asset";

        private sealed class CarSpec
        {
            public string Id;
            public string DisplayName;
            public Color PaintColor;
            public Color WreckColor;
            public Color RimColor;
            public Color SeatFabricColor;
            public Color SeatVinylColor;
            public Color DoorCardColor;
            public Color DoorLowerColor;
            public float MassKg;
            public float W;
            public float FrontY, RearY;
            public float FrontAxleZ, RearAxleZ, WheelY, TireR, TrackX;
            public float SillY, BeltY, RoofY;
            public float DoorY0, DoorY1, HoodY0, TrunkY1, HoodY, TrunkY;
            public float FwZ, SeatX;
            public bool Is2Door, IsRearEngine;
            public string EnginePrefabName;

            // Exact Sculta light pocket coords: Unity (X, Y, Z) = Sculta (X, Z, Y)
            public Vector3 HeadlightPosR; // mirror X for left
            public Vector3 TaillightPosR; // mirror X for left

            // Car stats
            public float Horsepower, TorqueNm, DisplacementL;
            public EngineFuelType FuelType;

            // Headlight profile
            public string HlName, HlRating;
            public float HlShortRange, HlShortAngle, HlShortInt, HlShortEm;
            public Color HlShortCol;
            public float HlLongRange, HlLongAngle, HlLongInt, HlLongEm;
            public Color HlLongCol;
            public int HlSellDm;

            // Taillight profile
            public string TlName, TlRating;
            public float TlNormalInt, TlBrakeInt, TlRange, TlNormalEm, TlBrakeEm;
            public Color TlColor;
            public int TlSellDm;
        }

        private static readonly CarSpec[] EasternCars =
        {
            new CarSpec
            {
                Id = "Lada2101", DisplayName = "1970 Lada 2101 Zhiguli",
                PaintColor = new Color(0.50f, 0.62f, 0.34f), WreckColor = new Color(0.32f, 0.35f, 0.26f),
                RimColor = new Color(0.76f, 0.78f, 0.81f),
                SeatFabricColor = new Color(0.54f, 0.34f, 0.19f), SeatVinylColor = new Color(0.44f, 0.27f, 0.14f),
                DoorCardColor = new Color(0.48f, 0.31f, 0.17f), DoorLowerColor = new Color(0.28f, 0.18f, 0.10f),
                MassKg = 955f, W = 1.61f, FrontY = 2.035f, RearY = -2.035f,
                FrontAxleZ = 1.21f, RearAxleZ = -1.21f, WheelY = -0.02f, TireR = 0.295f, TrackX = 0.695f,
                SillY = -0.14f, BeltY = 0.54f, RoofY = 1.12f,
                DoorY0 = -0.02f, DoorY1 = 0.72f, HoodY0 = 0.76f, TrunkY1 = -1.15f, HoodY = 0.535f, TrunkY = 0.53f,
                FwZ = 0.72f, SeatX = 0.33f,
                EnginePrefabName = "Engine_Golf1800_I4",
                HeadlightPosR = new Vector3(0.56f, 0.31f, 2.005f), TaillightPosR = new Vector3(0.56f, 0.28f, -2.015f),
                Horsepower = 64f, TorqueNm = 89f, DisplacementL = 1.198f, FuelType = EngineFuelType.Gasoline,
                HlName = "Lada 2101 Classic Round", HlRating = "STRONG · Classic Warm",
                HlShortRange = 40f, HlShortAngle = 62f, HlShortInt = 44f, HlShortCol = new Color(1.00f, 0.93f, 0.78f), HlShortEm = 1.9f,
                HlLongRange = 96f, HlLongAngle = 70f, HlLongInt = 115f, HlLongCol = new Color(1.00f, 0.96f, 0.85f), HlLongEm = 4.2f,
                HlSellDm = 48,
                TlName = "Lada 2101 Strip Taillight", TlRating = "Standard+",
                TlNormalInt = 1.9f, TlBrakeInt = 4.5f, TlRange = 6.8f, TlColor = new Color(0.94f, 0.10f, 0.06f), TlNormalEm = 1.8f, TlBrakeEm = 4.4f,
                TlSellDm = 28
            },
            new CarSpec
            {
                Id = "PolskiFiat125p", DisplayName = "1972 Polski Fiat 125p",
                PaintColor = new Color(0.90f, 0.89f, 0.85f), WreckColor = new Color(0.46f, 0.38f, 0.30f),
                RimColor = new Color(0.76f, 0.78f, 0.81f),
                SeatFabricColor = new Color(0.62f, 0.52f, 0.38f), SeatVinylColor = new Color(0.50f, 0.40f, 0.28f),
                DoorCardColor = new Color(0.56f, 0.46f, 0.34f), DoorLowerColor = new Color(0.34f, 0.27f, 0.20f),
                MassKg = 970f, W = 1.63f, FrontY = 2.115f, RearY = -2.115f,
                FrontAxleZ = 1.25f, RearAxleZ = -1.25f, WheelY = -0.02f, TireR = 0.305f, TrackX = 0.71f,
                SillY = -0.14f, BeltY = 0.54f, RoofY = 1.12f,
                DoorY0 = -0.02f, DoorY1 = 0.74f, HoodY0 = 0.78f, TrunkY1 = -1.19f, HoodY = 0.53f, TrunkY = 0.53f,
                FwZ = 0.74f, SeatX = 0.34f,
                EnginePrefabName = "Engine_Golf1800_I4",
                HeadlightPosR = new Vector3(0.51f, 0.31f, 2.085f), TaillightPosR = new Vector3(0.56f, 0.29f, -2.095f),
                Horsepower = 75f, TorqueNm = 114f, DisplacementL = 1.481f, FuelType = EngineFuelType.Gasoline,
                HlName = "Polski Fiat 125p Quad Halogen", HlRating = "BRIGHTEST · Quad Halogen",
                HlShortRange = 54f, HlShortAngle = 66f, HlShortInt = 72f, HlShortCol = new Color(1.00f, 0.98f, 0.92f), HlShortEm = 2.8f,
                HlLongRange = 135f, HlLongAngle = 74f, HlLongInt = 185f, HlLongCol = new Color(1.00f, 0.99f, 0.95f), HlLongEm = 6.2f,
                HlSellDm = 75,
                TlName = "Polski Fiat 125p Twin Taillight", TlRating = "Very Bright",
                TlNormalInt = 3.0f, TlBrakeInt = 6.5f, TlRange = 8.5f, TlColor = new Color(1.0f, 0.12f, 0.06f), TlNormalEm = 2.5f, TlBrakeEm = 6.0f,
                TlSellDm = 42
            },
            new CarSpec
            {
                Id = "Dacia1300", DisplayName = "1972 Dacia 1300",
                PaintColor = new Color(0.16f, 0.49f, 0.54f), WreckColor = new Color(0.26f, 0.34f, 0.33f),
                RimColor = new Color(0.76f, 0.78f, 0.81f),
                SeatFabricColor = new Color(0.28f, 0.30f, 0.33f), SeatVinylColor = new Color(0.20f, 0.22f, 0.24f),
                DoorCardColor = new Color(0.25f, 0.27f, 0.30f), DoorLowerColor = new Color(0.14f, 0.15f, 0.17f),
                MassKg = 920f, W = 1.64f, FrontY = 2.17f, RearY = -2.17f,
                FrontAxleZ = 1.24f, RearAxleZ = -1.20f, WheelY = -0.02f, TireR = 0.295f, TrackX = 0.71f,
                SillY = -0.13f, BeltY = 0.52f, RoofY = 1.11f,
                DoorY0 = -0.04f, DoorY1 = 0.70f, HoodY0 = 0.74f, TrunkY1 = -1.18f, HoodY = 0.47f, TrunkY = 0.42f,
                FwZ = 0.70f, SeatX = 0.33f,
                EnginePrefabName = "Engine_Golf1800_I4",
                HeadlightPosR = new Vector3(0.58f, 0.25f, 2.125f), TaillightPosR = new Vector3(0.54f, 0.22f, -2.145f),
                Horsepower = 54f, TorqueNm = 94f, DisplacementL = 1.289f, FuelType = EngineFuelType.Gasoline,
                HlName = "Dacia 1300 Wide Rect Headlight", HlRating = "BRIGHT · Wide Beam",
                HlShortRange = 44f, HlShortAngle = 76f, HlShortInt = 50f, HlShortCol = new Color(1.00f, 0.95f, 0.84f), HlShortEm = 2.1f,
                HlLongRange = 106f, HlLongAngle = 82f, HlLongInt = 130f, HlLongCol = new Color(1.00f, 0.97f, 0.89f), HlLongEm = 4.6f,
                HlSellDm = 55,
                TlName = "Dacia 1300 Wide Taillight", TlRating = "Bright",
                TlNormalInt = 2.2f, TlBrakeInt = 4.9f, TlRange = 7.4f, TlColor = new Color(0.95f, 0.11f, 0.06f), TlNormalEm = 2.0f, TlBrakeEm = 4.8f,
                TlSellDm = 32
            },
            new CarSpec
            {
                Id = "Moskvitch412", DisplayName = "1972 Moskvitch 412",
                PaintColor = new Color(0.74f, 0.86f, 0.83f), WreckColor = new Color(0.38f, 0.40f, 0.37f),
                RimColor = new Color(0.76f, 0.78f, 0.81f),
                SeatFabricColor = new Color(0.48f, 0.16f, 0.15f), SeatVinylColor = new Color(0.38f, 0.11f, 0.11f),
                DoorCardColor = new Color(0.44f, 0.15f, 0.14f), DoorLowerColor = new Color(0.26f, 0.09f, 0.09f),
                MassKg = 1045f, W = 1.55f, FrontY = 2.06f, RearY = -2.06f,
                FrontAxleZ = 1.20f, RearAxleZ = -1.20f, WheelY = -0.02f, TireR = 0.31f, TrackX = 0.67f,
                SillY = -0.14f, BeltY = 0.57f, RoofY = 1.18f,
                DoorY0 = -0.02f, DoorY1 = 0.72f, HoodY0 = 0.76f, TrunkY1 = -1.13f, HoodY = 0.56f, TrunkY = 0.55f,
                FwZ = 0.72f, SeatX = 0.31f,
                EnginePrefabName = "Engine_Golf1800_I4",
                HeadlightPosR = new Vector3(0.53f, 0.34f, 2.025f), TaillightPosR = new Vector3(0.65f, 0.39f, -2.04f),
                Horsepower = 75f, TorqueNm = 112f, DisplacementL = 1.478f, FuelType = EngineFuelType.Gasoline,
                HlName = "Moskvitch 412 Rally Halogen", HlRating = "VERY BRIGHT · Rally Rect",
                HlShortRange = 50f, HlShortAngle = 64f, HlShortInt = 62f, HlShortCol = new Color(0.95f, 0.98f, 1.00f), HlShortEm = 2.4f,
                HlLongRange = 122f, HlLongAngle = 72f, HlLongInt = 160f, HlLongCol = new Color(0.96f, 0.99f, 1.00f), HlLongEm = 5.4f,
                HlSellDm = 65,
                TlName = "Moskvitch 412 Bar Taillight", TlRating = "Bright",
                TlNormalInt = 2.4f, TlBrakeInt = 5.4f, TlRange = 7.8f, TlColor = new Color(0.98f, 0.10f, 0.06f), TlNormalEm = 2.1f, TlBrakeEm = 5.2f,
                TlSellDm = 36
            },
            new CarSpec
            {
                Id = "Skoda100", DisplayName = "1971 Skoda 100",
                PaintColor = new Color(0.36f, 0.68f, 0.56f), WreckColor = new Color(0.28f, 0.38f, 0.32f),
                RimColor = new Color(0.76f, 0.78f, 0.81f),
                SeatFabricColor = new Color(0.42f, 0.43f, 0.38f), SeatVinylColor = new Color(0.30f, 0.31f, 0.27f),
                DoorCardColor = new Color(0.38f, 0.39f, 0.34f), DoorLowerColor = new Color(0.22f, 0.23f, 0.20f),
                MassKg = 805f, W = 1.62f, FrontY = 2.08f, RearY = -2.08f,
                FrontAxleZ = 1.20f, RearAxleZ = -1.20f, WheelY = -0.02f, TireR = 0.295f, TrackX = 0.69f,
                SillY = -0.14f, BeltY = 0.50f, RoofY = 1.09f,
                DoorY0 = -0.02f, DoorY1 = 0.72f, HoodY0 = 0.76f, TrunkY1 = -1.10f, HoodY = 0.49f, TrunkY = 0.49f,
                FwZ = 0.72f, SeatX = 0.33f,
                IsRearEngine = true, EnginePrefabName = "Engine_Golf1800_I4",
                HeadlightPosR = new Vector3(0.56f, 0.29f, 2.035f), TaillightPosR = new Vector3(0.64f, 0.29f, -2.055f),
                Horsepower = 48f, TorqueNm = 74f, DisplacementL = 0.988f, FuelType = EngineFuelType.Gasoline,
                HlName = "Skoda 100 Recessed Round", HlRating = "MEDIUM · Warm Golden",
                HlShortRange = 33f, HlShortAngle = 58f, HlShortInt = 34f, HlShortCol = new Color(1.00f, 0.88f, 0.68f), HlShortEm = 1.5f,
                HlLongRange = 80f, HlLongAngle = 66f, HlLongInt = 86f, HlLongCol = new Color(1.00f, 0.92f, 0.74f), HlLongEm = 3.4f,
                HlSellDm = 38,
                TlName = "Skoda 100 Round Taillight", TlRating = "Standard",
                TlNormalInt = 1.4f, TlBrakeInt = 3.6f, TlRange = 6.0f, TlColor = new Color(0.92f, 0.12f, 0.05f), TlNormalEm = 1.4f, TlBrakeEm = 3.8f,
                TlSellDm = 24
            },
            new CarSpec
            {
                Id = "ZAZ968", DisplayName = "1972 ZAZ-968 Zaporozhets",
                PaintColor = new Color(0.78f, 0.13f, 0.12f), WreckColor = new Color(0.42f, 0.22f, 0.18f),
                RimColor = new Color(0.93f, 0.93f, 0.91f),
                SeatFabricColor = new Color(0.46f, 0.34f, 0.22f), SeatVinylColor = new Color(0.36f, 0.25f, 0.16f),
                DoorCardColor = new Color(0.42f, 0.30f, 0.20f), DoorLowerColor = new Color(0.24f, 0.18f, 0.12f),
                MassKg = 780f, W = 1.57f, FrontY = 1.865f, RearY = -1.865f,
                FrontAxleZ = 1.08f, RearAxleZ = -1.08f, WheelY = -0.02f, TireR = 0.285f, TrackX = 0.65f,
                SillY = -0.14f, BeltY = 0.49f, RoofY = 1.04f,
                DoorY0 = -0.26f, DoorY1 = 0.62f, HoodY0 = 0.64f, TrunkY1 = -0.98f, HoodY = 0.48f, TrunkY = 0.48f,
                FwZ = 0.61f, SeatX = 0.31f,
                Is2Door = true, IsRearEngine = true, EnginePrefabName = "Engine_Trabant601_2Stroke",
                HeadlightPosR = new Vector3(0.57f, 0.28f, 1.845f), TaillightPosR = new Vector3(0.58f, 0.27f, -1.845f),
                Horsepower = 40f, TorqueNm = 76f, DisplacementL = 1.197f, FuelType = EngineFuelType.Gasoline,
                HlName = "ZAZ-968 Vintage 6V Dome", HlRating = "DIM · 6V Yellow",
                HlShortRange = 21f, HlShortAngle = 52f, HlShortInt = 18f, HlShortCol = new Color(1.00f, 0.82f, 0.48f), HlShortEm = 1.0f,
                HlLongRange = 50f, HlLongAngle = 58f, HlLongInt = 46f, HlLongCol = new Color(1.00f, 0.86f, 0.56f), HlLongEm = 2.1f,
                HlSellDm = 28,
                TlName = "ZAZ-968 Round Vintage Tail", TlRating = "Dim",
                TlNormalInt = 0.9f, TlBrakeInt = 2.5f, TlRange = 4.6f, TlColor = new Color(0.86f, 0.14f, 0.05f), TlNormalEm = 1.0f, TlBrakeEm = 2.6f,
                TlSellDm = 20
            },
            new CarSpec
            {
                Id = "PolskiFiat126p", DisplayName = "1973 Polski Fiat 126p Maluch",
                PaintColor = new Color(0.91f, 0.91f, 0.89f), WreckColor = new Color(0.45f, 0.43f, 0.36f),
                RimColor = new Color(0.76f, 0.78f, 0.81f),
                SeatFabricColor = new Color(0.32f, 0.30f, 0.28f), SeatVinylColor = new Color(0.22f, 0.20f, 0.19f),
                DoorCardColor = new Color(0.26f, 0.24f, 0.22f), DoorLowerColor = new Color(0.14f, 0.13f, 0.12f),
                MassKg = 580f, W = 1.38f, FrontY = 1.525f, RearY = -1.525f,
                FrontAxleZ = 0.92f, RearAxleZ = -0.92f, WheelY = -0.02f, TireR = 0.255f, TrackX = 0.58f,
                SillY = -0.11f, BeltY = 0.46f, RoofY = 1.06f,
                DoorY0 = -0.26f, DoorY1 = 0.58f, HoodY0 = 0.64f, TrunkY1 = -1.28f, HoodY = 0.45f, TrunkY = 0.40f,
                FwZ = 0.57f, SeatX = 0.27f,
                Is2Door = true, IsRearEngine = true, EnginePrefabName = "Engine_Trabant601_2Stroke",
                HeadlightPosR = new Vector3(0.47f, 0.27f, 1.505f), TaillightPosR = new Vector3(0.52f, 0.25f, -1.515f),
                Horsepower = 23f, TorqueNm = 39f, DisplacementL = 0.594f, FuelType = EngineFuelType.Gasoline,
                HlName = "Fiat 126p Compact Bulb", HlRating = "DIMMEST · Compact Amber",
                HlShortRange = 18f, HlShortAngle = 48f, HlShortInt = 15f, HlShortCol = new Color(1.00f, 0.78f, 0.44f), HlShortEm = 0.85f,
                HlLongRange = 44f, HlLongAngle = 54f, HlLongInt = 38f, HlLongCol = new Color(1.00f, 0.84f, 0.52f), HlLongEm = 1.8f,
                HlSellDm = 25,
                TlName = "Fiat 126p Small Bar Tail", TlRating = "Dimmest",
                TlNormalInt = 0.8f, TlBrakeInt = 2.2f, TlRange = 4.2f, TlColor = new Color(0.84f, 0.14f, 0.05f), TlNormalEm = 0.9f, TlBrakeEm = 2.4f,
                TlSellDm = 18
            },
        };

        [MenuItem("Tools/RoadTrip/Build Eastern Bloc Content")]
        public static void BuildAll()
        {
            EnsureDir(EBMaterialsDir);
            EnsureDir(PartsPrefabsDir);
            EnsureDir(EasternCarsPrefabsDir);
            EnsureDir(EncountersPrefabsDir);
            EnsureDir(WorldPrefabsDir);
            EnsureDir(VehiclesDataDir);
            EnsureDir(WorldDataDir);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // Reuse existing high-craft PBR materials from Brukma!
            Material chrome = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_Chrome.mat") ?? GetOrCreateLit("M_EB_Chrome", new Color(0.88f, 0.90f, 0.92f), 0.92f, 0.88f);
            Material grilleBlack = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_GrilleBlack.mat") ?? GetOrCreateLit("M_EB_GrilleBlack", new Color(0.07f, 0.07f, 0.08f), 0.12f, 0.32f);
            Material rubberBlack = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_TrimDark.mat") ?? GetOrCreateLit("M_EB_DarkTrim", new Color(0.11f, 0.11f, 0.12f), 0.04f, 0.24f);
            Material tireRubber = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_TireRubber.mat") ?? GetOrCreateLit("M_EB_TireRubber", new Color(0.10f, 0.11f, 0.12f), 0f, 0.14f);
            Material hubcapSteel = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_Hubcap.mat") ?? GetOrCreateLit("M_EB_Hubcap", new Color(0.76f, 0.78f, 0.81f), 0.68f, 0.72f);
            Material amber = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_TurnSignalAmber.mat") ?? GetOrCreateLit("M_EB_Amber", new Color(0.95f, 0.46f, 0.05f), 0.04f, 0.80f);
            Material glass = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_Glass.mat") ?? GetOrCreateGlass("M_EB_Glass", new Color(0.62f, 0.78f, 0.86f, 0.36f));
            Material dashVinyl = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_DashBlackVinyl.mat") ?? GetOrCreateLit("M_EB_DashVinyl", new Color(0.11f, 0.11f, 0.12f), 0.04f, 0.32f);
            Material seatMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_TrabantSeatFabric.mat") ?? GetOrCreateLit("M_EB_Seat", new Color(0.48f, 0.40f, 0.32f), 0.0f, 0.22f);
            Material hlLens = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_HeadlightLens_Mod.mat") ?? GetOrCreateEmissive("M_EB_HeadlightLens", new Color(0.95f, 0.96f, 0.90f), Color.black, 0.94f);
            Material tlLens = GetOrCreateEmissive("M_EB_TaillightLens", new Color(0.86f, 0.10f, 0.06f), Color.black, 0.85f);

            // Existing modular parts reused cleanly inside our new cars!
            GameObject mirrorWartburg = AssetDatabase.LoadAssetAtPath<GameObject>($"{PartsPrefabsDir}/SideMirror_Wartburg.prefab");
            GameObject steeringWartburg = AssetDatabase.LoadAssetAtPath<GameObject>($"{PartsPrefabsDir}/SteeringWheel_Wartburg.prefab");
            GameObject steeringTrabant = AssetDatabase.LoadAssetAtPath<GameObject>($"{PartsPrefabsDir}/SteeringWheel_Trabant.prefab");
            GameObject radioWartburg = AssetDatabase.LoadAssetAtPath<GameObject>($"{PartsPrefabsDir}/Radio_Wartburg.prefab");

            // 1. Update existing 3 headlights with distinct per-car brightness profiles
            UpdateExistingHeadlight(PartsPrefabsDir + "/Headlight_Trabant.prefab", "Trabant 601 6V Round", "DIM · 6V Warm",
                24f, 54f, 22f, new Color(1.00f, 0.84f, 0.56f), 1.2f,
                58f, 62f, 56f, new Color(1.00f, 0.90f, 0.68f), 2.5f, 30);
            UpdateExistingHeadlight(PartsPrefabsDir + "/Headlight_Wartburg.prefab", "Wartburg 353 Rectangular", "STANDARD · Warm White",
                38f, 62f, 42f, new Color(1.00f, 0.94f, 0.80f), 1.8f,
                96f, 72f, 110f, new Color(1.00f, 0.97f, 0.88f), 4.0f, 45);
            UpdateExistingHeadlight(PartsPrefabsDir + "/Headlight_Barkas.prefab", "Barkas B1000 Truck Lamp", "UTILITY · Wide Amber",
                36f, 72f, 40f, new Color(1.00f, 0.91f, 0.70f), 1.8f,
                90f, 78f, 105f, new Color(1.00f, 0.95f, 0.80f), 3.9f, 44);

            // 2. Build 3 existing cars' swappable taillight prefabs
            GameObject tlTrabant = BuildTaillightPrefab("Taillight_Trabant", "Trabant 601 Bar Taillight", "Dim 6V",
                LightsModelsDir + "/Taillight_Trabant.obj", LightsModelsDir + "/Taillight_Lens_Trabant.obj",
                rubberBlack, tlLens, 1.0f, 2.7f, 5.0f, new Color(0.88f, 0.12f, 0.05f), 1.1f, 2.8f, 20);
            GameObject tlWartburg = BuildTaillightPrefab("Taillight_Wartburg", "Wartburg 353 Twin Taillight", "Standard",
                LightsModelsDir + "/Taillight_Wartburg.obj", LightsModelsDir + "/Taillight_Lens_Wartburg.obj",
                chrome, tlLens, 1.8f, 4.3f, 6.8f, new Color(0.94f, 0.10f, 0.06f), 1.7f, 4.2f, 28);
            GameObject tlBarkas = BuildTaillightPrefab("Taillight_Barkas", "Barkas B1000 Utility Tail", "Utility",
                LightsModelsDir + "/Taillight_Barkas.obj", LightsModelsDir + "/Taillight_Lens_Barkas.obj",
                rubberBlack, tlLens, 1.6f, 3.8f, 6.4f, new Color(0.92f, 0.11f, 0.05f), 1.5f, 3.9f, 26);

            // 3. Ensure existing 3 vehicles have TaillightSlot_L & TaillightSlot_R
            UpgradeVehicleWithTaillights(VehiclePrefabsDir + "/Trabant601.prefab", tlTrabant,
                new Vector3(-0.62f, 0.56f, -1.73f), new Vector3(0.62f, 0.56f, -1.73f));
            UpgradeVehicleWithTaillights(VehiclePrefabsDir + "/Wartburg353_1972.prefab", tlWartburg,
                new Vector3(-0.66f, 0.58f, -2.04f), new Vector3(0.66f, 0.58f, -2.04f));
            UpgradeVehicleWithTaillights(VehiclePrefabsDir + "/BarkasB1000_Truck.prefab", tlBarkas,
                new Vector3(-0.78f, 0.54f, -2.18f), new Vector3(0.78f, 0.54f, -2.18f));

            // 4. Build all 7 Sculta multi-part interactive cars + lights + wrecks!
            var allHeadlights = new List<GameObject>();
            AddIfExists(allHeadlights, PartsPrefabsDir + "/Headlight_Trabant.prefab");
            AddIfExists(allHeadlights, PartsPrefabsDir + "/Headlight_Wartburg.prefab");
            AddIfExists(allHeadlights, PartsPrefabsDir + "/Headlight_Barkas.prefab");

            var allTaillights = new List<GameObject> { tlTrabant, tlWartburg, tlBarkas };
            var drivableCars = new List<GameObject>();
            var wreckCars = new List<GameObject>();

            Material bayMetal = GetOrCreateLit("M_EB_BayMetal", new Color(0.14f, 0.15f, 0.16f), 0.28f, 0.34f);
            Material bayDetails = GetOrCreateLit("M_EB_BayDetails", new Color(0.28f, 0.30f, 0.33f), 0.48f, 0.50f);
            Material trunkLiner = GetOrCreateLit("M_EB_TrunkLiner", new Color(0.17f, 0.16f, 0.15f), 0.0f, 0.12f);
            Material intCarpet = GetOrCreateLit("M_EB_IntCarpet", new Color(0.14f, 0.13f, 0.12f), 0.0f, 0.10f);
            Material intHeadliner = GetOrCreateLit("M_EB_IntHeadliner", new Color(0.80f, 0.78f, 0.73f), 0.0f, 0.16f);
            Material intBakelite = GetOrCreateLit("M_EB_IntBakelite", new Color(0.05f, 0.05f, 0.055f), 0.05f, 0.65f);
            Material intAccentRed = GetOrCreateLit("M_EB_IntAccentRed", new Color(0.72f, 0.12f, 0.09f), 0.05f, 0.52f);
            Material intGaugeDial = GetOrCreateLit("M_EB_IntGaugeDial", new Color(0.84f, 0.82f, 0.72f), 0.08f, 0.58f);
            Material intWood = GetOrCreateLit("M_EB_IntWood", new Color(0.34f, 0.19f, 0.09f), 0.05f, 0.60f);

            foreach (CarSpec spec in EasternCars)
            {
                GameObject hl = BuildHeadlightPrefab($"Headlight_{spec.Id}", spec, chrome, hlLens);
                GameObject tl = BuildTaillightPrefab($"Taillight_{spec.Id}", spec.TlName, spec.TlRating,
                    $"{LightsModelsDir}/Taillight_{spec.Id}.obj", $"{LightsModelsDir}/Taillight_Lens_{spec.Id}.obj",
                    chrome, tlLens, spec.TlNormalInt, spec.TlBrakeInt, spec.TlRange, spec.TlColor,
                    spec.TlNormalEm, spec.TlBrakeEm, spec.TlSellDm);

                allHeadlights.Add(hl);
                allTaillights.Add(tl);

                // Glossy photo-matched paint (smoothness = 0.78) & weathered matte wreck paint
                Material paint = GetOrCreateLit($"M_EB_{spec.Id}_Paint", spec.PaintColor, 0.08f, 0.78f);
                Material wreckPaint = GetOrCreateLit($"M_EB_{spec.Id}_Wreck", spec.WreckColor, 0.02f, 0.14f);
                Material rimMat = GetOrCreateLit($"M_EB_{spec.Id}_Rim", spec.RimColor, spec.Id == "ZAZ968" ? 0.10f : 0.68f, spec.Id == "ZAZ968" ? 0.56f : 0.72f);

                // Per-car interior material dictionary matching Blender 5.3 FBX material slots
                var intMats = new Dictionary<string, Material>
                {
                    ["M_DashBlackVinyl"] = dashVinyl,
                    ["M_TrimChrome"] = chrome,
                    ["M_BakeliteBlack"] = intBakelite,
                    ["M_RubberPedal"] = rubberBlack,
                    ["M_SeatFabric"] = GetOrCreateLit($"M_EB_{spec.Id}_SeatFabric", spec.SeatFabricColor, 0.0f, 0.14f),
                    ["M_SeatVinyl"] = GetOrCreateLit($"M_EB_{spec.Id}_SeatVinyl", spec.SeatVinylColor, 0.02f, 0.42f),
                    ["M_DoorCard"] = GetOrCreateLit($"M_EB_{spec.Id}_DoorCard", spec.DoorCardColor, 0.02f, 0.40f),
                    ["M_DoorLower"] = GetOrCreateLit($"M_EB_{spec.Id}_DoorLower", spec.DoorLowerColor, 0.02f, 0.34f),
                    ["M_CarpetDark"] = intCarpet,
                    ["M_Headliner"] = intHeadliner,
                    ["M_MirrorGlass"] = chrome,
                    ["M_AccentRed"] = intAccentRed,
                    ["M_GaugeDial"] = intGaugeDial,
                    ["M_BodyPaint"] = paint,
                    ["M_WoodTrim"] = intWood,
                };
                var wreckIntMats = new Dictionary<string, Material>(intMats) { ["M_BodyPaint"] = wreckPaint };

                GameObject swPrefab = spec.Is2Door ? steeringTrabant : steeringWartburg;
                GameObject engPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{EnginePrefabsDir}/{spec.EnginePrefabName}.prefab");

                GameObject drivable = BuildMultiPartCarPrefab(spec, paint, chrome, grilleBlack, rubberBlack,
                    amber, glass, dashVinyl, seatMat, tireRubber, rimMat, bayMetal, bayDetails, trunkLiner,
                    intMats, hl, tl, mirrorWartburg, swPrefab, radioWartburg, engPrefab, isWreck: false);
                GameObject wreck = BuildMultiPartCarPrefab(spec, wreckPaint, chrome, grilleBlack, rubberBlack,
                    amber, glass, dashVinyl, seatMat, tireRubber, rubberBlack, bayMetal, bayDetails, trunkLiner,
                    wreckIntMats, hl, tl, mirrorWartburg, swPrefab, radioWartburg, engPrefab, isWreck: true);

                if (drivable != null) drivableCars.Add(drivable);
                if (wreck != null) wreckCars.Add(wreck);
            }

            // 5. Loot & Gas Station
            var lootPrefabs = BuildLootPrefabs();
            GameObject gasStation = BuildGasStationPrefab(chrome, rubberBlack);

            // 6. Update EncounterDatabase & link to DesertHighwayProfile
            EncounterDatabase db = AssetDatabase.LoadAssetAtPath<EncounterDatabase>(EncounterDbPath);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<EncounterDatabase>();
                AssetDatabase.CreateAsset(db, EncounterDbPath);
            }
            db.Configure(gasStation, wreckCars.ToArray(), lootPrefabs.ToArray(),
                allHeadlights.ToArray(), allTaillights.ToArray(),
                firstStationChunk: 2, stationInterval: 6, carChance: 0.50f, scrapChance: 0.35f);
            EditorUtility.SetDirty(db);

            InfiniteRoadProfile profile = AssetDatabase.LoadAssetAtPath<InfiniteRoadProfile>(ProfilePath);
            if (profile != null)
            {
                profile.ConfigureEncounterDatabase(db);
                EditorUtility.SetDirty(profile);
            }

            // 7. Update TestTrack.unity with ALL 7 real cars parked cleanly on flat ground + Day/Night + Economy + Gas Station!
            UpdateTestTrackScene(drivableCars, allHeadlights, allTaillights, lootPrefabs, gasStation);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[EasternBlocContentBuilder] REBUILT ALL {drivableCars.Count} multi-part Sculta cars (with opening doors, hoods, trunks, swappable engines/lights/mirrors/wheels), {wreckCars.Count} wrecks, {allHeadlights.Count} headlights, {allTaillights.Count} taillights & TestTrack.unity!");
        }

        private static void EnsureDir(string dir)
        {
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        }

        private static void AddIfExists(List<GameObject> list, string path)
        {
            GameObject g = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (g != null) list.Add(g);
        }

        private static Material GetOrCreateLit(string name, Color color, float metallic, float smoothness)
        {
            string path = $"{EBMaterialsDir}/{name}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material GetOrCreateGlass(string name, Color color)
        {
            Material m = GetOrCreateLit(name, color, 0f, 0.92f);
            if (m.HasProperty("_Surface"))
            {
                m.SetFloat("_Surface", 1f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material GetOrCreateEmissive(string name, Color baseColor, Color emColor, float smoothness)
        {
            Material m = GetOrCreateLit(name, baseColor, 0.05f, smoothness);
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emColor);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static GameObject CreateObjMeshChild(string name, Transform parent, string objPath, Material mat, Vector3 localPos = default, Quaternion localRot = default)
        {
            GameObject loaded = AssetDatabase.LoadAssetAtPath<GameObject>(objPath);
            GameObject go;
            if (loaded != null)
            {
                go = (GameObject)Object.Instantiate(loaded, parent);
                go.name = name;
                go.transform.localPosition = localPos;
                go.transform.localRotation = localRot == default ? Quaternion.identity : localRot;
                go.transform.localScale = Vector3.one;
                foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    mr.sharedMaterial = mat;
                }
            }
            else
            {
                go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = localPos;
                Debug.LogWarning($"[EasternBlocContentBuilder] Missing OBJ at {objPath}");
            }
            return go;
        }

        private static Bounds ComputeLocalBounds(GameObject go)
        {
            MeshFilter[] mfs = go.GetComponentsInChildren<MeshFilter>(true);
            bool has = false;
            Bounds b = default;
            Matrix4x4 inv = go.transform.worldToLocalMatrix;
            foreach (MeshFilter mf in mfs)
            {
                if (mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 m = inv * mf.transform.localToWorldMatrix;
                for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 corner = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3(x, y, z)));
                    if (!has) { b = new Bounds(corner, Vector3.zero); has = true; }
                    else b.Encapsulate(corner);
                }
            }
            return has ? b : new Bounds(Vector3.zero, Vector3.one);
        }

        private static void UpdateExistingHeadlight(
            string prefabPath, string displayName, string rating,
            float sRange, float sAngle, float sInt, Color sCol, float sEm,
            float lRange, float lAngle, float lInt, Color lCol, float lEm, int sellDm)
        {
            if (!File.Exists(prefabPath)) return;
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                HeadlightPart hl = root.GetComponent<HeadlightPart>();
                Light spot = root.GetComponentInChildren<Light>(true);
                MeshRenderer lens = root.transform.Find("LensMesh")?.GetComponentInChildren<MeshRenderer>(true);
                if (hl != null)
                {
                    hl.ConfigureHeadlightProfile(displayName, hl.MassKg, spot, lens, rating,
                        sRange, sAngle, sInt, sCol, sEm, lRange, lAngle, lInt, lCol, lEm);
                }
                SalvageableItem salv = root.GetComponent<SalvageableItem>() ?? root.AddComponent<SalvageableItem>();
                salv.Configure(displayName, sellDm, "Headlight");
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static GameObject BuildHeadlightPrefab(string fileName, CarSpec spec, Material bodyMat, Material lensMat)
        {
            string bodyPath = $"{LightsModelsDir}/Headlight_{spec.Id}.obj";
            string lensPath = $"{LightsModelsDir}/Headlight_Lens_{spec.Id}.obj";
            GameObject root = new GameObject(fileName);
            CreateObjMeshChild("BodyMesh", root.transform, bodyPath, bodyMat);
            GameObject lensGo = CreateObjMeshChild("LensMesh", root.transform, lensPath, lensMat);
            MeshRenderer lensMr = lensGo.GetComponentInChildren<MeshRenderer>(true);

            GameObject lightGo = new GameObject("SpotLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0f, 0.06f);
            lightGo.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
            Light spot = lightGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.enabled = false;
            spot.shadows = LightShadows.None;
            spot.range = spec.HlShortRange;
            spot.spotAngle = spec.HlShortAngle;
            spot.intensity = spec.HlShortInt;
            spot.color = spec.HlShortCol;

            SphereCollider col = root.AddComponent<SphereCollider>();
            col.center = new Vector3(0f, 0f, 0.02f);
            col.radius = 0.11f;

            root.AddComponent<HeadlightPart>().ConfigureHeadlightProfile(
                spec.HlName, 2.2f, spot, lensMr, spec.HlRating,
                spec.HlShortRange, spec.HlShortAngle, spec.HlShortInt, spec.HlShortCol, spec.HlShortEm,
                spec.HlLongRange, spec.HlLongAngle, spec.HlLongInt, spec.HlLongCol, spec.HlLongEm);

            root.AddComponent<Rigidbody>().mass = 2.2f;
            root.AddComponent<GrabbableProp>().Configure(spec.HlName, 2.2f);
            root.AddComponent<SalvageableItem>().Configure(spec.HlName, spec.HlSellDm, "Headlight");

            string path = $"{PartsPrefabsDir}/{fileName}.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildTaillightPrefab(
            string fileName, string displayName, string rating,
            string bodyPath, string lensPath, Material bodyMat, Material lensMat,
            float normalInt, float brakeInt, float range, Color col, float normalEm, float brakeEm, int sellDm)
        {
            GameObject root = new GameObject(fileName);
            CreateObjMeshChild("BodyMesh", root.transform, bodyPath, bodyMat);
            GameObject lensGo = CreateObjMeshChild("LensMesh", root.transform, lensPath, lensMat);
            MeshRenderer lensMr = lensGo.GetComponentInChildren<MeshRenderer>(true);

            GameObject lightGo = new GameObject("TailPointLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0f, -0.06f);
            Light pt = lightGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.enabled = false;
            pt.shadows = LightShadows.None;
            pt.range = range;
            pt.intensity = normalInt;
            pt.color = col;

            BoxCollider bc = root.AddComponent<BoxCollider>();
            bc.center = Vector3.zero;
            bc.size = new Vector3(0.22f, 0.14f, 0.08f);

            root.AddComponent<TaillightPart>().ConfigureTaillightProfile(
                displayName, 0.9f, pt, lensMr, rating, normalInt, brakeInt, range, col, normalEm, brakeEm);

            root.AddComponent<Rigidbody>().mass = 0.9f;
            root.AddComponent<GrabbableProp>().Configure(displayName, 0.9f);
            root.AddComponent<SalvageableItem>().Configure(displayName, sellDm, "Taillight");

            string path = $"{PartsPrefabsDir}/{fileName}.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static VehiclePartSlot CreateMountedSlot(
            Transform parent, string slotGoName, string slotLabel, VehiclePartType type,
            Vector3 localPos, Quaternion localRot, float snapRadius, Vector3 detachOffset,
            GameObject partPrefab, bool isLeft, VehicleHingedPart requiredPanel = null)
        {
            GameObject slotGo = new GameObject(slotGoName);
            slotGo.transform.SetParent(parent, false);
            slotGo.transform.localPosition = localPos;
            slotGo.transform.localRotation = localRot;

            SphereCollider trig = slotGo.AddComponent<SphereCollider>();
            trig.isTrigger = true;
            trig.radius = 0.24f;

            VehiclePart initialPart = null;
            if (partPrefab != null)
            {
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(partPrefab, slotGo.transform);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                initialPart = inst.GetComponent<VehiclePart>();
                if (inst.TryGetComponent<Rigidbody>(out var rb))
                {
                    Object.DestroyImmediate(rb);
                }
            }

            VehiclePartSlot slot = slotGo.AddComponent<VehiclePartSlot>();
            slot.ConfigureSlot(slotLabel, type, slotGo.transform, requiredPanel, snapRadius, detachOffset, initialPart, isLeft);
            return slot;
        }

        private static void UpgradeVehicleWithTaillights(string prefabPath, GameObject taillightPrefab, Vector3 leftPos, Vector3 rightPos)
        {
            if (!File.Exists(prefabPath) || taillightPrefab == null) return;
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                Transform modRoot = root.transform.Find("ModularParts") ?? root.transform;
                Transform oldL = modRoot.Find("TaillightSlot_L");
                if (oldL != null) Object.DestroyImmediate(oldL.gameObject);
                Transform oldR = modRoot.Find("TaillightSlot_R");
                if (oldR != null) Object.DestroyImmediate(oldR.gameObject);

                VehiclePartSlot tlL = CreateMountedSlot(modRoot, "TaillightSlot_L", "Left Taillight", VehiclePartType.Taillight,
                    leftPos, Quaternion.identity, 0.42f, new Vector3(-0.18f, 0.08f, -0.24f), taillightPrefab, true);
                VehiclePartSlot tlR = CreateMountedSlot(modRoot, "TaillightSlot_R", "Right Taillight", VehiclePartType.Taillight,
                    rightPos, Quaternion.identity, 0.42f, new Vector3(0.18f, 0.08f, -0.24f), taillightPrefab, false);

                VehicleLightingController lc = root.GetComponent<VehicleLightingController>();
                if (lc != null) lc.ConfigureTaillightSlots(new[] { tlL, tlR });

                ModularVehicle mv = root.GetComponent<ModularVehicle>();
                if (mv != null)
                {
                    VehiclePartSlot[] allSlots = root.GetComponentsInChildren<VehiclePartSlot>(true);
                    mv.ConfigureReferences(mv.PhysicsConfig, mv.Drivetrain.Spec, mv.Wheels,
                        mv.DriverSeatAnchor, mv.ExitDoorAnchor, mv.ChaseCameraPivot,
                        mv.EngineSlot, allSlots, mv.HoodPanel, mv.DisplayName);
                }

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static GameObject InstantiateBlenderFbxPart(
            string name, Transform parent, string fbxPath, Vector3 localPos,
            Dictionary<string, Material> materialMap, Material fallbackMat)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (asset == null)
            {
                Debug.LogWarning($"[EasternBlocContentBuilder] Missing Blender FBX at '{fbxPath}'");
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

        private static GameObject BuildMultiPartCarPrefab(
            CarSpec spec, Material paintMat, Material chromeMat, Material grilleBlack, Material rubberBlack,
            Material amberMat, Material glassMat, Material dashMat, Material seatMat,
            Material tireMat, Material rimMat, Material bayMetal, Material bayDetails, Material trunkLiner,
            Dictionary<string, Material> intMats,
            GameObject hlPrefab, GameObject tlPrefab,
            GameObject mirrorPrefab, GameObject swPrefab, GameObject radioPrefab, GameObject engPrefab, bool isWreck)
        {
            string modelDir = $"{VehiclesModelsRoot}/{spec.Id}";
            string outDir = isWreck ? EncountersPrefabsDir : EasternCarsPrefabsDir;
            string name = isWreck ? $"Wreck_{spec.Id}" : spec.Id;
            float hw = spec.W * 0.5f;

            GameObject root = new GameObject(name);
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = spec.MassKg;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            // Compound hollow chassis colliders (leaves cabin interior & door portals hollow!)
            float floorLen = Mathf.Max(1.0f, spec.DoorY1 - spec.DoorY0 + 1.2f);
            AddBoxCol(root, new Vector3(0f, spec.SillY + 0.04f, 0f), new Vector3(spec.W - 0.16f, 0.10f, floorLen));
            AddBoxCol(root, new Vector3(0f, 0.24f, 0.5f * (spec.HoodY0 + spec.FrontY)), new Vector3(spec.W - 0.14f, 0.44f, spec.FrontY - spec.HoodY0));
            AddBoxCol(root, new Vector3(0f, 0.24f, 0.5f * (spec.RearY + spec.TrunkY1)), new Vector3(spec.W - 0.14f, 0.44f, Mathf.Abs(spec.TrunkY1 - spec.RearY)));
            AddBoxCol(root, new Vector3(0f, spec.RoofY - 0.04f, -0.22f), new Vector3(spec.W - 0.48f, 0.07f, 1.15f));

            GameObject body = new GameObject("BodyVisuals");
            body.transform.SetParent(root.transform, false);

            // 1. Main sculpted ChassisShell + trim + chrome + bumpers + glass + bays + bespoke Blender 5.3 interior!
            CreateObjMeshChild("ChassisShell", body.transform, $"{modelDir}/{spec.Id}_ChassisShell.obj", paintMat);
            CreateObjMeshChild("Bumper_Front", body.transform, $"{modelDir}/{spec.Id}_BumperFront.obj", chromeMat);
            CreateObjMeshChild("Bumper_Rear", body.transform, $"{modelDir}/{spec.Id}_BumperRear.obj", chromeMat);
            CreateObjMeshChild("GrilleBlack", body.transform, $"{modelDir}/{spec.Id}_GrilleBlack.obj", grilleBlack);
            CreateObjMeshChild("ChromeTrim", body.transform, $"{modelDir}/{spec.Id}_ChromeTrim.obj", chromeMat);
            CreateObjMeshChild("RubberTrim", body.transform, $"{modelDir}/{spec.Id}_RubberTrim.obj", rubberBlack);
            CreateObjMeshChild("FrontSignals", body.transform, $"{modelDir}/{spec.Id}_FrontSignals.obj", amberMat);
            CreateObjMeshChild("GlassPanes", body.transform, $"{modelDir}/{spec.Id}_Glass.obj", glassMat);

            // Real under-hood & trunk/frunk spaces (front-engine vs rear-engine tailored!)
            CreateObjMeshChild("EngineBay", body.transform, $"{modelDir}/{spec.Id}_EngineBay.obj", bayMetal);
            CreateObjMeshChild("EngineBayDetails", body.transform, $"{modelDir}/{spec.Id}_EngineBayDetails.obj", bayDetails);
            CreateObjMeshChild("TrunkBay", body.transform, $"{modelDir}/{spec.Id}_TrunkBay.obj", trunkLiner);
            CreateObjMeshChild("SpareWheel", body.transform, $"{modelDir}/{spec.Id}_SpareWheel.obj", tireMat);

            // Car-specific multi-material Blender 5.3 interior cabin (floor, tunnel, dash, gauges, seats, pedals, shifter, headliner, pillars, visors, mirror)
            InstantiateBlenderFbxPart("InteriorCabin", body.transform, $"{modelDir}/{spec.Id}_InteriorCabin.fbx", Vector3.zero, intMats, dashMat);

            var allSlots = new List<VehiclePartSlot>();

            // 2. Opening & Detachable LEFT DOOR (DoorSlot_L -> DoorLeft_Hinge + DoorPart + SideMirrorSlot_L + Interior Card!)
            Vector3 doorHingeL = new Vector3(-hw + 0.03f, spec.BeltY - 0.24f, spec.DoorY1);
            VehiclePartSlot doorSlotL = BuildInteractiveDoor(
                body.transform, "DoorSlot_L", "Driver Door", true, doorHingeL, spec,
                $"{modelDir}/{spec.Id}_DoorLeft.obj", $"{modelDir}/{spec.Id}_DoorLeftChrome.obj",
                $"{modelDir}/{spec.Id}_DoorLeftGlass.obj", $"{modelDir}/{spec.Id}_DoorLeftInterior.fbx",
                paintMat, chromeMat, glassMat, intMats, dashMat, mirrorPrefab);
            allSlots.Add(doorSlotL);

            // 3. Opening & Detachable RIGHT DOOR
            Vector3 doorHingeR = new Vector3(hw - 0.03f, spec.BeltY - 0.24f, spec.DoorY1);
            VehiclePartSlot doorSlotR = BuildInteractiveDoor(
                body.transform, "DoorSlot_R", "Passenger Door", false, doorHingeR, spec,
                $"{modelDir}/{spec.Id}_DoorRight.obj", $"{modelDir}/{spec.Id}_DoorRightChrome.obj",
                $"{modelDir}/{spec.Id}_DoorRightGlass.obj", $"{modelDir}/{spec.Id}_DoorRightInterior.fbx",
                paintMat, chromeMat, glassMat, intMats, dashMat, null);
            allSlots.Add(doorSlotR);

            // 4. Opening HOOD (front hinge at cowl edge, swings UP -60 deg!)
            Vector3 hoodPivot = new Vector3(0f, spec.HoodY + 0.02f, spec.HoodY0);
            VehicleHingedPart hoodHinge = BuildHingedLid(
                body.transform, "Hood_Hinge", "Hood_Mesh", $"{modelDir}/{spec.Id}_Hood.obj",
                hoodPivot, paintMat, "Hood", HingedPanelKind.Hood, -60f,
                new Vector3(0f, -0.02f, (spec.FrontY - spec.HoodY0) * 0.48f),
                new Vector3(spec.W - 0.24f, 0.08f, spec.FrontY - spec.HoodY0 - 0.08f), 14f);

            // 5. Opening TRUNK LID (hinge at rear-window deck edge, swings UP +68 deg!)
            Vector3 trunkPivot = new Vector3(0f, spec.TrunkY + 0.02f, spec.TrunkY1);
            float trunkLen = Mathf.Max(0.24f, Mathf.Abs(spec.TrunkY1 - spec.RearY));
            VehicleHingedPart trunkHinge = BuildHingedLid(
                body.transform, "TrunkLid_Hinge", "TrunkLid_Mesh", $"{modelDir}/{spec.Id}_TrunkLid.obj",
                trunkPivot, paintMat, spec.IsRearEngine ? "Engine Lid" : "Trunk Lid", HingedPanelKind.Trunk, 68f,
                new Vector3(0f, -0.02f, -trunkLen * 0.48f),
                new Vector3(spec.W - 0.26f, 0.08f, trunkLen - 0.06f), 11f);

            // 6. Swappable Engine Bay Slot (front bay for front-engine, rear bay for Škoda/ZAZ/126p!)
            VehiclePartSlot engineSlot = null;
            if (engPrefab != null)
            {
                Vector3 engPos = spec.IsRearEngine
                    ? new Vector3(0f, 0.06f, 0.5f * (spec.RearY + spec.TrunkY1))
                    : new Vector3(0f, 0.06f, 0.5f * (spec.HoodY0 + spec.FrontY) - 0.06f);
                engineSlot = CreateMountedSlot(root.transform, "EngineSlot", "Engine Bay", VehiclePartType.Engine,
                    engPos, Quaternion.identity, 0.85f, new Vector3(0f, 0.30f, 0f),
                    isWreck ? null : engPrefab, false, spec.IsRearEngine ? trunkHinge : hoodHinge);
                allSlots.Add(engineSlot);
            }

            // 7. Flush Recessed Swappable Headlights & Taillights (at exact Sculta pocket coordinates!)
            GameObject modRoot = new GameObject("ModularParts");
            modRoot.transform.SetParent(root.transform, false);

            Vector3 hlPosL = new Vector3(-spec.HeadlightPosR.x, spec.HeadlightPosR.y, spec.HeadlightPosR.z);
            Vector3 tlPosL = new Vector3(-spec.TaillightPosR.x, spec.TaillightPosR.y, spec.TaillightPosR.z);

            VehiclePartSlot hlL = CreateMountedSlot(modRoot.transform, "HeadlightSlot_L", "Left Headlight", VehiclePartType.Headlight,
                hlPosL, Quaternion.identity, 0.44f, new Vector3(-0.18f, 0.12f, 0.24f), hlPrefab, true);
            VehiclePartSlot hlR = CreateMountedSlot(modRoot.transform, "HeadlightSlot_R", "Right Headlight", VehiclePartType.Headlight,
                spec.HeadlightPosR, Quaternion.identity, 0.44f, new Vector3(0.18f, 0.12f, 0.24f), hlPrefab, false);

            VehiclePartSlot tlL = CreateMountedSlot(modRoot.transform, "TaillightSlot_L", "Left Taillight", VehiclePartType.Taillight,
                tlPosL, Quaternion.identity, 0.44f, new Vector3(-0.18f, 0.10f, -0.24f), tlPrefab, true);
            VehiclePartSlot tlR = CreateMountedSlot(modRoot.transform, "TaillightSlot_R", "Right Taillight", VehiclePartType.Taillight,
                spec.TaillightPosR, Quaternion.identity, 0.44f, new Vector3(0.18f, 0.10f, -0.24f), tlPrefab, false);
            allSlots.Add(hlL); allSlots.Add(hlR); allSlots.Add(tlL); allSlots.Add(tlR);

            // 8. Sculta Revolved Tire + Vented Rim + Domed Hubcap Wheels (4 suspension modules!)
            var wheelModules = new List<WheelSuspensionModule>(4);
            Vector3[] wOffsets =
            {
                new Vector3(-spec.TrackX, spec.WheelY, spec.FrontAxleZ),
                new Vector3( spec.TrackX, spec.WheelY, spec.FrontAxleZ),
                new Vector3(-spec.TrackX, spec.WheelY, spec.RearAxleZ),
                new Vector3( spec.TrackX, spec.WheelY, spec.RearAxleZ),
            };
            string[] wNames = { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" };
            for (int i = 0; i < 4; i++)
            {
                bool isFront = i < 2;
                bool isLeft = (i % 2) == 0;
                GameObject wGo = new GameObject(wNames[i]);
                wGo.transform.SetParent(root.transform, false);
                wGo.transform.localPosition = wOffsets[i];

                GameObject steer = new GameObject("SteerPivot");
                steer.transform.SetParent(wGo.transform, false);
                GameObject spin = new GameObject("SpinPivot");
                spin.transform.SetParent(steer.transform, false);
                Quaternion flip = isLeft ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;

                CreateObjMeshChild("Tire", spin.transform, $"{modelDir}/{spec.Id}_WheelTire.obj", tireMat, Vector3.zero, flip);
                CreateObjMeshChild("Rim", spin.transform, $"{modelDir}/{spec.Id}_WheelRim.obj", rimMat, Vector3.zero, flip);
                CreateObjMeshChild("Hubcap", spin.transform, $"{modelDir}/{spec.Id}_WheelHubcap.obj", chromeMat, Vector3.zero, flip);

                WheelSuspensionModule mod = wGo.AddComponent<WheelSuspensionModule>();
                mod.ConfigureRole(isFront, isFront, spec.IsRearEngine ? !isFront : isFront, isLeft, steer.transform, spin.transform, null);
                wheelModules.Add(mod);
            }

            // 9. Steering Wheel & Radio slots (synced to Blender steering column shroud tip!)
            VehiclePartSlot swSlot = CreateMountedSlot(modRoot.transform, "SteeringWheelSlot", "Steering Wheel", VehiclePartType.SteeringWheel,
                new Vector3(-spec.SeatX, spec.BeltY + 0.04f, spec.FwZ - 0.36f), Quaternion.Euler(20f, 0f, 0f), 0.38f, new Vector3(0f, 0f, -0.20f),
                swPrefab, false);
            allSlots.Add(swSlot);
            if (!isWreck && radioPrefab != null)
            {
                allSlots.Add(CreateMountedSlot(modRoot.transform, "RadioSlot", "Radio Bay", VehiclePartType.Radio,
                    new Vector3(0f, spec.BeltY - 0.02f, spec.DoorY1 - 0.16f), Quaternion.identity, 0.34f, new Vector3(0f, 0f, -0.22f),
                    radioPrefab, false));
            }

            // 10. Anchors, Lighting, Fuel Tank, Physics & Engine Specs
            Transform drvAnchor = CreateAnchor(root.transform, "DriverSeatAnchor", new Vector3(-spec.W * 0.21f, spec.BeltY + 0.30f, spec.DoorY0 + 0.18f));
            Transform passAnchor = CreateAnchor(root.transform, "PassengerSeatAnchor", new Vector3(spec.W * 0.21f, spec.BeltY + 0.30f, spec.DoorY0 + 0.18f));
            Transform exitAnchor = CreateAnchor(root.transform, "ExitDoorAnchor", new Vector3(-hw - 0.85f, 0.08f, spec.DoorY0 + 0.22f));
            Transform chasePivot = CreateAnchor(root.transform, "ChaseCameraPivot", new Vector3(0f, 0.72f, 0f));

            VehicleLightingController lighting = root.AddComponent<VehicleLightingController>();
            lighting.Configure(new[] { hlL, hlR }, null, null, new[] { tlL, tlR });

            VehiclePhysicsConfig physCfg = GetOrCreatePhysicsConfig(spec);
            EngineSpecConfig engSpec = GetOrCreateEngineSpec(spec);

            FluidContainer tank = root.AddComponent<FluidContainer>();
            tank.Configure($"{spec.DisplayName} Tank", 36f, isWreck ? 2.5f : 26f, 0f, 0f, 0f);
            root.AddComponent<VehicleFuelSystem>().Configure(tank, null, null);

            ModularVehicle mv = root.AddComponent<ModularVehicle>();
            mv.ConfigureReferences(physCfg, engSpec, wheelModules.ToArray(), drvAnchor, exitAnchor, chasePivot,
                engineSlot, allSlots.ToArray(), hoodHinge, isWreck ? $"Abandoned {spec.DisplayName}" : spec.DisplayName);
            mv.ConfigureModularRefs(passAnchor, swSlot, lighting);

            if (!isWreck)
            {
                // Clickable Driver & Passenger Seats
                CreateSeatSpot(root.transform, "DriverSeatSpot", SeatRole.Driver, mv, drvAnchor, new Vector3(-spec.W * 0.21f, spec.SillY + 0.42f, spec.DoorY0 + 0.24f));
                CreateSeatSpot(root.transform, "PassengerSeatSpot", SeatRole.Passenger, mv, passAnchor, new Vector3(spec.W * 0.21f, spec.SillY + 0.42f, spec.DoorY0 + 0.24f));

                // Clickable Dashboard Headlight Switch & Ignition Switch
                CreateDashSwitch(modRoot.transform, "HeadlightSwitch", new Vector3(-spec.W * 0.30f, spec.BeltY + 0.02f, spec.DoorY1 - 0.16f), VehicleControlKind.HeadlightSwitch, mv, amberMat);
                CreateDashSwitch(modRoot.transform, "IgnitionSwitch", new Vector3(-spec.W * 0.12f, spec.BeltY + 0.02f, spec.DoorY1 - 0.16f), VehicleControlKind.Ignition, mv, chromeMat);

                root.AddComponent<VehicleAudioController>();
                root.AddComponent<VehicleInputBridge>();
            }
            else
            {
                rb.linearDamping = 2.0f;
                rb.angularDamping = 2.0f;
            }

            string path = $"{outDir}/{name}.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static VehiclePartSlot BuildInteractiveDoor(
            Transform body, string slotName, string label, bool isLeft, Vector3 hingeLocalPos, CarSpec spec,
            string doorObj, string chromeObj, string glassObj, string intFbx,
            Material paintMat, Material chromeMat, Material glassMat,
            Dictionary<string, Material> intMats, Material fallbackIntMat, GameObject mirrorPrefab)
        {
            GameObject slotGo = new GameObject(slotName);
            slotGo.transform.SetParent(body, false);
            slotGo.transform.localPosition = hingeLocalPos;
            BoxCollider trig = slotGo.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0f, 0.20f, -(spec.DoorY1 - spec.DoorY0) * 0.5f);
            trig.size = new Vector3(0.24f, 0.95f, spec.DoorY1 - spec.DoorY0 + 0.08f);

            GameObject hingeGo = new GameObject(isLeft ? "DoorLeft_Hinge" : "DoorRight_Hinge");
            hingeGo.transform.SetParent(slotGo.transform, false);
            hingeGo.transform.localPosition = Vector3.zero;

            // Offset children by -hingeLocalPos so car-origin Sculta & Blender meshes snap seamlessly to 0.0mm shutlines!
            CreateObjMeshChild(isLeft ? "DoorLeft_Mesh" : "DoorRight_Mesh", hingeGo.transform, doorObj, paintMat, -hingeLocalPos);
            CreateObjMeshChild(isLeft ? "DoorLeft_Chrome" : "DoorRight_Chrome", hingeGo.transform, chromeObj, chromeMat, -hingeLocalPos);
            CreateObjMeshChild(isLeft ? "DoorLeft_Glass" : "DoorRight_Glass", hingeGo.transform, glassObj, glassMat, -hingeLocalPos);
            InstantiateBlenderFbxPart(isLeft ? "DoorLeft_Interior" : "DoorRight_Interior", hingeGo.transform, intFbx, -hingeLocalPos, intMats, fallbackIntMat);

            float dLen = spec.DoorY1 - spec.DoorY0;
            GameObject colGo = new GameObject("DoorLowerCollider");
            colGo.transform.SetParent(hingeGo.transform, false);
            colGo.transform.localPosition = new Vector3(0f, 0.02f, -dLen * 0.5f);
            BoxCollider bc = colGo.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.14f, 0.58f, dLen * 0.96f);

            VehicleHingedPart vh = hingeGo.AddComponent<VehicleHingedPart>();
            vh.Configure(label, HingedPanelKind.Door, Vector3.up, isLeft ? 72f : -72f, new Vector3(0f, 0f, -dLen * 0.48f), 16f, 2.8f);

            DoorPart dp = hingeGo.AddComponent<DoorPart>();
            dp.ConfigureDoor(isLeft ? VehiclePartType.DoorLeft : VehiclePartType.DoorRight, label, 16f);
            hingeGo.AddComponent<GrabbableProp>().Configure(label, 16f);

            if (mirrorPrefab != null)
            {
                Vector3 mOff = new Vector3(isLeft ? -0.06f : 0.06f, 0.28f, -0.18f);
                CreateMountedSlot(hingeGo.transform, isLeft ? "SideMirrorSlot_L" : "SideMirrorSlot_R",
                    isLeft ? "Left Side Mirror" : "Right Side Mirror", VehiclePartType.SideMirror,
                    mOff, Quaternion.identity, 0.36f, new Vector3(isLeft ? -0.22f : 0.22f, 0f, 0f), mirrorPrefab, isLeft);
            }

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

            CreateObjMeshChild(meshName, hingeGo.transform, objPath, mat, -pivotLocalPos);

            BoxCollider bc = hingeGo.AddComponent<BoxCollider>();
            bc.center = comLocal;
            bc.size = colSize;

            VehicleHingedPart vh = hingeGo.AddComponent<VehicleHingedPart>();
            vh.Configure(displayName, kind, Vector3.right, openAngleDeg, comLocal, massKg, 2.6f);
            return vh;
        }

        private static void AddBoxCol(GameObject root, Vector3 center, Vector3 size)
        {
            BoxCollider bc = root.AddComponent<BoxCollider>();
            bc.center = center;
            bc.size = size;
        }

        private static void CreateSeatSpot(Transform parent, string name, SeatRole role, ModularVehicle mv, Transform anchor, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(0.46f, 0.54f, 0.50f);
            go.AddComponent<VehicleSeatSpot>().Configure(role, mv, anchor);
        }

        private static void CreateDashSwitch(Transform parent, string name, Vector3 localPos, VehicleControlKind kind, ModularVehicle mv, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * 0.042f;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            go.GetComponent<BoxCollider>().size = Vector3.one * 1.8f;
            go.AddComponent<VehicleInteractiveControl>().ConfigureVehicleControl(kind, mv);
        }

        private static VehiclePhysicsConfig GetOrCreatePhysicsConfig(CarSpec spec)
        {
            string path = $"{VehiclesDataDir}/{spec.Id}_PhysicsConfig.asset";
            VehiclePhysicsConfig cfg = AssetDatabase.LoadAssetAtPath<VehiclePhysicsConfig>(path);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<VehiclePhysicsConfig>();
                cfg.ResetDefaults();
                AssetDatabase.CreateAsset(cfg, path);
            }
            cfg.ConfigureChassisAndSuspension(
                massKg: spec.MassKg,
                comOffset: new Vector3(0f, 0.28f, spec.IsRearEngine ? -0.18f : 0.12f),
                spring: Mathf.Lerp(18000f, 26000f, Mathf.InverseLerp(580f, 1050f, spec.MassKg)),
                damper: 2250f,
                antiRoll: 6200f,
                maxForce: 24000f,
                restLen: 0.30f,
                travel: 0.22f,
                radius: spec.TireR,
                width: 0.176f);
            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        private static EngineSpecConfig GetOrCreateEngineSpec(CarSpec spec)
        {
            string path = $"{VehiclesDataDir}/{spec.Id}_EngineSpec.asset";
            EngineSpecConfig eng = AssetDatabase.LoadAssetAtPath<EngineSpecConfig>(path);
            if (eng == null)
            {
                eng = ScriptableObject.CreateInstance<EngineSpecConfig>();
                AssetDatabase.CreateAsset(eng, path);
            }
            AnimationCurve curve = new AnimationCurve(
                new Keyframe(0.0f, 0.38f, 0f, 1.0f),
                new Keyframe(0.35f, 0.78f, 0.8f, 0.7f),
                new Keyframe(0.62f, 1.00f, 0f, -0.4f),
                new Keyframe(1.0f, 0.55f, -1.2f, 0f));
            eng.Configure(
                $"{spec.DisplayName} Engine ({spec.DisplacementL:0.0}L)",
                spec.FuelType,
                spec.Id == "ZAZ968" || spec.Id == "PolskiFiat126p" ? EngineCoolingType.AirCooled : EngineCoolingType.WaterCooled,
                spec.DisplacementL, spec.Horsepower, spec.TorqueNm,
                idle: 820f, redline: 5400f, upshift: 4400f, downshift: 1700f,
                fuelL100Km: Mathf.Lerp(6.2f, 9.8f, Mathf.InverseLerp(0.6f, 1.5f, spec.DisplacementL)),
                oilL: 3.5f, weightKg: Mathf.Lerp(58f, 118f, Mathf.InverseLerp(0.6f, 1.5f, spec.DisplacementL)),
                engineBrakeNm: 24f, curve: curve);
            EditorUtility.SetDirty(eng);
            return eng;
        }

        private static List<GameObject> BuildLootPrefabs()
        {
            var defs = new (string file, string label, float targetHeight, float mass, int valueDm, Color col)[]
            {
                ("Loot_Suitcase",   "Vintage Leather Suitcase", 0.44f, 4.5f, 48, new Color(0.42f, 0.24f, 0.14f)),
                ("Loot_Toolbox",    "Steel Mechanic Toolbox",   0.26f, 6.2f, 55, new Color(0.68f, 0.18f, 0.14f)),
                ("Loot_CarBattery", "12V Car Battery",          0.22f, 11.5f, 40, new Color(0.16f, 0.18f, 0.20f)),
                ("Loot_OilCan",     "Metal Motor Oil Can",      0.30f, 3.0f, 24, new Color(0.76f, 0.56f, 0.16f)),
            };

            var list = new List<GameObject>();
            foreach (var d in defs)
            {
                Material mat = GetOrCreateLit($"M_EB_{d.file}", d.col, d.file == "Loot_Toolbox" || d.file == "Loot_OilCan" ? 0.45f : 0.05f, 0.36f);
                GameObject root = new GameObject(d.file);
                GameObject meshGo = CreateObjMeshChild("Mesh", root.transform, $"{LootModelsDir}/{d.file}.obj", mat);
                Bounds mb = ComputeLocalBounds(meshGo);
                if (mb.size.y > 0.01f)
                {
                    float s = d.targetHeight / mb.size.y;
                    meshGo.transform.localScale = Vector3.one * s;
                    Bounds sb = ComputeLocalBounds(meshGo);
                    meshGo.transform.localPosition = new Vector3(-sb.center.x, -sb.center.y, -sb.center.z);
                }

                Bounds finalB = ComputeLocalBounds(root);
                BoxCollider bc = root.AddComponent<BoxCollider>();
                bc.center = finalB.center;
                bc.size = Vector3.Max(finalB.size, Vector3.one * 0.14f);

                root.AddComponent<Rigidbody>().mass = d.mass;
                root.AddComponent<GrabbableProp>().Configure(d.label, d.mass);
                root.AddComponent<SalvageableItem>().Configure(d.label, d.valueDm, "Salvage");

                string path = $"{EncountersPrefabsDir}/{d.file}.prefab";
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
                Object.DestroyImmediate(root);
                list.Add(saved);
            }
            return list;
        }

        private static GameObject BuildGasStationPrefab(Material chromeMat, Material darkMat)
        {
            Material concrete = GetOrCreateLit("M_EB_StationConcrete", new Color(0.50f, 0.49f, 0.46f), 0f, 0.18f);
            Material minolYellow = GetOrCreateLit("M_EB_MinolYellow", new Color(0.90f, 0.72f, 0.12f), 0.04f, 0.36f);
            Material minolRed = GetOrCreateLit("M_EB_MinolRed", new Color(0.76f, 0.16f, 0.12f), 0.04f, 0.38f);
            Material kioskWall = GetOrCreateLit("M_EB_KioskWall", new Color(0.78f, 0.74f, 0.65f), 0f, 0.22f);
            Material kioskGlass = GetOrCreateLit("M_EB_KioskGlass", new Color(0.35f, 0.48f, 0.54f), 0.2f, 0.85f);
            Material signGlow = GetOrCreateEmissive("M_EB_StationSign", new Color(1.0f, 0.86f, 0.32f), new Color(1.0f, 0.78f, 0.26f) * 2.4f, 0.5f);
            Material binGreen = GetOrCreateLit("M_EB_SellBin", new Color(0.24f, 0.46f, 0.28f), 0.2f, 0.30f);

            GameObject root = new GameObject("GasStation_EastBloc");
            CreateBox("ConcretePad", root.transform, new Vector3(0f, 0.08f, 0f), new Vector3(14f, 0.22f, 18f), concrete, true);
            CreateBox("CanopyRoof", root.transform, new Vector3(-1.8f, 4.35f, 0f), new Vector3(7.4f, 0.38f, 10.6f), minolYellow, true);
            CreateBox("CanopyStripe", root.transform, new Vector3(-1.8f, 4.36f, 0f), new Vector3(7.48f, 0.14f, 10.68f), minolRed, false);
            CreateBox("Pillar_FL", root.transform, new Vector3(-4.2f, 2.2f, 4.2f), new Vector3(0.32f, 4.3f, 0.32f), darkMat, true);
            CreateBox("Pillar_RL", root.transform, new Vector3(-4.2f, 2.2f, -4.2f), new Vector3(0.32f, 4.3f, 0.32f), darkMat, true);
            CreateBox("Pillar_FR", root.transform, new Vector3(0.6f, 2.2f, 4.2f), new Vector3(0.32f, 4.3f, 0.32f), darkMat, true);
            CreateBox("Pillar_RR", root.transform, new Vector3(0.6f, 2.2f, -4.2f), new Vector3(0.32f, 4.3f, 0.32f), darkMat, true);
            CreateBox("SignPole", root.transform, new Vector3(-5.8f, 3.0f, 6.8f), new Vector3(0.24f, 6.0f, 0.24f), darkMat, true);
            GameObject signBox = CreateBox("SignBoard", root.transform, new Vector3(-5.8f, 6.0f, 6.8f), new Vector3(0.42f, 1.8f, 2.4f), signGlow, false);
            CreateBox("KioskBody", root.transform, new Vector3(3.8f, 1.55f, 0f), new Vector3(3.6f, 2.9f, 5.4f), kioskWall, true);
            CreateBox("KioskRoof", root.transform, new Vector3(3.8f, 3.12f, 0f), new Vector3(4.2f, 0.28f, 6.0f), minolRed, true);
            CreateBox("KioskWindow", root.transform, new Vector3(1.98f, 1.72f, 0f), new Vector3(0.08f, 1.2f, 3.2f), kioskGlass, false);
            CreateBox("PumpIsland", root.transform, new Vector3(-1.8f, 0.24f, 0f), new Vector3(1.3f, 0.16f, 5.8f), concrete, true);

            CreateFuelPump("Pump_Benzin", root.transform, new Vector3(-1.8f, 0.32f, 1.6f), minolRed, "Benzin 92 (Gasoline)", FluidType.Gasoline, 2, 5f);
            CreateFuelPump("Pump_Oil2T", root.transform, new Vector3(-1.8f, 0.32f, -1.6f), minolYellow, "2-Stroke Oil (2T)", FluidType.TwoStrokeOil, 4, 2f);

            GameObject sellZoneGo = new GameObject("SellCounterZone");
            sellZoneGo.transform.SetParent(root.transform, false);
            sellZoneGo.transform.localPosition = new Vector3(1.6f, 0.19f, 4.4f);
            CreateBox("BinBase", sellZoneGo.transform, new Vector3(0f, 0.42f, 0f), new Vector3(2.2f, 0.84f, 1.3f), binGreen, true);
            CreateBox("BinSign", sellZoneGo.transform, new Vector3(0f, 1.35f, -0.58f), new Vector3(1.8f, 0.45f, 0.10f), minolYellow, false);
            sellZoneGo.AddComponent<SellCounterZone>().Configure(new Vector3(0f, 1.15f, 0f), new Vector3(2.4f, 1.6f, 1.6f));

            GameObject lamp1Go = new GameObject("CanopyLight_1");
            lamp1Go.transform.SetParent(root.transform, false);
            lamp1Go.transform.localPosition = new Vector3(-1.8f, 4.0f, 2.2f);
            Light l1 = lamp1Go.AddComponent<Light>();
            l1.type = LightType.Point; l1.range = 18f; l1.intensity = 22f; l1.color = new Color(1.0f, 0.88f, 0.62f); l1.enabled = false;

            GameObject lamp2Go = new GameObject("CanopyLight_2");
            lamp2Go.transform.SetParent(root.transform, false);
            lamp2Go.transform.localPosition = new Vector3(-1.8f, 4.0f, -2.2f);
            Light l2 = lamp2Go.AddComponent<Light>();
            l2.type = LightType.Point; l2.range = 18f; l2.intensity = 22f; l2.color = new Color(1.0f, 0.88f, 0.62f); l2.enabled = false;

            root.AddComponent<NightAutoLight>().Configure(new[] { l1, l2 }, new[] { signBox.GetComponent<MeshRenderer>() }, new Color(1.0f, 0.84f, 0.36f), 2.8f);

            string path = $"{WorldPrefabsDir}/GasStation_EastBloc.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static void CreateFuelPump(string name, Transform parent, Vector3 localPos, Material mat,
            string label, FluidType type, int priceDm, float litersPerClick)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            GameObject mesh = CreateObjMeshChild("PumpMesh", go.transform, GasStationModelsDir + "/GasPump_EastBloc.obj", mat);
            Bounds mb = ComputeLocalBounds(mesh);
            if (mb.size.y > 0.05f)
            {
                float s = 1.55f / mb.size.y;
                mesh.transform.localScale = Vector3.one * s;
                Bounds sb = ComputeLocalBounds(mesh);
                mesh.transform.localPosition = new Vector3(-sb.center.x, -sb.min.y, -sb.center.z);
            }
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.78f, 0f);
            bc.size = new Vector3(0.75f, 1.55f, 0.55f);
            go.AddComponent<FuelPumpInteractable>().Configure(label, type, priceDm, litersPerClick);
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool withCollider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!withCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static Transform CreateAnchor(Transform parent, string name, Vector3 pos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            return go.transform;
        }

        private static void UpdateTestTrackScene(
            List<GameObject> drivableCars, List<GameObject> allHeadlights, List<GameObject> allTaillights,
            List<GameObject> lootPrefabs, GameObject gasStationPrefab)
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            GameObject oldDn = GameObject.Find("DayNightCycle");
            if (oldDn != null) Object.DestroyImmediate(oldDn);
            GameObject dnGo = new GameObject("DayNightCycle");
            DayNightCycleController dn = dnGo.AddComponent<DayNightCycleController>();
            Light dirLight = GameObject.Find("Directional Light")?.GetComponent<Light>() ?? RenderSettings.sun;
            Material skyMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/M_DesertSkybox.mat") ?? RenderSettings.skybox;
            dn.Configure(dirLight, skyMat, startHour: 16.5f);

            GameObject oldEco = GameObject.Find("PlayerEconomy");
            if (oldEco != null) Object.DestroyImmediate(oldEco);
            new GameObject("PlayerEconomy").AddComponent<PlayerEconomy>();

            GameObject oldShow = GameObject.Find("EasternBlocShowcase");
            if (oldShow != null) Object.DestroyImmediate(oldShow);
            GameObject showRoot = new GameObject("EasternBlocShowcase");

            // Park ALL 7 rebuilt photo-exact multi-part cars in a clean row along the starter shoulder!
            for (int i = 0; i < drivableCars.Count; i++)
            {
                GameObject carPrefab = drivableCars[i];
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(carPrefab, scene);
                inst.transform.SetParent(showRoot.transform, true);
                inst.name = carPrefab.name;
                // First 4 parked angled toward starter garage lot, next 3 slightly further down
                float px = 10.0f + (i % 4) * 3.6f;
                float pz = i < 4 ? -9.0f : -16.0f;
                float groundY = Terrain.activeTerrain != null
                    ? Terrain.activeTerrain.SampleHeight(new Vector3(px, 0f, pz)) + Terrain.activeTerrain.transform.position.y
                    : 0f;
                if (Physics.Raycast(new Vector3(px, 20f, pz), Vector3.down, out RaycastHit hit, 40f))
                {
                    groundY = Mathf.Max(groundY, hit.point.y);
                }
                groundY = Mathf.Max(0f, groundY);
                float py = groundY + EasternCars[i].TireR - EasternCars[i].WheelY + 0.04f;
                inst.transform.SetPositionAndRotation(new Vector3(px, py, pz), Quaternion.Euler(0f, -15f, 0f));
            }

            // Spare swappable headlights & taillights rack beside garage
            float lx = -6.5f;
            for (int i = 0; i < allHeadlights.Count; i++)
            {
                GameObject hl = (GameObject)PrefabUtility.InstantiatePrefab(allHeadlights[i], scene);
                hl.transform.SetParent(showRoot.transform, true);
                hl.name = $"Demo_{allHeadlights[i].name}";
                hl.transform.SetPositionAndRotation(new Vector3(lx - (i % 5) * 0.65f, 0.5f, -8.5f - (i / 5) * 0.8f), Quaternion.identity);
            }
            for (int i = 0; i < Mathf.Min(5, allTaillights.Count); i++)
            {
                GameObject tl = (GameObject)PrefabUtility.InstantiatePrefab(allTaillights[i], scene);
                tl.transform.SetParent(showRoot.transform, true);
                tl.name = $"Demo_{allTaillights[i].name}";
                tl.transform.SetPositionAndRotation(new Vector3(lx - i * 0.65f, 0.5f, -10.5f), Quaternion.identity);
            }

            if (gasStationPrefab != null)
            {
                GameObject gs = (GameObject)PrefabUtility.InstantiatePrefab(gasStationPrefab, scene);
                gs.transform.SetParent(showRoot.transform, true);
                gs.name = "StarterGasStation_Minol";
                gs.transform.SetPositionAndRotation(new Vector3(17.5f, 0.0f, 24f), Quaternion.identity);
            }

            for (int i = 0; i < Mathf.Min(2, lootPrefabs.Count); i++)
            {
                GameObject loot = (GameObject)PrefabUtility.InstantiatePrefab(lootPrefabs[i], scene);
                loot.transform.SetParent(showRoot.transform, true);
                loot.name = $"Starter_{lootPrefabs[i].name}";
                loot.transform.SetPositionAndRotation(new Vector3(6.8f + i * 1.1f, 0.5f, -10.5f), Quaternion.identity);
            }

            InfiniteRoadManager roadMgr = Object.FindAnyObjectByType<InfiniteRoadManager>();
            if (roadMgr != null) roadMgr.RebuildEditorPreviewNow();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }
}
