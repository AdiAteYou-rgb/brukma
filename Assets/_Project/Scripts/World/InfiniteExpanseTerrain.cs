using System;
using System.Collections.Generic;
using RoadTrip.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace RoadTrip.World
{
    /// <summary>
    /// Streams a true 360-degree infinite desert expanse around the player/camera
    /// in deterministic 160m x 160m tiles (7x7 ring = +-560m in every direction!).
    /// Seamlessly tucks under the main highway ribbon while adding an infinite 2D road grid
    /// (with asphalt/dirt roads, 4-way crossroads &amp; signposts), wind-bending trees, boulders,
    /// swaying grass, and rare seed-set off-road encounters.
    /// </summary>
    [DefaultExecutionOrder(-440)]
    public sealed class InfiniteExpanseTerrain : MonoBehaviour
    {
        public const float TileSize = 160f;
        public const int GridSpacing = 640; // Infinite 2D road grid every 640m in X and Z!
        private const int VertsPerSide = 21; // 8m quad spacing
        private const int RingRadius = 3;    // 7x7 = 49 tiles (~1.12km x 1.12km live window)

        [SerializeField] private InfiniteRoadManager roadManager;
        [SerializeField] private FloatingOriginManager floatingOrigin;
        [SerializeField] private bool enableExpanse = true;

        private sealed class ExpanseTile
        {
            public Vector2Int Coord;
            public GameObject Root;
            public List<Mesh> OwnedMeshes = new List<Mesh>(4);

            public void Dispose()
            {
                for (int i = 0; i < OwnedMeshes.Count; i++)
                {
                    if (OwnedMeshes[i] != null) Destroy(OwnedMeshes[i]);
                }
                OwnedMeshes.Clear();
                if (Root != null) Destroy(Root);
            }
        }

        private readonly Dictionary<Vector2Int, ExpanseTile> _tiles = new Dictionary<Vector2Int, ExpanseTile>(64);
        private readonly List<Vector2Int> _removeBuf = new List<Vector2Int>(16);
        private GameObject _container;
        private int _activeSeed = 202604;
        private Vector2Int _lastCenter = new Vector2Int(int.MinValue, int.MinValue);

        public int LoadedTileCount => _tiles.Count;

        private void Awake()
        {
            if (roadManager == null) roadManager = GetComponent<InfiniteRoadManager>();
            if (floatingOrigin == null) floatingOrigin = FindAnyObjectByType<FloatingOriginManager>();
        }

        private void Start()
        {
            if (!Application.isPlaying || !enableExpanse) return;
            _activeSeed = roadManager != null ? roadManager.ActiveSeed : 202604;
            EnsureContainer();
            UpdateStreaming(forceImmediate: true);
        }

        private void OnDestroy()
        {
            ClearAllTiles();
        }

        public void RebuildForSeed(int newSeed)
        {
            _activeSeed = newSeed;
            ClearAllTiles();
            _lastCenter = new Vector2Int(int.MinValue, int.MinValue);
            if (Application.isPlaying && enableExpanse)
            {
                EnsureContainer();
                UpdateStreaming(forceImmediate: true);
            }
        }

        private void Update()
        {
            if (!Application.isPlaying || !enableExpanse || roadManager == null || roadManager.Profile == null)
            {
                return;
            }
            UpdateStreaming(forceImmediate: false);
        }

        private void EnsureContainer()
        {
            if (_container != null) return;
            _container = new GameObject("ExpanseTiles");
            _container.transform.SetParent(transform, false);
        }

        private void ClearAllTiles()
        {
            foreach (var kv in _tiles) kv.Value?.Dispose();
            _tiles.Clear();
            if (_container != null)
            {
                Destroy(_container);
                _container = null;
            }
        }

        private void UpdateStreaming(bool forceImmediate)
        {
            InfiniteRoadProfile profile = roadManager.Profile;
            if (profile == null) return;

            double ox = floatingOrigin != null ? floatingOrigin.OriginOffsetX : 0.0;
            double oz = floatingOrigin != null ? floatingOrigin.OriginOffsetZ : 0.0;
            Vector3 localPos = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            double wx = localPos.x + ox;
            double wz = localPos.z + oz;

            Vector2Int center = new Vector2Int(
                Mathf.FloorToInt((float)(wx / TileSize)),
                Mathf.FloorToInt((float)(wz / TileSize)));

            if (!forceImmediate && center == _lastCenter && _tiles.Count == (RingRadius * 2 + 1) * (RingRadius * 2 + 1))
            {
                return;
            }
            _lastCenter = center;

            _removeBuf.Clear();
            foreach (var kv in _tiles)
            {
                if (Mathf.Abs(kv.Key.x - center.x) > RingRadius + 1 || Mathf.Abs(kv.Key.y - center.y) > RingRadius + 1)
                {
                    _removeBuf.Add(kv.Key);
                }
            }
            for (int i = 0; i < _removeBuf.Count; i++)
            {
                if (_tiles.TryGetValue(_removeBuf[i], out var oldTile))
                {
                    oldTile.Dispose();
                    _tiles.Remove(_removeBuf[i]);
                }
            }

            // Build missing tiles (up to 2 per frame normally, all immediately on start/seed reset)
            int built = 0;
            for (int dz = -RingRadius; dz <= RingRadius; dz++)
            {
                for (int dx = -RingRadius; dx <= RingRadius; dx++)
                {
                    Vector2Int coord = new Vector2Int(center.x + dx, center.y + dz);
                    if (_tiles.ContainsKey(coord)) continue;

                    ExpanseTile tile = BuildTile(coord, profile, ox, oz);
                    _tiles[coord] = tile;
                    built++;
                    if (!forceImmediate && built >= 2)
                    {
                        return;
                    }
                }
            }
        }

        private ExpanseTile BuildTile(Vector2Int coord, InfiniteRoadProfile profile, double ox, double oz)
        {
            double x0 = coord.x * (double)TileSize;
            double z0 = coord.y * (double)TileSize;
            var tile = new ExpanseTile { Coord = coord };

            var root = new GameObject($"Expanse_{coord.x}_{coord.y}");
            root.transform.SetParent(_container.transform, false);
            root.transform.position = new Vector3((float)(x0 - ox), (float)(-(floatingOrigin != null ? floatingOrigin.OriginOffsetY : 0.0)), (float)(z0 - oz));
            tile.Root = root;

            bool hasRoadNS = HasGridRoadNS(coord);
            bool hasRoadEW = HasGridRoadEW(coord);
            double nsRoadX = GetGridRoadX(coord.x);
            double ewRoadZ = GetGridRoadZ(coord.y);

            // Query all deterministic CrossroadRays so turning East or West on ANY crossroad continues forever!
            List<CrossroadRay> activeRays = roadManager != null && roadManager.Spline != null
                ? roadManager.Spline.GetActiveCrossroadRays(Mathf.Max(roadManager.MaxLoadedChunkIndex + 6, 19))
                : null;

            // 1) Terrain mesh seamlessly matching main highway outer edge & tucking cleanly underneath it!
            Mesh tMesh = BuildTerrainMesh(x0, z0, profile, hasRoadNS, nsRoadX, hasRoadEW, ewRoadZ, activeRays);
            tile.OwnedMeshes.Add(tMesh);
            var tGo = new GameObject("Terrain");
            tGo.transform.SetParent(root.transform, false);
            tGo.AddComponent<MeshFilter>().sharedMesh = tMesh;
            var tMr = tGo.AddComponent<MeshRenderer>();
            tMr.sharedMaterial = profile.TerrainMaterial;
            tMr.receiveShadows = true;
            tMr.shadowCastingMode = ShadowCastingMode.On;
            var tCol = tGo.AddComponent<MeshCollider>();
            tCol.sharedMesh = tMesh;
            tGo.AddComponent<RoadSurface>().Configure(SurfaceType.Dirt, 0.70f, 0.032f, 0.22f);

            // 2) Infinite 2D Desert Road Grid (NS & EW highways with 4-way crossroads!)
            if (hasRoadNS)
            {
                BuildExpanseRoadStrip(root.transform, tile.OwnedMeshes, x0, z0, isNorthSouth: true, nsRoadX, profile);
            }
            if (hasRoadEW)
            {
                BuildExpanseRoadStrip(root.transform, tile.OwnedMeshes, x0, z0, isNorthSouth: false, ewRoadZ, profile);
            }

            // 2b) Seamless infinite East-West continuations of EVERY main-highway 4-way crossroad!
            bool hasRayInTile = false;
            if (activeRays != null && activeRays.Count > 0)
            {
                for (int ri = 0; ri < activeRays.Count; ri++)
                {
                    if (BuildCrossroadRayTileStrip(root.transform, tile.OwnedMeshes, x0, z0, activeRays[ri], profile, hasRoadNS, nsRoadX))
                    {
                        hasRayInTile = true;
                    }
                }
            }

            // 3) Flora & Rare Seed-Set Encounters (strictly outside main highway ribbon & crossroad rays!)
            double tileCx = x0 + TileSize * 0.5;
            double tileCz = z0 + TileSize * 0.5;
            float distCenterToMain = EstimateDistToMainRoad(tileCx, tileCz, out _);
            if (distCenterToMain > 168f)
            {
                PopulateExpanseFlora(root.transform, tile.OwnedMeshes, coord, x0, z0, profile, hasRoadNS, nsRoadX, hasRoadEW, ewRoadZ, activeRays);
                if (hasRoadNS || hasRoadEW || hasRayInTile)
                {
                    SpawnRareTileEncounter(root.transform, coord, x0, z0, profile, hasRoadNS, nsRoadX, hasRoadEW, ewRoadZ, activeRays);
                }
            }

            return tile;
        }

        private static bool HasGridRoadNS(Vector2Int coord)
        {
            // Grid road every 4 tiles (640m), skip x == 0 (occupied by main highway)
            return coord.x != 0 && Mod(coord.x, 4) == 0;
        }

        private static bool HasGridRoadEW(Vector2Int coord)
        {
            // Grid road every 4 tiles (640m), skip z == 0 (starter flat zone)
            return coord.y != 0 && Mod(coord.y, 4) == 0;
        }

        private static double GetGridRoadX(int tileX) => tileX * (double)TileSize + TileSize * 0.5;
        private static double GetGridRoadZ(int tileZ) => tileZ * (double)TileSize + TileSize * 0.5;

        private static int Mod(int a, int m)
        {
            int r = a % m;
            return r < 0 ? r + m : r;
        }

        private float EstimateDistToMainRoad(double wx, double wz, out float closestRoadY)
        {
            closestRoadY = 0f;
            RoadSplineChain spline = roadManager != null ? roadManager.Spline : null;
            if (spline == null || roadManager.Profile == null) return 999f;
            float minBackZ = roadManager.Profile.StarterStartZ - roadManager.Profile.ChunkLength - 40f;
            if (wz < minBackZ)
            {
                return 999f;
            }

            // Scan all known chunks safely so curved highways never miss nearby expanse tiles!
            int maxChunk = Mathf.Max(roadManager.MaxLoadedChunkIndex, spline.HighestBoundaryChunk);
            int startC = roadManager.Profile.GenerateStarterBackstop ? -1 : 0;
            double bestDistSq = double.MaxValue;
            float bestY = 0f;

            for (int c = startC; c <= maxChunk; c++)
            {
                RoadSample[] samples = spline.GetChunkSamples(c);
                for (int i = 0; i < samples.Length; i += 2)
                {
                    double dx = wx - samples[i].X;
                    double dz = wz - samples[i].Z;
                    double dSq = dx * dx + dz * dz;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        bestY = (float)samples[i].Y;
                    }
                }
            }

            closestRoadY = bestY;
            return bestDistSq < double.MaxValue ? (float)Math.Sqrt(bestDistSq) : 999f;
        }

        private float EvalTileHeight(
            double wx, double wz, InfiniteRoadProfile profile,
            bool hasNS, double nsX, bool hasEW, double ewZ, List<CrossroadRay> activeRays,
            out float mud, out float ao, out float shoulder, out float relH)
        {
            float y = RoadSplineChain.EvaluateWorldDesertHeight(wx, wz, _activeSeed, profile, out mud, out ao, out relH);
            shoulder = 0f;

            // Carve flat roadbeds for the infinite 2D desert grid roads
            float roadY = y;
            const float hw = 4.2f;
            if (hasNS)
            {
                float d = Mathf.Abs((float)(wx - nsX));
                if (d < hw + 18f)
                {
                    float baseR = RoadSplineChain.EvaluateWorldDesertHeight(nsX, wz, _activeSeed, profile, out _, out _, out _) * 0.35f;
                    roadY = Mathf.Lerp(roadY, baseR, 1f - DeterministicNoise.SmoothStep01(hw + 3f, hw + 18f, d));
                    shoulder = Mathf.Max(shoulder, 1f - DeterministicNoise.SmoothStep01(hw + 0.5f, hw + 6.5f, d));
                    if (d <= hw + 0.3f) roadY -= 0.14f;
                }
            }
            if (hasEW)
            {
                float d = Mathf.Abs((float)(wz - ewZ));
                if (d < hw + 18f)
                {
                    float baseR = RoadSplineChain.EvaluateWorldDesertHeight(wx, ewZ, _activeSeed, profile, out _, out _, out _) * 0.35f;
                    roadY = Mathf.Lerp(roadY, baseR, 1f - DeterministicNoise.SmoothStep01(hw + 3f, hw + 18f, d));
                    shoulder = Mathf.Max(shoulder, 1f - DeterministicNoise.SmoothStep01(hw + 0.5f, hw + 6.5f, d));
                    if (d <= hw + 0.3f) roadY -= 0.14f;
                }
            }
            y = roadY;

            // Carve roadbeds for EVERY endless East-West crossroad continuation ray past |u| = 145m!
            RoadBranchSystem.ApplyCrossroadRaysCarve(wx, wz, activeRays, _activeSeed, profile, 145f, ref y, ref shoulder);

            // Tuck COMPLETELY below the main highway roadbed & carved terrain (even on tall mesas!) so nothing ever clips the road!
            float mainDist = EstimateDistToMainRoad(wx, wz, out float roadYRef);
            if (mainDist < 172f)
            {
                float tuck = 1f - DeterministicNoise.SmoothStep01(148f, 172f, mainDist);
                float safeUnderY = Mathf.Min(y - 3.5f, roadYRef - 6.0f);
                y = Mathf.Lerp(y, safeUnderY, tuck);
            }
            return y;
        }

        private Mesh BuildTerrainMesh(
            double x0, double z0, InfiniteRoadProfile profile,
            bool hasNS, double nsX, bool hasEW, double ewZ, List<CrossroadRay> activeRays)
        {
            const int n = VertsPerSide;
            float step = TileSize / (n - 1);
            var verts = new Vector3[n * n];
            var uvs = new Vector2[n * n];
            var cols = new Color[n * n];
            var tris = new int[(n - 1) * (n - 1) * 6];

            for (int j = 0; j < n; j++)
            {
                double wz = z0 + j * step;
                for (int i = 0; i < n; i++)
                {
                    double wx = x0 + i * step;
                    float y = EvalTileHeight(wx, wz, profile, hasNS, nsX, hasEW, ewZ, activeRays, out float mud, out float ao, out float sh, out float rel);
                    int idx = j * n + i;
                    verts[idx] = new Vector3(i * step, y, j * step);
                    uvs[idx] = new Vector2((float)(wx * 0.0625), (float)(wz * 0.0625));
                    cols[idx] = new Color(mud, ao, sh, Mathf.Clamp01(rel / 25f));
                }
            }

            int ti = 0;
            for (int j = 0; j < n - 1; j++)
            {
                for (int i = 0; i < n - 1; i++)
                {
                    int a = j * n + i, b = a + 1, c = a + n, d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }

            var mesh = new Mesh { name = $"ExpanseTerrain_{Mathf.RoundToInt((float)x0)}_{Mathf.RoundToInt((float)z0)}" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void BuildExpanseRoadStrip(
            Transform parent, List<Mesh> owned, double x0, double z0,
            bool isNorthSouth, double centerCoord, InfiniteRoadProfile profile)
        {
            const int segs = 20;
            const float hw = 4.2f;
            float step = TileSize / segs;
            bool isPaved = DeterministicNoise.Hash01(_activeSeed, Mathf.RoundToInt((float)(centerCoord / GridSpacing)), isNorthSouth ? 733 : 739) < 0.65f;

            var verts = new Vector3[(segs + 1) * 4];
            var norms = new Vector3[(segs + 1) * 4];
            var uvs = new Vector2[(segs + 1) * 4];
            var cols = new Color[(segs + 1) * 4];
            var tris = new int[segs * 18];
            float[] cross = { -1.12f, -1f, 1f, 1.12f };
            float[] yOff = { -0.20f, 0.03f, 0.03f, -0.20f };

            for (int k = 0; k <= segs; k++)
            {
                float along = k * step;
                double wx = isNorthSouth ? centerCoord : (x0 + along);
                double wz = isNorthSouth ? (z0 + along) : centerCoord;
                float mainDist = EstimateDistToMainRoad(wx, wz, out float roadYRef);
                float baseY = RoadSplineChain.EvaluateWorldDesertHeight(wx, wz, _activeSeed, profile, out _, out _, out _) * 0.35f + 0.06f;
                if (mainDist < 172f)
                {
                    float tuck = 1f - DeterministicNoise.SmoothStep01(148f, 172f, mainDist);
                    baseY = Mathf.Lerp(baseY, Mathf.Min(baseY - 2.5f, roadYRef - 5.0f), tuck);
                }

                for (int ci = 0; ci < 4; ci++)
                {
                    float lat = cross[ci] * hw;
                    float lx = isNorthSouth ? (float)(centerCoord - x0) + lat : along;
                    float lz = isNorthSouth ? along : (float)(centerCoord - z0) + lat;
                    int idx = k * 4 + ci;
                    verts[idx] = new Vector3(lx, baseY + yOff[ci], lz);
                    norms[idx] = Vector3.up;
                    uvs[idx] = new Vector2((cross[ci] + 1f) * 0.5f, along * 0.125f);
                    cols[idx] = new Color(ci == 1 || ci == 2 ? 0.3f : 0.85f, 0.9f, isPaved ? 0.35f : 0.85f, 1f);
                }

                if (k > 0)
                {
                    int r0 = (k - 1) * 4, r1 = k * 4;
                    int ti = (k - 1) * 18;
                    for (int ci = 0; ci < 3; ci++)
                    {
                        int a = r0 + ci, b = a + 1, c = r1 + ci, d = c + 1;
                        if (isNorthSouth) { tris[ti++] = a; tris[ti++] = c; tris[ti++] = b; tris[ti++] = b; tris[ti++] = c; tris[ti++] = d; }
                        else { tris[ti++] = a; tris[ti++] = b; tris[ti++] = c; tris[ti++] = b; tris[ti++] = d; tris[ti++] = c; }
                    }
                }
            }

            var mesh = new Mesh { name = isNorthSouth ? "ExpanseRoad_NS" : "ExpanseRoad_EW" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            owned.Add(mesh);

            var go = new GameObject(isNorthSouth ? "Road_NS" : "Road_EW");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = isPaved ? profile.RoadAsphaltMaterial : (profile.DirtRoadMaterial != null ? profile.DirtRoadMaterial : profile.RoadAsphaltMaterial);
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            if (isPaved) go.AddComponent<RoadSurface>().Configure(SurfaceType.Asphalt, 0.98f, 0.015f, 0f);
            else go.AddComponent<RoadSurface>().Configure(SurfaceType.Dirt, 0.80f, 0.026f, 0.14f);
        }

        private bool BuildCrossroadRayTileStrip(
            Transform parent, List<Mesh> owned, double x0, double z0,
            CrossroadRay ray, InfiniteRoadProfile profile, bool hasNS, double nsRoadX)
        {
            // Project tile corners onto ray axis to find exact u-interval overlapping this tile.
            float minU = float.MaxValue, maxU = float.MinValue;
            float minV = float.MaxValue, maxV = float.MinValue;
            for (int cy = 0; cy <= 1; cy++)
            {
                double cz = z0 + cy * TileSize;
                for (int cx = 0; cx <= 1; cx++)
                {
                    double cw = x0 + cx * TileSize;
                    double dx = cw - ray.OriginX;
                    double dz = cz - ray.OriginZ;
                    float u = (float)(dx * ray.DirX + dz * ray.DirZ);
                    float v = (float)(dx * ray.FwdX + dz * ray.FwdZ);
                    if (u < minU) minU = u;
                    if (u > maxU) maxU = u;
                    if (v < minV) minV = v;
                    if (v > maxV) maxV = v;
                }
            }

            // Quick reject if ray (even at max +-30m meander + halfWidth) misses this tile.
            float band = ray.HalfWidth + 46f;
            if (maxV < -band || minV > band) return false;

            float padMinU = minU - 8f;
            float padMaxU = maxU + 8f;
            float mainEndU = profile.TerrainHalfWidth; // 175m (main chunk wing extends to +180m so +-175m gives 5m seamless overlap!)
            bool builtAny = false;

            // Build negative side (West) and/or positive side (East) outside +-175m
            for (int sign = -1; sign <= 1; sign += 2)
            {
                float u0 = sign > 0 ? Mathf.Max(mainEndU, padMinU) : padMinU;
                float u1 = sign > 0 ? padMaxU : Mathf.Min(-mainEndU, padMaxU);
                if (u1 - u0 < 4f) continue;

                builtAny = true;
                int segs = Mathf.Max(6, Mathf.CeilToInt((u1 - u0) / 8f));
                var verts = new List<Vector3>((segs + 1) * 5);
                var norms = new List<Vector3>((segs + 1) * 5);
                var uvs = new List<Vector2>((segs + 1) * 5);
                var cols = new List<Color>((segs + 1) * 5);
                var tris = new List<int>(segs * 24);
                var mVerts = ray.IsPaved ? new List<Vector3>(64) : null;
                var mNorms = ray.IsPaved ? new List<Vector3>(64) : null;
                var mUvs = ray.IsPaved ? new List<Vector2>(64) : null;
                var mCols = ray.IsPaved ? new List<Color>(64) : null;
                var mTris = ray.IsPaved ? new List<int>(96) : null;

                float hw = ray.HalfWidth;
                float[] crossF = { -1.14f, -1f, 0f, 1f, 1.14f };
                float[] crossY = { -0.22f, 0f, ray.IsPaved ? 0.035f : 0.025f, 0f, -0.22f };

                Vector3 prevC = Vector3.zero;
                Vector3 prevPerp = Vector3.forward;
                for (int k = 0; k <= segs; k++)
                {
                    float u = Mathf.Lerp(u0, u1, k / (float)segs);
                    RoadBranchSystem.EvaluateCrossroadRayPoint(ray, u, _activeSeed, out double wx, out double wz, out Vector3 tang, out Vector3 perp);
                    float y = RoadBranchSystem.EvaluateCrossroadRayElevation(ray, u, _activeSeed, profile) + 0.16f;

                    Vector3 center = new Vector3((float)(wx - x0), y, (float)(wz - z0));
                    for (int ci = 0; ci < 5; ci++)
                    {
                        verts.Add(center + perp * (crossF[ci] * hw) + Vector3.up * crossY[ci]);
                        norms.Add(Vector3.up);
                        uvs.Add(new Vector2((crossF[ci] + 1f) * 0.5f, u * 0.125f));
                        float wear = ci == 2 ? 0.16f : (ci == 1 || ci == 3 ? 0.58f : 0.90f);
                        cols.Add(new Color(wear, 0.90f, ray.IsPaved ? 0.35f : 0.85f, 1f));
                    }

                    if (k > 0)
                    {
                        int r0 = (k - 1) * 5, r1 = k * 5;
                        for (int ci = 0; ci < 4; ci++)
                        {
                            int a = r0 + ci, bIdx = a + 1, c = r1 + ci, d = c + 1;
                            tris.Add(a); tris.Add(bIdx); tris.Add(c);
                            tris.Add(bIdx); tris.Add(d); tris.Add(c);
                        }

                        if (ray.IsPaved && (Mathf.Abs(u) % 12f) < 5.2f)
                        {
                            int di = mVerts.Count;
                            const float hd = 0.09f, lift = 0.055f;
                            mVerts.Add(prevC - prevPerp * hd + Vector3.up * lift);
                            mVerts.Add(prevC + prevPerp * hd + Vector3.up * lift);
                            mVerts.Add(center - perp * hd + Vector3.up * lift);
                            mVerts.Add(center + perp * hd + Vector3.up * lift);
                            mNorms.Add(Vector3.up); mNorms.Add(Vector3.up); mNorms.Add(Vector3.up); mNorms.Add(Vector3.up);
                            mUvs.Add(Vector2.zero); mUvs.Add(Vector2.right); mUvs.Add(Vector2.up); mUvs.Add(Vector2.one);
                            Color mc = new Color(0.22f, 0.90f, 0.35f, 1f);
                            mCols.Add(mc); mCols.Add(mc); mCols.Add(mc); mCols.Add(mc);
                            mTris.Add(di); mTris.Add(di + 1); mTris.Add(di + 2);
                            mTris.Add(di + 1); mTris.Add(di + 3); mTris.Add(di + 2);
                        }
                    }

                    prevC = center;
                    prevPerp = perp;

                    // Spawn sculpted 4-way signpost when crossing a secondary North-South expanse highway inside this tile!
                    if (hasNS && k > 0)
                    {
                        float prevWx = prevC.x + (float)x0;
                        _ = prevWx;
                        double wxPrev = wx - tang.x * ((u1 - u0) / segs);
                        if ((wxPrev <= nsRoadX && wx >= nsRoadX) || (wxPrev >= nsRoadX && wx <= nsRoadX))
                        {
                            float signX = (float)(nsRoadX - x0) + hw + 2.4f;
                            float signZ = center.z + hw + 2.4f;
                            if (signX >= 0f && signX <= TileSize && signZ >= 0f && signZ <= TileSize)
                            {
                                RoadSignMeshUtility.SpawnSculptedFourWaySign(
                                    parent, $"CrossSign_RayC{ray.ChunkIndex}",
                                    new Vector3(signX, y - 0.05f, signZ),
                                    Mathf.Atan2(perp.x, perp.z) * Mathf.Rad2Deg,
                                    profile, includeCollider: true, isEditorPreview: false);
                            }
                        }
                    }
                }

                var mesh = new Mesh { name = $"CrossroadRay_{ray.ChunkIndex}_{sign}" };
                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetUVs(0, uvs);
                mesh.SetColors(cols);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                owned.Add(mesh);

                var go = new GameObject($"CrossroadCont_C{ray.ChunkIndex}_{(sign < 0 ? "W" : "E")}");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = ray.IsPaved ? profile.RoadAsphaltMaterial : (profile.DirtRoadMaterial != null ? profile.DirtRoadMaterial : profile.RoadAsphaltMaterial);
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
                var mcCol = go.AddComponent<MeshCollider>();
                mcCol.sharedMesh = mesh;
                if (ray.IsPaved) go.AddComponent<RoadSurface>().Configure(SurfaceType.Asphalt, 0.98f, 0.015f, 0f);
                else go.AddComponent<RoadSurface>().Configure(SurfaceType.Dirt, 0.80f, 0.026f, 0.14f);

                if (mVerts != null && mVerts.Count > 0 && profile.RoadLineMaterial != null)
                {
                    var dm = new Mesh { name = $"CrossroadRayMarks_{ray.ChunkIndex}_{sign}" };
                    dm.SetVertices(mVerts);
                    dm.SetNormals(mNorms);
                    dm.SetUVs(0, mUvs);
                    dm.SetColors(mCols);
                    dm.SetTriangles(mTris, 0);
                    dm.RecalculateBounds();
                    owned.Add(dm);
                    var dGo = new GameObject("Markings");
                    dGo.transform.SetParent(go.transform, false);
                    dGo.AddComponent<MeshFilter>().sharedMesh = dm;
                    var dMr = dGo.AddComponent<MeshRenderer>();
                    dMr.sharedMaterial = profile.RoadLineMaterial;
                    dMr.shadowCastingMode = ShadowCastingMode.Off;
                    dMr.receiveShadows = true;
                }

                // Sculpted roadside delineator posts every 56m along the infinite crossroad ray!
                Mesh postMesh = RoadSignMeshUtility.GetDelineatorPostMesh(false);
                float firstPost = Mathf.Ceil(u0 / 56f) * 56f;
                for (float pu = firstPost; pu <= u1; pu += 56f)
                {
                    RoadBranchSystem.EvaluateCrossroadRayPoint(ray, pu, _activeSeed, out double pwx, out double pwz, out Vector3 ptang, out Vector3 pperp);
                    if (pwx < x0 || pwx > x0 + TileSize || pwz < z0 || pwz > z0 + TileSize) continue;
                    if (hasNS && Math.Abs(pwx - nsRoadX) < 10f) continue;
                    float py = RoadBranchSystem.EvaluateCrossroadRayElevation(ray, pu, _activeSeed, profile) - 0.04f;
                    for (int ps = -1; ps <= 1; ps += 2)
                    {
                        var post = new GameObject($"RayPost_{Mathf.RoundToInt(pu)}_{ps}");
                        post.transform.SetParent(go.transform, false);
                        post.transform.localPosition = new Vector3((float)(pwx - x0) + pperp.x * ps * (hw + 0.85f), py, (float)(pwz - z0) + pperp.z * ps * (hw + 0.85f));
                        post.transform.localRotation = Quaternion.Euler(0f, Mathf.Atan2(ptang.x, ptang.z) * Mathf.Rad2Deg, 0f);
                        post.AddComponent<MeshFilter>().sharedMesh = postMesh;
                        post.AddComponent<MeshRenderer>().sharedMaterial = profile.MarkerPostMaterial;
                    }
                }
            }

            return builtAny;
        }

        private static bool IsNearAnyCrossroadRay(double wx, double wz, List<CrossroadRay> activeRays, int seed, float margin)
        {
            if (activeRays == null) return false;
            for (int i = 0; i < activeRays.Count; i++)
            {
                if (RoadBranchSystem.DistanceToCrossroadRay(activeRays[i], wx, wz, seed, out _, out _) < activeRays[i].HalfWidth + margin)
                {
                    return true;
                }
            }
            return false;
        }

        private void PopulateExpanseFlora(
            Transform parent, List<Mesh> owned, Vector2Int coord, double x0, double z0,
            InfiniteRoadProfile profile, bool hasNS, double nsX, bool hasEW, double ewZ, List<CrossroadRay> activeRays)
        {
            int seed = unchecked((int)DeterministicNoise.Hash(_activeSeed, coord.x * 73856093 ^ coord.y * 19349663, 811));
            var rng = new System.Random(seed);

            // 1) Multi-species bending trees (6–10 per tile)
            if (profile.TreeMeshes != null && profile.TreeMeshes.Length > 0)
            {
                var treeGroup = new GameObject("Trees");
                treeGroup.transform.SetParent(parent, false);
                Material[] mats = { profile.TreeBarkMaterial, profile.FoliageCanopyMaterial };
                int count = 6 + rng.Next(5);
                for (int i = 0; i < count; i++)
                {
                    float lx = 8f + (float)rng.NextDouble() * (TileSize - 16f);
                    float lz = 8f + (float)rng.NextDouble() * (TileSize - 16f);
                    double wx = x0 + lx, wz = z0 + lz;
                    if (hasNS && Math.Abs(wx - nsX) < 12f) continue;
                    if (hasEW && Math.Abs(wz - ewZ) < 12f) continue;
                    if (IsNearAnyCrossroadRay(wx, wz, activeRays, _activeSeed, 9.0f)) continue;
                    float y = RoadSplineChain.EvaluateWorldDesertHeight(wx, wz, _activeSeed, profile, out _, out _, out _);
                    float s = Mathf.Lerp(profile.TreeScaleMin, profile.TreeScaleMax, (float)rng.NextDouble());

                    var tGo = new GameObject($"Tree_{i}");
                    tGo.transform.SetParent(treeGroup.transform, false);
                    tGo.transform.localPosition = new Vector3(lx, y - 0.18f, lz);
                    tGo.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                    tGo.transform.localScale = new Vector3(s, s * (0.88f + (float)rng.NextDouble() * 0.28f), s);
                    tGo.AddComponent<MeshFilter>().sharedMesh = profile.TreeMeshes[rng.Next(profile.TreeMeshes.Length)];
                    tGo.AddComponent<MeshRenderer>().sharedMaterials = mats;
                }
            }

            // 2) Batched desert grass tufts (1 draw call per expanse tile!)
            if (profile.GrassMeshes != null && profile.GrassMeshes.Length > 0 && profile.GrassMaterial != null)
            {
                var v = new List<Vector3>(1600);
                var n = new List<Vector3>(1600);
                var uv = new List<Vector2>(1600);
                var c = new List<Color>(1600);
                var t = new List<int>(2400);
                int gCount = 48;
                for (int i = 0; i < gCount; i++)
                {
                    float lx = 4f + (float)rng.NextDouble() * (TileSize - 8f);
                    float lz = 4f + (float)rng.NextDouble() * (TileSize - 8f);
                    double wx = x0 + lx, wz = z0 + lz;
                    if (hasNS && Math.Abs(wx - nsX) < 8f) continue;
                    if (hasEW && Math.Abs(wz - ewZ) < 8f) continue;
                    if (IsNearAnyCrossroadRay(wx, wz, activeRays, _activeSeed, 5.0f)) continue;
                    float y = RoadSplineChain.EvaluateWorldDesertHeight(wx, wz, _activeSeed, profile, out _, out _, out _);
                    float s = Mathf.Lerp(profile.GrassScaleMin, profile.GrassScaleMax, (float)rng.NextDouble());
                    Quaternion rot = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                    Matrix4x4 m = Matrix4x4.TRS(new Vector3(lx, y - 0.06f, lz), rot, Vector3.one * s);

                    Mesh gm = profile.GrassMeshes[rng.Next(profile.GrassMeshes.Length)];
                    var gv = gm.vertices; var gn = gm.normals; var guv = gm.uv; var gc = gm.colors; var gt = gm.triangles;
                    int vo = v.Count;
                    for (int k = 0; k < gv.Length; k++)
                    {
                        v.Add(m.MultiplyPoint3x4(gv[k]));
                        n.Add(gn.Length == gv.Length ? (rot * gn[k]) : Vector3.up);
                        uv.Add(guv.Length == gv.Length ? guv[k] : Vector2.zero);
                        c.Add(gc.Length == gv.Length ? gc[k] : Color.white);
                    }
                    for (int k = 0; k < gt.Length; k++) t.Add(gt[k] + vo);
                }

                if (v.Count > 0)
                {
                    var mesh = new Mesh { name = "ExpanseGrass", indexFormat = v.Count > 60000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                    mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetColors(c); mesh.SetTriangles(t, 0);
                    mesh.RecalculateBounds();
                    owned.Add(mesh);
                    var gGo = new GameObject("Grass");
                    gGo.transform.SetParent(parent, false);
                    gGo.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var mr = gGo.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = profile.GrassMaterial;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = true;
                }
            }
        }

        private void SpawnRareTileEncounter(
            Transform parent, Vector2Int coord, double x0, double z0,
            InfiniteRoadProfile profile, bool hasNS, double nsX, bool hasEW, double ewZ, List<CrossroadRay> activeRays)
        {
            EncounterDatabase db = profile.EncounterDatabase;
            if (db == null) return;

            int seed = unchecked((int)DeterministicNoise.Hash(_activeSeed, coord.x * 313 ^ coord.y * 977, 887));
            var rng = new System.Random(seed);
            // Rare set encounters (~11% of road-bearing expanse tiles, strictly off the road!)
            if (rng.NextDouble() >= 0.11) return;

            double wx = hasNS ? nsX + (rng.NextDouble() < 0.5 ? -22.0 : 22.0) : x0 + 80.0;
            double wz = hasEW ? ewZ + (rng.NextDouble() < 0.5 ? -22.0 : 22.0) : z0 + 80.0;
            if (IsNearAnyCrossroadRay(wx, wz, activeRays, _activeSeed, 14.0f)) return;
            float y = RoadSplineChain.EvaluateWorldDesertHeight(wx, wz, _activeSeed, profile, out _, out _, out _);
            Vector3 localPos = new Vector3((float)(wx - x0), y + 0.04f, (float)(wz - z0));

            GameObject prefab = null;
            if (rng.NextDouble() < 0.45 && db.AbandonedBuildingPrefabs != null && db.AbandonedBuildingPrefabs.Length > 0)
            {
                prefab = db.AbandonedBuildingPrefabs[rng.Next(db.AbandonedBuildingPrefabs.Length)];
            }
            else if (db.AbandonedCarPrefabs != null && db.AbandonedCarPrefabs.Length > 0)
            {
                prefab = db.AbandonedCarPrefabs[rng.Next(db.AbandonedCarPrefabs.Length)];
            }

            if (prefab == null) return;
            GameObject inst = Instantiate(prefab, parent);
            inst.name = $"ExpanseSetEnc_{coord.x}_{coord.y}";
            inst.transform.localPosition = localPos;
            inst.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
        }
    }
}
