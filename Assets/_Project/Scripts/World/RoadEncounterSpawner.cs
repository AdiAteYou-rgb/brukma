using RoadTrip.Vehicle;
using UnityEngine;

namespace RoadTrip.World
{
    /// <summary>
    /// Deterministically spawns Jalopy-style low-poly Gas Stations, abandoned Eastern Bloc wrecks
    /// (with removable/swappable headlights &amp; taillights), and roadside salvage piles on each
    /// streamed highway chunk.
    /// </summary>
    public static class RoadEncounterSpawner
    {
        public static bool IsGasStationChunk(int chunkIndex, EncounterDatabase db)
        {
            if (db == null || db.GasStationPrefab == null || chunkIndex < db.FirstGasStationChunk)
            {
                return false;
            }
            return (chunkIndex - db.FirstGasStationChunk) % db.GasStationIntervalChunks == 0;
        }

        public static void SpawnForChunk(
            int chunkIndex,
            RoadSplineChain spline,
            InfiniteRoadProfile profile,
            RoadBoundaryState startState,
            Transform chunkRoot,
            bool isEditorPreview)
        {
            EncounterDatabase db = profile != null ? profile.EncounterDatabase : null;
            if (db == null || chunkIndex <= 0)
            {
                return;
            }

            if (IsGasStationChunk(chunkIndex, db))
            {
                SpawnGasStation(chunkIndex, spline, profile, db, startState, chunkRoot, isEditorPreview);
                return;
            }

            int seed = unchecked((int)DeterministicNoise.Hash(spline.Seed, chunkIndex, 777));
            var rng = new System.Random(seed);
            double roll = rng.NextDouble();

            if (roll < db.AbandonedCarChance && db.AbandonedCarPrefabs != null && db.AbandonedCarPrefabs.Length > 0)
            {
                SpawnAbandonedCarEncounter(chunkIndex, spline, profile, db, startState, chunkRoot, rng, isEditorPreview);
            }
            else if (roll < db.AbandonedCarChance + db.RoadsideScrapChance)
            {
                SpawnRoadsideScrapEncounter(chunkIndex, spline, profile, db, startState, chunkRoot, rng, isEditorPreview);
            }
        }

        private static void SpawnGasStation(
            int chunkIndex,
            RoadSplineChain spline,
            InfiniteRoadProfile profile,
            EncounterDatabase db,
            RoadBoundaryState startState,
            Transform chunkRoot,
            bool isEditorPreview)
        {
            float sLocal = profile.ChunkLength * 0.5f;
            float lateral = profile.RoadHalfWidth + 11.5f;
            RoadSample s = spline.EvaluateSampleAt(chunkIndex, sLocal);
            float groundY = spline.EvaluateTerrainHeight(s, lateral, out _, out _, out _, out _);

            double wx = s.X + s.RightHoriz.x * lateral;
            double wz = s.Z + s.RightHoriz.z * lateral;
            Vector3 localPos = new Vector3((float)(wx - startState.X), (float)(groundY - 0.08f - startState.Y), (float)(wz - startState.Z));

            GameObject station = Object.Instantiate(db.GasStationPrefab, chunkRoot);
            station.name = $"GasStation_Chunk{chunkIndex:0000}";
            if (isEditorPreview) station.hideFlags = HideFlags.DontSave;
            station.transform.localPosition = localPos;
            // Face the canopy toward the road (local -X faces road when placed on right side)
            station.transform.localRotation = Quaternion.Euler(0f, s.YawRad * Mathf.Rad2Deg, 0f);
        }

        private static void SpawnAbandonedCarEncounter(
            int chunkIndex,
            RoadSplineChain spline,
            InfiniteRoadProfile profile,
            EncounterDatabase db,
            RoadBoundaryState startState,
            Transform chunkRoot,
            System.Random rng,
            bool isEditorPreview)
        {
            float sLocal = 22f + (float)rng.NextDouble() * Mathf.Max(10f, profile.ChunkLength - 44f);
            float side = rng.NextDouble() < 0.5 ? -1f : 1f;
            float lateral = side * (profile.RoadHalfWidth + 4.4f + (float)rng.NextDouble() * 2.2f);
            RoadSample s = spline.EvaluateSampleAt(chunkIndex, sLocal);
            float groundY = spline.EvaluateTerrainHeight(s, lateral, out _, out _, out _, out _);

            double wx = s.X + s.RightHoriz.x * lateral;
            double wz = s.Z + s.RightHoriz.z * lateral;
            Vector3 localPos = new Vector3((float)(wx - startState.X), (float)(groundY + 0.04f - startState.Y), (float)(wz - startState.Z));

            GameObject prefab = db.AbandonedCarPrefabs[rng.Next(db.AbandonedCarPrefabs.Length)];
            if (prefab == null) return;

            GameObject wreck = Object.Instantiate(prefab, chunkRoot);
            wreck.name = $"AbandonedCar_{chunkIndex:0000}";
            if (isEditorPreview) wreck.hideFlags = HideFlags.DontSave;
            wreck.transform.localPosition = localPos;
            float yawOffset = ((float)rng.NextDouble() - 0.5f) * 34f + (rng.NextDouble() < 0.35 ? 180f : 0f);
            wreck.transform.localRotation = Quaternion.Euler(0f, s.YawRad * Mathf.Rad2Deg + yawOffset, ((float)rng.NextDouble() - 0.5f) * 4f);

            // Randomly strip 0-1 lights so wrecks feel scavenged & authentic.
            if (!isEditorPreview && rng.NextDouble() < 0.35)
            {
                VehiclePartSlot[] slots = wreck.GetComponentsInChildren<VehiclePartSlot>(true);
                for (int i = 0; i < slots.Length; i++)
                {
                    if ((slots[i].AcceptedPartType == VehiclePartType.Headlight || slots[i].AcceptedPartType == VehiclePartType.Taillight)
                        && slots[i].IsOccupied && rng.NextDouble() < 0.35)
                    {
                        slots[i].DetachPart(applyDetachOffset: true, ignoreAccessCheck: true);
                        break;
                    }
                }
            }

            // Scatter 1-2 salvageable loot items beside the wreck.
            int lootCount = 1 + rng.Next(2);
            SpawnLootCluster(sLocal + 2.8f, lateral + side * 2.2f, lootCount, chunkIndex, spline, profile, db, startState, chunkRoot, rng, isEditorPreview, includeLights: rng.NextDouble() < 0.55);
        }

        private static void SpawnRoadsideScrapEncounter(
            int chunkIndex,
            RoadSplineChain spline,
            InfiniteRoadProfile profile,
            EncounterDatabase db,
            RoadBoundaryState startState,
            Transform chunkRoot,
            System.Random rng,
            bool isEditorPreview)
        {
            float sLocal = 18f + (float)rng.NextDouble() * Mathf.Max(10f, profile.ChunkLength - 36f);
            float side = rng.NextDouble() < 0.5 ? -1f : 1f;
            float lateral = side * (profile.RoadHalfWidth + 3.2f + (float)rng.NextDouble() * 3.0f);

            int lootCount = 2 + rng.Next(3);
            SpawnLootCluster(sLocal, lateral, lootCount, chunkIndex, spline, profile, db, startState, chunkRoot, rng, isEditorPreview, includeLights: true);
        }

        private static void SpawnLootCluster(
            float baseS,
            float baseLateral,
            int count,
            int chunkIndex,
            RoadSplineChain spline,
            InfiniteRoadProfile profile,
            EncounterDatabase db,
            RoadBoundaryState startState,
            Transform chunkRoot,
            System.Random rng,
            bool isEditorPreview,
            bool includeLights)
        {
            float maxS = Mathf.Max(4f, profile.ChunkLength - 4f);
            for (int i = 0; i < count; i++)
            {
                float sPos = Mathf.Clamp(baseS + ((float)rng.NextDouble() - 0.5f) * 5.0f, 3f, maxS);
                float lat = baseLateral + ((float)rng.NextDouble() - 0.5f) * 3.6f;

                GameObject prefab = null;
                double pickRoll = rng.NextDouble();
                if (includeLights && i == 0 && db.LooseHeadlightPrefabs != null && db.LooseHeadlightPrefabs.Length > 0 && pickRoll < 0.65)
                {
                    prefab = db.LooseHeadlightPrefabs[rng.Next(db.LooseHeadlightPrefabs.Length)];
                }
                else if (includeLights && i == 1 && db.LooseTaillightPrefabs != null && db.LooseTaillightPrefabs.Length > 0 && pickRoll < 0.70)
                {
                    prefab = db.LooseTaillightPrefabs[rng.Next(db.LooseTaillightPrefabs.Length)];
                }
                else if (db.LooseLootPrefabs != null && db.LooseLootPrefabs.Length > 0)
                {
                    prefab = db.LooseLootPrefabs[rng.Next(db.LooseLootPrefabs.Length)];
                }

                if (prefab == null) continue;

                RoadSample rs = spline.EvaluateSampleAt(chunkIndex, sPos);
                float y = spline.EvaluateTerrainHeight(rs, lat, out _, out _, out _, out _);
                double wx = rs.X + rs.RightHoriz.x * lat;
                double wz = rs.Z + rs.RightHoriz.z * lat;

                GameObject item = Object.Instantiate(prefab, chunkRoot);
                item.name = $"{prefab.name}_{chunkIndex}_{i}";
                if (isEditorPreview) item.hideFlags = HideFlags.DontSave;
                item.transform.localPosition = new Vector3((float)(wx - startState.X), (float)(y + 0.30f - startState.Y), (float)(wz - startState.Z));
                item.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            }
        }
    }
}
