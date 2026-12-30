using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoadTrip.World
{
    public enum BranchKind
    {
        BypassLoop = 0,
        DirtSpur = 1
    }

    public struct CrossroadSpec
    {
        public int ChunkIndex;
        public bool IsPaved;
        public double ArcLength;
        public float HalfWidth;
    }

    public struct CrossroadRay
    {
        public int ChunkIndex;
        public double OriginX;
        public double OriginZ;
        public float OriginY;
        public float DirX;   // Unit East-West axis (RightHoriz of main road)
        public float DirZ;
        public float FwdX;   // Unit perpendicular axis (Forward of main road)
        public float FwdZ;
        public float HalfWidth;
        public bool IsPaved;
    }

    public struct RoadBranchSegment
    {
        public int GroupId;
        public BranchKind Kind;
        public bool IsPaved;
        public float SideSign; // -1 = left, +1 = right
        public double StartArc;
        public double EndArc;
        public double PoiArc;
        public float MaxLateral;
        public float StartLateral;
        public float HalfWidth;
        public float PoiLateral;
        public float TurnaroundRadius;
    }

    /// <summary>
    /// Deterministic "The Long Drive"-style branching side road generator.
    /// Produces C2-smooth Y-junction bypass loops (paved or dirt) and winding desert dirt spurs
    /// with turnaround pads, flattened POI pads, and clean terrain carving synced across chunk seams.
    /// </summary>
    public static class RoadBranchSystem
    {
        public const int GroupSpanChunks = 3;
        public const int FirstCrossroadChunk = 3;
        public const int CrossroadIntervalChunks = 4;

        public static bool TryGetCrossroadInChunk(
            int seed,
            InfiniteRoadProfile profile,
            int chunkIndex,
            out CrossroadSpec cross)
        {
            cross = default;
            if (profile == null || !profile.EnableBranchRoads || chunkIndex < FirstCrossroadChunk)
            {
                return false;
            }

            if ((chunkIndex - FirstCrossroadChunk) % CrossroadIntervalChunks != 0)
            {
                return false;
            }

            // Never collide with a Gas Station forecourt chunk.
            if (RoadEncounterSpawner.IsGasStationChunk(chunkIndex, profile.EncounterDatabase))
            {
                return false;
            }

            float chunkLen = Mathf.Max(40f, profile.ChunkLength);
            bool isPaved = DeterministicNoise.Hash01(seed, chunkIndex, 641) < 0.72f;
            cross = new CrossroadSpec
            {
                ChunkIndex = chunkIndex,
                IsPaved = isPaved,
                ArcLength = (chunkIndex + 0.50) * chunkLen,
                HalfWidth = isPaved ? 4.5f : 4.2f
            };
            return true;
        }

        public static bool IsNearCrossroad(
            int seed,
            InfiniteRoadProfile profile,
            double arcLength,
            float margin)
        {
            if (profile == null || !profile.EnableBranchRoads || arcLength < 10.0)
            {
                return false;
            }

            float chunkLen = Mathf.Max(40f, profile.ChunkLength);
            int approxChunk = Mathf.FloorToInt((float)(arcLength / chunkLen));
            for (int c = Mathf.Max(FirstCrossroadChunk, approxChunk - 1); c <= approxChunk + 1; c++)
            {
                if (TryGetCrossroadInChunk(seed, profile, c, out CrossroadSpec cr))
                {
                    if (Math.Abs(arcLength - cr.ArcLength) < cr.HalfWidth + margin)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        public static bool TryGetBranchForGroup(
            int seed,
            InfiniteRoadProfile profile,
            int groupId,
            out RoadBranchSegment branch)
        {
            branch = default;
            if (profile == null || !profile.EnableBranchRoads || groupId < 0)
            {
                return false;
            }

            float roll = DeterministicNoise.Hash01(seed, groupId, 509);
            if (roll >= profile.BranchSpawnChance)
            {
                return false;
            }

            float chunkLen = Mathf.Max(40f, profile.ChunkLength);
            int baseChunk = 1 + groupId * GroupSpanChunks;

            // Keep branch start comfortably inside the first chunk of the group.
            float startOffsetChunks = 0.22f + DeterministicNoise.Hash01(seed, groupId, 521) * 0.45f;
            double startArc = (baseChunk + startOffsetChunks) * chunkLen;

            float kindRoll = DeterministicNoise.Hash01(seed, groupId, 541);
            // Every side branch loops smoothly back to the highway (no sudden dead-ends anywhere!).
            BranchKind kind = BranchKind.BypassLoop;
            bool isPaved = kindRoll < 0.54f;
            float side = DeterministicNoise.Hash01(seed, groupId, 563) < 0.5f ? -1f : 1f;

            // Avoid colliding with Gas Station forecourts (always on right side +1).
            EncounterDatabase encDb = profile.EncounterDatabase;
            if (side > 0f && encDb != null)
            {
                for (int c = baseChunk; c <= baseChunk + GroupSpanChunks; c++)
                {
                    if (RoadEncounterSpawner.IsGasStationChunk(c, encDb))
                    {
                        side = -1f;
                        break;
                    }
                }
            }

            double lenArc;
            float maxLat;
            float halfW;
            double poiArc;
            float poiLat;
            float turnaroundR;

            if (kind == BranchKind.BypassLoop)
            {
                float lenChunks = 1.78f + DeterministicNoise.Hash01(seed, groupId, 571) * 0.55f;
                lenArc = lenChunks * chunkLen;
                maxLat = 50f + DeterministicNoise.Hash01(seed, groupId, 577) * 52f;
                halfW = isPaved ? 3.2f : 3.0f;
                poiArc = startArc + lenArc * 0.5;
                poiLat = side * (maxLat + halfW + 10.5f);
                turnaroundR = 0f;
            }
            else
            {
                float lenChunks = 0.92f + DeterministicNoise.Hash01(seed, groupId, 587) * 0.36f;
                lenArc = lenChunks * chunkLen;
                maxLat = 48f + DeterministicNoise.Hash01(seed, groupId, 593) * 54f;
                halfW = 2.9f;
                poiArc = startArc + lenArc;
                poiLat = side * (maxLat + 14.5f);
                turnaroundR = 11f;
            }

            // Guarantee enough clearance within terrainHalfWidth (leave >= 20m outer margin).
            float safeMaxLat = Mathf.Max(36f, profile.TerrainHalfWidth - 36f);
            maxLat = Mathf.Min(maxLat, safeMaxLat);
            if (kind == BranchKind.BypassLoop)
            {
                poiLat = side * (maxLat + halfW + 10.5f);
            }
            else
            {
                poiLat = side * (maxLat + 14.5f);
            }

            float startLat = profile.RoadHalfWidth + halfW - 0.35f;
            // Ensure branch sweeps cleanly out beyond startLat.
            maxLat = Mathf.Max(maxLat, startLat + 28f);
            if (kind == BranchKind.BypassLoop)
            {
                poiLat = side * (maxLat + halfW + 10.5f);
            }
            else
            {
                poiLat = side * (maxLat + 14.5f);
            }

            branch = new RoadBranchSegment
            {
                GroupId = groupId,
                Kind = kind,
                IsPaved = isPaved,
                SideSign = side,
                StartArc = startArc,
                EndArc = startArc + lenArc,
                PoiArc = poiArc,
                MaxLateral = maxLat,
                StartLateral = startLat,
                HalfWidth = halfW,
                PoiLateral = poiLat,
                TurnaroundRadius = turnaroundR
            };
            return true;
        }

        public static List<RoadBranchSegment> GetBranchesOverlappingChunk(
            int seed,
            InfiniteRoadProfile profile,
            int chunkIndex)
        {
            var result = new List<RoadBranchSegment>(2);
            if (profile == null || !profile.EnableBranchRoads || chunkIndex < 0)
            {
                return result;
            }

            float chunkLen = Mathf.Max(40f, profile.ChunkLength);
            double cStart = chunkIndex * (double)chunkLen;
            double cEnd = cStart + chunkLen;
            int approxGroup = Mathf.Max(0, (chunkIndex - 1) / GroupSpanChunks);

            for (int g = Mathf.Max(0, approxGroup - 1); g <= approxGroup + 1; g++)
            {
                if (!TryGetBranchForGroup(seed, profile, g, out RoadBranchSegment b))
                {
                    continue;
                }

                double pad = b.TurnaroundRadius + 16.0;
                if (b.EndArc + pad >= cStart && b.StartArc - pad <= cEnd)
                {
                    result.Add(b);
                }
            }

            return result;
        }

        /// <summary>
        /// Evaluates the C2-smooth lateral centerline offset of a branch at global arcLength.
        /// Returns false if arcLength is outside [StartArc, EndArc].
        /// </summary>
        public static bool EvaluateBranchLateral(
            in RoadBranchSegment b,
            double arcLength,
            out float centerLat,
            out float slopeLatPerS,
            out float blend01)
        {
            double span = b.EndArc - b.StartArc;
            if (span <= 1.0 || arcLength < b.StartArc || arcLength > b.EndArc)
            {
                centerLat = 0f;
                slopeLatPerS = 0f;
                blend01 = 0f;
                return false;
            }

            float u = (float)((arcLength - b.StartArc) / span);
            float f, dfdu;

            if (b.Kind == BranchKind.BypassLoop)
            {
                // Symmetric quintic bell: 0 -> 1 (u=0..0.34), flat cruise (0.34..0.66), 1 -> 0 (0.66..1.0).
                if (u < 0.34f)
                {
                    float t = u / 0.34f;
                    f = Smooth5(t);
                    dfdu = Smooth5Deriv(t) / 0.34f;
                }
                else if (u > 0.66f)
                {
                    float t = (1f - u) / 0.34f;
                    f = Smooth5(t);
                    dfdu = -Smooth5Deriv(t) / 0.34f;
                }
                else
                {
                    f = 1f;
                    dfdu = 0f;
                }
            }
            else
            {
                // DirtSpur: smooth S-curve exiting highway and curving softly into hilltop turnaround.
                f = Smooth5(u);
                dfdu = Smooth5Deriv(u);
            }

            // Gentle natural desert meander along the middle section.
            float meanderEnv = Mathf.Sin(u * Mathf.PI);
            float meanderFreq = b.Kind == BranchKind.BypassLoop ? 2f : 1.5f;
            float meanderAmp = b.MaxLateral * 0.08f;
            float meander = Mathf.Sin(u * Mathf.PI * meanderFreq) * meanderAmp * meanderEnv;
            float dMeander = (Mathf.Cos(u * Mathf.PI * meanderFreq) * Mathf.PI * meanderFreq * meanderEnv
                              + Mathf.Sin(u * Mathf.PI * meanderFreq) * Mathf.Cos(u * Mathf.PI) * Mathf.PI) * meanderAmp;

            // Curve smoothly from StartLateral (right beside main asphalt edge!) out to MaxLateral.
            float spanLat = Mathf.Max(1f, b.MaxLateral - b.StartLateral);
            centerLat = b.SideSign * (b.StartLateral + f * spanLat + meander);
            slopeLatPerS = b.SideSign * (float)((dfdu * spanLat + dMeander) / span);
            blend01 = f;
            return true;
        }

        public static void EvaluateTerrainModification(
            int seed,
            InfiniteRoadProfile profile,
            double arcLength,
            float lateralDist,
            out float flattenMultiplier,
            out float branchShoulderBoost,
            out float roadRecessY,
            out bool onBranchSurface)
        {
            flattenMultiplier = 1f;
            branchShoulderBoost = 0f;
            roadRecessY = 0f;
            onBranchSurface = false;

            if (profile == null || !profile.EnableBranchRoads || arcLength < 10.0)
            {
                return;
            }

            float chunkLen = Mathf.Max(40f, profile.ChunkLength);
            int approxChunk = Mathf.FloorToInt((float)(arcLength / chunkLen));
            int approxGroup = Mathf.Max(0, (approxChunk - 1) / GroupSpanChunks);

            for (int g = Mathf.Max(0, approxGroup - 1); g <= approxGroup + 1; g++)
            {
                if (!TryGetBranchForGroup(seed, profile, g, out RoadBranchSegment b))
                {
                    continue;
                }

                if (arcLength < b.StartArc - 22.0 || arcLength > b.EndArc + 24.0)
                {
                    continue;
                }

                // 1) Branch ribbon corridor carving & gravel shoulder boost
                if (arcLength >= b.StartArc - 1.0 && arcLength <= b.EndArc + 1.0)
                {
                    double clampedArc = Math.Max(b.StartArc, Math.Min(b.EndArc, arcLength));
                    if (EvaluateBranchLateral(b, clampedArc, out float cLat, out _, out float blend01))
                    {
                        float distFromCenter = Mathf.Abs(lateralDist - cLat);
                        float flatW = b.HalfWidth + 4.4f;
                        float blendW = flatW + 14.5f;

                        // Smooth fade near junction endpoints where branch merges into main road bed.
                        if (distFromCenter < blendW)
                        {
                            float localFlat = DeterministicNoise.SmoothStep01(flatW, blendW, distFromCenter);
                            flattenMultiplier = Mathf.Min(flattenMultiplier, localFlat);

                            float shBoost = 1f - DeterministicNoise.SmoothStep01(b.HalfWidth + 0.5f, b.HalfWidth + 6.2f, distFromCenter);
                            branchShoulderBoost = Mathf.Max(branchShoulderBoost, shBoost * Mathf.Clamp01(blend01 * 3f + 0.35f));

                            if (distFromCenter <= b.HalfWidth + 0.35f && Math.Abs(lateralDist) > profile.RoadHalfWidth + 0.35f)
                            {
                                onBranchSurface = true;
                                roadRecessY = Mathf.Max(roadRecessY, 0.14f);
                            }
                        }
                    }
                }

                // 2) Turnaround circular pad at DirtSpur terminus
                if (b.Kind == BranchKind.DirtSpur && b.TurnaroundRadius > 1f)
                {
                    float ds = (float)(arcLength - b.EndArc);
                    float dd = lateralDist - b.SideSign * b.MaxLateral;
                    float dist = Mathf.Sqrt(ds * ds + dd * dd);
                    float padBlend = b.TurnaroundRadius + 13f;
                    if (dist < padBlend)
                    {
                        float localFlat = DeterministicNoise.SmoothStep01(b.TurnaroundRadius + 2.5f, padBlend, dist);
                        flattenMultiplier = Mathf.Min(flattenMultiplier, localFlat);
                        float shBoost = 1f - DeterministicNoise.SmoothStep01(b.TurnaroundRadius - 0.5f, b.TurnaroundRadius + 5.5f, dist);
                        branchShoulderBoost = Mathf.Max(branchShoulderBoost, shBoost);
                        if (dist <= b.TurnaroundRadius + 0.4f)
                        {
                            onBranchSurface = true;
                            roadRecessY = Mathf.Max(roadRecessY, 0.11f);
                        }
                    }
                }

                // 3) Flat POI pad beside branch apex/terminus so branch abandoned buildings sit level
                {
                    float dsPoi = Mathf.Abs((float)(arcLength - b.PoiArc)) - 10f;
                    float ddPoi = Mathf.Abs(lateralDist - b.PoiLateral) - 10f;
                    float poiDist = Mathf.Max(dsPoi, ddPoi);
                    if (poiDist < 14f)
                    {
                        flattenMultiplier = Mathf.Min(flattenMultiplier, DeterministicNoise.SmoothStep01(0f, 14f, poiDist));
                    }
                }
            }

            // 4) 4-Way East-West Crossroad corridor flattening & shoulder splatting
            for (int c = Mathf.Max(FirstCrossroadChunk, approxChunk - 1); c <= approxChunk + 1; c++)
            {
                if (!TryGetCrossroadInChunk(seed, profile, c, out CrossroadSpec cr))
                {
                    continue;
                }

                float dsCross = Mathf.Abs((float)(arcLength - cr.ArcLength));
                float flatW = cr.HalfWidth + 4.8f;
                float blendW = flatW + 14f;
                if (dsCross < blendW)
                {
                    flattenMultiplier = Mathf.Min(flattenMultiplier, DeterministicNoise.SmoothStep01(flatW, blendW, dsCross));
                    float sh = 1f - DeterministicNoise.SmoothStep01(cr.HalfWidth + 0.5f, cr.HalfWidth + 6.5f, dsCross);
                    branchShoulderBoost = Mathf.Max(branchShoulderBoost, sh);
                    if (dsCross <= cr.HalfWidth + 0.45f && Math.Abs(lateralDist) > profile.RoadHalfWidth + 0.25f)
                    {
                        onBranchSurface = true;
                        roadRecessY = Mathf.Max(roadRecessY, 0.14f);
                    }
                }
            }
        }

        public static bool IsNearAnyBranch(
            int seed,
            InfiniteRoadProfile profile,
            double arcLength,
            float lateralDist,
            float extraMargin)
        {
            if (profile == null || !profile.EnableBranchRoads || arcLength < 10.0)
            {
                return false;
            }

            float chunkLen = Mathf.Max(40f, profile.ChunkLength);
            int approxChunk = Mathf.FloorToInt((float)(arcLength / chunkLen));
            int approxGroup = Mathf.Max(0, (approxChunk - 1) / GroupSpanChunks);

            for (int g = Mathf.Max(0, approxGroup - 1); g <= approxGroup + 1; g++)
            {
                if (!TryGetBranchForGroup(seed, profile, g, out RoadBranchSegment b))
                {
                    continue;
                }

                if (arcLength < b.StartArc - extraMargin - 6.0 || arcLength > b.EndArc + extraMargin + 16.0)
                {
                    continue;
                }

                double clamped = Math.Max(b.StartArc, Math.Min(b.EndArc, arcLength));
                if (EvaluateBranchLateral(b, clamped, out float cLat, out _, out _))
                {
                    if (Mathf.Abs(lateralDist - cLat) < b.HalfWidth + extraMargin)
                    {
                        return true;
                    }
                }

                if (b.Kind == BranchKind.DirtSpur && b.TurnaroundRadius > 1f)
                {
                    float ds = (float)(arcLength - b.EndArc);
                    float dd = lateralDist - b.SideSign * b.MaxLateral;
                    if (Mathf.Sqrt(ds * ds + dd * dd) < b.TurnaroundRadius + extraMargin)
                    {
                        return true;
                    }
                }

                // Clear branch POI pad footprint
                if (Mathf.Abs((float)(arcLength - b.PoiArc)) < 14f + extraMargin * 0.4f
                    && Mathf.Abs(lateralDist - b.PoiLateral) < 13f + extraMargin * 0.4f)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Evaluates a gentle C2-smooth perpendicular meander along an infinite crossroad ray.
        /// Stays strictly straight within |signedU| &lt;= 200m so it matches main-chunk crossroad wings exactly.
        /// </summary>
        public static float EvaluateCrossroadRayCenterOffset(in CrossroadRay ray, float signedU, int seed, out float dvdu)
        {
            float absU = Mathf.Abs(signedU);
            if (absU <= 200f)
            {
                dvdu = 0f;
                return 0f;
            }

            float env = DeterministicNoise.SmoothStep01(200f, 360f, absU);
            float dEnv = 0f;
            if (absU < 360f)
            {
                float t = (absU - 200f) / 160f;
                float sign = signedU >= 0f ? 1f : -1f;
                dEnv = (6f * t * (1f - t) / 160f) * sign;
            }

            float phase = ray.ChunkIndex * 1.91f + (seed & 0xFF) * 0.037f;
            float w1 = 0.0042f, w2 = 0.0097f;
            float wave = Mathf.Sin(signedU * w1 + phase) * 20f + Mathf.Sin(signedU * w2 - phase * 0.7f) * 8f;
            float dWave = Mathf.Cos(signedU * w1 + phase) * 20f * w1 + Mathf.Cos(signedU * w2 - phase * 0.7f) * 8f * w2;
            dvdu = dEnv * wave + env * dWave;
            return env * wave;
        }

        public static void EvaluateCrossroadRayPoint(
            in CrossroadRay ray, float signedU, int seed,
            out double wx, out double wz, out Vector3 tangent, out Vector3 perp)
        {
            float v = EvaluateCrossroadRayCenterOffset(ray, signedU, seed, out float dvdu);
            wx = ray.OriginX + ray.DirX * signedU + ray.FwdX * v;
            wz = ray.OriginZ + ray.DirZ * signedU + ray.FwdZ * v;

            tangent = new Vector3(ray.DirX + ray.FwdX * dvdu, 0f, ray.DirZ + ray.FwdZ * dvdu).normalized;
            perp = new Vector3(-tangent.z, 0f, tangent.x).normalized;
        }

        public static float EvaluateCrossroadRayElevation(
            in CrossroadRay ray, float signedU, int seed, InfiniteRoadProfile profile)
        {
            EvaluateCrossroadRayPoint(ray, signedU, seed, out double wx, out double wz, out _, out _);
            float desertRoadY = RoadSplineChain.EvaluateWorldDesertHeight(wx, wz, seed, profile, out _, out _, out _) * 0.35f;
            float blend = DeterministicNoise.SmoothStep01(18f, 130f, Mathf.Abs(signedU));
            return Mathf.Lerp(ray.OriginY, desertRoadY, blend);
        }

        /// <summary>
        /// Projects a world XZ point onto a crossroad ray (with meander compensated by 2-step Newton refinement).
        /// Returns lateral distance from road centerline and signed arc coordinate u along the ray.
        /// </summary>
        public static float DistanceToCrossroadRay(
            in CrossroadRay ray, double wx, double wz, int seed, out float signedU, out float signedV)
        {
            double dx = wx - ray.OriginX;
            double dz = wz - ray.OriginZ;
            float u = (float)(dx * ray.DirX + dz * ray.DirZ);
            float vRaw = (float)(dx * ray.FwdX + dz * ray.FwdZ);
            float cOff = EvaluateCrossroadRayCenterOffset(ray, u, seed, out float dvdu);
            float denom = Mathf.Sqrt(1f + dvdu * dvdu);
            signedU = u;
            signedV = (vRaw - cOff) / denom;
            return Mathf.Abs(signedV);
        }

        public static void ApplyCrossroadRaysCarve(
            double wx, double wz, List<CrossroadRay> rays, int seed, InfiniteRoadProfile profile,
            float minAbsU, ref float y, ref float shoulder)
        {
            if (rays == null || rays.Count == 0) return;
            for (int i = 0; i < rays.Count; i++)
            {
                CrossroadRay ray = rays[i];
                float dist = DistanceToCrossroadRay(ray, wx, wz, seed, out float u, out _);
                if (Mathf.Abs(u) < minAbsU) continue;
                float hw = ray.HalfWidth;
                if (dist >= hw + 28f) continue;

                float roadY = EvaluateCrossroadRayElevation(ray, u, seed, profile);
                float t = 1f - DeterministicNoise.SmoothStep01(hw + 10f, hw + 28f, dist);
                y = Mathf.Lerp(y, roadY - 0.55f, t);
                shoulder = Mathf.Max(shoulder, 1f - DeterministicNoise.SmoothStep01(hw + 0.5f, hw + 9.0f, dist));
                if (dist <= hw + 10.0f)
                {
                    y = Mathf.Min(y, roadY - 0.55f);
                }
            }
        }

        private static float Smooth5(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        private static float Smooth5Deriv(float t)
        {
            t = Mathf.Clamp01(t);
            return 30f * t * t * (t - 1f) * (t - 1f);
        }
    }
}
