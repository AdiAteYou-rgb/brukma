using UnityEngine;

namespace RoadTrip.World
{
    /// <summary>
    /// Authoring-time configuration asset for the infinite curving/hilly desert highway generator.
    /// Reusable across TestTrack and future main map scenes.
    /// </summary>
    [CreateAssetMenu(fileName = "DesertHighwayProfile", menuName = "RoadTrip/World/Infinite Road Profile")]
    public sealed class InfiniteRoadProfile : ScriptableObject
    {
        [Header("Seed & Streaming")]
        [SerializeField] private int defaultSeed = 202604;
        [SerializeField, Min(30f)] private float chunkLength = 120f;
        [SerializeField, Range(8, 64)] private int samplesPerChunk = 32;
        [SerializeField, Range(2, 12)] private int chunksAhead = 6;
        [SerializeField, Range(1, 6)] private int chunksBehind = 2;
        [SerializeField] private bool keepStarterFlat = true;
        [SerializeField] private float starterStartZ = -24f;
        [SerializeField, Min(0f)] private float starterFlatLength = 60f;
        [SerializeField] private bool generateStarterBackstop = true;

        [Header("Road Geometry")]
        [SerializeField, Min(4f)] private float roadWidth = 12f;
        [SerializeField, Min(1f)] private float shoulderWidth = 3.5f;
        [SerializeField, Range(0f, 0.2f)] private float roadCrownHeight = 0.045f;
        [SerializeField, Range(0.05f, 1f)] private float roadEdgeDrop = 0.18f;
        [SerializeField, Min(1f)] private float dashLength = 5.5f;
        [SerializeField, Min(1f)] private float dashGap = 8.5f;
        [SerializeField, Min(0.05f)] private float dashWidth = 0.18f;
        [SerializeField, Min(0.05f)] private float edgeLineWidth = 0.14f;
        [SerializeField, Min(10f)] private float markerSpacing = 40f;

        [Header("Curves & Elevation")]
        [SerializeField, Range(0f, 0.01f)] private float maxCurvatureRadPerMeter = 0.0040f;
        [SerializeField, Range(10f, 80f)] private float maxYawFromForwardDeg = 68f;
        [SerializeField, Range(0f, 0.22f)] private float maxGrade = 0.105f;
        [SerializeField] private float minElevation = -14f;
        [SerializeField] private float maxElevation = 62f;
        [SerializeField, Range(0f, 40f)] private float bankingFactor = 14f;
        [SerializeField, Range(0f, 10f)] private float maxBankAngleDeg = 3.5f;
        [SerializeField, Range(0f, 1f)] private float straightStretchChance = 0.25f;
        [SerializeField, Range(0f, 1f)] private float flatStretchChance = 0.20f;

        [Header("Desert Terrain")]
        [SerializeField, Min(40f)] private float terrainHalfWidth = 175f;
        [SerializeField, Range(8, 36)] private int crossSectionHalfCount = 22;
        [SerializeField, Min(6f)] private float corridorClearWidth = 10.5f;
        [SerializeField, Min(12f)] private float terrainBlendEndWidth = 34f;
        [SerializeField, Range(0f, 1.5f)] private float roadsideDitchDepth = 0.32f;
        [SerializeField, Range(0f, 25f)] private float duneAmplitude = 9.5f;
        [SerializeField, Range(0f, 8f)] private float duneDetailAmplitude = 2.4f;
        [SerializeField, Min(20f)] private float mesaStartDist = 36f;
        [SerializeField, Min(40f)] private float mesaFullDist = 115f;
        [SerializeField, Range(0f, 90f)] private float mesaHeight = 42f;

        [Header("Foliage, Rocks & Atmosphere")]
        [SerializeField, Min(4f)] private float treeMinRadius = 13.5f;
        [SerializeField, Range(0, 60)] private int maxTreesPerChunk = 24;
        [SerializeField, Min(8f)] private float treeMinLateral = 13.0f;
        [SerializeField, Min(20f)] private float treeMaxLateral = 105f;
        [SerializeField, Range(0.25f, 1.5f)] private float treeScaleMin = 0.56f;
        [SerializeField, Range(0.8f, 3.0f)] private float treeScaleMax = 1.74f;

        [SerializeField, Min(3f)] private float boulderMinRadius = 10.5f;
        [SerializeField, Range(0, 80)] private int maxBouldersPerChunk = 36;
        [SerializeField, Min(7f)] private float boulderMinLateral = 11.2f;
        [SerializeField, Min(20f)] private float boulderMaxLateral = 130f;

        [SerializeField, Min(2f)] private float fernMinRadius = 5.2f;
        [SerializeField, Range(0, 140)] private int maxFernsPerChunk = 64;
        [SerializeField, Min(7f)] private float fernMinLateral = 9.0f;
        [SerializeField, Min(15f)] private float fernMaxLateral = 62f;
        [SerializeField, Range(0.2f, 1.2f)] private float fernScaleMin = 0.42f;
        [SerializeField, Range(0.8f, 3.0f)] private float fernScaleMax = 1.92f;

        [SerializeField, Min(1.5f)] private float grassMinRadius = 2.4f;
        [SerializeField, Range(0, 320)] private int maxGrassPerChunk = 170;
        [SerializeField, Min(5f)] private float grassMinLateral = 5.8f;
        [SerializeField, Min(15f)] private float grassMaxLateral = 78f;
        [SerializeField, Range(0.25f, 1.2f)] private float grassScaleMin = 0.55f;
        [SerializeField, Range(0.8f, 2.8f)] private float grassScaleMax = 1.68f;

        [SerializeField, Range(0, 6)] private int sunbeamsPerChunk = 2;

        [Header("Branching Roads (The Long Drive Style)")]
        [SerializeField] private bool enableBranchRoads = true;
        [SerializeField, Range(0f, 1f)] private float branchSpawnChance = 0.72f;
        [SerializeField] private Material dirtRoadMaterial;
        [SerializeField] private Material roadSignMaterial;

        [Header("Materials")]
        [SerializeField] private Material roadAsphaltMaterial;
        [SerializeField] private Material roadLineMaterial;
        [SerializeField] private Material terrainMaterial;
        [SerializeField] private Material treeBarkMaterial;
        [SerializeField] private Material foliageCanopyMaterial;
        [SerializeField] private Material foliageFernMaterial;
        [SerializeField] private Material grassMaterial;
        [SerializeField] private Material boulderMaterial;
        [SerializeField] private Material markerPostMaterial;
        [SerializeField] private Material volumetricSunbeamMaterial;

        [Header("Refined Meshes")]
        [SerializeField] private Mesh[] treeMeshes;
        [SerializeField] private Mesh[] boulderMeshes;
        [SerializeField] private Mesh[] fernMeshes;
        [SerializeField] private Mesh[] grassMeshes;
        [SerializeField] private Mesh shaftConeMesh;

        [Header("Encounters & Gas Stations")]
        [SerializeField] private EncounterDatabase encounterDatabase;

        // Public read-only accessors.
        public int DefaultSeed => defaultSeed;
        public float ChunkLength => chunkLength;
        public int SamplesPerChunk => samplesPerChunk;
        public int ChunksAhead => chunksAhead;
        public int ChunksBehind => chunksBehind;
        public bool KeepStarterFlat => keepStarterFlat;
        public float StarterStartZ => starterStartZ;
        public float StarterFlatLength => starterFlatLength;
        public bool GenerateStarterBackstop => generateStarterBackstop;

        public float RoadWidth => roadWidth;
        public float RoadHalfWidth => roadWidth * 0.5f;
        public float ShoulderWidth => shoulderWidth;
        public float RoadCrownHeight => roadCrownHeight;
        public float RoadEdgeDrop => roadEdgeDrop;
        public float DashLength => dashLength;
        public float DashGap => dashGap;
        public float DashWidth => dashWidth;
        public float EdgeLineWidth => edgeLineWidth;
        public float MarkerSpacing => markerSpacing;

        public float MaxCurvatureRadPerMeter => maxCurvatureRadPerMeter;
        public float MaxYawFromForwardDeg => maxYawFromForwardDeg;
        public float MaxGrade => maxGrade;
        public float MinElevation => minElevation;
        public float MaxElevation => maxElevation;
        public float BankingFactor => bankingFactor;
        public float MaxBankAngleDeg => maxBankAngleDeg;
        public float StraightStretchChance => straightStretchChance;
        public float FlatStretchChance => flatStretchChance;

        public float TerrainHalfWidth => terrainHalfWidth;
        public int CrossSectionHalfCount => crossSectionHalfCount;
        public float CorridorClearWidth => corridorClearWidth;
        public float TerrainBlendEndWidth => terrainBlendEndWidth;
        public float RoadsideDitchDepth => roadsideDitchDepth;
        public float DuneAmplitude => duneAmplitude;
        public float DuneDetailAmplitude => duneDetailAmplitude;
        public float MesaStartDist => mesaStartDist;
        public float MesaFullDist => mesaFullDist;
        public float MesaHeight => mesaHeight;

        public float TreeMinRadius => treeMinRadius;
        public int MaxTreesPerChunk => maxTreesPerChunk;
        public float TreeMinLateral => treeMinLateral;
        public float TreeMaxLateral => treeMaxLateral;
        public float TreeScaleMin => treeScaleMin;
        public float TreeScaleMax => treeScaleMax;

        public float BoulderMinRadius => boulderMinRadius;
        public int MaxBouldersPerChunk => maxBouldersPerChunk;
        public float BoulderMinLateral => boulderMinLateral;
        public float BoulderMaxLateral => boulderMaxLateral;

        public float FernMinRadius => fernMinRadius;
        public int MaxFernsPerChunk => maxFernsPerChunk;
        public float FernMinLateral => fernMinLateral;
        public float FernMaxLateral => fernMaxLateral;
        public float FernScaleMin => fernScaleMin;
        public float FernScaleMax => fernScaleMax;

        public float GrassMinRadius => grassMinRadius;
        public int MaxGrassPerChunk => maxGrassPerChunk;
        public float GrassMinLateral => grassMinLateral;
        public float GrassMaxLateral => grassMaxLateral;
        public float GrassScaleMin => grassScaleMin;
        public float GrassScaleMax => grassScaleMax;

        public int SunbeamsPerChunk => sunbeamsPerChunk;

        public bool EnableBranchRoads => enableBranchRoads;
        public float BranchSpawnChance => branchSpawnChance;
        public Material DirtRoadMaterial => dirtRoadMaterial;
        public Material RoadSignMaterial => roadSignMaterial;

        public Material RoadAsphaltMaterial => roadAsphaltMaterial;
        public Material RoadLineMaterial => roadLineMaterial;
        public Material TerrainMaterial => terrainMaterial;
        public Material TreeBarkMaterial => treeBarkMaterial;
        public Material FoliageCanopyMaterial => foliageCanopyMaterial;
        public Material FoliageFernMaterial => foliageFernMaterial;
        public Material GrassMaterial => grassMaterial;
        public Material BoulderMaterial => boulderMaterial;
        public Material MarkerPostMaterial => markerPostMaterial;
        public Material VolumetricSunbeamMaterial => volumetricSunbeamMaterial;

        public Mesh[] TreeMeshes => treeMeshes;
        public Mesh[] BoulderMeshes => boulderMeshes;
        public Mesh[] FernMeshes => fernMeshes;
        public Mesh[] GrassMeshes => grassMeshes;
        public Mesh ShaftConeMesh => shaftConeMesh;
        public EncounterDatabase EncounterDatabase => encounterDatabase;

        private void OnValidate()
        {
            samplesPerChunk = Mathf.Max(8, samplesPerChunk);
            chunksAhead = Mathf.Max(2, chunksAhead);
            chunksBehind = Mathf.Max(1, chunksBehind);
            terrainHalfWidth = Mathf.Max(roadWidth + 12f, terrainHalfWidth);
            mesaFullDist = Mathf.Max(mesaStartDist + 10f, mesaFullDist);
            terrainBlendEndWidth = Mathf.Max(corridorClearWidth + 4f, terrainBlendEndWidth);
            maxElevation = Mathf.Max(minElevation + 5f, maxElevation);

            // Prevent inner-curve terrain triangles from ever folding or inverting MeshCollider normals.
            float maxSafeCurvature = 0.78f / Mathf.Max(1f, terrainHalfWidth);
            if (maxCurvatureRadPerMeter > maxSafeCurvature)
            {
                maxCurvatureRadPerMeter = maxSafeCurvature;
            }
        }

        public void ConfigureAssets(
            Material roadAsphalt,
            Material roadLine,
            Material terrain,
            Material treeBark,
            Material foliageCanopy,
            Material foliageFern,
            Material boulder,
            Material markerPost,
            Material volumetricSunbeam,
            Mesh[] trees,
            Mesh[] boulders,
            Mesh[] ferns,
            Mesh shaftCone)
        {
            roadAsphaltMaterial = roadAsphalt;
            roadLineMaterial = roadLine;
            terrainMaterial = terrain;
            treeBarkMaterial = treeBark;
            foliageCanopyMaterial = foliageCanopy;
            foliageFernMaterial = foliageFern;
            boulderMaterial = boulder;
            markerPostMaterial = markerPost;
            volumetricSunbeamMaterial = volumetricSunbeam;
            treeMeshes = trees;
            boulderMeshes = boulders;
            fernMeshes = ferns;
            shaftConeMesh = shaftCone;
        }

        public void ConfigureEncounterDatabase(EncounterDatabase db)
        {
            encounterDatabase = db;
        }

        public void ConfigureBranchAndFlora(
            bool enableBranches,
            float spawnChance,
            Material dirtRoadMat,
            Material roadSignMat,
            Material grassMat,
            Mesh[] trees,
            Mesh[] grass,
            int crossHalfCount = 26,
            float maxCurvature = 0.0044f,
            float maxGrade = 0.115f,
            float straightChance = 0.18f)
        {
            enableBranchRoads = enableBranches;
            branchSpawnChance = Mathf.Clamp01(spawnChance);
            dirtRoadMaterial = dirtRoadMat;
            roadSignMaterial = roadSignMat;
            grassMaterial = grassMat;
            if (trees != null && trees.Length > 0) treeMeshes = trees;
            if (grass != null && grass.Length > 0) grassMeshes = grass;
            crossSectionHalfCount = Mathf.Clamp(crossHalfCount, 8, 36);
            maxCurvatureRadPerMeter = Mathf.Clamp(maxCurvature, 0f, 0.78f / Mathf.Max(1f, terrainHalfWidth));
            maxGrade = Mathf.Clamp(maxGrade, 0f, 0.22f);
            this.maxGrade = maxGrade;
            straightStretchChance = Mathf.Clamp01(straightChance);
            treeScaleMin = 0.56f;
            treeScaleMax = 1.74f;
            fernScaleMin = 0.42f;
            fernScaleMax = 1.92f;
            grassScaleMin = 0.55f;
            grassScaleMax = 1.68f;
            maxTreesPerChunk = 26;
            maxFernsPerChunk = 72;
            maxGrassPerChunk = 175;
        }
    }
}
