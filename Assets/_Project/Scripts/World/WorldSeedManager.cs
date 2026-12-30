using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RoadTrip.World
{
    public struct WorldEncounterEntry
    {
        public int ChunkIndex;
        public string Kind;
        public float DistanceKm;
    }

    /// <summary>
    /// Seed-based world creation manager. Persists the active seed in PlayerPrefs,
    /// deterministically pre-computes the set encounter manifest (Gas Stations, 4-Way Crossroads,
    /// Abandoned Buildings, Wrecks), and cleanly regenerates InfiniteRoadManager,
    /// InfiniteExpanseTerrain, and DesertWeatherController when creating a new world.
    /// Hotkey: [F8] opens/closes the World Seed creation modal (handled in Milestone0TelemetryHud).
    /// </summary>
    [DefaultExecutionOrder(-480)]
    public sealed class WorldSeedManager : MonoBehaviour
    {
        private const string PrefSeedKey = "RoadTrip_WorldSeedText";

        public static WorldSeedManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        [SerializeField] private InfiniteRoadManager roadManager;
        [SerializeField] private InfiniteExpanseTerrain expanseTerrain;
        [SerializeField] private DesertWeatherController weatherController;
        [SerializeField] private string defaultSeedText = "202604";

        public string ActiveSeedText { get; private set; } = "202604";
        public int ActiveSeed { get; private set; } = 202604;
        public bool IsSeedModalOpen { get; set; }

        private readonly List<WorldEncounterEntry> _manifest = new List<WorldEncounterEntry>(32);
        public IReadOnlyList<WorldEncounterEntry> Manifest => _manifest;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (roadManager == null) roadManager = GetComponent<InfiniteRoadManager>();
            if (expanseTerrain == null) expanseTerrain = GetComponent<InfiniteExpanseTerrain>();
            if (weatherController == null) weatherController = GetComponent<DesertWeatherController>();

            string saved = PlayerPrefs.GetString(PrefSeedKey, defaultSeedText);
            if (string.IsNullOrWhiteSpace(saved)) saved = defaultSeedText;
            ActiveSeedText = saved.Trim();
            ActiveSeed = ParseSeed(ActiveSeedText);

            if (Application.isPlaying)
            {
                RebuildManifest();
            }
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame)
            {
                IsSeedModalOpen = !IsSeedModalOpen;
                Cursor.lockState = IsSeedModalOpen ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = IsSeedModalOpen;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static int ParseSeed(string seedInput)
        {
            if (string.IsNullOrWhiteSpace(seedInput)) return 202604;
            string s = seedInput.Trim();
            if (int.TryParse(s, out int numeric)) return numeric;
            unchecked
            {
                int hash = 17;
                for (int i = 0; i < s.Length; i++)
                {
                    hash = hash * 31 + s[i];
                }
                return Math.Abs(hash == int.MinValue ? 424242 : hash);
            }
        }

        public void CreateNewWorld(string seedInput)
        {
            ActiveSeedText = string.IsNullOrWhiteSpace(seedInput) ? UnityEngine.Random.Range(100000, 999999).ToString() : seedInput.Trim();
            ActiveSeed = ParseSeed(ActiveSeedText);
            PlayerPrefs.SetString(PrefSeedKey, ActiveSeedText);
            PlayerPrefs.Save();

            if (roadManager != null)
            {
                roadManager.RegenerateWithSeed(ActiveSeed);
            }
            if (expanseTerrain != null)
            {
                expanseTerrain.RebuildForSeed(ActiveSeed);
            }
            if (weatherController != null)
            {
                weatherController.SetSeed(ActiveSeed);
            }

            RebuildManifest();
            Debug.Log($"[WorldSeedManager] Created seeded world '{ActiveSeedText}' (int={ActiveSeed}) with {_manifest.Count} pre-set landmarks/encounters in first 30 chunks.");
        }

        public string GenerateRandomSeedText()
        {
            return UnityEngine.Random.Range(100000, 999999).ToString();
        }

        private void RebuildManifest()
        {
            _manifest.Clear();
            InfiniteRoadProfile profile = roadManager != null ? roadManager.Profile : null;
            if (profile == null) return;
            EncounterDatabase db = profile.EncounterDatabase;
            float chunkLen = Mathf.Max(40f, profile.ChunkLength);

            for (int c = 1; c <= 30; c++)
            {
                float km = c * chunkLen * 0.001f;
                if (RoadBranchSystem.TryGetCrossroadInChunk(ActiveSeed, profile, c, out CrossroadSpec cr))
                {
                    _manifest.Add(new WorldEncounterEntry
                    {
                        ChunkIndex = c,
                        Kind = cr.IsPaved ? "4-Way Crossroad (Asphalt)" : "4-Way Crossroad (Dirt)",
                        DistanceKm = km
                    });
                }

                if (RoadEncounterSpawner.IsGasStationChunk(c, db))
                {
                    _manifest.Add(new WorldEncounterEntry { ChunkIndex = c, Kind = "Minol Gas Station", DistanceKm = km });
                    continue;
                }

                if (db == null) continue;
                int s = unchecked((int)DeterministicNoise.Hash(ActiveSeed, c, 777));
                var rng = new System.Random(s);
                double roll = rng.NextDouble();
                if (roll < db.AbandonedBuildingChance)
                {
                    _manifest.Add(new WorldEncounterEntry { ChunkIndex = c, Kind = "Abandoned Building", DistanceKm = km });
                }
                else if (roll < db.AbandonedBuildingChance + db.CrashPileupChance)
                {
                    _manifest.Add(new WorldEncounterEntry { ChunkIndex = c, Kind = "Off-Road Crash Pileup", DistanceKm = km });
                }
                else if (roll < db.AbandonedBuildingChance + db.CrashPileupChance + db.AbandonedCarChance)
                {
                    _manifest.Add(new WorldEncounterEntry { ChunkIndex = c, Kind = "Abandoned Wreck", DistanceKm = km });
                }
                else if (roll < db.AbandonedBuildingChance + db.CrashPileupChance + db.AbandonedCarChance + db.RoadsideScrapChance)
                {
                    _manifest.Add(new WorldEncounterEntry { ChunkIndex = c, Kind = "Salvage Stash", DistanceKm = km });
                }
            }
        }
    }
}
