using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoadTrip.World
{
    public struct RoadBoundaryState
    {
        public double X;
        public double Y;
        public double Z;
        public double ArcLength;
        public float YawRad;
        public float Curvature;
        public float Grade;
    }

    public struct RoadSample
    {
        public double X;
        public double Y;
        public double Z;
        public double ArcLength;
        public float YawRad;
        public float Curvature;
        public float Grade;
        public float BankRad;
        public Vector3 Forward;
        public Vector3 RightHoriz;
        public Vector3 RoadUp;
    }

    /// <summary>
    /// Deterministic, double-precision, C1/C2-continuous highway spine and desert terrain evaluator.
    /// Each chunk continues identically from the previous chunk's exact boundary state (position, yaw,
    /// curvature, grade, arc length), producing one seamless endless desert highway.
    /// </summary>
    public sealed class RoadSplineChain
    {
        private readonly InfiniteRoadProfile _profile;
        private readonly int _seed;
        private readonly List<RoadBoundaryState> _boundaries = new List<RoadBoundaryState>(64);
        private readonly Dictionary<int, RoadSample[]> _sampleCache = new Dictionary<int, RoadSample[]>(32);
        private readonly List<CrossroadRay> _crossroadRayCache = new List<CrossroadRay>(16);
        private int _cachedRayMaxChunk = -1;

        public int Seed => _seed;
        public InfiniteRoadProfile Profile => _profile;
        public int HighestBoundaryChunk => _boundaries.Count - 2;

        public RoadSplineChain(InfiniteRoadProfile profile, int seed)
        {
            _profile = profile;
            _seed = seed;

            _boundaries.Add(new RoadBoundaryState
            {
                X = 0.0,
                Y = 0.0,
                Z = profile != null ? profile.StarterStartZ : -24.0,
                ArcLength = 0.0,
                YawRad = 0f,
                Curvature = 0f,
                Grade = 0f
            });
        }

        public RoadBoundaryState GetChunkStart(int chunkIndex)
        {
            if (chunkIndex == -1)
            {
                double len = _profile.ChunkLength;
                return new RoadBoundaryState
                {
                    X = 0.0,
                    Y = 0.0,
                    Z = _profile.StarterStartZ - len,
                    ArcLength = -len,
                    YawRad = 0f,
                    Curvature = 0f,
                    Grade = 0f
                };
            }

            if (chunkIndex < 0)
            {
                chunkIndex = 0;
            }

            EnsureBoundary(chunkIndex);
            return _boundaries[chunkIndex];
        }

        public RoadBoundaryState GetChunkEnd(int chunkIndex)
        {
            if (chunkIndex == -1)
            {
                return _boundaries[0];
            }

            if (chunkIndex < 0)
            {
                chunkIndex = 0;
            }

            EnsureBoundary(chunkIndex + 1);
            return _boundaries[chunkIndex + 1];
        }

        /// <summary>
        /// Returns deterministic world-space rays for all 4-way crossroads up to at least minMaxChunk,
        /// allowing InfiniteExpanseTerrain to continue every crossroad seamlessly East &amp; West to infinity.
        /// </summary>
        public List<CrossroadRay> GetActiveCrossroadRays(int minMaxChunk = 19)
        {
            if (_profile == null || !_profile.EnableBranchRoads)
            {
                _crossroadRayCache.Clear();
                return _crossroadRayCache;
            }

            int targetMax = Mathf.Max(minMaxChunk, HighestBoundaryChunk + 2);
            if (_cachedRayMaxChunk >= targetMax && _crossroadRayCache.Count > 0)
            {
                return _crossroadRayCache;
            }

            _cachedRayMaxChunk = targetMax;
            _crossroadRayCache.Clear();
            float chunkLen = Mathf.Max(40f, _profile.ChunkLength);

            for (int c = RoadBranchSystem.FirstCrossroadChunk; c <= targetMax; c++)
            {
                if (!RoadBranchSystem.TryGetCrossroadInChunk(_seed, _profile, c, out CrossroadSpec cr))
                {
                    continue;
                }

                EnsureBoundary(c);
                float sLocal = Mathf.Clamp((float)(cr.ArcLength - c * (double)chunkLen), 4f, chunkLen - 4f);
                RoadSample s = EvaluateSampleAt(c, sLocal);
                _crossroadRayCache.Add(new CrossroadRay
                {
                    ChunkIndex = c,
                    OriginX = s.X,
                    OriginZ = s.Z,
                    OriginY = (float)s.Y,
                    DirX = s.RightHoriz.x,
                    DirZ = s.RightHoriz.z,
                    FwdX = s.Forward.x,
                    FwdZ = s.Forward.z,
                    HalfWidth = cr.HalfWidth,
                    IsPaved = cr.IsPaved
                });
            }

            return _crossroadRayCache;
        }

        public RoadSample[] GetChunkSamples(int chunkIndex)
        {
            if (_sampleCache.TryGetValue(chunkIndex, out var cached))
            {
                return cached;
            }

            RoadSample[] samples = BuildChunkSamples(chunkIndex, out RoadBoundaryState endState);
            if (chunkIndex >= 0 && chunkIndex == _boundaries.Count - 1)
            {
                _boundaries.Add(endState);
            }

            _sampleCache[chunkIndex] = samples;
            return samples;
        }

        public void PruneCacheOutside(int minChunk, int maxChunk)
        {
            if (_sampleCache.Count <= (maxChunk - minChunk + 10))
            {
                return;
            }

            var toRemove = new List<int>();
            foreach (var kv in _sampleCache)
            {
                if (kv.Key < minChunk - 2 || kv.Key > maxChunk + 2)
                {
                    toRemove.Add(kv.Key);
                }
            }

            for (int i = 0; i < toRemove.Count; i++)
            {
                _sampleCache.Remove(toRemove[i]);
            }
        }

        public RoadSample EvaluateSampleAt(int chunkIndex, float sLocal)
        {
            RoadSample[] samples = GetChunkSamples(chunkIndex);
            float chunkLen = _profile.ChunkLength;
            float tNorm = Mathf.Clamp01(sLocal / Mathf.Max(0.001f, chunkLen));
            float fIdx = tNorm * (samples.Length - 1);
            int i0 = Mathf.Clamp(Mathf.FloorToInt(fIdx), 0, samples.Length - 1);
            int i1 = Mathf.Min(i0 + 1, samples.Length - 1);
            float frac = fIdx - i0;

            return LerpSample(samples[i0], samples[i1], frac);
        }

        public RoadSample ExtrapolateBoundary(RoadSample boundary, float ds)
        {
            float yaw = boundary.YawRad + boundary.Curvature * ds;
            float sinY = Mathf.Sin(yaw);
            float cosY = Mathf.Cos(yaw);
            float y = (float)boundary.Y + boundary.Grade * ds;

            float bank = ComputeBankAngle(boundary.Curvature);
            return MakeSample(
                boundary.X + sinY * ds,
                y,
                boundary.Z + cosY * ds,
                boundary.ArcLength + ds,
                yaw,
                boundary.Curvature,
                boundary.Grade,
                bank);
        }

        public int FindClosestChunk(double worldX, double worldZ, int hintChunk, out RoadSample closestSample)
        {
            int start = Mathf.Max(0, hintChunk - 2);
            int end = Mathf.Max(start + 2, hintChunk + 4);
            // Also check backstop (-1) if player walks behind the garage.
            bool includeBackstop = _profile.GenerateStarterBackstop && worldZ < _profile.StarterStartZ + 10.0;

            int bestChunk = Mathf.Max(0, hintChunk);
            double bestDistSq = double.MaxValue;
            RoadSample bestSample = GetChunkSamples(bestChunk)[0];

            if (includeBackstop)
            {
                TestChunkClosest(-1, worldX, worldZ, ref bestChunk, ref bestDistSq, ref bestSample);
            }

            for (int c = start; c <= end; c++)
            {
                EnsureBoundary(c);
                TestChunkClosest(c, worldX, worldZ, ref bestChunk, ref bestDistSq, ref bestSample);
            }

            // Fallback scan over all generated chunks if target teleported far away.
            if (bestDistSq > 320.0 * 320.0)
            {
                int maxKnown = Mathf.Max(0, _boundaries.Count - 2);
                for (int c = 0; c <= maxKnown; c++)
                {
                    if (c >= start && c <= end) continue;
                    TestChunkClosest(c, worldX, worldZ, ref bestChunk, ref bestDistSq, ref bestSample);
                }
            }

            closestSample = bestSample;
            return bestChunk;
        }

        /// <summary>
        /// Evaluates deterministic world-space desert terrain height relative to a road spine sample.
        /// Guarantees a clean roadbed beneath the asphalt, smooth shoulders/swales, rolling dunes,
        /// and 5-tier stepped sandstone mesas outside the corridor.
        /// </summary>
        public float EvaluateTerrainHeight(
            in RoadSample sample,
            float lateralDist,
            out float mudWeight,
            out float aoWeight,
            out float shoulderMask,
            out float heightAboveRoad)
        {
            double wx = sample.X + sample.RightHoriz.x * lateralDist;
            double wz = sample.Z + sample.RightHoriz.z * lateralDist;
            float absD = Mathf.Abs(lateralDist);

            float roadHalfW = _profile.RoadHalfWidth;
            float shoulderW = _profile.ShoulderWidth;
            float sinBank = Mathf.Sin(sample.BankRad);
            float roadEdgeY = (float)sample.Y + (lateralDist >= 0f ? -sinBank : sinBank) * roadHalfW;
            float roadCenterY = (float)sample.Y + (lateralDist * -sinBank);

            // Base desert dunes + stepped sandstone mesas using 64-bit-safe Perlin noise.
            float duneMacro = (DeterministicNoise.Perlin2D(wx * 0.011 + 41.3, wz * 0.011 + 17.9, _seed + 11) - 0.36f) * _profile.DuneAmplitude;
            float duneDetail = (DeterministicNoise.Perlin2D(wx * 0.032 + 11.1, wz * 0.032 + 93.4, _seed + 29) - 0.5f) * _profile.DuneDetailAmplitude;

            float mesaMask = DeterministicNoise.SmoothStep01(_profile.MesaStartDist, _profile.MesaFullDist, absD);
            float mesaNoise = DeterministicNoise.Perlin2D(wx * 0.0085 + 7.2, wz * 0.0075 + 53.8, _seed + 53);
            float scaled = mesaNoise * 5f;
            float stepped = Mathf.Floor(scaled) / 5f + DeterministicNoise.SmoothStep01(0.65f, 0.95f, scaled - Mathf.Floor(scaled)) * 0.2f;
            float mesaH = Mathf.Max(0f, (stepped - 0.28f) * _profile.MesaHeight) * mesaMask;

            // Flatten around the starter garage, showcase lineup, Minol station, & abandoned garage apron so everything sits cleanly.
            float flatten = DeterministicNoise.SmoothStep01(_profile.CorridorClearWidth, _profile.TerrainBlendEndWidth, absD);
            double starterMinZ = _profile.StarterStartZ - 10.0;
            double starterMaxZ = Math.Max(_profile.StarterStartZ + _profile.StarterFlatLength * 0.72, 48.0);
            if (wz > starterMinZ - 26.0 && wz < starterMaxZ + 26.0)
            {
                float dX = Mathf.Abs((float)wx) - 38f;
                float dZ = Mathf.Max((float)(starterMinZ - wz), (float)(wz - starterMaxZ));
                float spawnDist = Mathf.Max(dX, dZ);
                float spawnClear = Mathf.Clamp01(spawnDist / 26f);
                flatten = Mathf.Min(flatten, spawnClear);
            }

            // Deterministic pad flattening for every procedural Gas Station and Abandoned Building along the highway.
            EncounterDatabase encDb = _profile.EncounterDatabase;
            if (encDb != null && sample.ArcLength > 0.0)
            {
                float chunkLen = Mathf.Max(1f, _profile.ChunkLength);
                int approxChunk = Mathf.FloorToInt((float)(sample.ArcLength / chunkLen));
                for (int ci = Mathf.Max(1, approxChunk - 1); ci <= approxChunk + 1; ci++)
                {
                    float sInChunk = (float)(sample.ArcLength - ci * (double)chunkLen);
                    if (RoadEncounterSpawner.IsGasStationChunk(ci, encDb))
                    {
                        float dsPad = Mathf.Abs(sInChunk - chunkLen * 0.5f) - 16f;
                        float ddPad = Mathf.Abs(lateralDist - (roadHalfW + 14.5f)) - 14f;
                        float dist = Mathf.Max(dsPad, ddPad);
                        if (dist < 14f)
                        {
                            flatten = Mathf.Min(flatten, DeterministicNoise.SmoothStep01(0f, 14f, dist));
                        }
                    }
                    else if (RoadEncounterSpawner.IsAbandonedBuildingChunk(ci, _seed, chunkLen, encDb, out float bSide, out float bS))
                    {
                        float dsPad = Mathf.Abs(sInChunk - bS) - 9f;
                        float ddPad = Mathf.Abs(lateralDist - bSide * (roadHalfW + 13.5f)) - 9f;
                        float dist = Mathf.Max(dsPad, ddPad);
                        if (dist < 12f)
                        {
                            flatten = Mathf.Min(flatten, DeterministicNoise.SmoothStep01(0f, 12f, dist));
                        }
                    }
                }
            }

            // Branching side road / bypass loop / dirt spur carving & POI pad flattening.
            float branchShoulderBoost = 0f;
            float branchRecessY = 0f;
            bool onBranchSurface = false;
            if (_profile.EnableBranchRoads && sample.ArcLength > 10.0)
            {
                RoadBranchSystem.EvaluateTerrainModification(
                    _seed, _profile, sample.ArcLength, lateralDist,
                    out float branchFlatten, out branchShoulderBoost, out branchRecessY, out onBranchSurface);
                flatten = Mathf.Min(flatten, branchFlatten);
            }

            // Scenic canyon backstop cliff rising smoothly behind the starter garage.
            float backCliff = 0f;
            float backCutoff = _profile.StarterStartZ - 14f;
            if (wz < backCutoff)
            {
                float backT = DeterministicNoise.SmoothStep01(backCutoff, backCutoff - 75f, (float)wz);
                float cliffNoise = DeterministicNoise.Perlin2D(wx * 0.02 + 3.7, wz * 0.02 + 9.1, _seed + 71);
                float roadBackMask = DeterministicNoise.SmoothStep01(8.0f, 22.0f, absD);
                // Keep the backstop highway corridor clear right behind garage, let cliffs frame both sides and far end.
                float farCap = DeterministicNoise.SmoothStep01(backCutoff - 42f, backCutoff - 105f, (float)wz);
                backCliff = backT * Mathf.Max(roadBackMask, farCap) * (12f + cliffNoise * 22f);
            }

            float rawOffset = (duneMacro + duneDetail + mesaH) * flatten + backCliff;
            float y;

            if (absD <= roadHalfW)
            {
                // Tuck terrain cleanly under the crowned asphalt roadbed mesh.
                y = roadCenterY - 0.14f;
            }
            else if (absD <= roadHalfW + shoulderW)
            {
                // Smooth gravel shoulder transitioning into a subtle drainage swale.
                float t = (absD - roadHalfW) / Mathf.Max(0.1f, shoulderW);
                float swale = Mathf.Sin(t * Mathf.PI) * _profile.RoadsideDitchDepth * Mathf.Clamp01(flatten + 0.35f);
                y = roadEdgeY - 0.04f - swale + rawOffset * (t * 0.25f);
            }
            else
            {
                float tOut = DeterministicNoise.SmoothStep01(roadHalfW + shoulderW, _profile.TerrainBlendEndWidth, absD);
                float ditchReturn = Mathf.Lerp(roadEdgeY - 0.08f, (float)sample.Y - 0.05f, tOut);
                y = ditchReturn + rawOffset;
            }

            if (onBranchSurface && absD > roadHalfW)
            {
                y -= branchRecessY;
            }

            // Vertex splat weights for RoadTrip_DesertSplat.shader:
            // R = mud/wet gravel patch, G = cavity/AO, B = road shoulder mask, A = relative height above road.
            float shoulder = 1f - DeterministicNoise.SmoothStep01(roadHalfW + 0.2f, roadHalfW + shoulderW + 4.5f, absD);
            shoulder = Mathf.Max(shoulder, branchShoulderBoost);
            float patchNoise = DeterministicNoise.Perlin2D(wx * 0.045, wz * 0.045, _seed + 97);
            float ao = Mathf.Clamp01(1f - Mathf.Abs(patchNoise - 0.5f) * 0.45f);

            // Smoothly blend outer edge of highway ribbon (112..164m) to pure world-space desert height
            // so InfiniteExpanseTerrain meets the ribbon seamlessly with zero cliff step!
            float outerBlend = DeterministicNoise.SmoothStep01(112f, 164f, absD);
            if (outerBlend > 0.0001f)
            {
                float worldY = EvaluateWorldDesertHeight(wx, wz, _seed, _profile, out float wMud, out float wAo, out _);
                y = Mathf.Lerp(y, worldY, outerBlend);
                shoulder *= (1f - outerBlend * 0.85f);
                ao = Mathf.Lerp(ao, wAo, outerBlend);

                // Keep crossroad corridor carved identically to InfiniteExpanseTerrain across the 112..175m seam!
                if (_profile.EnableBranchRoads && sample.ArcLength > 10.0)
                {
                    int approxC = Mathf.FloorToInt((float)(sample.ArcLength / Mathf.Max(40f, _profile.ChunkLength)));
                    if (RoadBranchSystem.TryGetCrossroadInChunk(_seed, _profile, approxC, out CrossroadSpec crNear))
                    {
                        float dsNear = Mathf.Abs((float)(sample.ArcLength - crNear.ArcLength));
                        if (dsNear < crNear.HalfWidth + 28f)
                        {
                            double centerWx = sample.X + sample.RightHoriz.x * lateralDist;
                            double centerWz = sample.Z + sample.RightHoriz.z * lateralDist;
                            float desertRayY = EvaluateWorldDesertHeight(centerWx, centerWz, _seed, _profile, out _, out _, out _) * 0.35f;
                            float rayBlend = DeterministicNoise.SmoothStep01(18f, 130f, absD);
                            float crTargetY = Mathf.Lerp((float)sample.Y, desertRayY, rayBlend);
                            float tCarve = 1f - DeterministicNoise.SmoothStep01(crNear.HalfWidth + 10f, crNear.HalfWidth + 28f, dsNear);
                            y = Mathf.Lerp(y, crTargetY - 0.55f, tCarve * outerBlend);
                            shoulder = Mathf.Max(shoulder, 1f - DeterministicNoise.SmoothStep01(crNear.HalfWidth + 0.5f, crNear.HalfWidth + 9.0f, dsNear));
                            if (dsNear <= crNear.HalfWidth + 12.0f)
                            {
                                y = Mathf.Min(y, crTargetY - 0.55f);
                            }
                        }
                    }
                }

                float rel = Mathf.Max(0f, y);
                mudWeight = Mathf.Lerp(DeterministicNoise.SmoothStep01(0.74f, 0.90f, patchNoise) * (1f - shoulder) * 0.25f, wMud, outerBlend);
                aoWeight = ao;
                shoulderMask = shoulder;
                heightAboveRoad = Mathf.Lerp(Mathf.Max(0f, y - (float)sample.Y), rel, outerBlend);
                return y;
            }

            float relAboveRoad = Mathf.Max(0f, y - (float)sample.Y);

            mudWeight = DeterministicNoise.SmoothStep01(0.74f, 0.90f, patchNoise) * (1f - shoulder) * 0.25f * (relAboveRoad < 1.2f ? 1f : 0f);
            aoWeight = ao;
            shoulderMask = shoulder;
            heightAboveRoad = relAboveRoad;
            return y;
        }

        /// <summary>
        /// Pure world-space desert height function shared identically by InfiniteExpanseTerrain
        /// and the outer edge of RoadSplineChain so 360-degree terrain tiles stitch seamlessly.
        /// </summary>
        public static float EvaluateWorldDesertHeight(
            double wx,
            double wz,
            int seed,
            InfiniteRoadProfile profile,
            out float mudWeight,
            out float aoWeight,
            out float relHeight)
        {
            float duneAmp = profile != null ? profile.DuneAmplitude : 9.5f;
            float detailAmp = profile != null ? profile.DuneDetailAmplitude : 2.4f;
            float mesaHMax = profile != null ? profile.MesaHeight : 42f;

            float duneMacro = (DeterministicNoise.Perlin2D(wx * 0.011 + 41.3, wz * 0.011 + 17.9, seed + 11) - 0.36f) * duneAmp;
            float duneDetail = (DeterministicNoise.Perlin2D(wx * 0.032 + 11.1, wz * 0.032 + 93.4, seed + 29) - 0.5f) * detailAmp;
            float mesaNoise = DeterministicNoise.Perlin2D(wx * 0.0085 + 7.2, wz * 0.0075 + 53.8, seed + 53);
            float scaled = mesaNoise * 5f;
            float stepped = Mathf.Floor(scaled) / 5f + DeterministicNoise.SmoothStep01(0.65f, 0.95f, scaled - Mathf.Floor(scaled)) * 0.2f;
            float mesaH = Mathf.Max(0f, (stepped - 0.28f) * mesaHMax) * 0.85f;

            float y = duneMacro + duneDetail + mesaH - 0.05f;
            float patchNoise = DeterministicNoise.Perlin2D(wx * 0.045, wz * 0.045, seed + 97);
            mudWeight = DeterministicNoise.SmoothStep01(0.74f, 0.90f, patchNoise) * 0.25f * (y < 1.2f ? 1f : 0f);
            aoWeight = Mathf.Clamp01(1f - Mathf.Abs(patchNoise - 0.5f) * 0.45f);
            relHeight = Mathf.Max(0f, y);
            return y;
        }

        private void EnsureBoundary(int index)
        {
            while (_boundaries.Count <= index)
            {
                int c = _boundaries.Count - 1;
                RoadSample[] samples = BuildChunkSamples(c, out RoadBoundaryState endState);
                _boundaries.Add(endState);
                _sampleCache[c] = samples;
            }
        }

        private RoadSample[] BuildChunkSamples(int chunkIndex, out RoadBoundaryState endState)
        {
            int n = _profile.SamplesPerChunk;
            float chunkLen = _profile.ChunkLength;
            float ds = chunkLen / n;
            RoadSample[] samples = new RoadSample[n + 1];

            if (chunkIndex == -1)
            {
                double startZ = _profile.StarterStartZ - chunkLen;
                for (int j = 0; j <= n; j++)
                {
                    float s = j * ds;
                    samples[j] = MakeSample(0.0, 0.0, startZ + s, -chunkLen + s, 0f, 0f, 0f, 0f);
                }

                endState = _boundaries[0];
                return samples;
            }

            RoadBoundaryState start = _boundaries[chunkIndex];
            ComputeChunkTargets(chunkIndex, start, out float midCurv, out float endCurv, out float midGrade, out float endGrade);

            float maxYawRad = _profile.MaxYawFromForwardDeg * Mathf.Deg2Rad;
            bool starterChunk = (chunkIndex == 0 && _profile.KeepStarterFlat);
            float flatLen = starterChunk ? Mathf.Clamp(_profile.StarterFlatLength, 0f, chunkLen * 0.85f) : 0f;

            double x = start.X;
            double y = start.Y;
            double z = start.Z;
            double arc = start.ArcLength;
            float yaw = start.YawRad;
            float curv = start.Curvature;
            float grade = start.Grade;

            samples[0] = MakeSample(x, y, z, arc, yaw, curv, grade, ComputeBankAngle(curv));

            for (int j = 0; j < n; j++)
            {
                float s0 = j * ds;
                float sMid = s0 + ds * 0.5f;
                float s1 = s0 + ds;

                float c0 = EvalParam(start.Curvature, midCurv, endCurv, s0, chunkLen, flatLen, starterChunk);
                float cMid = EvalParam(start.Curvature, midCurv, endCurv, sMid, chunkLen, flatLen, starterChunk);
                float c1 = EvalParam(start.Curvature, midCurv, endCurv, s1, chunkLen, flatLen, starterChunk);

                float g0 = EvalParam(start.Grade, midGrade, endGrade, s0, chunkLen, flatLen, starterChunk);
                float gMid = EvalParam(start.Grade, midGrade, endGrade, sMid, chunkLen, flatLen, starterChunk);
                float g1 = EvalParam(start.Grade, midGrade, endGrade, s1, chunkLen, flatLen, starterChunk);

                // RK2 midpoint integration for smooth, drift-free curves and hills.
                float yawMid = ClampYawSoft(yaw + c0 * ds * 0.5f, maxYawRad);
                float horizScale = 1f / Mathf.Sqrt(1f + gMid * gMid);
                float dsHoriz = ds * horizScale;

                x += Math.Sin(yawMid) * dsHoriz;
                z += Math.Cos(yawMid) * dsHoriz;
                y += gMid * dsHoriz;
                arc += ds;

                float yawNext = yaw + cMid * ds;
                if (yawNext > maxYawRad)
                {
                    yawNext = maxYawRad;
                    c1 = Mathf.Min(c1, 0f);
                }
                else if (yawNext < -maxYawRad)
                {
                    yawNext = -maxYawRad;
                    c1 = Mathf.Max(c1, 0f);
                }

                yaw = yawNext;
                curv = c1;
                grade = g1;

                samples[j + 1] = MakeSample(x, y, z, arc, yaw, curv, grade, ComputeBankAngle(curv));
            }

            // Clamp final boundary curvature/grade smoothly so next chunk stays well-behaved.
            float finalCurv = curv;
            if (Mathf.Abs(yaw) >= maxYawRad * 0.96f)
            {
                finalCurv = -Mathf.Sign(yaw) * Mathf.Abs(curv) * 0.3f;
            }

            endState = new RoadBoundaryState
            {
                X = x,
                Y = y,
                Z = z,
                ArcLength = arc,
                YawRad = yaw,
                Curvature = finalCurv,
                Grade = grade
            };

            return samples;
        }

        private void ComputeChunkTargets(
            int chunkIndex,
            RoadBoundaryState start,
            out float midCurv,
            out float endCurv,
            out float midGrade,
            out float endGrade)
        {
            float maxCurv = _profile.MaxCurvatureRadPerMeter;
            float maxYawRad = _profile.MaxYawFromForwardDeg * Mathf.Deg2Rad;
            float maxGrade = _profile.MaxGrade;

            // Deterministic horizontal curvature with occasional straight stretches and smooth yaw restoring bias.
            float straightRoll = DeterministicNoise.Hash01(_seed, chunkIndex, 13);
            bool isStraight = straightRoll < _profile.StraightStretchChance;
            float rawMidC = isStraight ? 0f : DeterministicNoise.SignedHash(_seed, chunkIndex, 17) * maxCurv;
            float rawEndC = isStraight ? 0f : DeterministicNoise.SignedHash(_seed, chunkIndex, 23) * maxCurv * 0.9f;

            // Gentle restoring bias when heading drifts far from +Z.
            float yawNorm = start.YawRad / Mathf.Max(0.1f, maxYawRad);
            if (Mathf.Abs(yawNorm) > 0.55f)
            {
                float restore = -Mathf.Sign(yawNorm) * DeterministicNoise.SmoothStep01(0.55f, 0.95f, Mathf.Abs(yawNorm));
                rawMidC = Mathf.Lerp(rawMidC, restore * maxCurv, 0.72f);
                rawEndC = Mathf.Lerp(rawEndC, restore * maxCurv * 0.85f, 0.78f);
            }

            // Guarantee visible sweeping curve & hill right after starter flat zone on chunk 0!
            if (chunkIndex == 0 && _profile.KeepStarterFlat)
            {
                float signC = DeterministicNoise.Hash01(_seed, 0, 31) >= 0.5f ? 1f : -1f;
                endCurv = signC * maxCurv * (0.58f + 0.32f * DeterministicNoise.Hash01(_seed, 0, 37));
                midCurv = endCurv * 0.5f;

                float signG = DeterministicNoise.Hash01(_seed, 0, 41) >= 0.3f ? 1f : -1f;
                endGrade = signG * maxGrade * (0.48f + 0.35f * DeterministicNoise.Hash01(_seed, 0, 43));
                midGrade = endGrade * 0.5f;
                return;
            }

            midCurv = Mathf.Clamp(rawMidC, -maxCurv, maxCurv);
            endCurv = Mathf.Clamp(rawEndC, -maxCurv, maxCurv);

            // Deterministic grade (uphill/downhill) with elevation restoring bias.
            float flatRoll = DeterministicNoise.Hash01(_seed, chunkIndex, 47);
            bool isFlat = flatRoll < _profile.FlatStretchChance;
            float rawMidG = isFlat ? 0f : DeterministicNoise.SignedHash(_seed, chunkIndex, 53) * maxGrade;
            float rawEndG = isFlat ? 0f : DeterministicNoise.SignedHash(_seed, chunkIndex, 59) * maxGrade * 0.9f;

            float elevSpan = Mathf.Max(1f, _profile.MaxElevation - _profile.MinElevation);
            float elevNorm = ((float)start.Y - _profile.MinElevation) / elevSpan;
            if (elevNorm > 0.74f)
            {
                float tDown = DeterministicNoise.SmoothStep01(0.74f, 0.98f, elevNorm);
                rawMidG = Mathf.Lerp(rawMidG, -maxGrade * 0.85f, tDown * 0.8f);
                rawEndG = Mathf.Lerp(rawEndG, -maxGrade * 0.75f, tDown * 0.85f);
            }
            else if (elevNorm < 0.24f)
            {
                float tUp = DeterministicNoise.SmoothStep01(0.24f, 0.02f, elevNorm);
                rawMidG = Mathf.Lerp(rawMidG, maxGrade * 0.85f, tUp * 0.8f);
                rawEndG = Mathf.Lerp(rawEndG, maxGrade * 0.75f, tUp * 0.85f);
            }

            midGrade = Mathf.Clamp(rawMidG, -maxGrade, maxGrade);
            endGrade = Mathf.Clamp(rawEndG, -maxGrade, maxGrade);
        }

        private static float EvalParam(float start, float mid, float end, float s, float chunkLen, float flatLen, bool starterFlat)
        {
            if (starterFlat)
            {
                if (s <= flatLen) return 0f;
                float u = (s - flatLen) / Mathf.Max(0.001f, chunkLen - flatLen);
                return Mathf.Lerp(0f, end, DeterministicNoise.SmoothStep5(u));
            }

            float t = Mathf.Clamp01(s / Mathf.Max(0.001f, chunkLen));
            if (t < 0.5f)
            {
                return Mathf.Lerp(start, mid, DeterministicNoise.SmoothStep5(t * 2f));
            }

            return Mathf.Lerp(mid, end, DeterministicNoise.SmoothStep5((t - 0.5f) * 2f));
        }

        private float ComputeBankAngle(float curvature)
        {
            float maxBankRad = _profile.MaxBankAngleDeg * Mathf.Deg2Rad;
            return Mathf.Clamp(curvature * _profile.BankingFactor, -maxBankRad, maxBankRad);
        }

        private static float ClampYawSoft(float yaw, float maxYaw)
        {
            if (yaw > maxYaw) return maxYaw;
            if (yaw < -maxYaw) return -maxYaw;
            return yaw;
        }

        private void TestChunkClosest(
            int chunkIndex,
            double worldX,
            double worldZ,
            ref int bestChunk,
            ref double bestDistSq,
            ref RoadSample bestSample)
        {
            RoadSample[] samples = GetChunkSamples(chunkIndex);
            // Step by 2 for fast search, then refine neighbors.
            for (int i = 0; i < samples.Length; i += 2)
            {
                double dx = samples[i].X - worldX;
                double dz = samples[i].Z - worldZ;
                double dSq = dx * dx + dz * dz;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestChunk = chunkIndex;
                    bestSample = samples[i];
                }
            }

            int last = samples.Length - 1;
            double ldx = samples[last].X - worldX;
            double ldz = samples[last].Z - worldZ;
            double ldSq = ldx * ldx + ldz * ldz;
            if (ldSq < bestDistSq)
            {
                bestDistSq = ldSq;
                bestChunk = chunkIndex;
                bestSample = samples[last];
            }
        }

        private static RoadSample MakeSample(
            double x, double y, double z, double arc,
            float yawRad, float curvature, float grade, float bankRad)
        {
            float sinY = Mathf.Sin(yawRad);
            float cosY = Mathf.Cos(yawRad);
            Vector3 horizFwd = new Vector3(sinY, 0f, cosY);
            Vector3 rightHoriz = new Vector3(cosY, 0f, -sinY);
            Vector3 tangent = new Vector3(sinY, grade, cosY).normalized;
            Vector3 upUnbanked = Vector3.Cross(tangent, rightHoriz).normalized;
            Vector3 rightBanked = rightHoriz * Mathf.Cos(bankRad) + upUnbanked * (-Mathf.Sin(bankRad));
            Vector3 roadUp = Vector3.Cross(tangent, rightBanked).normalized;

            if (roadUp.y < 0f)
            {
                roadUp = -roadUp;
            }

            return new RoadSample
            {
                X = x,
                Y = y,
                Z = z,
                ArcLength = arc,
                YawRad = yawRad,
                Curvature = curvature,
                Grade = grade,
                BankRad = bankRad,
                Forward = horizFwd,
                RightHoriz = rightHoriz,
                RoadUp = roadUp
            };
        }

        private static RoadSample LerpSample(in RoadSample a, in RoadSample b, float t)
        {
            float yaw = Mathf.Lerp(a.YawRad, b.YawRad, t);
            float curv = Mathf.Lerp(a.Curvature, b.Curvature, t);
            float grade = Mathf.Lerp(a.Grade, b.Grade, t);
            float bank = Mathf.Lerp(a.BankRad, b.BankRad, t);
            return MakeSample(
                a.X + (b.X - a.X) * t,
                a.Y + (b.Y - a.Y) * t,
                a.Z + (b.Z - a.Z) * t,
                a.ArcLength + (b.ArcLength - a.ArcLength) * t,
                yaw,
                curv,
                grade,
                bank);
        }
    }
}
