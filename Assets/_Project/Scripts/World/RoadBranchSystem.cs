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
            BranchKind kind = kindRoll < 0.62f ? BranchKind.BypassLoop : BranchKind.DirtSpur;

            bool isPaved = kind == BranchKind.BypassLoop && DeterministicNoise.Hash01(seed, groupId, 557) < 0.58f;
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
