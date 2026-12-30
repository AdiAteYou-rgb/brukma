using UnityEngine;

namespace RoadTrip.World
{
    /// <summary>
    /// ScriptableObject catalog of gas station, abandoned Eastern Bloc car wrecks,
    /// loose roadside salvage props, and swappable headlights/taillights spawned along the highway.
    /// </summary>
    [CreateAssetMenu(fileName = "EncounterDatabase", menuName = "RoadTrip/World/Encounter Database")]
    public sealed class EncounterDatabase : ScriptableObject
    {
        [Header("Gas Station")]
        [SerializeField] private GameObject gasStationPrefab;
        [SerializeField, Min(1)] private int firstGasStationChunk = 3;
        [SerializeField, Min(2)] private int gasStationIntervalChunks = 7;

        [Header("Random Roadside Encounters")]
        [SerializeField] private GameObject[] abandonedBuildingPrefabs = new GameObject[0];
        [SerializeField] private GameObject[] salvageableDrivablePrefabs = new GameObject[0];
        [SerializeField] private GameObject[] abandonedCarPrefabs = new GameObject[0];
        [SerializeField] private GameObject[] looseLootPrefabs = new GameObject[0];
        [SerializeField] private GameObject[] looseHeadlightPrefabs = new GameObject[0];
        [SerializeField] private GameObject[] looseTaillightPrefabs = new GameObject[0];
        [SerializeField] private GameObject[] looseEnginePrefabs = new GameObject[0];
        [SerializeField, Range(0f, 1f)] private float abandonedBuildingChance = 0.28f;
        [SerializeField, Range(0f, 1f)] private float crashPileupChance = 0.12f;
        [SerializeField, Range(0f, 1f)] private float abandonedCarChance = 0.30f;
        [SerializeField, Range(0f, 1f)] private float roadsideScrapChance = 0.20f;

        public GameObject GasStationPrefab => gasStationPrefab;
        public int FirstGasStationChunk => firstGasStationChunk;
        public int GasStationIntervalChunks => gasStationIntervalChunks;
        public GameObject[] AbandonedBuildingPrefabs => abandonedBuildingPrefabs;
        public GameObject[] SalvageableDrivablePrefabs => salvageableDrivablePrefabs;
        public GameObject[] AbandonedCarPrefabs => abandonedCarPrefabs;
        public GameObject[] LooseLootPrefabs => looseLootPrefabs;
        public GameObject[] LooseHeadlightPrefabs => looseHeadlightPrefabs;
        public GameObject[] LooseTaillightPrefabs => looseTaillightPrefabs;
        public GameObject[] LooseEnginePrefabs => looseEnginePrefabs;
        public float AbandonedBuildingChance => abandonedBuildingChance;
        public float CrashPileupChance => crashPileupChance;
        public float AbandonedCarChance => abandonedCarChance;
        public float RoadsideScrapChance => roadsideScrapChance;

        public void Configure(
            GameObject gasStation,
            GameObject[] abandonedCars,
            GameObject[] loot,
            GameObject[] headlights,
            GameObject[] taillights,
            int firstStationChunk = 2,
            int stationInterval = 6,
            float carChance = 0.30f,
            float scrapChance = 0.20f,
            GameObject[] abandonedBuildings = null,
            GameObject[] salvageableCars = null,
            GameObject[] engines = null,
            float buildingChance = 0.28f,
            float pileupChance = 0.12f)
        {
            gasStationPrefab = gasStation;
            abandonedBuildingPrefabs = abandonedBuildings ?? new GameObject[0];
            salvageableDrivablePrefabs = salvageableCars ?? new GameObject[0];
            abandonedCarPrefabs = abandonedCars ?? new GameObject[0];
            looseLootPrefabs = loot ?? new GameObject[0];
            looseHeadlightPrefabs = headlights ?? new GameObject[0];
            looseTaillightPrefabs = taillights ?? new GameObject[0];
            looseEnginePrefabs = engines ?? new GameObject[0];
            firstGasStationChunk = Mathf.Max(1, firstStationChunk);
            gasStationIntervalChunks = Mathf.Max(2, stationInterval);
            abandonedBuildingChance = Mathf.Clamp01(buildingChance);
            crashPileupChance = Mathf.Clamp01(pileupChance);
            abandonedCarChance = Mathf.Clamp01(carChance);
            roadsideScrapChance = Mathf.Clamp01(scrapChance);
        }
    }
}
