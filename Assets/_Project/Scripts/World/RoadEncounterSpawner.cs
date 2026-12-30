using RoadTrip.Vehicle;
using UnityEngine;

namespace RoadTrip.World
{
    /// <summary>
    /// Deterministically spawns enlarged Jalopy-style Minol Gas Stations (with walkable parts store),
    /// abandoned Eastern Bloc buildings (garages, barns, ruined outposts with parts &amp; cars inside),
    /// multi-car crash pileups, single abandoned wrecks/trucks/buses/sports cars, and roadside salvage stashes.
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

        public static bool IsAbandonedBuildingChunk(
            int chunkIndex,
            int splineSeed,
            float chunkLength,
            EncounterDatabase db,
            out float sideSign,
            out float sLocal)
        {
            sideSign = 1f;
            sLocal = chunkLength * 0.5f;
            if (db == null || chunkIndex <= 0 || IsGasStationChunk(chunkIndex, db))
            {
                return false;
            }
            if (db.AbandonedBuildingPrefabs == null || db.AbandonedBuildingPrefabs.Length == 0)
            {
                return false;
            }

            int seed = unchecked((int)DeterministicNoise.Hash(splineSeed, chunkIndex, 777));
            var rng = new System.Random(seed);
            double roll = rng.NextDouble();
            if (roll >= db.AbandonedBuildingChance)
            {
                return false;
            }

            sLocal = 24f + (float)rng.NextDouble() * Mathf.Max(12f, chunkLength - 48f);
            sideSign = rng.NextDouble() < 0.5 ? -1f : 1f;
            return true;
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

            float bChance = db.AbandonedBuildingChance;
            float pChance = db.CrashPileupChance;
            float cChance = db.AbandonedCarChance;
            float sChance = db.RoadsideScrapChance;

            if (roll < bChance && db.AbandonedBuildingPrefabs != null && db.AbandonedBuildingPrefabs.Length > 0)
            {
                SpawnAbandonedBuildingEncounter(chunkIndex, spline, profile, db, startState, chunkRoot, rng, isEditorPreview);
            }
            else if (roll < bChance + pChance && db.AbandonedCarPrefabs != null && db.AbandonedCarPrefabs.Length > 0)
            {
                SpawnCrashPileupEncounter(chunkIndex, spline, profile, db, startState, chunkRoot, rng, isEditorPreview);
            }
            else if (roll < bChance + pChance + cChance && db.AbandonedCarPrefabs != null && db.AbandonedCarPrefabs.Length > 0)
            {
                SpawnAbandonedCarEncounter(chunkIndex, spline, profile, db, startState, chunkRoot, rng, isEditorPreview);
            }
            else if (roll < bChance + pChance + cChance + sChance)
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
            float lateral = profile.RoadHalfWidth + 16.5f;
            RoadSample s = spline.EvaluateSampleAt(chunkIndex, sLocal);
            float groundY = spline.EvaluateTerrainHeight(s, lateral, out _, out _, out _, out _);

            double wx = s.X + s.RightHoriz.x * lateral;
            double wz = s.Z + s.RightHoriz.z * lateral;
            Vector3 localPos = new Vector3((float)(wx - startState.X), (float)(groundY - 0.08f - startState.Y), (float)(wz - startState.Z));

            GameObject station = Object.Instantiate(db.GasStationPrefab, chunkRoot);
            station.name = $"GasStation_Chunk{chunkIndex:0000}";
            if (isEditorPreview) station.hideFlags = HideFlags.DontSave;
            station.transform.localPosition = localPos;
            station.transform.localRotation = Quaternion.Euler(0f, s.YawRad * Mathf.Rad2Deg, 0f);
        }

        private static void SpawnAbandonedBuildingEncounter(
            int chunkIndex,
            RoadSplineChain spline,
            InfiniteRoadProfile profile,
            EncounterDatabase db,
            RoadBoundaryState startState,
            Transform chunkRoot,
            System.Random rng,
            bool isEditorPreview)
        {
            // First two draws MUST match IsAbandonedBuildingChunk so tree/boulder clearing aligns exactly!
            float sLocal = 24f + (float)rng.NextDouble() * Mathf.Max(12f, profile.ChunkLength - 48f);
            float side = rng.NextDouble() < 0.5 ? -1f : 1f;
            float lateral = side * (profile.RoadHalfWidth + 17.5f);
            double arcCheck = chunkIndex * (double)profile.ChunkLength + sLocal;
            if (profile.EnableBranchRoads)
            {
                if (RoadBranchSystem.IsNearCrossroad(spline.Seed, profile, arcCheck, 28f)) return;
                if (RoadBranchSystem.IsNearAnyBranch(spline.Seed, profile, arcCheck, lateral, 15f))
                {
                    side = -side;
                    lateral = -lateral;
                    if (RoadBranchSystem.IsNearAnyBranch(spline.Seed, profile, arcCheck, lateral, 15f)) return;
                }
            }

            RoadSample s = spline.EvaluateSampleAt(chunkIndex, sLocal);
            float groundY = spline.EvaluateTerrainHeight(s, lateral, out _, out _, out _, out _);

            double wx = s.X + s.RightHoriz.x * lateral;
            double wz = s.Z + s.RightHoriz.z * lateral;
            Vector3 localPos = new Vector3((float)(wx - startState.X), (float)(groundY - 0.08f - startState.Y), (float)(wz - startState.Z));

            GameObject buildingPrefab = db.AbandonedBuildingPrefabs[rng.Next(db.AbandonedBuildingPrefabs.Length)];
            if (buildingPrefab == null) return;

            GameObject building = Object.Instantiate(buildingPrefab, chunkRoot);
            building.name = $"{buildingPrefab.name}_{chunkIndex:0000}";
            if (isEditorPreview) building.hideFlags = HideFlags.DontSave;
            building.transform.localPosition = localPos;
            building.transform.localRotation = Quaternion.Euler(0f, s.YawRad * Mathf.Rad2Deg + (side < 0f ? 180f : 0f), 0f);

            // Populate vehicle spawn anchor inside the garage/barn/ruin (70% wreck, 30% drivable!)
            Transform carAnchor = building.transform.Find("CarSpawnAnchor");
            if (carAnchor != null)
            {
                GameObject carPrefab = null;
                bool useDrivable = db.SalvageableDrivablePrefabs != null && db.SalvageableDrivablePrefabs.Length > 0 && rng.NextDouble() < 0.30;
                if (useDrivable)
                {
                    carPrefab = db.SalvageableDrivablePrefabs[rng.Next(db.SalvageableDrivablePrefabs.Length)];
                }
                else if (db.AbandonedCarPrefabs != null && db.AbandonedCarPrefabs.Length > 0)
                {
                    carPrefab = db.AbandonedCarPrefabs[rng.Next(db.AbandonedCarPrefabs.Length)];
                }

                if (carPrefab != null)
                {
                    GameObject spawnedCar = Object.Instantiate(carPrefab, chunkRoot);
                    spawnedCar.name = $"{carPrefab.name}_Inside_{chunkIndex:0000}";
                    if (isEditorPreview) spawnedCar.hideFlags = HideFlags.DontSave;
                    spawnedCar.transform.SetPositionAndRotation(carAnchor.position, carAnchor.rotation);
                    if (!isEditorPreview && !useDrivable)
                    {
                        StripRandomLights(spawnedCar, rng, 0.40);
                    }
                }
            }

            // Populate every LootSpawn_* anchor inside the building
            for (int i = 0; i < building.transform.childCount; i++)
            {
                Transform child = building.transform.GetChild(i);
                if (!child.name.StartsWith("LootSpawn_")) continue;

                GameObject lootPrefab = PickBuildingLoot(child.name, db, rng);
                if (lootPrefab == null) continue;

                GameObject item = Object.Instantiate(lootPrefab, chunkRoot);
                item.name = $"{lootPrefab.name}_{chunkIndex}_{i}";
                if (isEditorPreview) item.hideFlags = HideFlags.DontSave;
                item.transform.SetPositionAndRotation(child.position, Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
            }
        }

        private static GameObject PickBuildingLoot(string anchorName, EncounterDatabase db, System.Random rng)
        {
            if (anchorName.Contains("Engine") && db.LooseEnginePrefabs != null && db.LooseEnginePrefabs.Length > 0 && rng.NextDouble() < 0.45)
            {
                return db.LooseEnginePrefabs[rng.Next(db.LooseEnginePrefabs.Length)];
            }

            double r = rng.NextDouble();
            if (r < 0.30 && db.LooseHeadlightPrefabs != null && db.LooseHeadlightPrefabs.Length > 0)
            {
                return db.LooseHeadlightPrefabs[rng.Next(db.LooseHeadlightPrefabs.Length)];
            }
            if (r < 0.55 && db.LooseTaillightPrefabs != null && db.LooseTaillightPrefabs.Length > 0)
            {
                return db.LooseTaillightPrefabs[rng.Next(db.LooseTaillightPrefabs.Length)];
            }
            if (db.LooseLootPrefabs != null && db.LooseLootPrefabs.Length > 0)
            {
                return db.LooseLootPrefabs[rng.Next(db.LooseLootPrefabs.Length)];
            }
            return null;
        }

        private static void SpawnCrashPileupEncounter(
            int chunkIndex,
            RoadSplineChain spline,
            InfiniteRoadProfile profile,
            EncounterDatabase db,
            RoadBoundaryState startState,
            Transform chunkRoot,
            System.Random rng,
            bool isEditorPreview)
        {
            float baseS = 24f + (float)rng.NextDouble() * Mathf.Max(12f, profile.ChunkLength - 48f);
            float side = rng.NextDouble() < 0.5 ? -1f : 1f;
            float baseLat = side * (profile.RoadHalfWidth + 12.2f);
            double arcCheck = chunkIndex * (double)profile.ChunkLength + baseS;
            if (profile.EnableBranchRoads)
            {
                if (RoadBranchSystem.IsNearCrossroad(spline.Seed, profile, arcCheck, 26f)) return;
                if (RoadBranchSystem.IsNearAnyBranch(spline.Seed, profile, arcCheck, baseLat, 14f))
                {
                    side = -side;
                    baseLat = -baseLat;
                    if (RoadBranchSystem.IsNearAnyBranch(spline.Seed, profile, arcCheck, baseLat, 14f)) return;
                }
            }

            for (int v = 0; v < 2; v++)
            {
                float sPos = baseS + (v == 0 ? -3.4f : 3.4f);
                float lat = baseLat + (v == 0 ? 0.5f : 1.6f) * side;
                RoadSample s = spline.EvaluateSampleAt(chunkIndex, sPos);
                float groundY = spline.EvaluateTerrainHeight(s, lat, out _, out _, out _, out _);

                double wx = s.X + s.RightHoriz.x * lat;
                double wz = s.Z + s.RightHoriz.z * lat;
                Vector3 localPos = new Vector3((float)(wx - startState.X), (float)(groundY + 0.08f - startState.Y), (float)(wz - startState.Z));

                GameObject prefab = db.AbandonedCarPrefabs[rng.Next(db.AbandonedCarPrefabs.Length)];
                if (prefab == null) continue;

                GameObject wreck = Object.Instantiate(prefab, chunkRoot);
                wreck.name = $"PileupWreck_{chunkIndex:0000}_{v}";
                if (isEditorPreview) wreck.hideFlags = HideFlags.DontSave;
                wreck.transform.localPosition = localPos;
                float yaw = s.YawRad * Mathf.Rad2Deg + (v == 0 ? 28f : -148f) + ((float)rng.NextDouble() - 0.5f) * 24f;
                wreck.transform.localRotation = Quaternion.Euler(0f, yaw, ((float)rng.NextDouble() - 0.5f) * 6f);

                if (!isEditorPreview)
                {
                    StripRandomLights(wreck, rng, 0.50);
                }
            }

            SpawnLootCluster(baseS, baseLat + side * 2.4f, 3 + rng.Next(2), chunkIndex, spline, profile, db, startState, chunkRoot, rng, isEditorPreview, includeLights: true);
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
            float lateral = side * (profile.RoadHalfWidth + 10.5f + (float)rng.NextDouble() * 4.5f);
            double arcCheck = chunkIndex * (double)profile.ChunkLength + sLocal;
            if (profile.EnableBranchRoads)
            {
                if (RoadBranchSystem.IsNearCrossroad(spline.Seed, profile, arcCheck, 26f)) return;
                if (RoadBranchSystem.IsNearAnyBranch(spline.Seed, profile, arcCheck, lateral, 14f))
                {
                    side = -side;
                    lateral = -lateral;
                    if (RoadBranchSystem.IsNearAnyBranch(spline.Seed, profile, arcCheck, lateral, 14f)) return;
                }
            }
            RoadSample s = spline.EvaluateSampleAt(chunkIndex, sLocal);
            float groundY = spline.EvaluateTerrainHeight(s, lateral, out _, out _, out _, out _);

            double wx = s.X + s.RightHoriz.x * lateral;
            double wz = s.Z + s.RightHoriz.z * lateral;
            Vector3 localPos = new Vector3((float)(wx - startState.X), (float)(groundY + 0.08f - startState.Y), (float)(wz - startState.Z));

            GameObject prefab = db.AbandonedCarPrefabs[rng.Next(db.AbandonedCarPrefabs.Length)];
            if (prefab == null) return;

            GameObject wreck = Object.Instantiate(prefab, chunkRoot);
            wreck.name = $"AbandonedCar_{chunkIndex:0000}";
            if (isEditorPreview) wreck.hideFlags = HideFlags.DontSave;
            wreck.transform.localPosition = localPos;
            float yawOffset = ((float)rng.NextDouble() - 0.5f) * 34f + (rng.NextDouble() < 0.35 ? 180f : 0f);
            wreck.transform.localRotation = Quaternion.Euler(0f, s.YawRad * Mathf.Rad2Deg + yawOffset, 0f);

            if (!isEditorPreview && rng.NextDouble() < 0.35)
            {
                StripRandomLights(wreck, rng, 0.35);
            }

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
            float lateral = side * (profile.RoadHalfWidth + 7.8f + (float)rng.NextDouble() * 3.4f);
            double arcCheck = chunkIndex * (double)profile.ChunkLength + sLocal;
            if (profile.EnableBranchRoads)
            {
                if (RoadBranchSystem.IsNearCrossroad(spline.Seed, profile, arcCheck, 22f)) return;
                if (RoadBranchSystem.IsNearAnyBranch(spline.Seed, profile, arcCheck, lateral, 12f)) return;
            }

            int lootCount = 3 + rng.Next(3);
            SpawnLootCluster(sLocal, lateral, lootCount, chunkIndex, spline, profile, db, startState, chunkRoot, rng, isEditorPreview, includeLights: true);
        }

        private static void StripRandomLights(GameObject wreck, System.Random rng, double chancePerSlot)
        {
            VehiclePartSlot[] slots = wreck.GetComponentsInChildren<VehiclePartSlot>(true);
            for (int i = 0; i < slots.Length; i++)
            {
                if ((slots[i].AcceptedPartType == VehiclePartType.Headlight || slots[i].AcceptedPartType == VehiclePartType.Taillight)
                    && slots[i].IsOccupied && rng.NextDouble() < chancePerSlot)
                {
                    slots[i].DetachPart(applyDetachOffset: true, ignoreAccessCheck: true);
                    break;
                }
            }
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

        /// <summary>
        /// Spawns a rewarding encounter (abandoned building with car &amp; loot, wreck, or salvage stash)
        /// beside any branching bypass loop apex or dirt spur turnaround pad whose PoiArc lies in chunkIndex.
        /// </summary>
        public static void SpawnBranchEncounters(
            int chunkIndex,
            RoadSplineChain spline,
            InfiniteRoadProfile profile,
            RoadBoundaryState startState,
            Transform chunkRoot,
            bool isEditorPreview)
        {
            EncounterDatabase db = profile != null ? profile.EncounterDatabase : null;
            if (db == null || !profile.EnableBranchRoads || chunkIndex <= 0)
            {
                return;
            }

            float chunkLen = Mathf.Max(40f, profile.ChunkLength);
            double cStart = chunkIndex * (double)chunkLen;
            double cEnd = cStart + chunkLen;
            var branches = RoadBranchSystem.GetBranchesOverlappingChunk(spline.Seed, profile, chunkIndex);
            for (int bi = 0; bi < branches.Count; bi++)
            {
                RoadBranchSegment b = branches[bi];
                if (b.PoiArc < cStart || b.PoiArc >= cEnd)
                {
                    continue;
                }

                float sLocal = Mathf.Clamp((float)(b.PoiArc - cStart), 4f, chunkLen - 4f);
                RoadSample s = spline.EvaluateSampleAt(chunkIndex, sLocal);
                float lat = b.PoiLateral;
                float groundY = spline.EvaluateTerrainHeight(s, lat, out _, out _, out _, out _);

                double wx = s.X + s.RightHoriz.x * lat;
                double wz = s.Z + s.RightHoriz.z * lat;
                Vector3 localPos = new Vector3((float)(wx - startState.X), (float)(groundY - 0.06f - startState.Y), (float)(wz - startState.Z));

                int seed = unchecked((int)DeterministicNoise.Hash(spline.Seed, b.GroupId, 911));
                var rng = new System.Random(seed);
                double roll = rng.NextDouble();

                if (roll < 0.52 && db.AbandonedBuildingPrefabs != null && db.AbandonedBuildingPrefabs.Length > 0)
                {
                    GameObject bPrefab = db.AbandonedBuildingPrefabs[rng.Next(db.AbandonedBuildingPrefabs.Length)];
                    if (bPrefab == null) continue;
                    GameObject building = Object.Instantiate(bPrefab, chunkRoot);
                    building.name = $"Branch_{bPrefab.name}_G{b.GroupId}";
                    if (isEditorPreview) building.hideFlags = HideFlags.DontSave;
                    building.transform.localPosition = localPos;
                    // Face building doorway back toward the branch road centerline!
                    building.transform.localRotation = Quaternion.Euler(0f, s.YawRad * Mathf.Rad2Deg + (b.SideSign < 0f ? 180f : 0f), 0f);

                    Transform carAnchor = building.transform.Find("CarSpawnAnchor");
                    if (carAnchor != null)
                    {
                        bool useDrivable = db.SalvageableDrivablePrefabs != null && db.SalvageableDrivablePrefabs.Length > 0 && rng.NextDouble() < 0.38;
                        GameObject carPrefab = useDrivable
                            ? db.SalvageableDrivablePrefabs[rng.Next(db.SalvageableDrivablePrefabs.Length)]
                            : (db.AbandonedCarPrefabs != null && db.AbandonedCarPrefabs.Length > 0 ? db.AbandonedCarPrefabs[rng.Next(db.AbandonedCarPrefabs.Length)] : null);
                        if (carPrefab != null)
                        {
                            GameObject spawnedCar = Object.Instantiate(carPrefab, chunkRoot);
                            spawnedCar.name = $"BranchCar_{carPrefab.name}_G{b.GroupId}";
                            if (isEditorPreview) spawnedCar.hideFlags = HideFlags.DontSave;
                            spawnedCar.transform.SetPositionAndRotation(carAnchor.position, carAnchor.rotation);
                            if (!isEditorPreview && !useDrivable)
                            {
                                StripRandomLights(spawnedCar, rng, 0.35);
                            }
                        }
                    }

                    for (int i = 0; i < building.transform.childCount; i++)
                    {
                        Transform child = building.transform.GetChild(i);
                        if (!child.name.StartsWith("LootSpawn_")) continue;
                        GameObject lootPrefab = PickBuildingLoot(child.name, db, rng);
                        if (lootPrefab == null) continue;
                        GameObject item = Object.Instantiate(lootPrefab, chunkRoot);
                        item.name = $"BranchLoot_{lootPrefab.name}_G{b.GroupId}_{i}";
                        if (isEditorPreview) item.hideFlags = HideFlags.DontSave;
                        item.transform.SetPositionAndRotation(child.position, Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
                    }
                }
                else if (roll < 0.82 && db.AbandonedCarPrefabs != null && db.AbandonedCarPrefabs.Length > 0)
                {
                    GameObject wreckPrefab = db.AbandonedCarPrefabs[rng.Next(db.AbandonedCarPrefabs.Length)];
                    if (wreckPrefab != null)
                    {
                        GameObject wreck = Object.Instantiate(wreckPrefab, chunkRoot);
                        wreck.name = $"BranchWreck_G{b.GroupId}";
                        if (isEditorPreview) wreck.hideFlags = HideFlags.DontSave;
                        wreck.transform.localPosition = localPos + Vector3.up * 0.14f;
                        wreck.transform.localRotation = Quaternion.Euler(0f, s.YawRad * Mathf.Rad2Deg + (float)(rng.NextDouble() * 360.0), 0f);
                        if (!isEditorPreview) StripRandomLights(wreck, rng, 0.40);
                    }
                    SpawnLootCluster(sLocal + 2.5f, lat - b.SideSign * 3.0f, 3, chunkIndex, spline, profile, db, startState, chunkRoot, rng, isEditorPreview, includeLights: true);
                }
                else
                {
                    SpawnLootCluster(sLocal, lat - b.SideSign * 2.0f, 4, chunkIndex, spline, profile, db, startState, chunkRoot, rng, isEditorPreview, includeLights: true);
                }
            }
        }
    }
}
