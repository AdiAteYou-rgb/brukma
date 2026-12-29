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
        [SerializeField] private GameObject[] abandonedCarPrefabs = new GameObject[0];
        [SerializeField] private GameObject[] looseLootPrefabs = new GameObject[0];
        [SerializeField] private GameObject[] looseHeadlightPrefabs = new GameObject[0];
        [SerializeField] private GameObject[] looseTaillightPrefabs = new GameObject[0];
        [SerializeField, Range(0f, 1f)] private float abandonedCarChance = 0.48f;
        [SerializeField, Range(0f, 1f)] private float roadsideScrapChance = 0.35f;

        public GameObject GasStationPrefab => gasStationPrefab;
        public int FirstGasStationChunk => firstGasStationChunk;
        public int GasStationIntervalChunks => gasStationIntervalChunks;
        public GameObject[] AbandonedCarPrefabs => abandonedCarPrefabs;
        public GameObject[] LooseLootPrefabs => looseLootPrefabs;
        public GameObject[] LooseHeadlightPrefabs => looseHeadlightPrefabs;
        public GameObject[] LooseTaillightPrefabs => looseTaillightPrefabs;
        public float AbandonedCarChance => abandonedCarChance;
        public float RoadsideScrapChance => roadsideScrapChance;

        public void Configure(
            GameObject gasStation,
            GameObject[] abandonedCars,
            GameObject[] loot,
            GameObject[] headlights,
            GameObject[] taillights,
            int firstStationChunk = 3,
            int stationInterval = 7,
            float carChance = 0.48f,
            float scrapChance = 0.35f)
        {
            gasStationPrefab = gasStation;
            abandonedCarPrefabs = abandonedCars ?? new GameObject[0];
            looseLootPrefabs = loot ?? new GameObject[0];
            looseHeadlightPrefabs = headlights ?? new GameObject[0];
            looseTaillightPrefabs = taillights ?? new GameObject[0];
            firstGasStationChunk = Mathf.Max(1, firstStationChunk);
            gasStationIntervalChunks = Mathf.Max(2, stationInterval);
            abandonedCarChance = Mathf.Clamp01(carChance);
            roadsideScrapChance = Mathf.Clamp01(scrapChance);
        }
    }
}
