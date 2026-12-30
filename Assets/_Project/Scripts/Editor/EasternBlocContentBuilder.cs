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
    /// Idempotent Editor builder that builds the curated 8-vehicle Eastern Bloc roster
    /// (5 distinct cars + ZIL-130 Truck + Ikarus 260 Bus + Melkus RS 1000 Sports Car) with
    /// single-sided opening/detachable doors, hoods/tailgates/flaps, compound hollow colliders,
    /// flush recessed swappable headlights &amp; taillights (distinct per-car brightness),
    /// swappable engines, bespoke Blender 5.3 interiors, enlarged Minol Gas Station with
    /// walkable Parts Store, 3 walkable Abandoned Buildings, and the Day/Night Cycle.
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
        private const string ModularPartsModelsDir = "Assets/_Project/Art/Models/ModularParts";
        private const string GasStationModelsDir = "Assets/_Project/Art/Models/GasStation";
        private const string BuildingsModelsDir = "Assets/_Project/Art/Models/Buildings";
        private const string LootModelsDir = "Assets/_Project/Art/Models/Props/Encounters";
        private const string GeneratedTexDir = "Assets/_Project/Textures/Generated";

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
            public bool IsTruck, IsBus, IsSport, UseWoodCargoBed;
            public float HoodOpenAngle = -60f, TrunkOpenAngle = 68f;
            public Vector3? HoodPivotOverride, TrunkPivotOverride;
            public Vector3? DoorHingeLOverride, DoorHingeROverride;
            public float DoorZ0Override = -999f, DoorZ1Override = -999f;
            public float DoorRightZ0Override = -999f, DoorRightZ1Override = -999f;
            public float EngineSlotY = 0.06f;
            public float EngineSlotZOverride = -999f;
            public float TankCapacityL = 36f, TankFillL = 26f;
            public float TireWidth = 0.176f;
            public float BrakeTorque = 620f, HandbrakeTorque = 950f, Grip = 1.05f, MaxSteer = 32f;
            public float[] GearRatios;
            public float ReverseRatio = -3.4f, FinalDrive = 3.9f;
            public float SeatYOffset = 0f, ExitXExtra = 0f;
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
                PaintColor = new Color(0.76f, 0.56f, 0.16f), WreckColor = new Color(0.38f, 0.31f, 0.18f),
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
                PaintColor = new Color(0.46f, 0.10f, 0.13f), WreckColor = new Color(0.30f, 0.16f, 0.16f),
                RimColor = new Color(0.84f, 0.85f, 0.86f),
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
                PaintColor = new Color(0.11f, 0.52f, 0.58f), WreckColor = new Color(0.20f, 0.33f, 0.34f),
                RimColor = new Color(0.76f, 0.78f, 0.81f),
                SeatFabricColor = new Color(0.28f, 0.30f, 0.33f), SeatVinylColor = new Color(0.20f, 0.22f, 0.24f),
                DoorCardColor = new Color(0.25f, 0.27f, 0.30f), DoorLowerColor = new Color(0.14f, 0.15f, 0.17f),
                MassKg = 920f, W = 1.64f, FrontY = 2.17f, RearY = -2.17f,
                FrontAxleZ = 1.24f, RearAxleZ = -1.20f, WheelY = -0.02f, TireR = 0.295f, TrackX = 0.71f,
                SillY = -0.13f, BeltY = 0.52f, RoofY = 1.11f,
                DoorY0 = -0.04f, DoorY1 = 0.70f, HoodY0 = 0.74f, TrunkY1 = -1.18f, HoodY = 0.47f, TrunkY = 0.42f,
                FwZ = 0.70f, SeatX = 0.33f,
                EngineSlotY = -0.04f,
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
                Id = "ZAZ968", DisplayName = "1972 ZAZ-968 Zaporozhets",
                PaintColor = new Color(0.80f, 0.14f, 0.12f), WreckColor = new Color(0.42f, 0.20f, 0.17f),
                RimColor = new Color(0.94f, 0.93f, 0.89f),
                SeatFabricColor = new Color(0.46f, 0.34f, 0.22f), SeatVinylColor = new Color(0.36f, 0.25f, 0.16f),
                DoorCardColor = new Color(0.42f, 0.30f, 0.20f), DoorLowerColor = new Color(0.24f, 0.18f, 0.12f),
                MassKg = 780f, W = 1.57f, FrontY = 1.865f, RearY = -1.865f,
                FrontAxleZ = 1.08f, RearAxleZ = -1.08f, WheelY = -0.02f, TireR = 0.285f, TrackX = 0.65f,
                SillY = -0.14f, BeltY = 0.49f, RoofY = 1.04f,
                DoorY0 = -0.26f, DoorY1 = 0.62f, HoodY0 = 0.64f, TrunkY1 = -0.98f, HoodY = 0.48f, TrunkY = 0.48f,
                FwZ = 0.61f, SeatX = 0.31f,
                EngineSlotY = -0.04f,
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
                PaintColor = new Color(0.95f, 0.72f, 0.10f), WreckColor = new Color(0.48f, 0.38f, 0.18f),
                RimColor = new Color(0.84f, 0.86f, 0.88f),
                SeatFabricColor = new Color(0.32f, 0.30f, 0.28f), SeatVinylColor = new Color(0.22f, 0.20f, 0.19f),
                DoorCardColor = new Color(0.26f, 0.24f, 0.22f), DoorLowerColor = new Color(0.14f, 0.13f, 0.12f),
                MassKg = 580f, W = 1.38f, FrontY = 1.525f, RearY = -1.525f,
                FrontAxleZ = 0.92f, RearAxleZ = -0.92f, WheelY = -0.02f, TireR = 0.255f, TrackX = 0.58f,
                SillY = -0.11f, BeltY = 0.46f, RoofY = 1.06f,
                DoorY0 = -0.26f, DoorY1 = 0.58f, HoodY0 = 0.64f, TrunkY1 = -1.28f, HoodY = 0.45f, TrunkY = 0.40f,
                FwZ = 0.57f, SeatX = 0.27f,
                EngineSlotY = -0.04f,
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
            new CarSpec
            {
                Id = "ZIL130_Truck", DisplayName = "1972 ZIL-130 Cargo Truck",
                PaintColor = new Color(0.32f, 0.56f, 0.72f), WreckColor = new Color(0.28f, 0.34f, 0.36f),
                RimColor = new Color(0.76f, 0.78f, 0.80f),
                SeatFabricColor = new Color(0.28f, 0.24f, 0.20f), SeatVinylColor = new Color(0.20f, 0.17f, 0.14f),
                DoorCardColor = new Color(0.24f, 0.21f, 0.18f), DoorLowerColor = new Color(0.16f, 0.14f, 0.12f),
                MassKg = 3600f, W = 2.36f, FrontY = 3.34f, RearY = -3.34f,
                FrontAxleZ = 2.25f, RearAxleZ = -1.55f, WheelY = 0.14f, TireR = 0.47f, TrackX = 0.96f,
                SillY = 0.58f, BeltY = 1.32f, RoofY = 2.22f,
                DoorY0 = 0.30f, DoorY1 = 1.26f, HoodY0 = 1.47f, TrunkY1 = -3.28f, HoodY = 1.40f, TrunkY = 0.84f,
                FwZ = 1.22f, SeatX = 0.42f,
                IsTruck = true, UseWoodCargoBed = true,
                DoorHingeLOverride = new Vector3(-0.93f, 1.28f, 1.26f),
                DoorHingeROverride = new Vector3( 0.93f, 1.28f, 1.26f),
                HoodPivotOverride = new Vector3(0f, 1.44f, 1.47f),
                TrunkPivotOverride = new Vector3(0f, 0.84f, -3.28f),
                HoodOpenAngle = -62f, TrunkOpenAngle = -95f,
                EngineSlotY = 0.72f, EngineSlotZOverride = 2.28f,
                TankCapacityL = 170f, TankFillL = 110f, TireWidth = 0.35f,
                BrakeTorque = 2400f, HandbrakeTorque = 3600f, Grip = 0.98f, MaxSteer = 30f,
                GearRatios = new[] { 6.40f, 3.60f, 2.04f, 1.32f, 1.00f }, ReverseRatio = -5.80f, FinalDrive = 6.30f,
                SeatYOffset = 0.08f, ExitXExtra = 0.22f,
                EnginePrefabName = "Engine_Fury5700_V8",
                HeadlightPosR = new Vector3(0.82f, 0.86f, 3.22f), TaillightPosR = new Vector3(0.86f, 0.62f, -3.26f),
                Horsepower = 150f, TorqueNm = 402f, DisplacementL = 6.0f, FuelType = EngineFuelType.Gasoline,
                HlName = "ZIL-130 Heavy Utility Lamp", HlRating = "STRONG · Wide Utility",
                HlShortRange = 46f, HlShortAngle = 72f, HlShortInt = 56f, HlShortCol = new Color(1.00f, 0.94f, 0.78f), HlShortEm = 2.2f,
                HlLongRange = 114f, HlLongAngle = 80f, HlLongInt = 148f, HlLongCol = new Color(1.00f, 0.97f, 0.86f), HlLongEm = 5.0f,
                HlSellDm = 62,
                TlName = "ZIL-130 Utility Taillight", TlRating = "Strong",
                TlNormalInt = 2.2f, TlBrakeInt = 5.2f, TlRange = 7.6f, TlColor = new Color(0.95f, 0.10f, 0.06f), TlNormalEm = 2.0f, TlBrakeEm = 5.0f,
                TlSellDm = 34
            },
            new CarSpec
            {
                Id = "Ikarus260_Bus", DisplayName = "1972 Ikarus 260 City Bus",
                PaintColor = new Color(0.92f, 0.70f, 0.16f), WreckColor = new Color(0.52f, 0.44f, 0.22f),
                RimColor = new Color(0.68f, 0.70f, 0.72f),
                SeatFabricColor = new Color(0.46f, 0.18f, 0.14f), SeatVinylColor = new Color(0.32f, 0.12f, 0.10f),
                DoorCardColor = new Color(0.30f, 0.28f, 0.24f), DoorLowerColor = new Color(0.18f, 0.17f, 0.15f),
                MassKg = 6200f, W = 2.42f, FrontY = 4.20f, RearY = -4.20f,
                FrontAxleZ = 2.35f, RearAxleZ = -2.25f, WheelY = 0.13f, TireR = 0.46f, TrackX = 0.98f,
                SillY = 0.42f, BeltY = 1.24f, RoofY = 2.74f,
                DoorY0 = 2.58f, DoorY1 = 3.52f, HoodY0 = 3.47f, TrunkY1 = -3.19f, HoodY = 0.96f, TrunkY = 1.04f,
                FwZ = 3.74f, SeatX = 0.62f,
                IsBus = true, IsRearEngine = true,
                DoorZ0Override = 2.58f, DoorZ1Override = 3.52f,
                DoorRightZ0Override = 2.60f, DoorRightZ1Override = 3.70f,
                DoorHingeLOverride = new Vector3(-1.16f, 1.25f, 3.52f),
                DoorHingeROverride = new Vector3( 1.16f, 1.25f, 3.70f),
                HoodPivotOverride = new Vector3(0f, 0.96f, 4.17f),
                TrunkPivotOverride = new Vector3(0f, 1.04f, -4.17f),
                HoodOpenAngle = -75f, TrunkOpenAngle = 75f,
                EngineSlotY = 0.64f, EngineSlotZOverride = -3.65f,
                TankCapacityL = 250f, TankFillL = 160f, TireWidth = 0.33f,
                BrakeTorque = 4200f, HandbrakeTorque = 6200f, Grip = 0.96f, MaxSteer = 28f,
                GearRatios = new[] { 6.80f, 3.90f, 2.25f, 1.40f, 1.00f }, ReverseRatio = -6.10f, FinalDrive = 5.90f,
                SeatYOffset = 0.14f, ExitXExtra = 0.30f,
                EnginePrefabName = "Engine_Ikarus10300_Diesel",
                HeadlightPosR = new Vector3(0.84f, 0.62f, 4.18f), TaillightPosR = new Vector3(0.92f, 0.72f, -4.20f),
                Horsepower = 192f, TorqueNm = 696f, DisplacementL = 10.35f, FuelType = EngineFuelType.Diesel,
                HlName = "Ikarus 260 Coach Headlamp", HlRating = "STRONG · Coach Beam",
                HlShortRange = 48f, HlShortAngle = 74f, HlShortInt = 58f, HlShortCol = new Color(1.00f, 0.95f, 0.82f), HlShortEm = 2.3f,
                HlLongRange = 118f, HlLongAngle = 82f, HlLongInt = 152f, HlLongCol = new Color(1.00f, 0.98f, 0.90f), HlLongEm = 5.2f,
                HlSellDm = 60,
                TlName = "Ikarus 260 Coach Taillight", TlRating = "Bright",
                TlNormalInt = 2.3f, TlBrakeInt = 5.4f, TlRange = 7.8f, TlColor = new Color(0.96f, 0.10f, 0.06f), TlNormalEm = 2.1f, TlBrakeEm = 5.2f,
                TlSellDm = 32
            },
            new CarSpec
            {
                Id = "MelkusRS1000_Sport", DisplayName = "1972 Melkus RS 1000",
                PaintColor = new Color(0.92f, 0.28f, 0.06f), WreckColor = new Color(0.46f, 0.22f, 0.12f),
                RimColor = new Color(0.84f, 0.68f, 0.24f),
                SeatFabricColor = new Color(0.16f, 0.16f, 0.17f), SeatVinylColor = new Color(0.10f, 0.10f, 0.11f),
                DoorCardColor = new Color(0.14f, 0.14f, 0.15f), DoorLowerColor = new Color(0.08f, 0.08f, 0.09f),
                MassKg = 720f, W = 1.70f, FrontY = 2.00f, RearY = -2.00f,
                FrontAxleZ = 1.22f, RearAxleZ = -1.23f, WheelY = -0.03f, TireR = 0.285f, TrackX = 0.74f,
                SillY = -0.14f, BeltY = 0.40f, RoofY = 0.84f,
                DoorY0 = -0.21f, DoorY1 = 0.65f, HoodY0 = 0.78f, TrunkY1 = -0.87f, HoodY = 0.35f, TrunkY = 0.46f,
                FwZ = 0.60f, SeatX = 0.34f,
                Is2Door = true, IsRearEngine = true, IsSport = true,
                DoorHingeLOverride = new Vector3(-0.82f, 0.30f, 0.65f),
                DoorHingeROverride = new Vector3( 0.82f, 0.30f, 0.65f),
                HoodPivotOverride = new Vector3(0f, 0.36f, 0.78f),
                TrunkPivotOverride = new Vector3(0f, 0.46f, -0.87f),
                EngineSlotY = -0.06f, EngineSlotZOverride = -1.34f,
                TankCapacityL = 55f, TankFillL = 42f, TireWidth = 0.24f,
                BrakeTorque = 950f, HandbrakeTorque = 1350f, Grip = 1.28f, MaxSteer = 34f,
                GearRatios = new[] { 3.45f, 2.12f, 1.44f, 1.08f, 0.84f }, ReverseRatio = -3.20f, FinalDrive = 4.10f,
                SeatYOffset = -0.08f, ExitXExtra = 0.08f,
                EnginePrefabName = "Engine_Wartburg353_2StrokeI3",
                HeadlightPosR = new Vector3(0.58f, 0.22f, 1.92f), TaillightPosR = new Vector3(0.52f, 0.24f, -1.96f),
                Horsepower = 90f, TorqueNm = 138f, DisplacementL = 1.0f, FuelType = EngineFuelType.TwoStrokeMix,
                HlName = "Melkus RS 1000 Quartz Rally", HlRating = "ULTRA · Quartz Halogen",
                HlShortRange = 62f, HlShortAngle = 68f, HlShortInt = 82f, HlShortCol = new Color(0.96f, 0.99f, 1.00f), HlShortEm = 3.2f,
                HlLongRange = 152f, HlLongAngle = 76f, HlLongInt = 210f, HlLongCol = new Color(0.98f, 0.99f, 1.00f), HlLongEm = 7.0f,
                HlSellDm = 92,
                TlName = "Melkus RS 1000 Quad Sports Tail", TlRating = "Ultra Bright",
                TlNormalInt = 3.2f, TlBrakeInt = 7.2f, TlRange = 9.0f, TlColor = new Color(1.00f, 0.08f, 0.05f), TlNormalEm = 2.8f, TlBrakeEm = 6.6f,
                TlSellDm = 48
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

            // Reuse existing high-craft PBR materials from Brukma + smooth clean chrome/mirror glass!
            Material chrome = GetOrCreateLit("M_EB_CleanChrome", new Color(0.90f, 0.92f, 0.94f), 0.96f, 0.92f);
            Material mirrorGlass = GetOrCreateLit("M_EB_MirrorGlass", new Color(0.86f, 0.91f, 0.94f), 0.98f, 0.98f);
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

            // Build RadioStationDatabase (Late Night Frequency podcast -> Floral Green 01..11!) & upgrade all 3 radio prefabs with 3D turning knobs + sliding dial needle!
            BuildRadioStationDatabaseAndUpgradeRadios(chrome, rubberBlack);
            UpgradeSideMirrorCleanChrome(PartsPrefabsDir + "/SideMirror_Wartburg.prefab", chrome, mirrorGlass);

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

            // 3. Ensure existing 3 vehicles have TaillightSlot_L & TaillightSlot_R flush inside real taillight pockets
            UpgradeVehicleWithTaillights(VehiclePrefabsDir + "/Trabant601.prefab", tlTrabant,
                new Vector3(-0.67f, 0.36f, -1.745f), new Vector3(0.67f, 0.36f, -1.745f));
            UpgradeVehicleWithTaillights(VehiclePrefabsDir + "/Wartburg353_1972.prefab", tlWartburg,
                new Vector3(-0.53f, 0.275f, -2.025f), new Vector3(0.53f, 0.275f, -2.025f));
            UpgradeVehicleWithTaillights(VehiclePrefabsDir + "/BarkasB1000_Truck.prefab", tlBarkas,
                new Vector3(-0.78f, 0.54f, -2.18f), new Vector3(0.78f, 0.54f, -2.18f));

            // 4. Build all 8 curated Sculta multi-part interactive vehicles + lights + wrecks!
            var allHeadlights = new List<GameObject>();
            AddIfExists(allHeadlights, PartsPrefabsDir + "/Headlight_Trabant.prefab");
            AddIfExists(allHeadlights, PartsPrefabsDir + "/Headlight_Wartburg.prefab");
            AddIfExists(allHeadlights, PartsPrefabsDir + "/Headlight_Barkas.prefab");

            var allTaillights = new List<GameObject> { tlTrabant, tlWartburg, tlBarkas };
            var drivableCars = new List<GameObject>();
            var wreckCars = new List<GameObject>();
            var hlById = new Dictionary<string, GameObject>();
            var tlById = new Dictionary<string, GameObject>();

            Material bayMetal = GetOrCreateLit("M_EB_BayMetal", new Color(0.14f, 0.15f, 0.16f), 0.28f, 0.34f);
            Material bayDetails = GetOrCreateLit("M_EB_BayDetails", new Color(0.28f, 0.30f, 0.33f), 0.48f, 0.50f);
            Material trunkLiner = GetOrCreateLit("M_EB_TrunkLiner", new Color(0.17f, 0.16f, 0.15f), 0.0f, 0.12f);
            Material intCarpet = GetOrCreateLit("M_EB_IntCarpet", new Color(0.14f, 0.13f, 0.12f), 0.0f, 0.10f);
            Material intHeadliner = GetOrCreateLit("M_EB_IntHeadliner", new Color(0.80f, 0.78f, 0.73f), 0.0f, 0.16f);
            Material intBakelite = GetOrCreateLit("M_EB_IntBakelite", new Color(0.05f, 0.05f, 0.055f), 0.05f, 0.65f);
            Material intAccentRed = GetOrCreateLit("M_EB_IntAccentRed", new Color(0.72f, 0.12f, 0.09f), 0.05f, 0.52f);
            Material intGaugeDial = GetOrCreateLit("M_EB_IntGaugeDial", new Color(0.84f, 0.82f, 0.72f), 0.08f, 0.58f);
            Material intWood = GetOrCreateLit("M_EB_IntWood", new Color(0.34f, 0.19f, 0.09f), 0.05f, 0.60f);
            Material cargoWood = GetOrCreateLit("M_EB_CargoWood", new Color(0.42f, 0.30f, 0.18f), 0.0f, 0.14f);

            foreach (CarSpec spec in EasternCars)
            {
                GameObject hl = BuildHeadlightPrefab($"Headlight_{spec.Id}", spec, chrome, hlLens);
                GameObject tl = BuildTaillightPrefab($"Taillight_{spec.Id}", spec.TlName, spec.TlRating,
                    $"{LightsModelsDir}/Taillight_{spec.Id}.obj", $"{LightsModelsDir}/Taillight_Lens_{spec.Id}.obj",
                    chrome, tlLens, spec.TlNormalInt, spec.TlBrakeInt, spec.TlRange, spec.TlColor,
                    spec.TlNormalEm, spec.TlBrakeEm, spec.TlSellDm);

                allHeadlights.Add(hl);
                allTaillights.Add(tl);
                hlById[spec.Id] = hl;
                tlById[spec.Id] = tl;

                // Glossy photo-matched paint (smoothness = 0.78) & weathered matte wreck paint
                Material paint = GetOrCreateLit($"M_EB_{spec.Id}_Paint", spec.PaintColor, spec.IsSport ? 0.18f : 0.08f, spec.IsSport ? 0.86f : 0.78f);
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
                    ["M_MirrorGlass"] = mirrorGlass,
                    ["M_AccentRed"] = intAccentRed,
                    ["M_GaugeDial"] = intGaugeDial,
                    ["M_BodyPaint"] = paint,
                    ["M_WoodTrim"] = intWood,
                };
                var wreckIntMats = new Dictionary<string, Material>(intMats) { ["M_BodyPaint"] = wreckPaint };

                GameObject swPrefab = spec.Is2Door ? steeringTrabant : steeringWartburg;
                GameObject engPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{EnginePrefabsDir}/{spec.EnginePrefabName}.prefab");

                GameObject drivable = BuildMultiPartCarPrefab(spec, paint, chrome, grilleBlack, rubberBlack,
                    amber, glass, dashVinyl, seatMat, tireRubber, rimMat, bayMetal, bayDetails,
                    spec.UseWoodCargoBed ? cargoWood : trunkLiner,
                    intMats, hl, tl, mirrorWartburg, swPrefab, radioWartburg, engPrefab, isWreck: false);
                GameObject wreck = BuildMultiPartCarPrefab(spec, wreckPaint, chrome, grilleBlack, rubberBlack,
                    amber, glass, dashVinyl, seatMat, tireRubber, rubberBlack, bayMetal, bayDetails,
                    spec.UseWoodCargoBed ? cargoWood : trunkLiner,
                    wreckIntMats, hl, tl, mirrorWartburg, swPrefab, radioWartburg, engPrefab, isWreck: true);

                if (drivable != null) drivableCars.Add(drivable);
                if (wreck != null) wreckCars.Add(wreck);
            }

            // 5. Loot, Engines, Upgraded Gas Station (with walkable Parts Store) & 3 Abandoned Buildings
            var lootPrefabs = BuildLootPrefabs();
            GameObject wheelWartburg = AssetDatabase.LoadAssetAtPath<GameObject>($"{PartsPrefabsDir}/WheelTire_Wartburg.prefab");
            GameObject engGolf = AssetDatabase.LoadAssetAtPath<GameObject>($"{EnginePrefabsDir}/Engine_Golf1800_I4.prefab");
            GameObject engV8 = AssetDatabase.LoadAssetAtPath<GameObject>($"{EnginePrefabsDir}/Engine_Fury5700_V8.prefab");
            GameObject engDiesel = AssetDatabase.LoadAssetAtPath<GameObject>($"{EnginePrefabsDir}/Engine_Ikarus10300_Diesel.prefab");
            GameObject engTrabant = AssetDatabase.LoadAssetAtPath<GameObject>($"{EnginePrefabsDir}/Engine_Trabant601_2Stroke.prefab");

            var looseEngines = new List<GameObject>();
            if (engGolf != null) looseEngines.Add(engGolf);
            if (engV8 != null) looseEngines.Add(engV8);
            if (engDiesel != null) looseEngines.Add(engDiesel);
            if (engTrabant != null) looseEngines.Add(engTrabant);

            GameObject gasStation = BuildGasStationPrefab(chrome, rubberBlack, hlById, tlById,
                wheelWartburg, radioWartburg, mirrorWartburg, engGolf, engV8);
            var buildingPrefabs = BuildAbandonedBuildingPrefabs(chrome, rubberBlack, cargoWood);

            // 6. Update EncounterDatabase & link to DesertHighwayProfile
            EncounterDatabase db = AssetDatabase.LoadAssetAtPath<EncounterDatabase>(EncounterDbPath);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<EncounterDatabase>();
                AssetDatabase.CreateAsset(db, EncounterDbPath);
            }
            db.Configure(gasStation, wreckCars.ToArray(), lootPrefabs.ToArray(),
                allHeadlights.ToArray(), allTaillights.ToArray(),
                firstStationChunk: 4, stationInterval: 9, carChance: 0.065f, scrapChance: 0.05f,
                abandonedBuildings: buildingPrefabs.ToArray(),
                salvageableCars: drivableCars.ToArray(),
                engines: looseEngines.ToArray(),
                buildingChance: 0.06f, pileupChance: 0.025f);
            EditorUtility.SetDirty(db);

            InfiniteRoadProfile profile = AssetDatabase.LoadAssetAtPath<InfiniteRoadProfile>(ProfilePath);
            if (profile != null)
            {
                profile.ConfigureEncounterDatabase(db);
                EditorUtility.SetDirty(profile);
            }

            // 7. Update TestTrack.unity with ALL 8 vehicles parked cleanly on desert ground + Day/Night + Economy + Gas Station + Abandoned Garage!
            UpdateTestTrackScene(drivableCars, wreckCars, allHeadlights, allTaillights, lootPrefabs, gasStation, buildingPrefabs);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[EasternBlocContentBuilder] REBUILT ALL {drivableCars.Count} vehicles (5 cars + ZIL-130 + Ikarus 260 + Melkus RS 1000), {wreckCars.Count} wrecks, {allHeadlights.Count} headlights, {allTaillights.Count} taillights, {buildingPrefabs.Count} abandoned buildings, upgraded Gas Station w/ Parts Store & TestTrack.unity!");
        }

        private static void EnsureDir(string dir)
        {
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        }

        private static void SetAudioStreaming(string assetPath)
        {
            AudioImporter imp = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (imp == null) return;
            AudioImporterSampleSettings s = imp.defaultSampleSettings;
            bool changed = s.loadType != AudioClipLoadType.Streaming;
            if (changed)
            {
                s.loadType = AudioClipLoadType.Streaming;
                imp.defaultSampleSettings = s;
                imp.SaveAndReimport();
            }
        }

        private static void BuildRadioStationDatabaseAndUpgradeRadios(Material chromeMat, Material darkMat)
        {
            const string radioAudioRoot = "Assets/_Project/Audio/Radio";
            const string albumDir = radioAudioRoot + "/FloralGreen";
            const string podcastPath = radioAudioRoot + "/Podcast_TitleFight_FloralGreen.wav";

            var tracks = new (string file, string title)[]
            {
                ("01_Numb_But_I_Still_Feel_It.mp3", "1. Numb, But I Still Feel It"),
                ("02_Leaf.mp3", "2. Leaf"),
                ("03_Like_a_Ritual.mp3", "3. Like a Ritual"),
                ("05_Head_in_the_Ceiling_Fan.mp3", "5. Head in the Ceiling Fan"),
                ("06_Make_You_Cry.mp3", "6. Make You Cry"),
                ("07_Sympathy.mp3", "7. Sympathy"),
                ("08_Frown.mp3", "8. Frown"),
                ("09_Calloused.mp3", "9. Calloused"),
                ("10_Lefty.mp3", "10. Lefty"),
                ("11_In_Between.mp3", "11. In-Between"),
            };

            SetAudioStreaming(podcastPath);
            foreach (var t in tracks) SetAudioStreaming($"{albumDir}/{t.file}");

            var clips = new List<AudioClip>(1 + tracks.Length);
            var titles = new List<string>(1 + tracks.Length);

            AudioClip podcastClip = AssetDatabase.LoadAssetAtPath<AudioClip>(podcastPath);
            if (podcastClip != null)
            {
                clips.Add(podcastClip);
                titles.Add("Late Night Frequency — Title Fight Intro");
            }
            else
            {
                Debug.LogWarning($"[EasternBlocContentBuilder] Missing podcast AudioClip at {podcastPath}");
            }

            foreach (var t in tracks)
            {
                string p = $"{albumDir}/{t.file}";
                AudioClip c = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
                if (c != null)
                {
                    clips.Add(c);
                    titles.Add(t.title);
                }
                else
                {
                    Debug.LogWarning($"[EasternBlocContentBuilder] Missing album track AudioClip at {p}");
                }
            }

            string dbPath = $"{WorldDataDir}/RadioStationDatabase.asset";
            RadioStationDatabase stationDb = AssetDatabase.LoadAssetAtPath<RadioStationDatabase>(dbPath);
            if (stationDb == null)
            {
                stationDb = ScriptableObject.CreateInstance<RadioStationDatabase>();
                AssetDatabase.CreateAsset(stationDb, dbPath);
            }

            stationDb.Configure(new[]
            {
                new RadioStationEntry
                {
                    stationName = "Desert Wave",
                    isFm = true,
                    frequencyMhz = 89.4f,
                    fallbackSynthPreset = 0,
                    playFromStartOnFirstTune = false
                },
                new RadioStationEntry
                {
                    stationName = "Late Night Frequency (Title Fight)",
                    isFm = true,
                    frequencyMhz = 94.5f,
                    playlistClips = clips.ToArray(),
                    trackTitles = titles.ToArray(),
                    playFromStartOnFirstTune = true,
                    fallbackSynthPreset = -1
                },
                new RadioStationEntry
                {
                    stationName = "Highway Jazz",
                    isFm = true,
                    frequencyMhz = 102.8f,
                    fallbackSynthPreset = 1,
                    playFromStartOnFirstTune = false
                },
                new RadioStationEntry
                {
                    stationName = "East Bloc Weather",
                    isFm = false,
                    frequencyMhz = 96.2f,
                    fallbackSynthPreset = 2,
                    playFromStartOnFirstTune = false
                }
            });
            EditorUtility.SetDirty(stationDb);
            Debug.Log($"[EasternBlocContentBuilder] RadioStationDatabase configured with {clips.Count} clips on FM 94.5 (Late Night Frequency — Title Fight / Floral Green).");

            // Upgrade all 3 retro car radio prefabs with visible 3D turning knobs, pushable band button, and glowing red dial needle!
            Material knobBody = GetOrCreateLit("M_EB_RadioKnobBody", new Color(0.08f, 0.08f, 0.09f), 0.06f, 0.55f);
            Material tickWhite = GetOrCreateEmissive("M_EB_RadioTickWhite", new Color(0.95f, 0.95f, 0.92f), new Color(0.95f, 0.95f, 0.90f) * 0.45f, 0.4f);
            Material needleRed = GetOrCreateEmissive("M_EB_RadioNeedleRed", new Color(1.0f, 0.22f, 0.08f), new Color(1.0f, 0.22f, 0.06f) * 2.2f, 0.5f);

            string[] radioPrefabs = { "Radio_Wartburg", "Radio_Trabant", "Radio_Barkas" };
            foreach (string rf in radioPrefabs)
            {
                string path = $"{PartsPrefabsDir}/{rf}.prefab";
                if (!File.Exists(path)) continue;

                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    CarRadioPart radio = root.GetComponent<CarRadioPart>();
                    if (radio == null) continue;

                    Transform volTr = root.transform.Find("Knob_Volume");
                    Transform tuneTr = root.transform.Find("Knob_Tune");
                    Transform bandTr = root.transform.Find("Button_Band");

                    Transform volVis = volTr != null ? BuildRadioKnobVisual(volTr, "KnobVisual", knobBody, chromeMat, tickWhite) : null;
                    Transform tuneVis = tuneTr != null ? BuildRadioKnobVisual(tuneTr, "KnobVisual", knobBody, chromeMat, tickWhite) : null;
                    Transform bandVis = bandTr != null ? BuildRadioBandButtonVisual(bandTr, "BandButtonVisual", knobBody, chromeMat) : null;

                    Transform oldNeedle = root.transform.Find("DialNeedle");
                    if (oldNeedle != null) Object.DestroyImmediate(oldNeedle.gameObject);
                    GameObject needleGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    needleGo.name = "DialNeedle";
                    needleGo.transform.SetParent(root.transform, false);
                    needleGo.transform.localPosition = new Vector3(-0.014f, 0.008f, -0.0775f);
                    needleGo.transform.localScale = new Vector3(0.0028f, 0.019f, 0.0022f);
                    needleGo.GetComponent<MeshRenderer>().sharedMaterial = needleRed;
                    Object.DestroyImmediate(needleGo.GetComponent<Collider>());

                    // Compute exact needle X range matching DialBacklight width!
                    float minX = -0.040f, maxX = 0.040f;
                    Transform dial = root.transform.Find("DialBacklight");
                    if (dial != null)
                    {
                        float halfW = dial.localScale.x * 0.45f;
                        minX = dial.localPosition.x - halfW;
                        maxX = dial.localPosition.x + halfW;
                        needleGo.transform.localPosition = new Vector3(Mathf.Lerp(minX, maxX, Mathf.InverseLerp(88f, 108f, 94.5f)), dial.localPosition.y, dial.localPosition.z - 0.0025f);
                    }

                    radio.ConfigureRadioVisualsAndStations(volVis, tuneVis, bandVis, needleGo.transform, stationDb, minX, maxX);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        private static Transform BuildRadioKnobVisual(Transform knobParent, string name, Material bodyMat, Material chromeMat, Material tickMat)
        {
            Transform old = knobParent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            GameObject pivot = new GameObject(name);
            pivot.transform.SetParent(knobParent, false);
            pivot.transform.localPosition = new Vector3(0f, 0f, -0.009f);
            pivot.transform.localRotation = Quaternion.identity;

            // Main knurled cylinder barrel facing -Z toward driver
            GameObject cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cyl.name = "Barrel";
            cyl.transform.SetParent(pivot.transform, false);
            cyl.transform.localPosition = Vector3.zero;
            cyl.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            cyl.transform.localScale = new Vector3(0.025f, 0.009f, 0.025f);
            cyl.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;
            Object.DestroyImmediate(cyl.GetComponent<Collider>());

            // Chrome center cap flush on knob face
            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cap.name = "ChromeCap";
            cap.transform.SetParent(pivot.transform, false);
            cap.transform.localPosition = new Vector3(0f, 0f, -0.0085f);
            cap.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            cap.transform.localScale = new Vector3(0.015f, 0.0018f, 0.015f);
            cap.GetComponent<MeshRenderer>().sharedMaterial = chromeMat;
            Object.DestroyImmediate(cap.GetComponent<Collider>());

            // Bright white indicator tick bar pointing straight UP (+Y) at 0° so rotation is super obvious!
            GameObject tick = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tick.name = "IndicatorTick";
            tick.transform.SetParent(pivot.transform, false);
            tick.transform.localPosition = new Vector3(0f, 0.0072f, -0.0098f);
            tick.transform.localScale = new Vector3(0.0028f, 0.0092f, 0.0022f);
            tick.GetComponent<MeshRenderer>().sharedMaterial = tickMat;
            Object.DestroyImmediate(tick.GetComponent<Collider>());

            return pivot.transform;
        }

        private static Transform BuildRadioBandButtonVisual(Transform bandParent, string name, Material bodyMat, Material chromeMat)
        {
            Transform old = bandParent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            GameObject go = new GameObject(name);
            go.transform.SetParent(bandParent, false);
            go.transform.localPosition = new Vector3(0f, 0f, -0.006f);

            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cap.name = "Cap";
            cap.transform.SetParent(go.transform, false);
            cap.transform.localScale = new Vector3(0.056f, 0.012f, 0.010f);
            cap.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;
            Object.DestroyImmediate(cap.GetComponent<Collider>());

            GameObject strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            strip.name = "ChromeStrip";
            strip.transform.SetParent(go.transform, false);
            strip.transform.localPosition = new Vector3(0f, 0f, -0.0055f);
            strip.transform.localScale = new Vector3(0.048f, 0.003f, 0.0018f);
            strip.GetComponent<MeshRenderer>().sharedMaterial = chromeMat;
            Object.DestroyImmediate(strip.GetComponent<Collider>());

            return go.transform;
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

            // Compound hollow chassis colliders (leaves cabin interior, door portals, engine bays, trunks & cargo bed hollow!)
            if (spec.IsTruck)
            {
                // Cab floor + cab roof + hollow front engine bay + open hollow cargo bed
                AddBoxCol(root, new Vector3(0f, 0.52f, 0.85f), new Vector3(spec.W - 0.36f, 0.14f, 1.35f));
                AddBoxCol(root, new Vector3(0f, spec.RoofY - 0.05f, 0.65f), new Vector3(spec.W - 0.44f, 0.09f, 1.15f));
                // Hollow front engine bay (floor pan + grille wall + cab firewall + left/right side walls)
                AddBoxCol(root, new Vector3(0f, 0.60f, 2.34f), new Vector3(1.34f, 0.10f, 1.66f));
                AddBoxCol(root, new Vector3(0f, 0.98f, 3.16f), new Vector3(1.34f, 0.72f, 0.14f));
                AddBoxCol(root, new Vector3(0f, 1.00f, 1.50f), new Vector3(1.50f, 0.78f, 0.12f));
                AddBoxCol(root, new Vector3(-0.64f, 0.96f, 2.34f), new Vector3(0.12f, 0.66f, 1.56f));
                AddBoxCol(root, new Vector3( 0.64f, 0.96f, 2.34f), new Vector3(0.12f, 0.66f, 1.56f));
                // Cargo bed floor
                AddBoxCol(root, new Vector3(0f, 0.82f, -1.65f), new Vector3(spec.W - 0.12f, 0.16f, 3.25f));
                // Cargo bed walls (headboard, left & right sides; rear tailgate opens!)
                AddBoxCol(root, new Vector3(0f, 1.24f, -0.06f), new Vector3(spec.W - 0.12f, 0.72f, 0.12f));
                AddBoxCol(root, new Vector3(-hw + 0.08f, 1.22f, -1.65f), new Vector3(0.12f, 0.68f, 3.22f));
                AddBoxCol(root, new Vector3( hw - 0.08f, 1.22f, -1.65f), new Vector3(0.12f, 0.68f, 3.22f));
            }
            else if (spec.IsBus)
            {
                // Full wide bus floor, solid roof, front dash bulkhead, hollow rear diesel bay (aisle, doors & hatch hollow!)
                AddBoxCol(root, new Vector3(0f, 0.36f, 0f), new Vector3(spec.W - 0.12f, 0.22f, 8.20f));
                AddBoxCol(root, new Vector3(0f, spec.RoofY - 0.06f, 0f), new Vector3(spec.W - 0.14f, 0.12f, 8.20f));
                AddBoxCol(root, new Vector3(0f, 0.72f, 3.82f), new Vector3(spec.W - 0.18f, 0.72f, 0.70f));
                // Hollow rear diesel engine bay open at the rear engine hatch
                AddBoxCol(root, new Vector3(0f, 0.82f, -3.22f), new Vector3(spec.W - 0.20f, 0.84f, 0.10f));
                AddBoxCol(root, new Vector3(0f, 1.24f, -3.70f), new Vector3(spec.W - 0.20f, 0.10f, 0.92f));
                AddBoxCol(root, new Vector3(-hw + 0.12f, 0.82f, -3.70f), new Vector3(0.16f, 0.84f, 0.92f));
                AddBoxCol(root, new Vector3( hw - 0.12f, 0.82f, -3.70f), new Vector3(0.16f, 0.84f, 0.92f));
                // Solid side walls behind the front entry doors
                AddBoxCol(root, new Vector3(-hw + 0.08f, 1.48f, -0.78f), new Vector3(0.12f, 2.08f, 6.70f));
                AddBoxCol(root, new Vector3( hw - 0.08f, 1.48f, -0.78f), new Vector3(0.12f, 2.08f, 6.70f));
            }
            else
            {
                // Full-length low underbody floor pan leaving BOTH front and rear bays deeply open!
                float totalLen = Mathf.Max(1.8f, (spec.FrontY - spec.RearY) - 0.16f);
                float totalMidZ = 0.5f * (spec.RearY + spec.FrontY);
                AddBoxCol(root, new Vector3(0f, spec.SillY + 0.03f, totalMidZ), new Vector3(spec.W - 0.16f, 0.08f, totalLen));

                // Hollow U-shaped FRONT bay (nose wall + firewall bulkhead + left/right fenders)
                float bayBaseY = spec.SillY + 0.07f;
                float frontWallH = Mathf.Max(0.22f, (spec.HoodY - 0.05f) - bayBaseY);
                float frontMidY = bayBaseY + frontWallH * 0.5f;
                float frontDepth = Mathf.Max(0.20f, spec.FrontY - spec.HoodY0 - 0.14f);
                float frontMidZ = 0.5f * (spec.HoodY0 + spec.FrontY - 0.14f);
                AddBoxCol(root, new Vector3(0f, frontMidY, spec.FrontY - 0.07f), new Vector3(spec.W - 0.12f, frontWallH, 0.14f));
                AddBoxCol(root, new Vector3(0f, frontMidY + 0.02f, spec.HoodY0 - 0.05f), new Vector3(spec.W - 0.14f, frontWallH + 0.04f, 0.10f));
                AddBoxCol(root, new Vector3(-hw + 0.08f, frontMidY, frontMidZ), new Vector3(0.14f, frontWallH, frontDepth));
                AddBoxCol(root, new Vector3( hw - 0.08f, frontMidY, frontMidZ), new Vector3(0.14f, frontWallH, frontDepth));

                // Hollow U-shaped REAR bay / trunk (tail wall + rear seat bulkhead + left/right fenders)
                float rearWallH = Mathf.Max(0.22f, (spec.TrunkY - 0.05f) - bayBaseY);
                float rearMidY = bayBaseY + rearWallH * 0.5f;
                float rearSpan = Mathf.Abs(spec.TrunkY1 - spec.RearY);
                float rearDepth = Mathf.Max(0.14f, rearSpan - 0.14f);
                float rearMidZ = 0.5f * (spec.RearY + 0.14f + spec.TrunkY1);
                AddBoxCol(root, new Vector3(0f, rearMidY, spec.RearY + 0.07f), new Vector3(spec.W - 0.12f, rearWallH, 0.14f));
                AddBoxCol(root, new Vector3(0f, rearMidY + 0.02f, spec.TrunkY1 + 0.05f), new Vector3(spec.W - 0.14f, rearWallH + 0.04f, 0.10f));
                AddBoxCol(root, new Vector3(-hw + 0.08f, rearMidY, rearMidZ), new Vector3(0.14f, rearWallH, rearDepth));
                AddBoxCol(root, new Vector3( hw - 0.08f, rearMidY, rearMidZ), new Vector3(0.14f, rearWallH, rearDepth));

                // Cabin rear-quarter lower side walls between door trailing edge and trunk bulkhead
                float qtrLen = spec.DoorY0 - spec.TrunkY1;
                if (qtrLen > 0.18f)
                {
                    float qtrH = Mathf.Max(0.30f, spec.BeltY - spec.SillY - 0.08f);
                    float qtrY = spec.SillY + 0.06f + qtrH * 0.5f;
                    float qtrZ = 0.5f * (spec.DoorY0 + spec.TrunkY1);
                    AddBoxCol(root, new Vector3(-hw + 0.07f, qtrY, qtrZ), new Vector3(0.12f, qtrH, qtrLen));
                    AddBoxCol(root, new Vector3( hw - 0.07f, qtrY, qtrZ), new Vector3(0.12f, qtrH, qtrLen));
                }

                // Thin roof panel
                AddBoxCol(root, new Vector3(0f, spec.RoofY - 0.04f, -0.22f), new Vector3(spec.W - 0.48f, 0.07f, spec.IsSport ? 0.92f : 1.15f));
            }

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
            Vector3 doorHingeL = spec.DoorHingeLOverride ?? new Vector3(-hw + 0.03f, spec.BeltY - 0.24f, spec.DoorY1);
            VehiclePartSlot doorSlotL = BuildInteractiveDoor(
                body.transform, "DoorSlot_L", "Driver Door", true, doorHingeL, spec,
                $"{modelDir}/{spec.Id}_DoorLeft.obj", $"{modelDir}/{spec.Id}_DoorLeftChrome.obj",
                $"{modelDir}/{spec.Id}_DoorLeftGlass.obj", $"{modelDir}/{spec.Id}_DoorLeftInterior.fbx",
                paintMat, chromeMat, glassMat, intMats, dashMat, mirrorPrefab);
            allSlots.Add(doorSlotL);

            // 3. Opening & Detachable RIGHT DOOR
            Vector3 doorHingeR = spec.DoorHingeROverride ?? new Vector3(hw - 0.03f, spec.BeltY - 0.24f, spec.DoorY1);
            VehiclePartSlot doorSlotR = BuildInteractiveDoor(
                body.transform, "DoorSlot_R", spec.IsBus ? "Entry Door" : "Passenger Door", false, doorHingeR, spec,
                $"{modelDir}/{spec.Id}_DoorRight.obj", $"{modelDir}/{spec.Id}_DoorRightChrome.obj",
                $"{modelDir}/{spec.Id}_DoorRightGlass.obj", $"{modelDir}/{spec.Id}_DoorRightInterior.fbx",
                paintMat, chromeMat, glassMat, intMats, dashMat, spec.IsTruck || spec.IsBus ? mirrorPrefab : null);
            allSlots.Add(doorSlotR);

            // 4. Opening HOOD / Front Service Flap
            Vector3 hoodPivot = spec.HoodPivotOverride ?? new Vector3(0f, spec.HoodY + 0.02f, spec.HoodY0);
            Vector3 hoodCom = spec.IsBus ? new Vector3(0f, -0.24f, 0f) : new Vector3(0f, -0.02f, (spec.FrontY - spec.HoodY0) * 0.48f);
            Vector3 hoodColSize = spec.IsBus ? new Vector3(1.42f, 0.46f, 0.10f) : new Vector3(spec.IsTruck ? 1.18f : spec.W - 0.24f, 0.08f, Mathf.Max(0.4f, spec.FrontY - spec.HoodY0 - 0.08f));
            VehicleHingedPart hoodHinge = BuildHingedLid(
                body.transform, "Hood_Hinge", "Hood_Mesh", $"{modelDir}/{spec.Id}_Hood.obj",
                hoodPivot, paintMat, spec.IsBus ? "Front Service Flap" : "Hood", HingedPanelKind.Hood, spec.HoodOpenAngle,
                hoodCom, hoodColSize, spec.IsBus ? 8f : 14f);

            // 5. Opening TRUNK LID / Tailgate / Rear Diesel Hatch
            Vector3 trunkPivot = spec.TrunkPivotOverride ?? new Vector3(0f, spec.TrunkY + 0.02f, spec.TrunkY1);
            float trunkLen = Mathf.Max(0.24f, Mathf.Abs(spec.TrunkY1 - spec.RearY));
            Vector3 trunkCom = spec.IsTruck ? new Vector3(0f, 0.34f, 0f)
                : (spec.IsBus ? new Vector3(0f, -0.32f, 0f) : new Vector3(0f, -0.02f, -trunkLen * 0.48f));
            Vector3 trunkColSize = spec.IsTruck ? new Vector3(2.20f, 0.66f, 0.10f)
                : (spec.IsBus ? new Vector3(1.56f, 0.62f, 0.10f) : new Vector3(spec.W - 0.26f, 0.08f, trunkLen - 0.06f));
            string trunkLabel = spec.IsTruck ? "Tailgate" : (spec.IsBus ? "Diesel Engine Hatch" : (spec.IsRearEngine ? "Engine Lid" : "Trunk Lid"));
            Material trunkLidMat = spec.UseWoodCargoBed ? trunkLiner : paintMat;
            VehicleHingedPart trunkHinge = BuildHingedLid(
                body.transform, "TrunkLid_Hinge", "TrunkLid_Mesh", $"{modelDir}/{spec.Id}_TrunkLid.obj",
                trunkPivot, trunkLidMat, trunkLabel, HingedPanelKind.Trunk, spec.TrunkOpenAngle,
                trunkCom, trunkColSize, spec.IsTruck ? 24f : 11f);

            // 5b. Unmistakable per-car exterior trim, racks, stripes, intake ears, taxi sign, stacks & liveries!
            AddCarDistinguishingFeatures(spec, body.transform, hoodHinge.transform, trunkHinge.transform, chromeMat, grilleBlack, rubberBlack, amberMat, trunkLiner);

            // 6. Swappable Engine Bay Slot (front bay for front-engine, rear bay for rear-engine cars/bus!)
            VehiclePartSlot engineSlot = null;
            if (engPrefab != null)
            {
                float engZ = spec.EngineSlotZOverride > -900f
                    ? spec.EngineSlotZOverride
                    : (spec.IsRearEngine
                        ? 0.5f * (spec.RearY + spec.TrunkY1)
                        : 0.5f * (spec.HoodY0 + spec.FrontY) - 0.06f);
                Vector3 engPos = new Vector3(0f, spec.EngineSlotY, engZ);
                engineSlot = CreateMountedSlot(root.transform, "EngineSlot", "Engine Bay", VehiclePartType.Engine,
                    engPos, Quaternion.identity, 0.95f, new Vector3(0f, 0.30f, 0f),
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
            // Offset hub UP by staticRideLen & steerPivot DOWN by -staticRideLen so Edit Mode matches live WheelSuspensionModule.UpdateVisuals!
            float restLen = (spec.IsBus || spec.IsTruck) ? 0.36f : 0.30f;
            float staticRideLen = restLen * 0.68f;
            bool isRwd = spec.IsTruck || spec.IsBus || spec.IsRearEngine || spec.Id == "Lada2101" || spec.Id == "PolskiFiat125p";
            var wheelModules = new List<WheelSuspensionModule>(4);
            Vector3[] wOffsets =
            {
                new Vector3(-spec.TrackX, spec.WheelY + staticRideLen, spec.FrontAxleZ),
                new Vector3( spec.TrackX, spec.WheelY + staticRideLen, spec.FrontAxleZ),
                new Vector3(-spec.TrackX, spec.WheelY + staticRideLen, spec.RearAxleZ),
                new Vector3( spec.TrackX, spec.WheelY + staticRideLen, spec.RearAxleZ),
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
                steer.transform.localPosition = new Vector3(0f, -staticRideLen, 0f);
                GameObject spin = new GameObject("SpinPivot");
                spin.transform.SetParent(steer.transform, false);
                Quaternion flip = isLeft ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;

                CreateObjMeshChild("Tire", spin.transform, $"{modelDir}/{spec.Id}_WheelTire.obj", tireMat, Vector3.zero, flip);
                CreateObjMeshChild("Rim", spin.transform, $"{modelDir}/{spec.Id}_WheelRim.obj", rimMat, Vector3.zero, flip);
                CreateObjMeshChild("Hubcap", spin.transform, $"{modelDir}/{spec.Id}_WheelHubcap.obj", chromeMat, Vector3.zero, flip);

                WheelSuspensionModule mod = wGo.AddComponent<WheelSuspensionModule>();
                mod.ConfigureRole(isFront, isFront, isRwd ? !isFront : isFront, isLeft, steer.transform, spin.transform, null);
                wheelModules.Add(mod);
            }

            // 9. Steering Wheel & Radio slots (synced to Blender steering column shroud tip — radio mounted cleanly in center console!)
            float swX = -spec.SeatX;
            float swY = spec.BeltY + (spec.IsBus ? 0.18f : (spec.IsTruck ? 0.06f : (spec.IsSport ? -0.01f : 0.01f)));
            float swZ = spec.IsBus ? spec.FwZ - 0.44f : spec.FwZ - 0.34f;
            float swPitch = spec.IsBus ? 40f : (spec.IsTruck ? 32f : 20f);
            VehiclePartSlot swSlot = CreateMountedSlot(modRoot.transform, "SteeringWheelSlot", "Steering Wheel", VehiclePartType.SteeringWheel,
                new Vector3(swX, swY, swZ), Quaternion.Euler(swPitch, 0f, 0f), 0.38f, new Vector3(0f, 0f, -0.20f),
                swPrefab, false);
            allSlots.Add(swSlot);
            if (!isWreck && radioPrefab != null)
            {
                // Place radio cleanly in center/passenger console BELOW dashboard crash pad so it never blocks steering wheel or dials!
                float rX = spec.IsBus ? 0.05f : (spec.IsSport ? 0.14f : 0.08f);
                float rY = spec.BeltY - (spec.IsBus ? 0.06f : (spec.IsTruck ? 0.12f : 0.11f));
                float rZ = spec.IsBus ? spec.FwZ - 0.20f : spec.FwZ - 0.20f;
                allSlots.Add(CreateMountedSlot(modRoot.transform, "RadioSlot", "Radio Bay", VehiclePartType.Radio,
                    new Vector3(rX, rY, rZ), Quaternion.identity, 0.34f, new Vector3(0f, 0f, -0.22f),
                    radioPrefab, false));
            }

            // 10. Anchors, Lighting, Fuel Tank, Physics & Engine Specs (lower eye height for clean windshield sightline!)
            float seatPosX = spec.IsBus ? spec.SeatX : spec.W * 0.21f;
            float seatPosZ = spec.IsBus ? 2.86f : spec.DoorY0 + 0.04f;
            float eyeLift = spec.IsBus ? 0.36f : (spec.IsTruck ? 0.25f : (spec.IsSport ? 0.12f : 0.18f));
            float seatEyeY = spec.BeltY + eyeLift + spec.SeatYOffset;
            Transform drvAnchor = CreateAnchor(root.transform, "DriverSeatAnchor", new Vector3(-seatPosX, seatEyeY, seatPosZ));
            Transform passAnchor = CreateAnchor(root.transform, "PassengerSeatAnchor", new Vector3(seatPosX, seatEyeY, spec.IsBus ? 1.80f : seatPosZ));
            Transform exitAnchor = CreateAnchor(root.transform, "ExitDoorAnchor", new Vector3(-hw - 0.85f - spec.ExitXExtra, 0.08f, seatPosZ + 0.04f));
            Transform chasePivot = CreateAnchor(root.transform, "ChaseCameraPivot", new Vector3(0f, spec.IsBus ? 1.6f : (spec.IsTruck ? 1.25f : 0.72f), 0f));

            VehicleLightingController lighting = root.AddComponent<VehicleLightingController>();
            lighting.Configure(new[] { hlL, hlR }, null, null, new[] { tlL, tlR });

            VehiclePhysicsConfig physCfg = GetOrCreatePhysicsConfig(spec);
            EngineSpecConfig engSpec = GetOrCreateEngineSpec(spec);

            FluidContainer tank = root.AddComponent<FluidContainer>();
            float fillL = isWreck ? Mathf.Min(8f, spec.TankCapacityL * 0.08f) : spec.TankFillL;
            EngineFuelType actualFuel = spec.FuelType;
            if (engPrefab != null && engPrefab.TryGetComponent<EnginePart>(out var ep) && ep.EngineSpec != null)
            {
                actualFuel = ep.EngineSpec.FuelType;
            }
            if (actualFuel == EngineFuelType.Diesel)
                tank.Configure($"{spec.DisplayName} Diesel Tank", spec.TankCapacityL, 0f, fillL, 0f, 0f);
            else if (actualFuel == EngineFuelType.TwoStrokeMix)
                tank.Configure($"{spec.DisplayName} 2T Tank", spec.TankCapacityL, fillL * 0.97f, 0f, fillL * 0.03f, 0f);
            else
                tank.Configure($"{spec.DisplayName} Tank", spec.TankCapacityL, fillL, 0f, 0f, 0f);
            root.AddComponent<VehicleFuelSystem>().Configure(tank, null, null);

            ModularVehicle mv = root.AddComponent<ModularVehicle>();
            mv.ConfigureReferences(physCfg, engSpec, wheelModules.ToArray(), drvAnchor, exitAnchor, chasePivot,
                engineSlot, allSlots.ToArray(), hoodHinge, isWreck ? $"Abandoned {spec.DisplayName}" : spec.DisplayName);
            mv.ConfigureModularRefs(passAnchor, swSlot, lighting);

            if (!isWreck)
            {
                // Clickable Driver & Passenger Seats (non-trigger so ObjectGrabController raycast hits [E/F] boarding!)
                float spotY = spec.SillY + (spec.IsBus ? 0.56f : (spec.IsTruck ? 0.48f : 0.42f));
                GameObject drvSeatSpot = CreateSeatSpot(root.transform, "DriverSeatSpot", SeatRole.Driver, mv, drvAnchor, new Vector3(-seatPosX, spotY, seatPosZ + 0.06f));
                CreateSeatSpot(root.transform, "PassengerSeatSpot", SeatRole.Passenger, mv, passAnchor, new Vector3(seatPosX, spotY, spec.IsBus ? 1.80f : seatPosZ + 0.06f));

                DriverSeatController seatCtrl = root.AddComponent<DriverSeatController>();
                seatCtrl.Configure(drvSeatSpot.transform, drvAnchor, -0.14f, 0.12f, -0.06f, 0.09f);

                // Clickable Dashboard Headlight Pull Switch, Ignition Key Lock & Handbrake Lever (sculpted Blender FBXs!)
                float dashZ = spec.IsBus ? spec.FwZ - 0.22f : spec.FwZ - 0.21f;
                float swLowerY = spec.BeltY - (spec.IsBus ? 0.04f : (spec.IsTruck ? 0.06f : 0.07f));
                CreateDashSwitch(modRoot.transform, "HeadlightSwitch", new Vector3(-seatPosX - 0.16f, swLowerY, dashZ), VehicleControlKind.HeadlightSwitch, mv, amberMat);
                CreateDashSwitch(modRoot.transform, "IgnitionSwitch", new Vector3(-seatPosX + 0.14f, swLowerY, dashZ), VehicleControlKind.Ignition, mv, chromeMat);
                CreateDashSwitch(modRoot.transform, "HandbrakeLever", new Vector3(spec.IsBus ? -seatPosX + 0.28f : 0f, spec.SillY + 0.20f, seatPosZ + 0.26f), VehicleControlKind.Handbrake, mv, rubberBlack);

                // Live 3D analog speedometer, fuel gauge & RPM dial inside every Eastern Bloc car's binnacle!
                BuildEasternBlocGaugeCluster(body.transform, mv, root.GetComponent<VehicleFuelSystem>(), spec, chromeMat, grilleBlack);

                // Wire real engine, horn, tire skid/roll, door, hood, switch & seat-ratchet audio clips!
                // (No VehicleInputBridge on vehicles — PlayerRig owns the single bridge and targets activeVehicle on boarding!)
                RoadTripAudioWiringTool.WireSingleVehiclePrefab(root);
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
            float dZ0 = (!isLeft && spec.DoorRightZ0Override > -900f) ? spec.DoorRightZ0Override
                : (spec.DoorZ0Override > -900f ? spec.DoorZ0Override : spec.DoorY0);
            float dZ1 = (!isLeft && spec.DoorRightZ1Override > -900f) ? spec.DoorRightZ1Override
                : (spec.DoorZ1Override > -900f ? spec.DoorZ1Override : spec.DoorY1);
            float dLen = Mathf.Max(0.45f, dZ1 - dZ0);
            float trigH = spec.IsBus ? 1.95f : (spec.IsTruck ? 1.25f : 0.95f);
            float colH = spec.IsBus ? 1.75f : (spec.IsTruck ? 0.92f : 0.58f);
            float colY = spec.IsBus ? 0.02f : 0.02f;

            GameObject slotGo = new GameObject(slotName);
            slotGo.transform.SetParent(body, false);
            slotGo.transform.localPosition = hingeLocalPos;
            BoxCollider trig = slotGo.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0f, spec.IsBus ? 0.05f : 0.20f, -dLen * 0.5f);
            trig.size = new Vector3(0.26f, trigH, dLen + 0.08f);

            GameObject hingeGo = new GameObject(isLeft ? "DoorLeft_Hinge" : "DoorRight_Hinge");
            hingeGo.transform.SetParent(slotGo.transform, false);
            hingeGo.transform.localPosition = Vector3.zero;

            // Offset children by -hingeLocalPos so car-origin Sculta & Blender meshes snap seamlessly to 0.0mm shutlines!
            CreateObjMeshChild(isLeft ? "DoorLeft_Mesh" : "DoorRight_Mesh", hingeGo.transform, doorObj, paintMat, -hingeLocalPos);
            CreateObjMeshChild(isLeft ? "DoorLeft_Chrome" : "DoorRight_Chrome", hingeGo.transform, chromeObj, chromeMat, -hingeLocalPos);
            CreateObjMeshChild(isLeft ? "DoorLeft_Glass" : "DoorRight_Glass", hingeGo.transform, glassObj, glassMat, -hingeLocalPos);
            InstantiateBlenderFbxPart(isLeft ? "DoorLeft_Interior" : "DoorRight_Interior", hingeGo.transform, intFbx, -hingeLocalPos, intMats, fallbackIntMat);

            GameObject colGo = new GameObject("DoorLowerCollider");
            colGo.transform.SetParent(hingeGo.transform, false);
            colGo.transform.localPosition = new Vector3(0f, colY, -dLen * 0.5f);
            BoxCollider bc = colGo.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.14f, colH, dLen * 0.96f);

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

        private static void AddCarDistinguishingFeatures(
            CarSpec spec, Transform body, Transform hoodHinge, Transform trunkHinge,
            Material chromeMat, Material grilleBlack, Material rubberBlack, Material amberMat, Material woodMat)
        {
            Material ivory = GetOrCreateLit("M_EB_TrimIvory", new Color(0.95f, 0.93f, 0.86f), 0.05f, 0.62f);
            Material white = GetOrCreateLit("M_EB_TrimRaceWhite", new Color(0.96f, 0.96f, 0.94f), 0.05f, 0.78f);
            Material crimson = GetOrCreateLit("M_EB_TrimCrimson", new Color(0.76f, 0.11f, 0.09f), 0.05f, 0.66f);
            Material taxiYellow = GetOrCreateLit("M_EB_TrimTaxiYellow", new Color(0.98f, 0.78f, 0.10f), 0.05f, 0.68f);
            Material taxiGlow = GetOrCreateEmissive("M_EB_TaxiSignGlow", new Color(1.0f, 0.86f, 0.25f), new Color(1.0f, 0.78f, 0.18f) * 1.6f, 0.5f);
            Material vinylBlack = GetOrCreateLit("M_EB_VinylBlack", new Color(0.08f, 0.085f, 0.09f), 0.02f, 0.20f);
            Material steelHw = GetOrCreateLit("M_EB_SteelHardware", new Color(0.48f, 0.50f, 0.54f), 0.85f, 0.55f);
            Material paintMat = GetOrCreateLit($"M_EB_{spec.Id}_Paint", spec.PaintColor, spec.IsSport ? 0.18f : 0.08f, spec.IsSport ? 0.86f : 0.78f);

            var trimMats = new Dictionary<string, Material>
            {
                ["M_TrimChrome"] = chromeMat,
                ["M_TrimIvory"] = ivory,
                ["M_TrimRaceWhite"] = white,
                ["M_TrimCrimson"] = crimson,
                ["M_TrimTaxiYellow"] = taxiYellow,
                ["M_TaxiSignGlow"] = taxiGlow,
                ["M_VinylBlack"] = vinylBlack,
                ["M_RubberTrim"] = rubberBlack,
                ["M_GrilleBlack"] = grilleBlack,
                ["M_AmberLens"] = amberMat,
                ["M_WoodTrim"] = woodMat,
                ["M_BodyPaint"] = paintMat,
                ["M_BakeliteBlack"] = vinylBlack,
                ["M_SteelHardware"] = steelHw,
            };

            string carDir = $"{VehiclesModelsRoot}/{spec.Id}";
            string mainTrim = $"{carDir}/{spec.Id}_Trim.fbx";
            if (File.Exists(mainTrim))
            {
                InstantiateBlenderFbxPart("DistinguishingTrim", body, mainTrim, Vector3.zero, trimMats, chromeMat);
            }

            string hoodTrim = $"{carDir}/{spec.Id}_HoodTrim.fbx";
            if (hoodHinge != null && File.Exists(hoodTrim))
            {
                InstantiateBlenderFbxPart("HoodTrim", hoodHinge, hoodTrim, -hoodHinge.localPosition, trimMats, white);
            }

            string trunkTrim = $"{carDir}/{spec.Id}_TrunkTrim.fbx";
            if (trunkHinge != null && File.Exists(trunkTrim))
            {
                InstantiateBlenderFbxPart("TrunkTrim", trunkHinge, trunkTrim, -trunkHinge.localPosition, trimMats, grilleBlack);
            }
        }

        private static void BuildEasternBlocGaugeCluster(
            Transform bodyParent, ModularVehicle vehicle, VehicleFuelSystem fuelSys, CarSpec spec,
            Material chromeMat, Material bezelMat)
        {
            Material matSpeedo = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_SpeedoDial_140.mat");
            Material matFuel = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_FuelDial.mat");
            Material matRpm = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_RpmDial.mat");
            Material matNeedle = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_GaugeNeedle.mat")
                ?? GetOrCreateEmissive("M_EB_GaugeNeedle", new Color(1f, 0.36f, 0.1f), new Color(1f, 0.3f, 0.08f) * 1.4f, 0.6f);
            if (matSpeedo == null || matFuel == null || matRpm == null) return;

            float gx = -spec.SeatX;
            float gy = spec.IsBus ? 1.40f : (spec.IsTruck ? 1.36f : (spec.IsSport ? 0.36f : spec.BeltY + 0.048f));
            float gz = spec.IsBus ? 3.535f : (spec.IsTruck ? 1.035f : (spec.IsSport ? 0.430f : spec.FwZ - 0.335f));
            float scale = spec.IsBus ? 1.25f : (spec.IsTruck ? 1.15f : (spec.IsSport ? 0.90f : (spec.Id == "PolskiFiat126p" ? 0.78f : 0.90f)));

            GameObject clusterGo = new GameObject("DashboardGaugeCluster");
            clusterGo.transform.SetParent(bodyParent, false);
            clusterGo.transform.localPosition = new Vector3(gx, gy, gz);
            clusterGo.transform.localScale = Vector3.one * scale;

            // Slim recessed bezel backing plate facing driver (-Z)
            CreateBox("BackingPlate", clusterGo.transform, new Vector3(0f, 0f, 0.014f), new Vector3(0.36f, 0.105f, 0.012f), bezelMat, false);

            Transform speedN = CreateGaugeDial("Speedometer", clusterGo.transform, new Vector3(0f, 0.002f, 0f), 0.088f, 0.036f, matSpeedo, chromeMat, matNeedle);
            Transform fuelN = CreateGaugeDial("FuelGauge", clusterGo.transform, new Vector3(-0.112f, -0.002f, 0f), 0.060f, 0.024f, matFuel, chromeMat, matNeedle);
            Transform rpmN = CreateGaugeDial("RpmGauge", clusterGo.transform, new Vector3(0.112f, -0.002f, 0f), 0.060f, 0.024f, matRpm, chromeMat, matNeedle);

            float maxKmh = spec.IsSport ? 180f : (spec.IsBus || spec.IsTruck ? 100f : 140f);
            DashboardGaugeCluster cluster = clusterGo.AddComponent<DashboardGaugeCluster>();
            cluster.Configure(vehicle, fuelSys, speedN, fuelN, rpmN, maxKmh, null, null, null);
        }

        private static Transform CreateGaugeDial(
            string name, Transform parent, Vector3 pos, float diam, float needleLen,
            Material faceMat, Material chromeMat, Material needleMat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;

            GameObject bezel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bezel.name = "Bezel";
            bezel.transform.SetParent(go.transform, false);
            bezel.transform.localPosition = new Vector3(0f, 0f, 0.004f);
            bezel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            bezel.transform.localScale = new Vector3(diam + 0.009f, 0.005f, diam + 0.009f);
            bezel.GetComponent<Renderer>().sharedMaterial = chromeMat;
            Object.DestroyImmediate(bezel.GetComponent<Collider>());

            GameObject face = GameObject.CreatePrimitive(PrimitiveType.Quad);
            face.name = "Face";
            face.transform.SetParent(go.transform, false);
            face.transform.localPosition = new Vector3(0f, 0f, -0.002f);
            face.transform.localScale = new Vector3(diam, diam, 1f);
            face.GetComponent<Renderer>().sharedMaterial = faceMat;
            Object.DestroyImmediate(face.GetComponent<Collider>());

            GameObject pivot = new GameObject("NeedlePivot");
            pivot.transform.SetParent(go.transform, false);
            pivot.transform.localPosition = new Vector3(0f, 0f, -0.0055f);
            CreateBox("NeedleBlade", pivot.transform, new Vector3(0f, needleLen * 0.42f, 0f), new Vector3(0.0036f, needleLen, 0.0018f), needleMat, false);
            return pivot.transform;
        }

        private static GameObject CreateSeatSpot(Transform parent, string name, SeatRole role, ModularVehicle mv, Transform anchor, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = false; // Must be non-trigger so ObjectGrabController raycast hits [E / F] boarding!
            bc.size = new Vector3(0.48f, 0.56f, 0.52f);
            go.AddComponent<VehicleSeatSpot>().Configure(role, mv, anchor);
            return go;
        }

        private static void CreateDashSwitch(Transform parent, string name, Vector3 localPos, VehicleControlKind kind, ModularVehicle mv, Material accentMat)
        {
            string fbxName = kind == VehicleControlKind.HeadlightSwitch ? "Control_HeadlightPullSwitch.fbx"
                : (kind == VehicleControlKind.Ignition ? "Control_IgnitionKeyLock.fbx" : "Control_HandbrakeLever.fbx");
            string fbxPath = $"{ModularPartsModelsDir}/{fbxName}";

            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;

            Material chrome = GetOrCreateLit("M_EB_CleanChrome", new Color(0.90f, 0.92f, 0.94f), 0.96f, 0.92f);
            Material rubber = GetOrCreateLit("M_EB_RubberCtrl", new Color(0.08f, 0.082f, 0.086f), 0f, 0.24f);
            Material steel = GetOrCreateLit("M_EB_SteelHardware", new Color(0.48f, 0.50f, 0.54f), 0.85f, 0.55f);
            var ctrlMats = new Dictionary<string, Material>
            {
                ["M_TrimChrome"] = chrome,
                ["M_AmberLens"] = accentMat,
                ["M_SteelHardware"] = steel,
                ["M_BakeliteBlack"] = rubber,
                ["M_RubberTrim"] = rubber,
            };

            if (File.Exists(fbxPath))
            {
                InstantiateBlenderFbxPart("ControlMesh", root.transform, fbxPath, Vector3.zero, ctrlMats, chrome);
            }
            BoxCollider bc = root.AddComponent<BoxCollider>();
            bc.center = kind == VehicleControlKind.Handbrake ? new Vector3(0f, 0.12f, -0.10f) : new Vector3(0f, 0f, -0.025f);
            bc.size = kind == VehicleControlKind.Handbrake ? new Vector3(0.10f, 0.26f, 0.28f) : Vector3.one * 0.075f;
            root.AddComponent<VehicleInteractiveControl>().ConfigureVehicleControl(kind, mv);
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
            float massScale = spec.MassKg / 950f;
            float spring = spec.IsBus ? 148000f : (spec.IsTruck ? 88000f : (spec.IsSport ? 34000f : Mathf.Lerp(18000f, 26500f, Mathf.InverseLerp(580f, 1050f, spec.MassKg))));
            float damper = spec.IsBus ? 14500f : (spec.IsTruck ? 8600f : (spec.IsSport ? 3600f : 2350f * Mathf.Clamp(massScale, 0.78f, 1.25f)));
            float antiRoll = spec.IsBus ? 34000f : (spec.IsTruck ? 19500f : (spec.IsSport ? 13500f : 6500f));
            float maxForce = spec.IsBus ? 185000f : (spec.IsTruck ? 108000f : (spec.IsSport ? 36000f : 24000f));
            float restLen = spec.IsBus || spec.IsTruck ? 0.36f : 0.30f;
            float travel = spec.IsBus || spec.IsTruck ? 0.28f : (spec.IsSport ? 0.19f : 0.22f);
            Vector3 comOffset = spec.IsBus
                ? new Vector3(0f, 0.56f, -0.35f)
                : (spec.IsTruck ? new Vector3(0f, 0.48f, 0.22f)
                : new Vector3(0f, spec.IsSport ? 0.12f : 0.26f, spec.IsRearEngine ? -0.18f : 0.12f));

            cfg.ConfigureChassisAndSuspension(
                massKg: spec.MassKg,
                comOffset: comOffset,
                spring: spring,
                damper: damper,
                antiRoll: antiRoll,
                maxForce: maxForce,
                restLen: restLen,
                travel: travel,
                radius: spec.TireR,
                width: spec.TireWidth);

            // Distinct per-car handling & anti-spin stability!
            float grip = spec.Grip, maxSteer = spec.MaxSteer;
            float fLat = 1.00f, rLat = 1.08f, yawStab = 1.5f, counter = 0.28f, downf = 0.16f, drag = 0.95f, hiSteer = 0.36f, steerResp = 6.5f, angDamp = 0.26f, minComY = 0.16f;
            switch (spec.Id)
            {
                case "MelkusRS1000_Sport":
                    grip = 1.48f; maxSteer = 33f;
                    fLat = 1.04f; rLat = 1.34f; yawStab = 3.8f; counter = 0.44f; downf = 1.55f; drag = 0.68f; hiSteer = 0.32f; steerResp = 8.8f; angDamp = 0.42f; minComY = 0.11f;
                    break;
                case "Lada2101":
                    grip = 1.06f; maxSteer = 33f;
                    fLat = 1.02f; rLat = 1.07f; yawStab = 1.4f; counter = 0.28f; downf = 0.15f; drag = 0.98f; hiSteer = 0.38f; steerResp = 6.4f; angDamp = 0.24f; minComY = 0.18f;
                    break;
                case "PolskiFiat125p":
                    grip = 1.12f; maxSteer = 32f;
                    fLat = 0.98f; rLat = 1.16f; yawStab = 2.1f; counter = 0.32f; downf = 0.22f; drag = 0.94f; hiSteer = 0.32f; steerResp = 5.8f; angDamp = 0.30f; minComY = 0.18f;
                    break;
                case "Dacia1300":
                    grip = 1.15f; maxSteer = 33f;
                    fLat = 1.04f; rLat = 1.20f; yawStab = 2.3f; counter = 0.34f; downf = 0.20f; drag = 0.90f; hiSteer = 0.36f; steerResp = 6.8f; angDamp = 0.30f; minComY = 0.17f;
                    break;
                case "ZAZ968":
                    grip = 1.05f; maxSteer = 36f;
                    fLat = 0.96f; rLat = 1.12f; yawStab = 1.7f; counter = 0.28f; downf = 0.12f; drag = 0.96f; hiSteer = 0.40f; steerResp = 7.2f; angDamp = 0.24f; minComY = 0.17f;
                    break;
                case "PolskiFiat126p":
                    grip = 1.14f; maxSteer = 40f;
                    fLat = 1.04f; rLat = 1.20f; yawStab = 2.2f; counter = 0.34f; downf = 0.14f; drag = 0.88f; hiSteer = 0.38f; steerResp = 9.0f; angDamp = 0.32f; minComY = 0.16f;
                    break;
                case "ZIL130_Truck":
                    grip = 1.04f; maxSteer = 30f;
                    fLat = 0.95f; rLat = 1.18f; yawStab = 2.8f; counter = 0.22f; downf = 0.35f; drag = 2.60f; hiSteer = 0.42f; steerResp = 4.0f; angDamp = 0.48f; minComY = 0.45f;
                    break;
                case "Ikarus260_Bus":
                    grip = 1.05f; maxSteer = 28f;
                    fLat = 0.94f; rLat = 1.24f; yawStab = 3.4f; counter = 0.25f; downf = 0.45f; drag = 3.20f; hiSteer = 0.44f; steerResp = 3.4f; angDamp = 0.55f; minComY = 0.50f;
                    break;
            }
            cfg.ConfigureBrakesAndGrip(spec.BrakeTorque, spec.HandbrakeTorque, grip, maxSteer);
            cfg.ConfigureHandlingProfile(fLat, rLat, yawStab, counter, downf, drag, hiSteer, steerResp, angDamp, minComY);
            if (spec.GearRatios != null && spec.GearRatios.Length > 0)
            {
                cfg.ConfigureTransmission(spec.GearRatios, spec.ReverseRatio, spec.FinalDrive, 0.88f);
            }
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
                idle: spec.IsBus ? 650f : 820f,
                redline: spec.IsBus ? 2400f : (spec.IsTruck ? 3400f : (spec.IsSport ? 6400f : 5400f)),
                upshift: spec.IsBus ? 1950f : (spec.IsTruck ? 2800f : (spec.IsSport ? 5600f : 4400f)),
                downshift: spec.IsBus ? 1100f : 1700f,
                fuelL100Km: spec.IsBus ? 28f : (spec.IsTruck ? 24f : Mathf.Lerp(6.2f, 9.8f, Mathf.InverseLerp(0.6f, 1.5f, spec.DisplacementL))),
                oilL: spec.IsBus ? 18f : (spec.IsTruck ? 10f : 3.5f),
                weightKg: spec.IsBus ? 480f : (spec.IsTruck ? 310f : Mathf.Lerp(58f, 118f, Mathf.InverseLerp(0.6f, 1.5f, spec.DisplacementL))),
                engineBrakeNm: spec.IsBus ? 110f : (spec.IsTruck ? 68f : 24f),
                curve: curve);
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

        private static Material GetOrCreateWeatheredBuildingPbr(
            string matName, Color tint, string albedoFile, string normalFile, string roughFile,
            float metallic, float smoothness, float bump, float scale, float grime = 0.45f, float dirt = 0.25f)
        {
            Shader s = Shader.Find("RoadTrip/URP_WeatheredPBR");
            if (s == null) return GetOrCreateLit(matName, tint, metallic, smoothness);
            string path = $"{EBMaterialsDir}/{matName}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(s);
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != s)
            {
                m.shader = s;
            }
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_BumpScale", bump);
            m.SetFloat("_UseTriplanar", 1f);
            m.SetFloat("_WorldSpaceTriplanar", 0f);
            m.SetFloat("_TriplanarScale", scale);
            m.SetFloat("_GrimeStrength", grime);
            m.SetFloat("_DirtStrength", dirt);
            m.SetFloat("_DirtHeight", 1.1f);
            m.SetFloat("_EdgeWearStrength", 0.18f);
            Texture2D texA = !string.IsNullOrEmpty(albedoFile) ? AssetDatabase.LoadAssetAtPath<Texture2D>($"{GeneratedTexDir}/{albedoFile}") : null;
            Texture2D texN = !string.IsNullOrEmpty(normalFile) ? AssetDatabase.LoadAssetAtPath<Texture2D>($"{GeneratedTexDir}/{normalFile}") : null;
            Texture2D texR = !string.IsNullOrEmpty(roughFile) ? AssetDatabase.LoadAssetAtPath<Texture2D>($"{GeneratedTexDir}/{roughFile}") : null;
            Texture2D texT = AssetDatabase.LoadAssetAtPath<Texture2D>($"{GeneratedTexDir}/T_Turbulence_RGBA.png");
            if (texA != null) m.SetTexture("_BaseMap", texA);
            if (texN != null) m.SetTexture("_BumpMap", texN);
            if (texR != null) m.SetTexture("_RoughnessMap", texR);
            if (texT != null) m.SetTexture("_TurbulenceMap", texT);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Texture2D GetOrCreateMinolSignTexture()
        {
            string texPath = $"{GeneratedTexDir}/T_MinolSign.png";
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (existing != null) return existing;
            const int w = 512, h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            Color yellow = new Color(0.95f, 0.76f, 0.10f);
            Color red = new Color(0.80f, 0.12f, 0.08f);
            Color cream = new Color(0.98f, 0.94f, 0.78f);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool border = x < 14 || x >= w - 14 || y < 14 || y >= h - 14;
                    bool inner = x < 24 || x >= w - 24 || y < 24 || y >= h - 24;
                    bool stripe = y >= 28 && y < 62;
                    tex.SetPixel(x, y, border ? red : (inner ? cream : (stripe ? red : yellow)));
                }
            }
            // Crisp blocky vintage "MINOL" letterforms centered in upper red/yellow band
            string[] glyphs = {
                "1000110001110111000110001", // M
                "1111100100001000010011111", // I
                "1000111001101011001110001", // N
                "0111010001100011000101110", // O
                "1000010000100001000011111", // L
            };
            const int cell = 14;
            int totalW = glyphs.Length * 5 * cell + (glyphs.Length - 1) * cell;
            int x0 = (w - totalW) / 2;
            int y0 = 104;
            for (int gi = 0; gi < glyphs.Length; gi++)
            {
                string g = glyphs[gi];
                int gx = x0 + gi * 6 * cell;
                for (int r = 0; r < 5; r++)
                {
                    for (int c = 0; c < 5; c++)
                    {
                        if (g[r * 5 + c] != '1') continue;
                        for (int py = 0; py < cell; py++)
                            for (int px = 0; px < cell; px++)
                                tex.SetPixel(gx + c * cell + px, y0 + (4 - r) * cell + py, red);
                    }
                }
            }
            tex.Apply(true);
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        }

        private static Texture2D GetOrCreateSeamlessPlasterTexture()
        {
            string texPath = $"{GeneratedTexDir}/T_SmoothPlaster_A.png";
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (existing != null) return existing;
            const int s = 256;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, true);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    // Seamless periodic multi-octave stucco grain (no ripples, no grid lines!)
                    float u = x / (float)s * Mathf.PI * 2f;
                    float v = y / (float)s * Mathf.PI * 2f;
                    float n = 0.5f
                        + 0.14f * Mathf.Sin(u * 2f + 0.4f) * Mathf.Cos(v * 2f - 0.2f)
                        + 0.08f * Mathf.Sin(u * 5f - v * 3f + 1.1f)
                        + 0.05f * Mathf.Cos(u * 9f + v * 7f);
                    float fine = (((x * 73856093 ^ y * 19349663) & 0xFF) / 255f - 0.5f) * 0.07f;
                    float g = Mathf.Clamp01(0.84f + (n - 0.5f) * 0.16f + fine);
                    tex.SetPixel(x, y, new Color(g, g * 0.99f, g * 0.97f, 1f));
                }
            }
            tex.Apply(true);
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        }

        private static Dictionary<string, Material> BuildWeatheredBuildingMatMap(Material chromeMat, Material darkMat)
        {
            Material concrete = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_ConcreteGarage.mat")
                ?? GetOrCreateWeatheredBuildingPbr("M_EB_BldgConcrete", new Color(0.54f, 0.52f, 0.48f), "T_Concrete_A.png", "T_Concrete_N.png", "T_Concrete_R.png", 0f, 0.16f, 1.0f, 0.35f);
            Material asphalt = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_RoadAsphalt.mat")
                ?? GetOrCreateWeatheredBuildingPbr("M_EB_BldgAsphalt", new Color(0.22f, 0.23f, 0.25f), "T_Asphalt_A.png", "T_Asphalt_N.png", "T_Asphalt_R.png", 0f, 0.20f, 0.45f, 0.4f);
            Material brick = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_GarageBrick.mat")
                ?? GetOrCreateWeatheredBuildingPbr("M_EB_BldgBrick", new Color(0.58f, 0.32f, 0.22f), "T_Brick_A.png", "T_Brick_N.png", "T_Brick_R.png", 0f, 0.14f, 1.3f, 0.6f);
            Material wood = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_WorkbenchWood.mat")
                ?? GetOrCreateWeatheredBuildingPbr("M_EB_BldgWood", new Color(0.48f, 0.33f, 0.20f), "T_Wood_A.png", "T_Wood_N.png", "T_Wood_R.png", 0f, 0.24f, 0.65f, 0.8f);

            GetOrCreateSeamlessPlasterTexture();
            Material stucco = GetOrCreateWeatheredBuildingPbr("M_EB_BldgStucco", new Color(0.88f, 0.83f, 0.72f), "T_SmoothPlaster_A.png", null, null, 0f, 0.12f, 0.0f, 0.5f, 0.24f, 0.16f);
            Material smoothConcrete = GetOrCreateWeatheredBuildingPbr("M_EB_BldgSmoothConcrete", new Color(0.58f, 0.57f, 0.54f), "T_SmoothPlaster_A.png", null, null, 0f, 0.14f, 0.0f, 0.45f, 0.36f, 0.22f);
            Material floorTile = GetOrCreateWeatheredBuildingPbr("M_EB_BldgFloorTile", new Color(0.60f, 0.57f, 0.51f), "T_Concrete_A.png", "T_Concrete_N.png", "T_Concrete_R.png", 0f, 0.34f, 0.35f, 0.65f, 0.28f, 0.18f);
            Material barnWood = GetOrCreateWeatheredBuildingPbr("M_EB_BldgBarnWood", new Color(0.36f, 0.25f, 0.16f), "T_Wood_A.png", "T_Wood_N.png", "T_Wood_R.png", 0f, 0.14f, 1.15f, 0.75f, 0.62f, 0.38f);
            Material rustMetal = GetOrCreateWeatheredBuildingPbr("M_EB_BldgRustMetal", new Color(0.40f, 0.24f, 0.16f), "T_CastMetal_A.png", "T_CastMetal_N.png", "T_CastMetal_R.png", 0.45f, 0.24f, 1.05f, 1.2f, 0.70f, 0.35f);
            Material steel = GetOrCreateWeatheredBuildingPbr("M_EB_BldgSteel", new Color(0.26f, 0.29f, 0.33f), "T_CastMetal_A.png", "T_CastMetal_N.png", "T_CastMetal_R.png", 0.76f, 0.44f, 0.55f, 1.4f, 0.48f, 0.22f);
            Material minolYellow = GetOrCreateWeatheredBuildingPbr("M_EB_MinolYellowPBR", new Color(0.94f, 0.76f, 0.12f), "T_CarPaint_A.png", "T_CarPaint_N.png", "T_CarPaint_R.png", 0.05f, 0.46f, 0.25f, 0.7f, 0.32f, 0.22f);
            Material minolRed = GetOrCreateWeatheredBuildingPbr("M_EB_MinolRedPBR", new Color(0.80f, 0.14f, 0.10f), "T_CarPaint_A.png", "T_CarPaint_N.png", "T_CarPaint_R.png", 0.05f, 0.48f, 0.25f, 0.7f, 0.32f, 0.22f);
            Material dieselBlue = GetOrCreateWeatheredBuildingPbr("M_EB_DieselBluePBR", new Color(0.16f, 0.36f, 0.66f), "T_CarPaint_A.png", "T_CarPaint_N.png", "T_CarPaint_R.png", 0.08f, 0.48f, 0.25f, 0.7f, 0.32f, 0.20f);
            Material binGreen = GetOrCreateWeatheredBuildingPbr("M_EB_SellBinPBR", new Color(0.22f, 0.48f, 0.27f), "T_CastMetal_A.png", "T_CastMetal_N.png", "T_CastMetal_R.png", 0.24f, 0.34f, 0.55f, 1.1f, 0.48f, 0.28f);
            Material shopGlass = GetOrCreateGlass("M_EB_ShopGlass", new Color(0.60f, 0.78f, 0.86f, 0.28f));
            Material signGlow = GetOrCreateEmissive("M_EB_StationSign", new Color(1.0f, 0.86f, 0.32f), new Color(1.0f, 0.78f, 0.26f) * 2.1f, 0.5f);
            Material lampGlow = GetOrCreateEmissive("M_EB_LampTube", new Color(0.98f, 0.96f, 0.88f), new Color(1.0f, 0.95f, 0.82f) * 1.9f, 0.4f);

            return new Dictionary<string, Material>
            {
                ["M_BldgConcrete"] = concrete,
                ["M_BldgSmoothConcrete"] = smoothConcrete,
                ["M_BldgAsphalt"] = asphalt,
                ["M_BldgStucco"] = stucco,
                ["M_BldgFloorTile"] = floorTile,
                ["M_BldgBrick"] = brick,
                ["M_BldgWood"] = wood,
                ["M_BldgBarnWood"] = barnWood,
                ["M_BldgRustMetal"] = rustMetal,
                ["M_BldgSteel"] = steel,
                ["M_BldgChrome"] = chromeMat,
                ["M_MinolYellow"] = minolYellow,
                ["M_MinolRed"] = minolRed,
                ["M_DieselBlue"] = dieselBlue,
                ["M_SellBinGreen"] = binGreen,
                ["M_BldgGlass"] = shopGlass,
                ["M_StationSignGlow"] = signGlow,
                ["M_LampTubeGlow"] = lampGlow,
                ["M_BldgTrimDark"] = darkMat,
            };
        }

        private static GameObject BuildGasStationPrefab(
            Material chromeMat, Material darkMat,
            Dictionary<string, GameObject> hlById, Dictionary<string, GameObject> tlById,
            GameObject wheelPrefab, GameObject radioPrefab, GameObject mirrorPrefab,
            GameObject engineGolfPrefab, GameObject engineV8Prefab)
        {
            var bMats = BuildWeatheredBuildingMatMap(chromeMat, darkMat);
            Material minolYellow = bMats["M_MinolYellow"];
            Material minolRed = bMats["M_MinolRed"];
            Material dieselBlue = bMats["M_DieselBlue"];
            Material lampTube = bMats["M_LampTubeGlow"];

            GameObject root = new GameObject("GasStation_EastBloc");
            var nightLights = new List<Light>();
            var glowRenderers = new List<MeshRenderer>();

            // 1. High-craft Blender 5.3 architectural shell (H-beams, domed bollards, corrugated roofs, mullioned windows, pylon!)
            InstantiateBlenderFbxPart("StationArchitecture", root.transform, $"{BuildingsModelsDir}/MinolGasStation_Main.fbx", Vector3.zero, bMats, bMats["M_BldgConcrete"]);

            // Crisp Minol sign banner decal quads on both faces of the pylon cabinet!
            Texture2D minolTex = GetOrCreateMinolSignTexture();
            if (minolTex != null)
            {
                Material minolBanner = GetOrCreateEmissive("M_EB_MinolBanner", Color.white, Color.white * 1.15f, 0.35f);
                minolBanner.SetTexture("_BaseMap", minolTex);
                minolBanner.SetTexture("_EmissionMap", minolTex);
                for (int side = -1; side <= 1; side += 2)
                {
                    GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    quad.name = side < 0 ? "MinolLogo_West" : "MinolLogo_East";
                    quad.transform.SetParent(root.transform, false);
                    quad.transform.localPosition = new Vector3(-9.4f + side * 0.34f, 6.85f, 10.6f);
                    quad.transform.localRotation = Quaternion.Euler(0f, side < 0 ? 90f : -90f, 0f);
                    quad.transform.localScale = new Vector3(2.45f, 1.32f, 1f);
                    Object.DestroyImmediate(quad.GetComponent<Collider>());
                    var qr = quad.GetComponent<MeshRenderer>();
                    qr.sharedMaterial = minolBanner;
                    glowRenderers.Add(qr);
                }
            }

            // Invisible clean walkable colliders matching EXACT doorway (Z: 0.6..3.0) & walls/islands/columns!
            GameObject colRoot = new GameObject("WalkableColliders");
            colRoot.transform.SetParent(root.transform, false);
            AddInvisibleCol(colRoot.transform, "PadCol", new Vector3(0f, 0.08f, 0f), new Vector3(22f, 0.22f, 26f));
            AddInvisibleCol(colRoot.transform, "ApronCol", new Vector3(-12.5f, 0.03f, 0f), new Vector3(3.4f, 0.14f, 24.4f));
            AddInvisibleCol(colRoot.transform, "IslandNCol", new Vector3(-4.2f, 0.26f, 3.4f), new Vector3(1.52f, 0.19f, 5.4f));
            AddInvisibleCol(colRoot.transform, "IslandSCol", new Vector3(-4.2f, 0.26f, -3.4f), new Vector3(1.52f, 0.19f, 4.2f));
            AddInvisibleCol(colRoot.transform, "CanopyCol", new Vector3(-4.2f, 4.78f, 0f), new Vector3(10.6f, 0.36f, 14.2f));
            foreach (var cp in new[] { new Vector2(-8.4f, 5.8f), new Vector2(-8.4f, -5.8f), new Vector2(0f, 5.8f), new Vector2(0f, -5.8f) })
                AddInvisibleCol(colRoot.transform, $"PillarCol_{cp.x}_{cp.y}", new Vector3(cp.x, 2.38f, cp.y), new Vector3(0.50f, 4.45f, 0.50f));
            AddInvisibleCol(colRoot.transform, "PylonCol", new Vector3(-9.4f, 3.8f, 10.6f), new Vector3(0.65f, 7.6f, 2.4f));

            float sx0 = 0.6f, sx1 = 10.2f, sz0 = -3.7f, sz1 = 7.3f;
            float sCx = 0.5f * (sx0 + sx1), sCz = 0.5f * (sz0 + sz1);
            float sW = sx1 - sx0, sD = sz1 - sz0;
            AddInvisibleCol(colRoot.transform, "ShopFloorCol", new Vector3(sCx, 0.20f, sCz), new Vector3(sW, 0.06f, sD));
            AddInvisibleCol(colRoot.transform, "ShopRoofCol", new Vector3(sCx, 4.04f, sCz), new Vector3(sW + 0.9f, 0.28f, sD + 0.9f));
            AddInvisibleCol(colRoot.transform, "WallBackCol", new Vector3(sx1, 2.08f, sCz), new Vector3(0.30f, 3.8f, sD));
            AddInvisibleCol(colRoot.transform, "WallNCol", new Vector3(sCx, 2.08f, sz1), new Vector3(sW, 3.8f, 0.30f));
            AddInvisibleCol(colRoot.transform, "WallSCol", new Vector3(sCx, 2.08f, sz0), new Vector3(sW, 3.8f, 0.30f));
            AddInvisibleCol(colRoot.transform, "FrontLintelCol", new Vector3(sx0, 3.38f, 1.8f), new Vector3(0.32f, 1.24f, 2.6f));
            AddInvisibleCol(colRoot.transform, "FrontSCol", new Vector3(sx0, 2.08f, -1.58f), new Vector3(0.30f, 3.8f, 4.25f));
            AddInvisibleCol(colRoot.transform, "FrontNCol", new Vector3(sx0, 2.08f, 5.18f), new Vector3(0.30f, 3.8f, 4.25f));
            AddInvisibleCol(colRoot.transform, "SvcColFL", new Vector3(1.1f, 1.88f, -10.8f), new Vector3(0.28f, 3.4f, 0.28f));
            AddInvisibleCol(colRoot.transform, "SvcColRL", new Vector3(9.7f, 1.88f, -10.8f), new Vector3(0.28f, 3.4f, 0.28f));

            // 2. Canopy & Shop Lighting
            Vector2[] lampPos = { new(-6.6f, 3.6f), new(-6.6f, -3.6f), new(-1.8f, 3.6f), new(-1.8f, -3.6f) };
            for (int i = 0; i < lampPos.Length; i++)
            {
                Vector2 lp = lampPos[i];
                GameObject tube = CreateBox($"CanopyTube_{i}", root.transform, new Vector3(lp.x, 4.46f, lp.y), new Vector3(0.30f, 0.06f, 1.8f), lampTube, false);
                glowRenderers.Add(tube.GetComponent<MeshRenderer>());
                nightLights.Add(CreatePointLight($"CanopyLight_{i}", root.transform, new Vector3(lp.x, 4.15f, lp.y), 20f, 22f, new Color(1.0f, 0.90f, 0.66f), false));
            }
            GameObject st1 = CreateBox("ShopTube_1", root.transform, new Vector3(5.2f, 3.84f, 4.2f), new Vector3(2.2f, 0.06f, 0.22f), lampTube, false);
            GameObject st2 = CreateBox("ShopTube_2", root.transform, new Vector3(5.2f, 3.84f, -0.6f), new Vector3(2.2f, 0.06f, 0.22f), lampTube, false);
            glowRenderers.Add(st1.GetComponent<MeshRenderer>());
            glowRenderers.Add(st2.GetComponent<MeshRenderer>());
            CreatePointLight("ShopFillLight", root.transform, new Vector3(5.2f, 3.4f, 1.8f), 16f, 18f, new Color(1.0f, 0.95f, 0.84f), true);
            nightLights.Add(CreatePointLight("ShopNightLight_N", root.transform, new Vector3(5.2f, 3.4f, 4.8f), 14f, 14f, new Color(1.0f, 0.94f, 0.80f), false));
            nightLights.Add(CreatePointLight("ShopNightLight_S", root.transform, new Vector3(5.2f, 3.4f, -1.2f), 14f, 14f, new Color(1.0f, 0.94f, 0.80f), false));

            // 3. Fuel Pumps (Benzin 92, Diesel DK, 2T Oil)
            CreateFuelPump("Pump_Benzin", root.transform, new Vector3(-4.2f, 0.355f, 4.5f), minolRed, "Benzin 92 (Gasoline)", FluidType.Gasoline, 2, 5f);
            CreateFuelPump("Pump_Diesel", root.transform, new Vector3(-4.2f, 0.355f, 2.3f), dieselBlue, "Diesel (DK)", FluidType.Diesel, 2, 8f);
            CreateFuelPump("Pump_Oil2T", root.transform, new Vector3(-4.2f, 0.355f, -3.4f), minolYellow, "2-Stroke Oil (2T)", FluidType.TwoStrokeOil, 4, 2f);

            // 4. Sculpted Parts Store Furniture & Props (ZERO basic cubes!)
            GameObject counter = InstantiateBlenderFbxPart("CheckoutCounter", root.transform, $"{BuildingsModelsDir}/Prop_CheckoutCounter.fbx", new Vector3(3.4f, 0.23f, 5.2f), bMats, bMats["M_BldgWood"]);
            AddInvisibleCol(colRoot.transform, "CheckoutCounterCol", new Vector3(3.4f, 0.71f, 5.2f), new Vector3(2.86f, 0.96f, 0.92f));
            InstantiateBlenderFbxPart("CashRegister", root.transform, $"{BuildingsModelsDir}/Prop_RetroCashRegister.fbx", new Vector3(3.9f, 1.19f, 5.2f), bMats, bMats["M_BldgSteel"]);

            GameObject shopSellGo = new GameObject("ShopSellCounterZone");
            shopSellGo.transform.SetParent(root.transform, false);
            shopSellGo.transform.localPosition = new Vector3(2.6f, 1.20f, 5.2f);
            CreateBox("CounterTray", shopSellGo.transform, new Vector3(0f, 0.02f, 0f), new Vector3(0.92f, 0.04f, 0.62f), bMats["M_SellBinGreen"], false);
            shopSellGo.AddComponent<SellCounterZone>().Configure(new Vector3(0f, 0.45f, 0f), new Vector3(1.2f, 0.95f, 0.9f));

            // Bolted Steel Parts Racks (Back wall + South wall)
            GameObject r1 = InstantiateBlenderFbxPart("Shelf_Headlights", root.transform, $"{BuildingsModelsDir}/Prop_SteelPartsRack.fbx", new Vector3(9.1f, 0.23f, 1.8f), bMats, bMats["M_BldgSteel"]);
            if (r1 != null) r1.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            AddInvisibleCol(colRoot.transform, "Shelf1Col", new Vector3(9.1f, 1.23f, 1.8f), new Vector3(0.64f, 2.0f, 6.2f));

            CreateShopItem("Shop_HL_125p", root.transform, new Vector3(9.0f, 1.14f, 4.0f), new Vector3(-0.8f, 0.0f, -0.2f),
                "Polski Fiat 125p Quad Halogen", "BRIGHTEST · Quad Halogen", 110, GetDict(hlById, "PolskiFiat125p"), 0.36f);
            CreateShopItem("Shop_HL_Melkus", root.transform, new Vector3(9.0f, 1.14f, 2.9f), new Vector3(-0.8f, 0.0f, 0.2f),
                "Melkus RS 1000 Quartz Rally", "ULTRA · Quartz Halogen", 125, GetDict(hlById, "MelkusRS1000_Sport"), 0.36f);
            CreateShopItem("Shop_HL_ZIL", root.transform, new Vector3(9.0f, 1.14f, 1.8f), new Vector3(-0.8f, 0.0f, 0f),
                "ZIL-130 Heavy Utility Lamp", "STRONG · Wide Utility", 95, GetDict(hlById, "ZIL130_Truck"), 0.36f);
            CreateShopItem("Shop_HL_Ikarus", root.transform, new Vector3(9.0f, 1.14f, 0.7f), new Vector3(-0.8f, 0.0f, 0f),
                "Ikarus 260 Coach Headlamp", "STRONG · Coach Beam", 90, GetDict(hlById, "Ikarus260_Bus"), 0.36f);
            CreateShopItem("Shop_HL_Lada", root.transform, new Vector3(9.0f, 1.14f, -0.4f), new Vector3(-0.8f, 0.0f, 0f),
                "Lada 2101 Classic Round", "STRONG · Classic Warm", 65, GetDict(hlById, "Lada2101"), 0.36f);

            InstantiateBlenderFbxPart("Shelf_PartsAndTails", root.transform, $"{BuildingsModelsDir}/Prop_SteelPartsRack.fbx", new Vector3(5.4f, 0.23f, -2.9f), bMats, bMats["M_BldgSteel"]);
            AddInvisibleCol(colRoot.transform, "Shelf2Col", new Vector3(5.4f, 1.23f, -2.9f), new Vector3(6.2f, 2.0f, 0.64f));

            CreateShopItem("Shop_TL_125p", root.transform, new Vector3(3.2f, 1.14f, -2.85f), new Vector3(0f, 0f, 0.85f),
                "Polski Fiat 125p Twin Taillight", "Very Bright", 55, GetDict(tlById, "PolskiFiat125p"), 0.30f);
            CreateShopItem("Shop_TL_Melkus", root.transform, new Vector3(4.3f, 1.14f, -2.85f), new Vector3(0f, 0f, 0.85f),
                "Melkus RS 1000 Quad Sports Tail", "Ultra Bright", 60, GetDict(tlById, "MelkusRS1000_Sport"), 0.30f);
            CreateShopItem("Shop_Wheel", root.transform, new Vector3(5.5f, 1.14f, -2.85f), new Vector3(0f, 0f, 0.90f),
                "Spare Wheel & Tire", "Fits standard sedans", 55, wheelPrefab, 0.56f);
            CreateShopItem("Shop_Radio", root.transform, new Vector3(6.6f, 1.14f, -2.85f), new Vector3(0f, 0f, 0.85f),
                "Retro Car Radio", "Cabin dash upgrade", 65, radioPrefab, 0.30f);
            CreateShopItem("Shop_Mirror", root.transform, new Vector3(7.6f, 1.14f, -2.85f), new Vector3(0f, 0f, 0.85f),
                "Chrome Side Mirror", "Fits door mirror slot", 40, mirrorPrefab, 0.30f);

            // Slatted wooden Euro-Pallet under engines!
            InstantiateBlenderFbxPart("EnginePallet", root.transform, $"{BuildingsModelsDir}/Prop_EuroPallet.fbx", new Vector3(6.4f, 0.23f, 0.5f), bMats, bMats["M_BldgWood"]);
            AddInvisibleCol(colRoot.transform, "PalletCol", new Vector3(6.4f, 0.31f, 0.5f), new Vector3(2.8f, 0.16f, 1.4f));
            CreateShopItem("Shop_Engine_I4", root.transform, new Vector3(5.7f, 0.39f, 0.5f), new Vector3(0f, 0.25f, 1.1f),
                "1.8L I4 Engine (Golf)", "Reliable swap engine", 190, engineGolfPrefab, 0.78f);
            CreateShopItem("Shop_Engine_V8", root.transform, new Vector3(7.1f, 0.39f, 0.5f), new Vector3(0f, 0.25f, 1.1f),
                "5.7L V8 Engine (Fury)", "Heavy muscle / truck power", 320, engineV8Prefab, 0.78f);

            // Service Bay: Workbench w/ vise + true cylindrical ribbed 200L oil drums + hanging conical industrial lamp!
            InstantiateBlenderFbxPart("Workbench", root.transform, $"{BuildingsModelsDir}/Prop_GarageWorkbench.fbx", new Vector3(8.8f, 0.19f, -7.8f), bMats, bMats["M_BldgWood"]);
            AddInvisibleCol(colRoot.transform, "WorkbenchCol", new Vector3(8.8f, 0.64f, -7.8f), new Vector3(1.12f, 0.90f, 3.22f));
            InstantiateBlenderFbxPart("ServiceLamp", root.transform, $"{BuildingsModelsDir}/Prop_IndustrialLampShade.fbx", new Vector3(5.4f, 3.55f, -7.8f), bMats, bMats["M_BldgSteel"]);

            InstantiateBlenderFbxPart("OilDrum_1", root.transform, $"{BuildingsModelsDir}/Prop_OilDrum_200L.fbx", new Vector3(8.9f, 0.19f, -4.9f), bMats, minolRed);
            AddInvisibleCol(colRoot.transform, "Drum1Col", new Vector3(8.9f, 0.63f, -4.9f), new Vector3(0.58f, 0.88f, 0.58f));
            var drumBlueMats = new Dictionary<string, Material>(bMats) { ["M_MinolRed"] = dieselBlue };
            InstantiateBlenderFbxPart("OilDrum_2", root.transform, $"{BuildingsModelsDir}/Prop_OilDrum_200L.fbx", new Vector3(8.15f, 0.19f, -5.0f), drumBlueMats, dieselBlue);
            AddInvisibleCol(colRoot.transform, "Drum2Col", new Vector3(8.15f, 0.63f, -5.0f), new Vector3(0.58f, 0.88f, 0.58f));

            // Ribbed open-top steel scrap SellCounterZone bin!
            GameObject sellZoneGo = new GameObject("SellCounterZone");
            sellZoneGo.transform.SetParent(root.transform, false);
            sellZoneGo.transform.localPosition = new Vector3(2.8f, 0.19f, -9.2f);
            InstantiateBlenderFbxPart("ScrapSellBin", sellZoneGo.transform, $"{BuildingsModelsDir}/Prop_ScrapSellBin.fbx", Vector3.zero, bMats, bMats["M_SellBinGreen"]);
            AddInvisibleCol(sellZoneGo.transform, "BinCol", new Vector3(0f, 0.43f, 0f), new Vector3(2.4f, 0.86f, 1.4f));
            sellZoneGo.AddComponent<SellCounterZone>().Configure(new Vector3(0f, 1.15f, 0f), new Vector3(2.6f, 1.6f, 1.7f));

            root.AddComponent<NightAutoLight>().Configure(nightLights.ToArray(), glowRenderers.ToArray(), new Color(1.0f, 0.84f, 0.36f), 2.8f);

            string path = $"{WorldPrefabsDir}/GasStation_EastBloc.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static void UpgradeSideMirrorCleanChrome(string prefabPath, Material cleanChrome, Material mirrorGlass)
        {
            if (!File.Exists(prefabPath)) return;
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                bool dirty = false;
                foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mats = mr.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (mats[i] == null) continue;
                        string mn = mats[i].name;
                        if (mn.Contains("MirrorGlass")) { mats[i] = mirrorGlass; changed = true; }
                        else if (mn.Contains("Chrome")) { mats[i] = cleanChrome; changed = true; }
                    }
                    if (changed) { mr.sharedMaterials = mats; dirty = true; }
                }
                if (dirty) PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void AddInvisibleCol(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = size;
        }

        private static GameObject GetDict(Dictionary<string, GameObject> dict, string key)
        {
            return dict != null && dict.TryGetValue(key, out GameObject go) ? go : null;
        }

        private static Light CreatePointLight(string name, Transform parent, Vector3 pos, float range, float intensity, Color col, bool enabledByDefault)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = range;
            l.intensity = intensity;
            l.color = col;
            l.shadows = LightShadows.None;
            l.enabled = enabledByDefault;
            return l;
        }

        private static void BuildSteelShelf(string name, Transform parent, Vector3 localPos, Quaternion localRot, float width, Material steelMat)
        {
            GameObject s = new GameObject(name);
            s.transform.SetParent(parent, false);
            s.transform.localPosition = localPos;
            s.transform.localRotation = localRot;
            float hw = width * 0.5f;
            CreateBox("Post_FL", s.transform, new Vector3(-hw, 1.0f, 0.28f), new Vector3(0.08f, 2.0f, 0.08f), steelMat, true);
            CreateBox("Post_RL", s.transform, new Vector3(-hw, 1.0f, -0.28f), new Vector3(0.08f, 2.0f, 0.08f), steelMat, true);
            CreateBox("Post_FR", s.transform, new Vector3( hw, 1.0f, 0.28f), new Vector3(0.08f, 2.0f, 0.08f), steelMat, true);
            CreateBox("Post_RR", s.transform, new Vector3( hw, 1.0f, -0.28f), new Vector3(0.08f, 2.0f, 0.08f), steelMat, true);
            CreateBox("Deck_Low", s.transform, new Vector3(0f, 0.28f, 0f), new Vector3(width, 0.06f, 0.64f), steelMat, true);
            CreateBox("Deck_Mid", s.transform, new Vector3(0f, 0.90f, 0f), new Vector3(width, 0.06f, 0.64f), steelMat, true);
            CreateBox("Deck_Top", s.transform, new Vector3(0f, 1.62f, 0f), new Vector3(width, 0.06f, 0.64f), steelMat, true);
        }

        private static void CreateShopItem(
            string name, Transform parent, Vector3 localPos, Vector3 spawnOffset,
            string displayName, string specs, int priceDm, GameObject itemPrefab, float previewMaxSize)
        {
            if (itemPrefab == null) return;
            GameObject holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = localPos;

            GameObject preview = (GameObject)Object.Instantiate(itemPrefab, holder.transform);
            preview.name = "PreviewVisual";
            preview.transform.localPosition = Vector3.zero;
            preview.transform.localRotation = Quaternion.identity;

            // Strip physics, lights, and scripts from the shelf preview (multi-pass handles RequireComponent dependencies!)
            foreach (var rb in preview.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
            foreach (var col in preview.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
            foreach (var lgt in preview.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(lgt);
            for (int pass = 0; pass < 5; pass++)
            {
                MonoBehaviour[] mbs = preview.GetComponentsInChildren<MonoBehaviour>(true);
                if (mbs.Length == 0) break;
                for (int i = mbs.Length - 1; i >= 0; i--)
                {
                    if (mbs[i] != null) Object.DestroyImmediate(mbs[i]);
                }
            }

            Bounds b = ComputeLocalBounds(preview);
            float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            Bounds sb = b;
            if (maxDim > 0.01f)
            {
                float s = previewMaxSize / maxDim;
                preview.transform.localScale = Vector3.one * s;
                sb = ComputeLocalBounds(preview);
                preview.transform.localPosition = new Vector3(-sb.center.x, -sb.min.y, -sb.center.z);
            }

            BoxCollider hit = holder.AddComponent<BoxCollider>();
            hit.center = new Vector3(0f, Mathf.Max(0.14f, sb.size.y * 0.5f), 0f);
            hit.size = Vector3.one * Mathf.Max(0.32f, previewMaxSize * 1.15f);
            holder.AddComponent<ShopPartDisplay>().Configure(displayName, specs, priceDm, itemPrefab, spawnOffset, stock: 3, preview: preview);
        }

        private static List<GameObject> BuildAbandonedBuildingPrefabs(Material chromeMat, Material darkMat, Material woodMat)
        {
            var bMats = BuildWeatheredBuildingMatMap(chromeMat, darkMat);
            var list = new List<GameObject>();

            // 1. Precast Concrete Garage (9m × 11m × 3.8m, open 4.2m doorway facing -X!)
            var garageMats = new Dictionary<string, Material>(bMats) { ["M_BldgConcrete"] = bMats["M_BldgSmoothConcrete"] };
            {
                GameObject g = new GameObject("AbandonedBuilding_ConcreteGarage");
                InstantiateBlenderFbxPart("Architecture", g.transform, $"{BuildingsModelsDir}/Abandoned_ConcreteGarage.fbx", Vector3.zero, garageMats, bMats["M_BldgSmoothConcrete"]);
                InstantiateBlenderFbxPart("Workbench", g.transform, $"{BuildingsModelsDir}/Prop_GarageWorkbench.fbx", new Vector3(3.2f, 0.14f, 3.2f), bMats, bMats["M_BldgWood"]);

                GameObject col = new GameObject("WalkableColliders"); col.transform.SetParent(g.transform, false);
                AddInvisibleCol(col.transform, "Floor", new Vector3(0f, 0.06f, 0f), new Vector3(9.1f, 0.16f, 11.1f));
                AddInvisibleCol(col.transform, "WallBack", new Vector3(4.35f, 1.95f, 0f), new Vector3(0.34f, 3.8f, 11.0f));
                AddInvisibleCol(col.transform, "WallN", new Vector3(0f, 1.95f, 5.35f), new Vector3(8.7f, 3.8f, 0.34f));
                AddInvisibleCol(col.transform, "WallS", new Vector3(0f, 1.95f, -5.35f), new Vector3(8.7f, 3.8f, 0.34f));
                AddInvisibleCol(col.transform, "FrontL", new Vector3(-4.35f, 1.95f, -3.75f), new Vector3(0.34f, 3.8f, 3.3f));
                AddInvisibleCol(col.transform, "FrontR", new Vector3(-4.35f, 1.95f,  3.75f), new Vector3(0.34f, 3.8f, 3.3f));
                AddInvisibleCol(col.transform, "FrontLintel", new Vector3(-4.35f, 3.45f, 0f), new Vector3(0.38f, 0.85f, 4.4f));
                AddInvisibleCol(col.transform, "Roof", new Vector3(0f, 3.98f, 0f), new Vector3(9.6f, 0.24f, 11.6f));
                AddInvisibleCol(col.transform, "BenchCol", new Vector3(3.2f, 0.59f, 3.2f), new Vector3(1.12f, 0.90f, 3.22f));

                CreateAnchor(g.transform, "CarSpawnAnchor", new Vector3(-0.2f, 0.48f, -0.4f));
                CreateAnchor(g.transform, "LootSpawn_1", new Vector3(3.1f, 1.2f, 2.6f));
                CreateAnchor(g.transform, "LootSpawn_2", new Vector3(3.1f, 1.2f, 3.8f));
                CreateAnchor(g.transform, "LootSpawn_3", new Vector3(2.4f, 0.4f, -3.8f));
                CreateAnchor(g.transform, "LootSpawn_4", new Vector3(-2.6f, 0.4f, 3.8f));
                CreateAnchor(g.transform, "LootSpawn_Engine", new Vector3(2.2f, 0.55f, 4.2f));
                list.Add(SaveBuildingPrefab(g, "AbandonedBuilding_ConcreteGarage"));
            }

            // 2. Roadside Timber Barn (11m × 13m × 5.2m — big enough for a ZIL-130 Truck or classic car!)
            {
                GameObject g = new GameObject("AbandonedBuilding_RoadsideBarn");
                InstantiateBlenderFbxPart("Architecture", g.transform, $"{BuildingsModelsDir}/Abandoned_RoadsideBarn.fbx", Vector3.zero, bMats, bMats["M_BldgBarnWood"]);
                InstantiateBlenderFbxPart("Drum1", g.transform, $"{BuildingsModelsDir}/Prop_OilDrum_200L.fbx", new Vector3(3.8f, 0.14f, 4.6f), bMats, bMats["M_MinolRed"]);
                InstantiateBlenderFbxPart("Pallet1", g.transform, $"{BuildingsModelsDir}/Prop_EuroPallet.fbx", new Vector3(3.8f, 0.14f, -4.6f), bMats, bMats["M_BldgWood"]);

                GameObject col = new GameObject("WalkableColliders"); col.transform.SetParent(g.transform, false);
                AddInvisibleCol(col.transform, "Floor", new Vector3(0f, 0.06f, 0f), new Vector3(11.1f, 0.16f, 13.1f));
                AddInvisibleCol(col.transform, "WallBack", new Vector3(5.35f, 2.4f, 0f), new Vector3(0.32f, 4.8f, 13.0f));
                AddInvisibleCol(col.transform, "WallN", new Vector3(0f, 2.4f, 6.35f), new Vector3(10.7f, 4.8f, 0.32f));
                AddInvisibleCol(col.transform, "WallS", new Vector3(0f, 2.4f, -6.35f), new Vector3(10.7f, 4.8f, 0.32f));
                AddInvisibleCol(col.transform, "FrontL", new Vector3(-5.35f, 2.4f, -4.45f), new Vector3(0.32f, 4.8f, 3.9f));
                AddInvisibleCol(col.transform, "FrontR", new Vector3(-5.35f, 2.4f,  4.45f), new Vector3(0.32f, 4.8f, 3.9f));
                AddInvisibleCol(col.transform, "FrontHeader", new Vector3(-5.35f, 4.4f, 0f), new Vector3(0.34f, 0.9f, 5.2f));
                AddInvisibleCol(col.transform, "RoofN", new Vector3(0f, 5.42f, 3.45f), new Vector3(11.9f, 0.24f, 7.6f));
                AddInvisibleCol(col.transform, "RoofS", new Vector3(0f, 5.42f, -3.45f), new Vector3(11.9f, 0.24f, 7.6f));

                CreateAnchor(g.transform, "CarSpawnAnchor", new Vector3(0.2f, 0.48f, 0f));
                CreateAnchor(g.transform, "LootSpawn_1", new Vector3(3.8f, 1.15f, 4.6f));
                CreateAnchor(g.transform, "LootSpawn_2", new Vector3(3.8f, 0.45f, -4.6f));
                CreateAnchor(g.transform, "LootSpawn_3", new Vector3(2.8f, 0.4f, 3.2f));
                CreateAnchor(g.transform, "LootSpawn_4", new Vector3(-2.8f, 0.4f, -4.4f));
                CreateAnchor(g.transform, "LootSpawn_5", new Vector3(-2.8f, 0.4f, 4.4f));
                CreateAnchor(g.transform, "LootSpawn_Engine", new Vector3(3.6f, 0.55f, 2.2f));
                list.Add(SaveBuildingPrefab(g, "AbandonedBuilding_RoadsideBarn"));
            }

            // 3. Ruined Brick Outpost (10m × 10m jagged broken brick ruin & collapsed half-roof)
            {
                GameObject g = new GameObject("AbandonedBuilding_RuinedOutpost");
                InstantiateBlenderFbxPart("Architecture", g.transform, $"{BuildingsModelsDir}/Abandoned_RuinedOutpost.fbx", Vector3.zero, bMats, bMats["M_BldgBrick"]);

                GameObject col = new GameObject("WalkableColliders"); col.transform.SetParent(g.transform, false);
                AddInvisibleCol(col.transform, "Floor", new Vector3(0f, 0.05f, 0f), new Vector3(10.1f, 0.14f, 10.1f));
                AddInvisibleCol(col.transform, "WallBack", new Vector3(4.85f, 1.75f, 0f), new Vector3(0.40f, 3.4f, 10.0f));
                AddInvisibleCol(col.transform, "WallN", new Vector3(0f, 1.25f, 4.85f), new Vector3(9.6f, 2.4f, 0.40f));
                AddInvisibleCol(col.transform, "WallS", new Vector3(-0.5f, 1.75f, -4.85f), new Vector3(8.8f, 3.4f, 0.40f));
                AddInvisibleCol(col.transform, "FrontL", new Vector3(-4.85f, 1.75f, -3.55f), new Vector3(0.40f, 3.4f, 2.9f));
                AddInvisibleCol(col.transform, "FrontR", new Vector3(-4.85f, 1.05f,  3.55f), new Vector3(0.40f, 2.0f, 2.9f));
                AddInvisibleCol(col.transform, "PartialRoof", new Vector3(2.2f, 3.45f, -1.8f), new Vector3(5.6f, 0.22f, 6.4f));

                CreateAnchor(g.transform, "CarSpawnAnchor", new Vector3(0.0f, 0.42f, -0.2f));
                CreateAnchor(g.transform, "LootSpawn_1", new Vector3(3.2f, 0.4f, 2.8f));
                CreateAnchor(g.transform, "LootSpawn_2", new Vector3(3.2f, 0.4f, -3.4f));
                CreateAnchor(g.transform, "LootSpawn_3", new Vector3(-2.6f, 0.4f, -3.4f));
                CreateAnchor(g.transform, "LootSpawn_4", new Vector3(-2.2f, 0.4f, 3.4f));
                CreateAnchor(g.transform, "LootSpawn_5", new Vector3(1.2f, 0.4f, 3.6f));
                list.Add(SaveBuildingPrefab(g, "AbandonedBuilding_RuinedOutpost"));
            }

            _ = woodMat;
            return list;
        }

        private static GameObject SaveBuildingPrefab(GameObject root, string fileName)
        {
            string path = $"{EncountersPrefabsDir}/{fileName}.prefab";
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
            List<GameObject> drivableCars, List<GameObject> wreckCars, List<GameObject> allHeadlights, List<GameObject> allTaillights,
            List<GameObject> lootPrefabs, GameObject gasStationPrefab, List<GameObject> buildingPrefabs)
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // Rebuild procedural desert road preview FIRST so raycasts hit the actual road/ground mesh!
            InfiniteRoadManager roadMgr = Object.FindAnyObjectByType<InfiniteRoadManager>();
            if (roadMgr != null)
            {
                roadMgr.RebuildEditorPreviewNow();
                Physics.SyncTransforms();
            }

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

            // Arrange all 8 vehicles cleanly in 2 rows (front: 5 classic cars; back: Truck, Bus, Sports Car!)
            Vector2[] slots =
            {
                new Vector2( 9.5f,  -8.5f), // Lada 2101
                new Vector2(13.0f,  -8.5f), // Polski Fiat 125p
                new Vector2(16.5f,  -8.5f), // Dacia 1300
                new Vector2(20.0f,  -8.5f), // ZAZ-968
                new Vector2(23.5f,  -8.5f), // Polski Fiat 126p
                new Vector2(10.5f, -18.5f), // ZIL-130 Truck
                new Vector2(16.5f, -18.5f), // Ikarus 260 Bus
                new Vector2(22.5f, -18.5f), // Melkus RS 1000
            };

            for (int i = 0; i < drivableCars.Count; i++)
            {
                GameObject carPrefab = drivableCars[i];
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(carPrefab, scene);
                inst.transform.SetParent(showRoot.transform, true);
                inst.name = carPrefab.name;
                Vector2 xz = i < slots.Length ? slots[i] : new Vector2(10f + i * 3.8f, -26f);
                float groundY = SampleGroundY(xz.x, xz.y);
                float py = groundY + EasternCars[i].TireR - EasternCars[i].WheelY + 0.01f;
                inst.transform.SetPositionAndRotation(new Vector3(xz.x, py, xz.y), Quaternion.Euler(0f, -15f, 0f));
            }

            // Spare swappable headlights & taillights neatly laid out on a real steel mechanic workbench (NO floating lights!)
            var bMats = BuildWeatheredBuildingMatMap(
                GetOrCreateLit("M_EB_CleanChrome", new Color(0.90f, 0.92f, 0.94f), 0.96f, 0.92f),
                AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_TrimDark.mat") ?? GetOrCreateLit("M_EB_DarkTrim", new Color(0.11f, 0.11f, 0.12f), 0.04f, 0.24f));
            float tableY = SampleGroundY(-8.2f, -9.6f);
            GameObject rack = new GameObject("DemoPartsWorkbench");
            rack.transform.SetParent(showRoot.transform, true);
            rack.transform.SetPositionAndRotation(new Vector3(-8.2f, tableY, -9.6f), Quaternion.Euler(0f, 90f, 0f));
            InstantiateBlenderFbxPart("BenchMesh", rack.transform, $"{BuildingsModelsDir}/Prop_GarageWorkbench.fbx", Vector3.zero, bMats, bMats["M_BldgWood"]);
            AddInvisibleCol(rack.transform, "BenchCol", new Vector3(0f, 0.45f, 0f), new Vector3(1.12f, 0.90f, 3.22f));

            // Upgrade StarterGarage hanging lamp from plain cube to lathe-spun conical industrial shade!
            GameObject starterGarage = GameObject.Find("TestTrackWorld/StarterGarage/GarageRealismTrim");
            if (starterGarage != null)
            {
                foreach (string old in new[] { "LampCord", "LampShade", "LampBulb" })
                {
                    Transform t = starterGarage.transform.Find(old);
                    if (t != null) Object.DestroyImmediate(t.gameObject);
                }
                Transform oldShade = starterGarage.transform.Find("ConicalIndustrialLamp");
                if (oldShade != null) Object.DestroyImmediate(oldShade.gameObject);
                InstantiateBlenderFbxPart("ConicalIndustrialLamp", starterGarage.transform, $"{BuildingsModelsDir}/Prop_IndustrialLampShade.fbx", new Vector3(0f, 3.96f, 0f), bMats, bMats["M_BldgSteel"]);
            }

            float benchTopY = tableY + 0.94f;
            for (int i = 0; i < allHeadlights.Count; i++)
            {
                GameObject hl = (GameObject)PrefabUtility.InstantiatePrefab(allHeadlights[i], scene);
                hl.transform.SetParent(showRoot.transform, true);
                hl.name = $"Demo_{allHeadlights[i].name}";
                hl.transform.SetPositionAndRotation(new Vector3(-9.55f + (i % 6) * 0.52f, benchTopY + 0.08f, -9.35f - (i / 6) * 0.34f), Quaternion.identity);
            }
            for (int i = 0; i < Mathf.Min(6, allTaillights.Count); i++)
            {
                GameObject tl = (GameObject)PrefabUtility.InstantiatePrefab(allTaillights[i], scene);
                tl.transform.SetParent(showRoot.transform, true);
                tl.name = $"Demo_{allTaillights[i].name}";
                tl.transform.SetPositionAndRotation(new Vector3(-9.55f + i * 0.52f, benchTopY + 0.08f, -10.05f), Quaternion.identity);
            }

            if (gasStationPrefab != null)
            {
                GameObject gs = (GameObject)PrefabUtility.InstantiatePrefab(gasStationPrefab, scene);
                gs.transform.SetParent(showRoot.transform, true);
                gs.name = "StarterGasStation_Minol";
                float gy = SampleGroundY(24f, 28f);
                gs.transform.SetPositionAndRotation(new Vector3(24f, gy - 0.01f, 28f), Quaternion.identity);
            }

            // Starter walkable Abandoned Concrete Garage across the highway with a wreck & loose loot inside!
            if (buildingPrefabs != null && buildingPrefabs.Count > 0)
            {
                GameObject garagePrefab = buildingPrefabs[0];
                GameObject garage = (GameObject)PrefabUtility.InstantiatePrefab(garagePrefab, scene);
                garage.transform.SetParent(showRoot.transform, true);
                garage.name = "StarterAbandonedGarage";
                float by = SampleGroundY(-18f, 32f);
                garage.transform.SetPositionAndRotation(new Vector3(-18f, by - 0.01f, 32f), Quaternion.Euler(0f, 180f, 0f));

                Transform carAnchor = garage.transform.Find("CarSpawnAnchor");
                if (carAnchor != null && wreckCars != null && wreckCars.Count > 0)
                {
                    GameObject wreck = (GameObject)PrefabUtility.InstantiatePrefab(wreckCars[0], scene);
                    wreck.transform.SetParent(showRoot.transform, true);
                    wreck.name = $"StarterGarage_{wreckCars[0].name}";
                    wreck.transform.SetPositionAndRotation(carAnchor.position, carAnchor.rotation);
                }
                for (int i = 0; i < garage.transform.childCount; i++)
                {
                    Transform ch = garage.transform.GetChild(i);
                    if (!ch.name.StartsWith("LootSpawn_") || lootPrefabs.Count == 0) continue;
                    GameObject lp = lootPrefabs[i % lootPrefabs.Count];
                    GameObject item = (GameObject)PrefabUtility.InstantiatePrefab(lp, scene);
                    item.transform.SetParent(showRoot.transform, true);
                    item.name = $"StarterGarage_{lp.name}_{i}";
                    item.transform.SetPositionAndRotation(ch.position, Quaternion.Euler(0f, i * 47f, 0f));
                }
            }

            for (int i = 0; i < Mathf.Min(2, lootPrefabs.Count); i++)
            {
                GameObject loot = (GameObject)PrefabUtility.InstantiatePrefab(lootPrefabs[i], scene);
                loot.transform.SetParent(showRoot.transform, true);
                loot.name = $"Starter_{lootPrefabs[i].name}";
                loot.transform.SetPositionAndRotation(new Vector3(6.8f + i * 1.1f, 0.5f, -10.5f), Quaternion.identity);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static float SampleGroundY(float x, float z)
        {
            // Preview road chunks have no MeshCollider in Edit Mode; -0.05f matches RoadSplineChain's flat starter apron!
            float groundY = -0.05f;
            bool hitAny = false;
            if (Terrain.activeTerrain != null)
            {
                groundY = Terrain.activeTerrain.SampleHeight(new Vector3(x, 0f, z)) + Terrain.activeTerrain.transform.position.y;
                hitAny = true;
            }
            if (Physics.Raycast(new Vector3(x, 25f, z), Vector3.down, out RaycastHit hit, 50f))
            {
                groundY = hitAny ? Mathf.Max(groundY, hit.point.y) : hit.point.y;
            }
            return groundY;
        }
    }
}
