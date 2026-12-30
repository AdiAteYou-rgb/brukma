using System;
using System.Collections.Generic;
using RoadTrip.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace RoadTrip.World
{
    public sealed class RoadChunkInstance
    {
        public int ChunkIndex { get; }
        public GameObject Root { get; }
        public List<Mesh> OwnedMeshes { get; }
        public RoadBoundaryState StartState { get; }
        public RoadBoundaryState EndState { get; }

        public RoadChunkInstance(
            int chunkIndex,
            GameObject root,
            List<Mesh> ownedMeshes,
            RoadBoundaryState startState,
            RoadBoundaryState endState)
        {
            ChunkIndex = chunkIndex;
            Root = root;
            OwnedMeshes = ownedMeshes;
            StartState = startState;
            EndState = endState;
        }

        public void Dispose(bool immediate)
        {
            if (OwnedMeshes != null)
            {
                for (int i = 0; i < OwnedMeshes.Count; i++)
                {
                    Mesh m = OwnedMeshes[i];
                    if (m == null) continue;
                    if (immediate) UnityEngine.Object.DestroyImmediate(m);
                    else UnityEngine.Object.Destroy(m);
                }
                OwnedMeshes.Clear();
            }

            if (Root != null)
            {
                if (immediate) UnityEngine.Object.DestroyImmediate(Root);
                else UnityEngine.Object.Destroy(Root);
            }
        }
    }

    /// <summary>
    /// Builds one complete deterministic highway chunk with:
    /// - Seamless curved/banked asphalt mesh + MeshCollider + RoadSurface(Asphalt)
    /// - Seamless displaced desert terrain ribbon + MeshCollider + RoadSurface(Dirt)
    /// - Combined continuous arc-length road markings (dashed center + edge lines)
    /// - Roadside marker posts (BoxCollider)
    /// - Poisson-scattered fractal desert trees (trunk CapsuleCollider)
    /// - Poisson-scattered displaced sandstone boulders (convex MeshCollider)
    /// - Combined Poisson-scattered backlit SSS fern/scrub clusters (1 draw call)
    /// - Subtle volumetric god-ray sunbeams aligned to the scene sun
    /// </summary>
    public static class RoadChunkBuilder
    {
        private const int RoadCrossVerts = 7;

        public static RoadChunkInstance BuildChunk(
            int chunkIndex,
            RoadSplineChain spline,
            InfiniteRoadProfile profile,
            Vector3 originOffset,
            Transform parent,
            bool includeColliders,
            bool isEditorPreview = false)
        {
            RoadSample[] samples = spline.GetChunkSamples(chunkIndex);
            RoadBoundaryState startState = spline.GetChunkStart(chunkIndex);
            RoadBoundaryState endState = spline.GetChunkEnd(chunkIndex);
            var ownedMeshes = new List<Mesh>(6);

            string chunkName = chunkIndex == -1 ? "RoadChunk_Backstop" : $"RoadChunk_{chunkIndex:0000}";
            var root = new GameObject(chunkName);
            if (isEditorPreview) root.hideFlags = HideFlags.DontSave;
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(
                (float)(startState.X - originOffset.x),
                (float)(startState.Y - originOffset.y),
                (float)(startState.Z - originOffset.z));

            Vector3 anchorDoubleOffset = new Vector3(
                (float)startState.X,
                (float)startState.Y,
                (float)startState.Z);

            // 1) Displaced Desert Terrain Ribbon (with seam-matching finite-difference normals).
            Mesh terrainMesh = BuildTerrainMesh(chunkIndex, samples, spline, profile, startState, isEditorPreview);
            ownedMeshes.Add(terrainMesh);
            var terrainGo = CreateChild(root.transform, "Terrain", isEditorPreview);
            terrainGo.AddComponent<MeshFilter>().sharedMesh = terrainMesh;
            var terrainMr = terrainGo.AddComponent<MeshRenderer>();
            terrainMr.sharedMaterial = profile.TerrainMaterial;
            terrainMr.shadowCastingMode = ShadowCastingMode.On;
            terrainMr.receiveShadows = true;
            if (includeColliders)
            {
                var mc = terrainGo.AddComponent<MeshCollider>();
                mc.convex = false;
                mc.sharedMesh = terrainMesh;
                terrainGo.AddComponent<RoadSurface>().Configure(SurfaceType.Dirt, 0.68f, 0.032f, 0.22f);
            }

            // 2) Curved, Crowned, Banked Asphalt Highway.
            Mesh roadMesh = BuildRoadMesh(chunkIndex, samples, profile, startState, isEditorPreview);
            ownedMeshes.Add(roadMesh);
            var roadGo = CreateChild(root.transform, "RoadAsphalt", isEditorPreview);
            roadGo.AddComponent<MeshFilter>().sharedMesh = roadMesh;
            var roadMr = roadGo.AddComponent<MeshRenderer>();
            roadMr.sharedMaterial = profile.RoadAsphaltMaterial;
            roadMr.shadowCastingMode = ShadowCastingMode.Off;
            roadMr.receiveShadows = true;
            if (includeColliders)
            {
                var mc = roadGo.AddComponent<MeshCollider>();
                mc.convex = false;
                mc.sharedMesh = roadMesh;
                roadGo.AddComponent<RoadSurface>().Configure(SurfaceType.Asphalt, 1.0f, 0.014f, 0f);
            }

            // 3) Combined Continuous Road Markings (dashed center + left/right white edge stripes).
            if (profile.RoadLineMaterial != null)
            {
                Mesh markingsMesh = BuildRoadMarkingsMesh(chunkIndex, samples, profile, startState, isEditorPreview);
                if (markingsMesh != null)
                {
                    ownedMeshes.Add(markingsMesh);
                    var markGo = CreateChild(root.transform, "RoadMarkings", isEditorPreview);
                    markGo.AddComponent<MeshFilter>().sharedMesh = markingsMesh;
                    var markMr = markGo.AddComponent<MeshRenderer>();
                    markMr.sharedMaterial = profile.RoadLineMaterial;
                    markMr.shadowCastingMode = ShadowCastingMode.Off;
                    markMr.receiveShadows = true;
                }
            }

            // 4) Roadside Marker Posts (with BoxCollider, cleared at branch junctions!).
            if (profile.MarkerPostMaterial != null)
            {
                BuildMarkerPosts(chunkIndex, spline, samples, profile, startState, root.transform, ownedMeshes, includeColliders, isEditorPreview);
            }

            // 4b) Branching Side Roads & 4-Way Crossroads.
            if (chunkIndex >= 0 && profile.EnableBranchRoads)
            {
                BuildBranchRoads(chunkIndex, spline, profile, startState, root.transform, ownedMeshes, includeColliders, isEditorPreview);
                BuildCrossroad(chunkIndex, spline, profile, startState, root.transform, ownedMeshes, includeColliders, isEditorPreview);
            }

            // 5) Poisson-scattered Fractal & Multi-Species Desert Trees (with trunk CapsuleCollider).
            var treePositionsLocal = new List<Vector3>(24);
            if (profile.TreeMeshes != null && profile.TreeMeshes.Length > 0 && profile.MaxTreesPerChunk > 0)
            {
                BuildTrees(chunkIndex, spline, profile, startState, root.transform, includeColliders, isEditorPreview, treePositionsLocal);
            }

            // 6) Poisson-scattered Displaced Sandstone Boulders (with convex MeshCollider).
            if (profile.BoulderMeshes != null && profile.BoulderMeshes.Length > 0 && profile.MaxBouldersPerChunk > 0)
            {
                BuildBoulders(chunkIndex, spline, profile, startState, root.transform, includeColliders, isEditorPreview);
            }

            // 7) Combined Poisson-scattered Backlit SSS Desert Ferns/Scrub (1 draw call).
            if (profile.FernMeshes != null && profile.FernMeshes.Length > 0 && profile.MaxFernsPerChunk > 0 && profile.FoliageFernMaterial != null)
            {
                Mesh fernMesh = BuildCombinedFernsMesh(chunkIndex, spline, profile, startState, isEditorPreview);
                if (fernMesh != null)
                {
                    ownedMeshes.Add(fernMesh);
                    var fernGo = CreateChild(root.transform, "Ferns", isEditorPreview);
                    fernGo.AddComponent<MeshFilter>().sharedMesh = fernMesh;
                    var fernMr = fernGo.AddComponent<MeshRenderer>();
                    fernMr.sharedMaterial = profile.FoliageFernMaterial;
                    fernMr.shadowCastingMode = ShadowCastingMode.On;
                    fernMr.receiveShadows = true;
                }
            }

            // 7b) Combined Swaying Desert Grass Tufts (1 draw call, GPU wind wave animation!).
            if (profile.GrassMeshes != null && profile.GrassMeshes.Length > 0 && profile.MaxGrassPerChunk > 0 && profile.GrassMaterial != null)
            {
                Mesh grassMesh = BuildCombinedGrassMesh(chunkIndex, spline, profile, startState, isEditorPreview);
                if (grassMesh != null)
                {
                    ownedMeshes.Add(grassMesh);
                    var grassGo = CreateChild(root.transform, "Grass", isEditorPreview);
                    grassGo.AddComponent<MeshFilter>().sharedMesh = grassMesh;
                    var grassMr = grassGo.AddComponent<MeshRenderer>();
                    grassMr.sharedMaterial = profile.GrassMaterial;
                    grassMr.shadowCastingMode = ShadowCastingMode.Off;
                    grassMr.receiveShadows = true;
                }
            }

            // 8) Volumetric sunbeams slanting from scene sun across scenic tree clusters.
            if (chunkIndex >= 0 && profile.ShaftConeMesh != null && profile.VolumetricSunbeamMaterial != null && profile.SunbeamsPerChunk > 0 && treePositionsLocal.Count > 0)
            {
                BuildSunbeams(chunkIndex, spline, profile, root.transform, treePositionsLocal, isEditorPreview);
            }

            // 9) Deterministic Gas Stations, Abandoned Eastern Bloc Cars, Roadside Salvage & Branch POIs.
            if (chunkIndex > 0 && profile.EncounterDatabase != null)
            {
                RoadEncounterSpawner.SpawnForChunk(chunkIndex, spline, profile, startState, root.transform, isEditorPreview);
                if (profile.EnableBranchRoads)
                {
                    RoadEncounterSpawner.SpawnBranchEncounters(chunkIndex, spline, profile, startState, root.transform, isEditorPreview);
                }
            }

            _ = anchorDoubleOffset;
            return new RoadChunkInstance(chunkIndex, root, ownedMeshes, startState, endState);
        }

        private static Mesh BuildTerrainMesh(
            int chunkIndex,
            RoadSample[] samples,
            RoadSplineChain spline,
            InfiniteRoadProfile profile,
            RoadBoundaryState start,
            bool isEditorPreview)
        {
            float[] lateralOffsets = BuildTerrainLateralOffsets(profile);
            int nx = lateralOffsets.Length;
            int nz = samples.Length;
            float ds = profile.ChunkLength / (nz - 1);

            int vCount = nx * nz;
            var verts = new Vector3[vCount];
            var norms = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var cols = new Color[vCount];
            var tris = new int[(nx - 1) * (nz - 1) * 6];

            const float eps = 0.6f;

            for (int j = 0; j < nz; j++)
            {
                RoadSample s = samples[j];
                RoadSample sPrev = j > 0 ? samples[j - 1] : spline.ExtrapolateBoundary(s, -eps);
                RoadSample sNext = j < nz - 1 ? samples[j + 1] : spline.ExtrapolateBoundary(s, eps);
                float spanS = (j > 0 && j < nz - 1) ? (2f * ds) : (j == 0 ? (eps + ds) : (ds + eps));

                for (int i = 0; i < nx; i++)
                {
                    float d = lateralOffsets[i];
                    float y = spline.EvaluateTerrainHeight(s, d, out float mud, out float ao, out float shoulder, out float relH);

                    double wx = s.X + s.RightHoriz.x * d;
                    double wz = s.Z + s.RightHoriz.z * d;

                    // Analytical central differences using extrapolated neighbor samples at chunk boundaries
                    // guarantee identical vertex normals across chunk seams!
                    float yPrev = spline.EvaluateTerrainHeight(sPrev, d, out _, out _, out _, out _);
                    float yNext = spline.EvaluateTerrainHeight(sNext, d, out _, out _, out _, out _);
                    float yLeft = spline.EvaluateTerrainHeight(s, d - eps, out _, out _, out _, out _);
                    float yRight = spline.EvaluateTerrainHeight(s, d + eps, out _, out _, out _, out _);

                    Vector3 dPds = new Vector3(s.Forward.x, (yNext - yPrev) / spanS, s.Forward.z);
                    Vector3 dPdd = new Vector3(s.RightHoriz.x, (yRight - yLeft) / (2f * eps), s.RightHoriz.z);
                    Vector3 normal = Vector3.Cross(dPds, dPdd).normalized;
                    if (normal.y < 0f) normal = -normal;
                    if (normal.sqrMagnitude < 1e-6f) normal = Vector3.up;

                    int idx = j * nx + i;
                    verts[idx] = new Vector3((float)(wx - start.X), (float)(y - start.Y), (float)(wz - start.Z));
                    norms[idx] = normal;
                    uvs[idx] = new Vector2((float)(wx * 0.0625), (float)(wz * 0.0625));
                    cols[idx] = new Color(mud, ao, shoulder, Mathf.Clamp01(relH / 25f));
                }
            }

            int ti = 0;
            for (int j = 0; j < nz - 1; j++)
            {
                for (int i = 0; i < nx - 1; i++)
                {
                    int a = j * nx + i;
                    int b = a + 1;
                    int c = a + nx;
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }

            var mesh = new Mesh
            {
                name = $"TerrainChunkMesh_{chunkIndex}",
                indexFormat = vCount > 60000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            if (isEditorPreview) mesh.hideFlags = HideFlags.DontSave;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static float[] BuildTerrainLateralOffsets(InfiniteRoadProfile profile)
        {
            float halfRoad = profile.RoadHalfWidth;
            float shoulder = profile.ShoulderWidth;
            float halfTerrain = profile.TerrainHalfWidth;
            int halfCount = Mathf.Max(8, profile.CrossSectionHalfCount);

            // Symmetric non-uniform stations: dense near road edge & shoulder, wider out toward mesas.
            var rightSide = new List<float>(halfCount)
            {
                halfRoad * 0.5f,
                halfRoad,
                halfRoad + shoulder * 0.5f,
                halfRoad + shoulder
            };

            int outerSteps = Mathf.Max(4, halfCount - rightSide.Count);
            float startOuter = halfRoad + shoulder;
            for (int i = 1; i <= outerSteps; i++)
            {
                float t = i / (float)outerSteps;
                float dist = Mathf.Lerp(startOuter, halfTerrain, Mathf.Pow(t, 1.65f));
                rightSide.Add(dist);
            }

            var all = new float[rightSide.Count * 2 + 1];
            int mid = rightSide.Count;
            all[mid] = 0f;
            for (int i = 0; i < rightSide.Count; i++)
            {
                all[mid + 1 + i] = rightSide[i];
                all[mid - 1 - i] = -rightSide[i];
            }

            return all;
        }

        private static Mesh BuildRoadMesh(
            int chunkIndex,
            RoadSample[] samples,
            InfiniteRoadProfile profile,
            RoadBoundaryState start,
            bool isEditorPreview)
        {
            float halfW = profile.RoadHalfWidth;
            float crown = profile.RoadCrownHeight;
            float edgeDrop = profile.RoadEdgeDrop;

            float[] lat = { -halfW - 0.55f, -halfW, -halfW * 0.5f, 0f, halfW * 0.5f, halfW, halfW + 0.55f };
            float[] yOff = { -edgeDrop, 0f, crown * 0.72f, crown, crown * 0.72f, 0f, -edgeDrop };
            float[] wear = { 0.85f, 0.70f, 0.25f, 0.12f, 0.25f, 0.70f, 0.85f };
            float[] aoCol = { 0.74f, 0.90f, 0.96f, 0.98f, 0.96f, 0.90f, 0.74f };
            float[] dust = { 0.92f, 0.68f, 0.22f, 0.14f, 0.22f, 0.68f, 0.92f };

            int nz = samples.Length;
            int nx = RoadCrossVerts;
            var verts = new Vector3[nx * nz];
            var norms = new Vector3[nx * nz];
            var uvs = new Vector2[nx * nz];
            var cols = new Color[nx * nz];
            var tris = new int[(nx - 1) * (nz - 1) * 6];

            for (int j = 0; j < nz; j++)
            {
                RoadSample s = samples[j];
                float sinB = Mathf.Sin(s.BankRad);
                float cosB = Mathf.Cos(s.BankRad);
                float arcV = (float)(s.ArcLength * 0.125);

                for (int i = 0; i < nx; i++)
                {
                    float d = lat[i];
                    float localX = d * cosB;
                    float localY = -d * sinB + yOff[i];

                    double wx = s.X + s.RightHoriz.x * localX;
                    double wy = s.Y + localY;
                    double wz = s.Z + s.RightHoriz.z * localX;

                    int idx = j * nx + i;
                    verts[idx] = new Vector3((float)(wx - start.X), (float)(wy - start.Y), (float)(wz - start.Z));
                    norms[idx] = s.RoadUp;
                    uvs[idx] = new Vector2((d + halfW) / (halfW * 2f), arcV);
                    cols[idx] = new Color(wear[i], aoCol[i], dust[i], 1f);
                }
            }

            int ti = 0;
            for (int j = 0; j < nz - 1; j++)
            {
                for (int i = 0; i < nx - 1; i++)
                {
                    int a = j * nx + i;
                    int b = a + 1;
                    int c = a + nx;
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }

            var mesh = new Mesh { name = $"RoadAsphaltMesh_{chunkIndex}" };
            if (isEditorPreview) mesh.hideFlags = HideFlags.DontSave;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildRoadMarkingsMesh(
            int chunkIndex,
            RoadSample[] samples,
            InfiniteRoadProfile profile,
            RoadBoundaryState start,
            bool isEditorPreview)
        {
            var verts = new List<Vector3>(512);
            var norms = new List<Vector3>(512);
            var uvs = new List<Vector2>(512);
            var cols = new List<Color>(512);
            var tris = new List<int>(768);

            float period = profile.DashLength + profile.DashGap;
            float halfDashW = profile.DashWidth * 0.5f;
            float halfEdgeW = profile.EdgeLineWidth * 0.5f;
            float edgeLat = profile.RoadHalfWidth - 0.45f;
            float crown = profile.RoadCrownHeight;
            const float lift = 0.015f;

            for (int j = 0; j < samples.Length - 1; j++)
            {
                RoadSample a = samples[j];
                RoadSample b = samples[j + 1];

                // Dashed center line using continuous global arc length so dashes never pop across seams.
                double midArc = (a.ArcLength + b.ArcLength) * 0.5;
                double mod = midArc % period;
                if (mod < 0.0) mod += period;
                if (mod < profile.DashLength)
                {
                    AddRoadStripQuad(a, b, 0f, halfDashW, crown + lift, start, verts, norms, uvs, cols, tris);
                }

                // Subtle faded left & right edge lines.
                float edgeY = crown * 0.14f + lift;
                AddRoadStripQuad(a, b, -edgeLat, halfEdgeW, edgeY, start, verts, norms, uvs, cols, tris);
                AddRoadStripQuad(a, b, edgeLat, halfEdgeW, edgeY, start, verts, norms, uvs, cols, tris);
            }

            if (verts.Count == 0)
            {
                return null;
            }

            var mesh = new Mesh
            {
                name = $"RoadMarkingsMesh_{chunkIndex}",
                indexFormat = verts.Count > 60000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            if (isEditorPreview) mesh.hideFlags = HideFlags.DontSave;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddRoadStripQuad(
            in RoadSample a, in RoadSample b, float centerLat, float halfStripW, float yOff, RoadBoundaryState start,
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color> cols, List<int> tris)
        {
            int idx = verts.Count;

            verts.Add(RoadPointLocal(a, centerLat - halfStripW, yOff, start));
            verts.Add(RoadPointLocal(a, centerLat + halfStripW, yOff, start));
            verts.Add(RoadPointLocal(b, centerLat - halfStripW, yOff, start));
            verts.Add(RoadPointLocal(b, centerLat + halfStripW, yOff, start));

            norms.Add(a.RoadUp);
            norms.Add(a.RoadUp);
            norms.Add(b.RoadUp);
            norms.Add(b.RoadUp);

            uvs.Add(new Vector2(0f, (float)(a.ArcLength * 0.25)));
            uvs.Add(new Vector2(1f, (float)(a.ArcLength * 0.25)));
            uvs.Add(new Vector2(0f, (float)(b.ArcLength * 0.25)));
            uvs.Add(new Vector2(1f, (float)(b.ArcLength * 0.25)));

            Color c = new Color(0.22f, 0.90f, 0.35f, 1f);
            cols.Add(c); cols.Add(c); cols.Add(c); cols.Add(c);

            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 1);
            tris.Add(idx + 1); tris.Add(idx + 2); tris.Add(idx + 3);
        }

        private static Vector3 RoadPointLocal(in RoadSample s, float lateral, float yOff, RoadBoundaryState start)
        {
            float sinB = Mathf.Sin(s.BankRad);
            float cosB = Mathf.Cos(s.BankRad);
            float lx = lateral * cosB;
            float ly = -lateral * sinB + yOff;
            double wx = s.X + s.RightHoriz.x * lx;
            double wy = s.Y + ly;
            double wz = s.Z + s.RightHoriz.z * lx;
            return new Vector3((float)(wx - start.X), (float)(wy - start.Y), (float)(wz - start.Z));
        }

        private static void BuildMarkerPosts(
            int chunkIndex,
            RoadSplineChain spline,
            RoadSample[] samples,
            InfiniteRoadProfile profile,
            RoadBoundaryState start,
            Transform chunkRoot,
            List<Mesh> ownedMeshes,
            bool includeColliders,
            bool isEditorPreview)
        {
            float spacing = Mathf.Max(10f, profile.MarkerSpacing);
            double arcStart = samples[0].ArcLength;
            double arcEnd = samples[samples.Length - 1].ArcLength;
            double firstMarker = Math.Ceiling(arcStart / spacing) * spacing;
            if (firstMarker > arcEnd) return;

            var postsGroup = CreateChild(chunkRoot, "MarkerPosts", isEditorPreview);
            Mesh postMesh = RoadSignMeshUtility.GetDelineatorPostMesh(isEditorPreview);

            float lateral = profile.RoadHalfWidth + 0.85f;
            float chunkLen = profile.ChunkLength;

            for (double arc = firstMarker; arc <= arcEnd; arc += spacing)
            {
                float sLocal = (float)(arc - arcStart);
                // Keep starter garage & parked vehicle area clear of marker posts.
                if (chunkIndex == 0 && sLocal < 42f) continue;
                if (chunkIndex == -1 && sLocal > chunkLen - 24f) continue;

                float tNorm = Mathf.Clamp01(sLocal / Mathf.Max(0.001f, chunkLen));
                int idx = Mathf.Clamp(Mathf.RoundToInt(tNorm * (samples.Length - 1)), 0, samples.Length - 1);
                RoadSample s = samples[idx];

                for (int side = -1; side <= 1; side += 2)
                {
                    float d = side * lateral;
                    if (profile.EnableBranchRoads && (RoadBranchSystem.IsNearAnyBranch(spline.Seed, profile, arc, d, 5.5f) || RoadBranchSystem.IsNearCrossroad(spline.Seed, profile, arc, 7.5f)))
                    {
                        continue;
                    }
                    Vector3 pos = RoadPointLocal(s, d, -0.05f, start);
                    var post = CreateChild(postsGroup.transform, $"Post_{(side < 0 ? "L" : "R")}_{Mathf.RoundToInt((float)arc)}", isEditorPreview);
                    post.transform.localPosition = pos;
                    post.transform.localRotation = Quaternion.Euler(0f, s.YawRad * Mathf.Rad2Deg, 0f);
                    post.AddComponent<MeshFilter>().sharedMesh = postMesh;
                    post.AddComponent<MeshRenderer>().sharedMaterial = profile.MarkerPostMaterial;
                    if (includeColliders)
                    {
                        var col = post.AddComponent<BoxCollider>();
                        col.center = new Vector3(0f, 0.58f, 0f);
                        col.size = new Vector3(0.24f, 1.24f, 0.24f);
                    }
                }
            }
        }

        private static Mesh CreateBeveledPostMesh(bool isEditorPreview)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh src = go.GetComponent<MeshFilter>().sharedMesh;
            Mesh mesh = new Mesh { name = "MarkerPostMesh" };
            if (isEditorPreview) mesh.hideFlags = HideFlags.DontSave;

            Vector3[] v = src.vertices;
            Vector3[] n = src.normals;
            Vector2[] uv = src.uv;
            Color[] c = new Color[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                v[i] = new Vector3(v[i].x * 0.22f, (v[i].y + 0.5f) * 1.22f, v[i].z * 0.22f);
                c[i] = new Color(0.32f, Mathf.Lerp(0.68f, 0.98f, v[i].y / 1.22f), Mathf.Clamp01(1f - v[i].y / 0.8f), 1f);
            }

            mesh.vertices = v;
            mesh.normals = n;
            mesh.uv = uv;
            mesh.colors = c;
            mesh.triangles = src.triangles;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            UnityEngine.Object.DestroyImmediate(go);
            return mesh;
        }

        private static void BuildTrees(
            int chunkIndex,
            RoadSplineChain spline,
            InfiniteRoadProfile profile,
            RoadBoundaryState start,
            Transform chunkRoot,
            bool includeColliders,
            bool isEditorPreview,
            List<Vector3> outLocalPositions)
        {
            int seed = unchecked((int)DeterministicNoise.Hash(spline.Seed, chunkIndex, 101));
            var rng = new System.Random(seed);
            float len = profile.ChunkLength;
            float maxLat = profile.TreeMaxLateral;
            float minLat = profile.TreeMinLateral;

            Rect bounds = new Rect(2f, -maxLat, Mathf.Max(4f, len - 4f), maxLat * 2f);
            bool hasStation = RoadEncounterSpawner.IsGasStationChunk(chunkIndex, profile.EncounterDatabase);
            float stationMidS = len * 0.5f;
            bool hasBuilding = RoadEncounterSpawner.IsAbandonedBuildingChunk(chunkIndex, spline.Seed, len, profile.EncounterDatabase, out float bSide, out float bS);
            var pts = RuntimePoissonDiskSampler.Sample(bounds, profile.TreeMinRadius, 18, rng, pt =>
            {
                float absD = Mathf.Abs(pt.y);
                if (absD < minLat) return false;
                if (chunkIndex == 0 && pt.x < 74f && absD < 38f) return false;
                if (chunkIndex == -1 && pt.x > len - 22f && absD < 18f) return false;
                if (hasStation && pt.y > 0f && Mathf.Abs(pt.x - stationMidS) < 28f && pt.y < profile.RoadHalfWidth + 36f) return false;
                if (hasBuilding && pt.y * bSide > 0f && Mathf.Abs(pt.x - bS) < 16f && absD < profile.RoadHalfWidth + 28f) return false;
                if (profile.EnableBranchRoads && (RoadBranchSystem.IsNearAnyBranch(spline.Seed, profile, start.ArcLength + pt.x, pt.y, 4.8f) || RoadBranchSystem.IsNearCrossroad(spline.Seed, profile, start.ArcLength + pt.x, 7.2f))) return false;
                return true;
            });

            var treesGroup = CreateChild(chunkRoot, "Trees", isEditorPreview);
            Material[] treeMats = { profile.TreeBarkMaterial, profile.FoliageCanopyMaterial };
            int count = Mathf.Min(pts.Count, profile.MaxTreesPerChunk);

            for (int i = 0; i < count; i++)
            {
                Vector2 pt = pts[i];
                RoadSample s = spline.EvaluateSampleAt(chunkIndex, pt.x);
                float y = spline.EvaluateTerrainHeight(s, pt.y, out _, out _, out _, out _);

                double wx = s.X + s.RightHoriz.x * pt.y;
                double wz = s.Z + s.RightHoriz.z * pt.y;
                Vector3 localPos = new Vector3((float)(wx - start.X), (float)(y - 0.16f - start.Y), (float)(wz - start.Z));

                // Wide organic size variation (saplings to towering desert landmarks)
                float tSize = (float)rng.NextDouble();
                float scale = Mathf.Lerp(profile.TreeScaleMin, profile.TreeScaleMax, tSize * tSize * 0.45f + tSize * 0.55f);
                float scaleXZ = scale * (0.90f + (float)rng.NextDouble() * 0.22f);
                float scaleY = scale * (0.86f + (float)rng.NextDouble() * 0.30f);
                var go = CreateChild(treesGroup.transform, $"Tree_{i:00}", isEditorPreview);
                go.transform.localPosition = localPos;
                go.transform.localScale = new Vector3(scaleXZ, scaleY, scaleXZ);
                go.transform.localRotation = Quaternion.Euler(
                    ((float)rng.NextDouble() - 0.5f) * 5f,
                    (float)rng.NextDouble() * 360f,
                    ((float)rng.NextDouble() - 0.5f) * 5f);

                Mesh mesh = profile.TreeMeshes[rng.Next(profile.TreeMeshes.Length)];
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = treeMats;

                if (includeColliders)
                {
                    var col = go.AddComponent<CapsuleCollider>();
                    col.center = new Vector3(0f, 1.6f, 0f);
                    col.radius = 0.28f;
                    col.height = 3.4f;
                }

                outLocalPositions.Add(localPos);
            }
        }

        private static void BuildBoulders(
            int chunkIndex,
            RoadSplineChain spline,
            InfiniteRoadProfile profile,
            RoadBoundaryState start,
            Transform chunkRoot,
            bool includeColliders,
            bool isEditorPreview)
        {
            int seed = unchecked((int)DeterministicNoise.Hash(spline.Seed, chunkIndex, 202));
            var rng = new System.Random(seed);
            float len = profile.ChunkLength;
            float maxLat = profile.BoulderMaxLateral;
            float minLat = profile.BoulderMinLateral;

            Rect bounds = new Rect(2f, -maxLat, Mathf.Max(4f, len - 4f), maxLat * 2f);
            bool hasStation = RoadEncounterSpawner.IsGasStationChunk(chunkIndex, profile.EncounterDatabase);
            float stationMidS = len * 0.5f;
            bool hasBuilding = RoadEncounterSpawner.IsAbandonedBuildingChunk(chunkIndex, spline.Seed, len, profile.EncounterDatabase, out float bSide, out float bS);
            var pts = RuntimePoissonDiskSampler.Sample(bounds, profile.BoulderMinRadius, 18, rng, pt =>
            {
                float absD = Mathf.Abs(pt.y);
                if (absD < minLat) return false;
                if (chunkIndex == 0 && pt.x < 74f && absD < 38f) return false;
                if (chunkIndex == -1 && pt.x > len - 22f && absD < 18f) return false;
                if (hasStation && pt.y > 0f && Mathf.Abs(pt.x - stationMidS) < 28f && pt.y < profile.RoadHalfWidth + 36f) return false;
                if (hasBuilding && pt.y * bSide > 0f && Mathf.Abs(pt.x - bS) < 16f && absD < profile.RoadHalfWidth + 28f) return false;
                if (profile.EnableBranchRoads && (RoadBranchSystem.IsNearAnyBranch(spline.Seed, profile, start.ArcLength + pt.x, pt.y, 4.2f) || RoadBranchSystem.IsNearCrossroad(spline.Seed, profile, start.ArcLength + pt.x, 6.2f))) return false;
                return true;
            });

            var rocksGroup = CreateChild(chunkRoot, "Rocks", isEditorPreview);
            int count = Mathf.Min(pts.Count, profile.MaxBouldersPerChunk);

            for (int i = 0; i < count; i++)
            {
                Vector2 pt = pts[i];
                RoadSample s = spline.EvaluateSampleAt(chunkIndex, pt.x);
                float y = spline.EvaluateTerrainHeight(s, pt.y, out _, out _, out _, out _);

                float absD = Mathf.Abs(pt.y);
                float baseScale = absD > 34f
                    ? (1.6f + (float)rng.NextDouble() * 2.6f)
                    : (0.7f + (float)rng.NextDouble() * 1.2f);
                float sx = baseScale;
                float sy = baseScale * (0.65f + (float)rng.NextDouble() * 0.55f);
                float sz = baseScale * (0.80f + (float)rng.NextDouble() * 0.42f);

                double wx = s.X + s.RightHoriz.x * pt.y;
                double wz = s.Z + s.RightHoriz.z * pt.y;

                var go = CreateChild(rocksGroup.transform, $"Boulder_{i:00}", isEditorPreview);
                go.transform.localPosition = new Vector3((float)(wx - start.X), (float)(y - 0.14f * sy - start.Y), (float)(wz - start.Z));
                go.transform.localScale = new Vector3(sx, sy, sz);
                go.transform.localRotation = Quaternion.Euler(
                    ((float)rng.NextDouble() - 0.5f) * 14f,
                    (float)rng.NextDouble() * 360f,
                    ((float)rng.NextDouble() - 0.5f) * 14f);

                Mesh mesh = profile.BoulderMeshes[rng.Next(profile.BoulderMeshes.Length)];
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = profile.BoulderMaterial;

                if (includeColliders)
                {
                    var mc = go.AddComponent<MeshCollider>();
                    mc.convex = true;
                    mc.sharedMesh = mesh;
                }
            }
        }

        private static Mesh BuildCombinedFernsMesh(
            int chunkIndex,
            RoadSplineChain spline,
            InfiniteRoadProfile profile,
            RoadBoundaryState start,
            bool isEditorPreview)
        {
            int seed = unchecked((int)DeterministicNoise.Hash(spline.Seed, chunkIndex, 303));
            var rng = new System.Random(seed);
            float len = profile.ChunkLength;
            float maxLat = profile.FernMaxLateral;
            float minLat = profile.FernMinLateral;

            Rect bounds = new Rect(1.5f, -maxLat, Mathf.Max(3f, len - 3f), maxLat * 2f);
            bool hasStation = RoadEncounterSpawner.IsGasStationChunk(chunkIndex, profile.EncounterDatabase);
            float stationMidS = len * 0.5f;
            bool hasBuilding = RoadEncounterSpawner.IsAbandonedBuildingChunk(chunkIndex, spline.Seed, len, profile.EncounterDatabase, out float bSide, out float bS);
            var pts = RuntimePoissonDiskSampler.Sample(bounds, profile.FernMinRadius, 14, rng, pt =>
            {
                float absD = Mathf.Abs(pt.y);
                if (absD < minLat) return false;
                if (chunkIndex == 0 && pt.x < 74f && absD < 38f) return false;
                if (chunkIndex == -1 && pt.x > len - 22f && absD < 16f) return false;
                if (hasStation && pt.y > 0f && Mathf.Abs(pt.x - stationMidS) < 28f && pt.y < profile.RoadHalfWidth + 36f) return false;
                if (hasBuilding && pt.y * bSide > 0f && Mathf.Abs(pt.x - bS) < 16f && absD < profile.RoadHalfWidth + 28f) return false;
                if (profile.EnableBranchRoads && (RoadBranchSystem.IsNearAnyBranch(spline.Seed, profile, start.ArcLength + pt.x, pt.y, 2.2f) || RoadBranchSystem.IsNearCrossroad(spline.Seed, profile, start.ArcLength + pt.x, 4.2f))) return false;
                return true;
            });

            int count = Mathf.Min(pts.Count, profile.MaxFernsPerChunk);
            if (count == 0) return null;

            // Pre-cache source fern mesh arrays once per chunk.
            int meshCount = profile.FernMeshes.Length;
            var srcVerts = new Vector3[meshCount][];
            var srcNorms = new Vector3[meshCount][];
            var srcUvs = new Vector2[meshCount][];
            var srcCols = new Color[meshCount][];
            var srcTris = new int[meshCount][];
            for (int m = 0; m < meshCount; m++)
            {
                Mesh fm = profile.FernMeshes[m];
                srcVerts[m] = fm.vertices;
                srcNorms[m] = fm.normals;
                srcUvs[m] = fm.uv;
                srcCols[m] = fm.colors;
                srcTris[m] = fm.triangles;
            }

            var outV = new List<Vector3>(count * 40);
            var outN = new List<Vector3>(count * 40);
            var outUv = new List<Vector2>(count * 40);
            var outC = new List<Color>(count * 40);
            var outT = new List<int>(count * 64);

            for (int i = 0; i < count; i++)
            {
                Vector2 pt = pts[i];
                RoadSample s = spline.EvaluateSampleAt(chunkIndex, pt.x);
                float y = spline.EvaluateTerrainHeight(s, pt.y, out _, out _, out _, out _);

                double wx = s.X + s.RightHoriz.x * pt.y;
                double wz = s.Z + s.RightHoriz.z * pt.y;
                Vector3 pos = new Vector3((float)(wx - start.X), (float)(y - 0.04f - start.Y), (float)(wz - start.Z));
                float scale = Mathf.Lerp(profile.FernScaleMin, profile.FernScaleMax, (float)rng.NextDouble());
                float scaleY = scale * (0.80f + (float)rng.NextDouble() * 0.45f);
                Quaternion rot = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                Matrix4x4 mtx = Matrix4x4.TRS(pos, rot, new Vector3(scale, scaleY, scale));

                int mIdx = rng.Next(meshCount);
                Vector3[] sv = srcVerts[mIdx];
                Vector3[] sn = srcNorms[mIdx];
                Vector2[] suv = srcUvs[mIdx];
                Color[] sc = srcCols[mIdx];
                int[] st = srcTris[mIdx];

                int vOffset = outV.Count;
                for (int k = 0; k < sv.Length; k++)
                {
                    outV.Add(mtx.MultiplyPoint3x4(sv[k]));
                    outN.Add(sn.Length == sv.Length ? (rot * sn[k]) : Vector3.up);
                    outUv.Add(suv.Length == sv.Length ? suv[k] : Vector2.zero);
                    outC.Add(sc.Length == sv.Length ? sc[k] : Color.white);
                }

                for (int k = 0; k < st.Length; k++)
                {
                    outT.Add(st[k] + vOffset);
                }
            }

            if (outV.Count == 0) return null;

            var mesh = new Mesh
            {
                name = $"CombinedFernsMesh_{chunkIndex}",
                indexFormat = outV.Count > 60000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            if (isEditorPreview) mesh.hideFlags = HideFlags.DontSave;
            mesh.SetVertices(outV);
            mesh.SetNormals(outN);
            mesh.SetUVs(0, outUv);
            mesh.SetColors(outC);
            mesh.SetTriangles(outT, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildCombinedGrassMesh(
            int chunkIndex,
            RoadSplineChain spline,
            InfiniteRoadProfile profile,
            RoadBoundaryState start,
            bool isEditorPreview)
        {
            int seed = unchecked((int)DeterministicNoise.Hash(spline.Seed, chunkIndex, 606));
            var rng = new System.Random(seed);
            float len = profile.ChunkLength;
            float maxLat = profile.GrassMaxLateral;
            float minLat = profile.GrassMinLateral;

            bool hasStation = RoadEncounterSpawner.IsGasStationChunk(chunkIndex, profile.EncounterDatabase);
            float stationMidS = len * 0.5f;
            bool hasBuilding = RoadEncounterSpawner.IsAbandonedBuildingChunk(chunkIndex, spline.Seed, len, profile.EncounterDatabase, out float bSide, out float bS);

            // Stratified dual-zone scatter guarantees balanced lush grass along BOTH highway verges AND rolling hills
            // (eliminating the single-cluster bias of capped Poisson-disk sampling across a huge rect).
            int totalTarget = Mathf.Max(profile.MaxGrassPerChunk, 260);
            int vergeTarget = Mathf.RoundToInt(totalTarget * 0.54f);
            int hillTarget = totalTarget - vergeTarget;
            var pts = new List<Vector2>(totalTarget);

            // Zone A: Dense roadside verges on BOTH left & right sides (plus near branch edges)
            int vergeCols = Mathf.Max(8, vergeTarget / 4);
            float vergeOuter = Mathf.Min(23.5f, maxLat * 0.4f);
            for (int c = 0; c < vergeCols; c++)
            {
                float baseS = (c + 0.5f) * (len / vergeCols);
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int k = 0; k < 2; k++)
                    {
                        float s = Mathf.Clamp(baseS + ((float)rng.NextDouble() - 0.5f) * (len / vergeCols * 0.9f), 1.0f, len - 1.0f);
                        float dMag = Mathf.Lerp(minLat + 0.35f, vergeOuter, Mathf.Pow((float)rng.NextDouble(), 0.72f));
                        Vector2 pt = new Vector2(s, side * dMag);
                        if (IsGrassPointValid(pt, chunkIndex, len, spline, profile, start, hasStation, stationMidS, hasBuilding, bSide, bS))
                        {
                            pts.Add(pt);
                        }
                    }
                }
            }

            // Zone B: Rolling desert hillsides on BOTH sides out to maxLat
            int hillCols = 8;
            int hillRows = Mathf.Max(4, hillTarget / (hillCols * 2));
            for (int c = 0; c < hillCols; c++)
            {
                float s0 = c * (len / hillCols);
                float ds = len / hillCols;
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int r = 0; r < hillRows; r++)
                    {
                        float s = Mathf.Clamp(s0 + (float)rng.NextDouble() * ds, 1.5f, len - 1.5f);
                        float d0 = Mathf.Lerp(vergeOuter - 2f, maxLat, r / (float)hillRows);
                        float d1 = Mathf.Lerp(vergeOuter - 2f, maxLat, (r + 1) / (float)hillRows);
                        float d = Mathf.Lerp(d0, d1, (float)rng.NextDouble());
                        Vector2 pt = new Vector2(s, side * d);
                        if (IsGrassPointValid(pt, chunkIndex, len, spline, profile, start, hasStation, stationMidS, hasBuilding, bSide, bS))
                        {
                            pts.Add(pt);
                        }
                    }
                }
            }

            int count = pts.Count;
            if (count == 0) return null;

            int meshCount = profile.GrassMeshes.Length;
            var srcVerts = new Vector3[meshCount][];
            var srcNorms = new Vector3[meshCount][];
            var srcUvs = new Vector2[meshCount][];
            var srcCols = new Color[meshCount][];
            var srcTris = new int[meshCount][];
            for (int m = 0; m < meshCount; m++)
            {
                Mesh gm = profile.GrassMeshes[m];
                srcVerts[m] = gm.vertices;
                srcNorms[m] = gm.normals;
                srcUvs[m] = gm.uv;
                srcCols[m] = gm.colors;
                srcTris[m] = gm.triangles;
            }

            var outV = new List<Vector3>(count * 42);
            var outN = new List<Vector3>(count * 42);
            var outUv = new List<Vector2>(count * 42);
            var outC = new List<Color>(count * 42);
            var outT = new List<int>(count * 64);

            for (int i = 0; i < count; i++)
            {
                Vector2 pt = pts[i];
                RoadSample s = spline.EvaluateSampleAt(chunkIndex, pt.x);
                float y = spline.EvaluateTerrainHeight(s, pt.y, out _, out _, out _, out _);

                double wx = s.X + s.RightHoriz.x * pt.y;
                double wz = s.Z + s.RightHoriz.z * pt.y;
                Vector3 pos = new Vector3((float)(wx - start.X), (float)(y - 0.05f - start.Y), (float)(wz - start.Z));

                float scale = Mathf.Lerp(profile.GrassScaleMin, profile.GrassScaleMax, (float)rng.NextDouble());
                float scaleY = scale * (0.78f + (float)rng.NextDouble() * 0.48f);
                Quaternion rot = Quaternion.Euler(
                    ((float)rng.NextDouble() - 0.5f) * 8f,
                    (float)rng.NextDouble() * 360f,
                    ((float)rng.NextDouble() - 0.5f) * 8f);
                Matrix4x4 mtx = Matrix4x4.TRS(pos, rot, new Vector3(scale, scaleY, scale));

                int mIdx = rng.Next(meshCount);
                Vector3[] sv = srcVerts[mIdx];
                Vector3[] sn = srcNorms[mIdx];
                Vector2[] suv = srcUvs[mIdx];
                Color[] sc = srcCols[mIdx];
                int[] st = srcTris[mIdx];

                int vOffset = outV.Count;
                for (int k = 0; k < sv.Length; k++)
                {
                    outV.Add(mtx.MultiplyPoint3x4(sv[k]));
                    outN.Add(sn.Length == sv.Length ? (rot * sn[k]) : Vector3.up);
                    outUv.Add(suv.Length == sv.Length ? suv[k] : Vector2.zero);
                    outC.Add(sc.Length == sv.Length ? sc[k] : Color.white);
                }

                for (int k = 0; k < st.Length; k++)
                {
                    outT.Add(st[k] + vOffset);
                }
            }

            if (outV.Count == 0) return null;

            var mesh = new Mesh
            {
                name = $"CombinedGrassMesh_{chunkIndex}",
                indexFormat = outV.Count > 60000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            if (isEditorPreview) mesh.hideFlags = HideFlags.DontSave;
            mesh.SetVertices(outV);
            mesh.SetNormals(outN);
            mesh.SetUVs(0, outUv);
            mesh.SetColors(outC);
            mesh.SetTriangles(outT, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static bool IsGrassPointValid(
            Vector2 pt,
            int chunkIndex,
            float len,
            RoadSplineChain spline,
            InfiniteRoadProfile profile,
            RoadBoundaryState start,
            bool hasStation,
            float stationMidS,
            bool hasBuilding,
            float bSide,
            float bS)
        {
            float absD = Mathf.Abs(pt.y);
            if (absD < profile.GrassMinLateral) return false;
            if (chunkIndex == 0 && pt.x < 72f && absD < 36f) return false;
            if (chunkIndex == -1 && pt.x > len - 22f && absD < 14f) return false;
            if (hasStation && pt.y > 0f && Mathf.Abs(pt.x - stationMidS) < 26f && pt.y < profile.RoadHalfWidth + 34f) return false;
            if (hasBuilding && pt.y * bSide > 0f && Mathf.Abs(pt.x - bS) < 15f && absD < profile.RoadHalfWidth + 26f) return false;
            if (profile.EnableBranchRoads && (RoadBranchSystem.IsNearAnyBranch(spline.Seed, profile, start.ArcLength + pt.x, pt.y, 1.35f) || RoadBranchSystem.IsNearCrossroad(spline.Seed, profile, start.ArcLength + pt.x, 3.2f))) return false;
            return true;
        }

        private static void BuildCrossroad(
            int chunkIndex,
            RoadSplineChain spline,
            InfiniteRoadProfile profile,
            RoadBoundaryState start,
            Transform chunkRoot,
            List<Mesh> ownedMeshes,
            bool includeColliders,
            bool isEditorPreview)
        {
            if (!RoadBranchSystem.TryGetCrossroadInChunk(spline.Seed, profile, chunkIndex, out CrossroadSpec cr))
            {
                return;
            }

            float sLocal = Mathf.Clamp((float)(cr.ArcLength - start.ArcLength), 4f, profile.ChunkLength - 4f);
            RoadSample s = spline.EvaluateSampleAt(chunkIndex, sLocal);
            float halfTerrain = profile.TerrainHalfWidth;
            float hw = cr.HalfWidth;
            const float stepLat = 6f;

            var group = CreateChild(chunkRoot, $"Crossroad_C{chunkIndex:0000}", isEditorPreview);
            Material roadMat = cr.IsPaved ? profile.RoadAsphaltMaterial : (profile.DirtRoadMaterial != null ? profile.DirtRoadMaterial : profile.RoadAsphaltMaterial);

            // Build split left & right crossroad wings starting flush at the main asphalt edges (zero center z-fighting!)
            // and continuing seamlessly into InfiniteExpanseTerrain's infinite crossroad ray at +-175..179m!
            CrossroadRay ray = new CrossroadRay
            {
                ChunkIndex = chunkIndex,
                OriginX = s.X,
                OriginZ = s.Z,
                OriginY = (float)s.Y,
                DirX = s.RightHoriz.x,
                DirZ = s.RightHoriz.z,
                FwdX = s.Forward.x,
                FwdZ = s.Forward.z,
                HalfWidth = cr.HalfWidth,
                IsPaved = cr.IsPaved
            };
            for (int side = -1; side <= 1; side += 2)
            {
                float lat0 = side * (profile.RoadHalfWidth - 0.15f);
                float lat1 = side * (halfTerrain + 5f);
                int steps = Mathf.Max(8, Mathf.CeilToInt(Mathf.Abs(lat1 - lat0) / stepLat));

                var verts = new List<Vector3>((steps + 1) * 5);
                var norms = new List<Vector3>((steps + 1) * 5);
                var uvs = new List<Vector2>((steps + 1) * 5);
                var cols = new List<Color>((steps + 1) * 5);
                var tris = new List<int>(steps * 24);
                var mVerts = cr.IsPaved ? new List<Vector3>(64) : null;
                var mNorms = cr.IsPaved ? new List<Vector3>(64) : null;
                var mUvs = cr.IsPaved ? new List<Vector2>(64) : null;
                var mCols = cr.IsPaved ? new List<Color>(64) : null;
                var mTris = cr.IsPaved ? new List<int>(96) : null;

                float[] crossF = { -1.14f, -1f, 0f, 1f, 1.14f };
                float[] crossY = { -0.22f, 0f, cr.IsPaved ? 0.035f : 0.025f, 0f, -0.22f };

                Vector3 prevC = Vector3.zero;
                for (int k = 0; k <= steps; k++)
                {
                    float lat = Mathf.Lerp(lat0, lat1, k / (float)steps);
                    float rayY = RoadBranchSystem.EvaluateCrossroadRayElevation(ray, lat, spline.Seed, profile) + 0.16f;
                    float mainEdgeY = (float)s.Y + (-Mathf.Sin(s.BankRad) * (side * profile.RoadHalfWidth)) - 0.005f;
                    float distOut = Mathf.Max(0f, Mathf.Abs(lat) - profile.RoadHalfWidth);
                    float juncT = DeterministicNoise.SmoothStep01(0f, 22f, distOut);
                    float baseY = Mathf.Lerp(mainEdgeY, rayY, juncT);

                    double wx = s.X + s.RightHoriz.x * lat;
                    double wz = s.Z + s.RightHoriz.z * lat;
                    Vector3 center = new Vector3((float)(wx - start.X), (float)(baseY - start.Y), (float)(wz - start.Z));

                    for (int ci = 0; ci < 5; ci++)
                    {
                        float offF = crossF[ci] * hw;
                        verts.Add(center + s.Forward * offF + Vector3.up * crossY[ci]);
                        norms.Add(Vector3.up);
                        uvs.Add(new Vector2((crossF[ci] + 1f) * 0.5f, distOut * 0.125f));
                        float wear = ci == 2 ? 0.16f : (ci == 1 || ci == 3 ? 0.58f : 0.90f);
                        cols.Add(new Color(wear, 0.90f, cr.IsPaved ? 0.35f : 0.85f, 1f));
                    }

                    if (k > 0)
                    {
                        int r0 = (k - 1) * 5;
                        int r1 = k * 5;
                        for (int ci = 0; ci < 4; ci++)
                        {
                            int a = r0 + ci, bIdx = a + 1, c = r1 + ci, d = c + 1;
                            if (side > 0) { tris.Add(a); tris.Add(bIdx); tris.Add(c); tris.Add(bIdx); tris.Add(d); tris.Add(c); }
                            else { tris.Add(a); tris.Add(c); tris.Add(bIdx); tris.Add(bIdx); tris.Add(c); tris.Add(d); }
                        }

                        if (cr.IsPaved && distOut > 4f && (distOut % 12f) < 5.2f)
                        {
                            int di = mVerts.Count;
                            const float hd = 0.09f;
                            const float lift = 0.055f;
                            mVerts.Add(prevC - s.Forward * hd + Vector3.up * lift);
                            mVerts.Add(prevC + s.Forward * hd + Vector3.up * lift);
                            mVerts.Add(center - s.Forward * hd + Vector3.up * lift);
                            mVerts.Add(center + s.Forward * hd + Vector3.up * lift);
                            mNorms.Add(Vector3.up); mNorms.Add(Vector3.up); mNorms.Add(Vector3.up); mNorms.Add(Vector3.up);
                            mUvs.Add(Vector2.zero); mUvs.Add(Vector2.right); mUvs.Add(Vector2.up); mUvs.Add(Vector2.one);
                            Color mc = new Color(0.22f, 0.90f, 0.35f, 1f);
                            mCols.Add(mc); mCols.Add(mc); mCols.Add(mc); mCols.Add(mc);
                            mTris.Add(di); mTris.Add(di + 1); mTris.Add(di + 2);
                            mTris.Add(di + 1); mTris.Add(di + 3); mTris.Add(di + 2);
                        }
                    }

                    prevC = center;
                }

                var mesh = new Mesh { name = $"CrossroadWing_{chunkIndex}_{side}" };
                if (isEditorPreview) mesh.hideFlags = HideFlags.DontSave;
                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetUVs(0, uvs);
                mesh.SetColors(cols);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                ownedMeshes.Add(mesh);

                var wingGo = CreateChild(group.transform, side < 0 ? "Wing_West" : "Wing_East", isEditorPreview);
                wingGo.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = wingGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = roadMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
                if (includeColliders)
                {
                    var mc = wingGo.AddComponent<MeshCollider>();
                    mc.sharedMesh = mesh;
                    if (cr.IsPaved) wingGo.AddComponent<RoadSurface>().Configure(SurfaceType.Asphalt, 0.98f, 0.015f, 0f);
                    else wingGo.AddComponent<RoadSurface>().Configure(SurfaceType.Dirt, 0.80f, 0.026f, 0.14f);
                }

                if (mVerts != null && mVerts.Count > 0 && profile.RoadLineMaterial != null)
                {
                    var dm = new Mesh { name = $"CrossroadMarks_{chunkIndex}_{side}" };
                    if (isEditorPreview) dm.hideFlags = HideFlags.DontSave;
                    dm.SetVertices(mVerts);
                    dm.SetNormals(mNorms);
                    dm.SetUVs(0, mUvs);
                    dm.SetColors(mCols);
                    dm.SetTriangles(mTris, 0);
                    dm.RecalculateBounds();
                    ownedMeshes.Add(dm);
                    var dGo = CreateChild(wingGo.transform, "Markings", isEditorPreview);
                    dGo.AddComponent<MeshFilter>().sharedMesh = dm;
                    var dMr = dGo.AddComponent<MeshRenderer>();
                    dMr.sharedMaterial = profile.RoadLineMaterial;
                    dMr.shadowCastingMode = ShadowCastingMode.Off;
                    dMr.receiveShadows = true;
                }
            }

            // 4-Way directional signposts at NE & SW corners of intersection
            BuildFourWaySignpost(group.transform, "CrossSign_NE", s, profile.RoadHalfWidth + 1.9f, cr.HalfWidth + 2.2f, start, profile, includeColliders, isEditorPreview);
            BuildFourWaySignpost(group.transform, "CrossSign_SW", s, -(profile.RoadHalfWidth + 1.9f), -(cr.HalfWidth + 2.2f), start, profile, includeColliders, isEditorPreview);
        }

        private static void BuildFourWaySignpost(
            Transform parent, string name, in RoadSample s, float lat, float fwdOff, RoadBoundaryState start,
            InfiniteRoadProfile profile, bool includeColliders, bool isEditorPreview)
        {
            double wx = s.X + s.RightHoriz.x * lat + s.Forward.x * fwdOff;
            double wz = s.Z + s.RightHoriz.z * lat + s.Forward.z * fwdOff;
            Vector3 pos = new Vector3((float)(wx - start.X), (float)(s.Y - 0.05 - start.Y), (float)(wz - start.Z));
            RoadSignMeshUtility.SpawnSculptedFourWaySign(parent, name, pos, s.YawRad * Mathf.Rad2Deg, profile, includeColliders, isEditorPreview);
        }

        private static void BuildBranchRoads(
            int chunkIndex,
            RoadSplineChain spline,
            InfiniteRoadProfile profile,
            RoadBoundaryState start,
            Transform chunkRoot,
            List<Mesh> ownedMeshes,
            bool includeColliders,
            bool isEditorPreview)
        {
            var branches = RoadBranchSystem.GetBranchesOverlappingChunk(spline.Seed, profile, chunkIndex);
            if (branches.Count == 0) return;

            float chunkLen = profile.ChunkLength;
            double cStartArc = start.ArcLength;
            double cEndArc = cStartArc + chunkLen;
            var group = CreateChild(chunkRoot, "BranchRoads", isEditorPreview);

            for (int bi = 0; bi < branches.Count; bi++)
            {
                RoadBranchSegment b = branches[bi];
                double segStart = Math.Max(b.StartArc, cStartArc);
                double segEnd = Math.Min(b.EndArc, cEndArc);

                if (segEnd - segStart > 1.5)
                {
                    int steps = Mathf.Max(8, Mathf.CeilToInt((float)((segEnd - segStart) / 3.0)));
                    var verts = new List<Vector3>((steps + 1) * 5);
                    var norms = new List<Vector3>((steps + 1) * 5);
                    var uvs = new List<Vector2>((steps + 1) * 5);
                    var cols = new List<Color>((steps + 1) * 5);
                    var tris = new List<int>(steps * 24);

                    var dashVerts = b.IsPaved ? new List<Vector3>(128) : null;
                    var dashNorms = b.IsPaved ? new List<Vector3>(128) : null;
                    var dashUvs = b.IsPaved ? new List<Vector2>(128) : null;
                    var dashCols = b.IsPaved ? new List<Color>(128) : null;
                    var dashTris = b.IsPaved ? new List<int>(192) : null;

                    float hw = b.HalfWidth;
                    float crown = b.IsPaved ? 0.035f : 0.025f;
                    float[] crossF = { -1.16f, -1f, 0f, 1f, 1.16f };
                    float[] crossY = { -0.22f, 0.0f, crown, 0.0f, -0.22f };

                    Vector3 prevCenter = Vector3.zero;
                    Vector3 prevRight = Vector3.right;
                    bool hasPrev = false;

                    for (int k = 0; k <= steps; k++)
                    {
                        double arc = segStart + (segEnd - segStart) * (k / (double)steps);
                        float sLocal = Mathf.Clamp((float)(arc - cStartArc), 0f, chunkLen);
                        RoadSample s = spline.EvaluateSampleAt(chunkIndex, sLocal);
                        RoadBranchSystem.EvaluateBranchLateral(b, arc, out float cLat, out float slopeLatPerS, out float blend01);

                        // Blend elevation smoothly from exact main road outer edge at junction to carved terrain height.
                        float terrainY = spline.EvaluateTerrainHeight(s, cLat, out _, out _, out _, out _);
                        float mainEdgeY = (float)s.Y + (-Mathf.Sin(s.BankRad) * (b.SideSign * profile.RoadHalfWidth)) - 0.01f;
                        float distOut = Mathf.Max(0f, Mathf.Abs(cLat) - b.StartLateral);
                        float juncT = Mathf.Clamp01(distOut / 10f);
                        float baseY = Mathf.Lerp(mainEdgeY, terrainY + 0.16f, DeterministicNoise.SmoothStep01(0.0f, 1.0f, juncT));
                        baseY += (b.IsPaved ? 0.03f : 0.025f) * juncT;

                        double wx = s.X + s.RightHoriz.x * cLat;
                        double wz = s.Z + s.RightHoriz.z * cLat;
                        Vector3 center = new Vector3((float)(wx - start.X), (float)(baseY - start.Y), (float)(wz - start.Z));

                        Vector3 tangent = (s.Forward + s.RightHoriz * slopeLatPerS);
                        tangent.y = 0f;
                        if (tangent.sqrMagnitude < 1e-5f) tangent = s.Forward;
                        tangent.Normalize();
                        Vector3 right = new Vector3(tangent.z, 0f, -tangent.x).normalized;

                        float arcV = (float)(arc * 0.125);
                        for (int ci = 0; ci < 5; ci++)
                        {
                            float latOff = crossF[ci] * hw;
                            float yOff = crossY[ci];
                            verts.Add(center + right * latOff + Vector3.up * yOff);
                            norms.Add(Vector3.up);
                            uvs.Add(new Vector2((crossF[ci] + 1f) * 0.5f, arcV));
                            float wear = ci == 2 ? 0.16f : (ci == 1 || ci == 3 ? 0.58f : 0.90f);
                            cols.Add(new Color(wear, 0.90f, b.IsPaved ? 0.35f : 0.85f, 1f));
                        }

                        if (k > 0)
                        {
                            int r0 = (k - 1) * 5;
                            int r1 = k * 5;
                            for (int ci = 0; ci < 4; ci++)
                            {
                                int a = r0 + ci, bIdx = a + 1, c = r1 + ci, d = c + 1;
                                tris.Add(a); tris.Add(c); tris.Add(bIdx);
                                tris.Add(bIdx); tris.Add(c); tris.Add(d);
                            }

                            if (b.IsPaved && hasPrev && blend01 > 0.18f)
                            {
                                double mod = arc % 11.0;
                                if (mod < 4.5)
                                {
                                    int di = dashVerts.Count;
                                    const float hd = 0.08f;
                                    const float lift = 0.052f;
                                    dashVerts.Add(prevCenter - prevRight * hd + Vector3.up * lift);
                                    dashVerts.Add(prevCenter + prevRight * hd + Vector3.up * lift);
                                    dashVerts.Add(center - right * hd + Vector3.up * lift);
                                    dashVerts.Add(center + right * hd + Vector3.up * lift);
                                    dashNorms.Add(Vector3.up); dashNorms.Add(Vector3.up); dashNorms.Add(Vector3.up); dashNorms.Add(Vector3.up);
                                    dashUvs.Add(new Vector2(0, 0)); dashUvs.Add(new Vector2(1, 0)); dashUvs.Add(new Vector2(0, 1)); dashUvs.Add(new Vector2(1, 1));
                                    Color mc = new Color(0.22f, 0.90f, 0.35f, 1f);
                                    dashCols.Add(mc); dashCols.Add(mc); dashCols.Add(mc); dashCols.Add(mc);
                                    dashTris.Add(di); dashTris.Add(di + 2); dashTris.Add(di + 1);
                                    dashTris.Add(di + 1); dashTris.Add(di + 2); dashTris.Add(di + 3);
                                }
                            }
                        }

                        prevCenter = center;
                        prevRight = right;
                        hasPrev = true;
                    }

                    var bMesh = new Mesh
                    {
                        name = $"BranchRoadMesh_{chunkIndex}_{b.GroupId}",
                        indexFormat = verts.Count > 60000 ? IndexFormat.UInt32 : IndexFormat.UInt16
                    };
                    if (isEditorPreview) bMesh.hideFlags = HideFlags.DontSave;
                    bMesh.SetVertices(verts);
                    bMesh.SetNormals(norms);
                    bMesh.SetUVs(0, uvs);
                    bMesh.SetColors(cols);
                    bMesh.SetTriangles(tris, 0);
                    bMesh.RecalculateNormals();
                    bMesh.RecalculateTangents();
                    bMesh.RecalculateBounds();
                    ownedMeshes.Add(bMesh);

                    Material roadMat = b.IsPaved ? profile.RoadAsphaltMaterial : (profile.DirtRoadMaterial != null ? profile.DirtRoadMaterial : profile.RoadAsphaltMaterial);
                    var bGo = CreateChild(group.transform, $"Branch_{(b.IsPaved ? "Asphalt" : "Dirt")}_G{b.GroupId}", isEditorPreview);
                    bGo.AddComponent<MeshFilter>().sharedMesh = bMesh;
                    var bMr = bGo.AddComponent<MeshRenderer>();
                    bMr.sharedMaterial = roadMat;
                    bMr.shadowCastingMode = ShadowCastingMode.Off;
                    bMr.receiveShadows = true;
                    if (includeColliders)
                    {
                        var mc = bGo.AddComponent<MeshCollider>();
                        mc.convex = false;
                        mc.sharedMesh = bMesh;
                        if (b.IsPaved) bGo.AddComponent<RoadSurface>().Configure(SurfaceType.Asphalt, 0.96f, 0.016f, 0f);
                        else bGo.AddComponent<RoadSurface>().Configure(SurfaceType.Dirt, 0.80f, 0.026f, 0.14f);
                    }

                    if (dashVerts != null && dashVerts.Count > 0 && profile.RoadLineMaterial != null)
                    {
                        var dm = new Mesh { name = $"BranchMarkings_{chunkIndex}_{b.GroupId}" };
                        if (isEditorPreview) dm.hideFlags = HideFlags.DontSave;
                        dm.SetVertices(dashVerts);
                        dm.SetNormals(dashNorms);
                        dm.SetUVs(0, dashUvs);
                        dm.SetColors(dashCols);
                        dm.SetTriangles(dashTris, 0);
                        dm.RecalculateBounds();
                        ownedMeshes.Add(dm);
                        var dGo = CreateChild(bGo.transform, "Markings", isEditorPreview);
                        dGo.AddComponent<MeshFilter>().sharedMesh = dm;
                        var dMr = dGo.AddComponent<MeshRenderer>();
                        dMr.sharedMaterial = profile.RoadLineMaterial;
                        dMr.shadowCastingMode = ShadowCastingMode.Off;
                        dMr.receiveShadows = true;
                    }
                }

                // DirtSpur circular turnaround pad
                if (b.Kind == BranchKind.DirtSpur && b.EndArc >= cStartArc && b.EndArc < cEndArc && b.TurnaroundRadius > 1f)
                {
                    float sLocal = Mathf.Clamp((float)(b.EndArc - cStartArc), 0f, chunkLen);
                    RoadSample s = spline.EvaluateSampleAt(chunkIndex, sLocal);
                    float lat = b.SideSign * b.MaxLateral;
                    float y = spline.EvaluateTerrainHeight(s, lat, out _, out _, out _, out _) + 0.16f;
                    double wx = s.X + s.RightHoriz.x * lat;
                    double wz = s.Z + s.RightHoriz.z * lat;
                    Vector3 center = new Vector3((float)(wx - start.X), (float)(y - start.Y), (float)(wz - start.Z));

                    Mesh disc = CreateTurnaroundDiscMesh(b.TurnaroundRadius, isEditorPreview);
                    ownedMeshes.Add(disc);
                    var padGo = CreateChild(group.transform, $"TurnaroundPad_G{b.GroupId}", isEditorPreview);
                    padGo.transform.localPosition = center;
                    padGo.AddComponent<MeshFilter>().sharedMesh = disc;
                    var pmr = padGo.AddComponent<MeshRenderer>();
                    pmr.sharedMaterial = profile.DirtRoadMaterial != null ? profile.DirtRoadMaterial : profile.RoadAsphaltMaterial;
                    pmr.shadowCastingMode = ShadowCastingMode.Off;
                    pmr.receiveShadows = true;
                    if (includeColliders)
                    {
                        var mc = padGo.AddComponent<MeshCollider>();
                        mc.sharedMesh = disc;
                        padGo.AddComponent<RoadSurface>().Configure(SurfaceType.Dirt, 0.80f, 0.026f, 0.14f);
                    }
                }

                // Directional Eastern European junction signpost at StartArc (and EndArc for bypass loops!)
                if (b.StartArc >= cStartArc && b.StartArc < cEndArc)
                {
                    BuildJunctionSignpost(group.transform, $"JunctionSign_Start_G{b.GroupId}", chunkIndex, b.StartArc - 2.0, b.SideSign, spline, profile, start, includeColliders, isEditorPreview);
                }
                if (b.Kind == BranchKind.BypassLoop && b.EndArc >= cStartArc && b.EndArc < cEndArc)
                {
                    BuildJunctionSignpost(group.transform, $"JunctionSign_End_G{b.GroupId}", chunkIndex, b.EndArc + 2.0, b.SideSign, spline, profile, start, includeColliders, isEditorPreview);
                }
            }
        }

        private static Mesh CreateTurnaroundDiscMesh(float radius, bool isEditorPreview)
        {
            const int segs = 20;
            var v = new Vector3[segs + 1];
            var n = new Vector3[segs + 1];
            var uv = new Vector2[segs + 1];
            var c = new Color[segs + 1];
            var t = new int[segs * 3];

            v[0] = new Vector3(0f, 0.02f, 0f);
            n[0] = Vector3.up;
            uv[0] = new Vector2(0.5f, 0.5f);
            c[0] = new Color(0.25f, 0.90f, 0.80f, 1f);

            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float cx = Mathf.Cos(a);
                float sz = Mathf.Sin(a);
                v[i + 1] = new Vector3(cx * radius, -0.06f, sz * radius);
                n[i + 1] = Vector3.up;
                uv[i + 1] = new Vector2(cx * 0.5f + 0.5f, sz * 0.5f + 0.5f);
                c[i + 1] = new Color(0.85f, 0.88f, 0.95f, 1f);

                int next = ((i + 1) % segs) + 1;
                t[i * 3] = 0;
                t[i * 3 + 1] = next;
                t[i * 3 + 2] = i + 1;
            }

            var mesh = new Mesh { name = "TurnaroundDiscMesh" };
            if (isEditorPreview) mesh.hideFlags = HideFlags.DontSave;
            mesh.vertices = v;
            mesh.normals = n;
            mesh.uv = uv;
            mesh.colors = c;
            mesh.triangles = t;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void BuildJunctionSignpost(
            Transform parent,
            string name,
            int chunkIndex,
            double arc,
            float sideSign,
            RoadSplineChain spline,
            InfiniteRoadProfile profile,
            RoadBoundaryState start,
            bool includeColliders,
            bool isEditorPreview)
        {
            float sLocal = Mathf.Clamp((float)(arc - start.ArcLength), 0f, profile.ChunkLength);
            RoadSample s = spline.EvaluateSampleAt(chunkIndex, sLocal);
            float lat = sideSign * (profile.RoadHalfWidth + 1.85f);
            Vector3 pos = RoadPointLocal(s, lat, -0.05f, start);
            RoadSignMeshUtility.SpawnSculptedJunctionSign(parent, name, pos, s.YawRad * Mathf.Rad2Deg, sideSign, profile, includeColliders, isEditorPreview);
        }

        private static void BuildSunbeams(
            int chunkIndex,
            RoadSplineChain spline,
            InfiniteRoadProfile profile,
            Transform chunkRoot,
            List<Vector3> treePositionsLocal,
            bool isEditorPreview)
        {
            Light sun = RenderSettings.sun;
            Vector3 sunFwd = sun != null ? sun.transform.forward : (Quaternion.Euler(28f, -38f, 0f) * Vector3.forward);
            Quaternion beamRot = Quaternion.FromToRotation(Vector3.down, sunFwd);
            var group = CreateChild(chunkRoot, "Sunbeams", isEditorPreview);

            int seed = unchecked((int)DeterministicNoise.Hash(spline.Seed, chunkIndex, 404));
            var rng = new System.Random(seed);
            int beamCount = Mathf.Min(profile.SunbeamsPerChunk, treePositionsLocal.Count);

            for (int i = 0; i < beamCount; i++)
            {
                Vector3 anchor = treePositionsLocal[(i * 7 + rng.Next(Mathf.Max(1, treePositionsLocal.Count))) % treePositionsLocal.Count];
                var go = CreateChild(group.transform, $"Sunbeam_{i}", isEditorPreview);
                go.transform.localPosition = anchor + new Vector3(0f, 8.8f, 0f);
                go.transform.localRotation = beamRot;
                go.transform.localScale = new Vector3(1.1f, 1.0f, 1.1f);
                go.AddComponent<MeshFilter>().sharedMesh = profile.ShaftConeMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = profile.VolumetricSunbeamMaterial;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        private static GameObject CreateChild(Transform parent, string name, bool isEditorPreview)
        {
            var go = new GameObject(name);
            if (isEditorPreview) go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(parent, false);
            return go;
        }
    }
}
