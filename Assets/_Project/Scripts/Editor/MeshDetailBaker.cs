using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RoadTrip.Editor
{
    /// <summary>
    /// Bakes refined Unity Mesh assets under Assets/_Project/Art/Meshes/Refined/:
    /// - Refines all raw .obj meshes WITHOUT changing pivots/bounds: adds box-projected UVs (fixing
    ///   missing vt=0), crease-angle smooth normals, tangents, and vertex-color Edge Wear (R),
    ///   Crevice AO (G), and Ground Dust gradient (B).
    /// - Procedurally builds displaced sandstone desert terrain & boulders, fractal desert trees
    ///   (bark + alpha-masked canopy submeshes), alpha-masked fern clusters, sculpted car seats,
    ///   finned radiator, beveled workbench tabletop, and automotive exterior trim details.
    /// </summary>
    public static class MeshDetailBaker
    {
        public const string RefinedDir = "Assets/_Project/Art/Meshes/Refined";

        public static Mesh RefineObjMesh(string objAssetPath, string outName, float creaseAngleDeg = 42f)
        {
            EnsureDir();
            ModelImporter importer = AssetImporter.GetAtPath(objAssetPath) as ModelImporter;
            if (importer != null && !importer.isReadable)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
            }

            Mesh src = LoadFirstMesh(objAssetPath);
            if (src == null)
            {
                Debug.LogError($"[MeshDetailBaker] Could not load mesh from '{objAssetPath}'.");
                return null;
            }

            Vector3[] verts = src.vertices;
            int[] tris = src.triangles;
            Vector2[] srcUV = (src.uv != null && src.uv.Length == verts.Length) ? src.uv : null;
            Bounds bounds = src.bounds;

            Mesh m = new Mesh { name = outName };
            if (verts.Length > 60000 || tris.Length > 60000)
            {
                m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            }

            // Compute hard triangle normals for crease-angle smoothing & curvature baking.
            int triCount = tris.Length / 3;
            var triNormals = new Vector3[triCount];
            for (int t = 0; t < triCount; t++)
            {
                Vector3 a = verts[tris[t * 3]];
                Vector3 b = verts[tris[t * 3 + 1]];
                Vector3 c = verts[tris[t * 3 + 2]];
                triNormals[t] = Vector3.Cross(b - a, c - a).normalized;
            }

            // Spatial position key to merge identical vertices across split OBJ faces.
            var posToTris = new Dictionary<Vector3Int, List<int>>(verts.Length);
            var posKeys = new Vector3Int[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                posKeys[i] = Quantize(verts[i], 2000f);
            }
            for (int t = 0; t < triCount; t++)
            {
                for (int k = 0; k < 3; k++)
                {
                    Vector3Int key = posKeys[tris[t * 3 + k]];
                    if (!posToTris.TryGetValue(key, out var list))
                    {
                        list = new List<int>(6);
                        posToTris[key] = list;
                    }
                    if (!list.Contains(t)) list.Add(t);
                }
            }

            // 1) Crease-angle smooth normals + expand unique vertex splits if UV missing.
            float cosThresh = Mathf.Cos(creaseAngleDeg * Mathf.Deg2Rad);

            var outVerts = new List<Vector3>(verts.Length);
            var outNormals = new List<Vector3>(verts.Length);
            var outUVs = new List<Vector2>(verts.Length);
            var outColors = new List<Color>(verts.Length);
            var outTris = new int[tris.Length];

            float height = Mathf.Max(bounds.size.y, 0.05f);

            for (int t = 0; t < triCount; t++)
            {
                Vector3 tn = triNormals[t];
                for (int k = 0; k < 3; k++)
                {
                    int vi = tris[t * 3 + k];
                    Vector3 p = verts[vi];
                    List<int> adj = posToTris[posKeys[vi]];

                    Vector3 smoothN = Vector3.zero;
                    float convexSum = 0f;
                    float concaveSum = 0f;
                    int pairCount = 0;

                    for (int ai = 0; ai < adj.Count; ai++)
                    {
                        int at = adj[ai];
                        Vector3 an = triNormals[at];
                        float dot = Vector3.Dot(tn, an);
                        if (dot >= cosThresh)
                        {
                            smoothN += an;
                        }

                        if (at != t)
                        {
                            // Measure dihedral sign using centroid offset from current triangle plane.
                            Vector3 centA = (verts[tris[at * 3]] + verts[tris[at * 3 + 1]] + verts[tris[at * 3 + 2]]) / 3f;
                            float side = Vector3.Dot(centA - p, tn);
                            float angleMag = Mathf.Clamp01(1f - dot);
                            if (side < -0.0005f)
                            {
                                convexSum += angleMag * 1.45f; // outward ridge = edge wear!
                            }
                            else if (side > 0.0005f)
                            {
                                concaveSum += angleMag * 1.65f; // recessed pocket = crevice AO!
                            }
                            pairCount++;
                        }
                    }

                    Vector3 fallbackN = tn.sqrMagnitude > 1e-6f
                        ? tn
                        : ((p - bounds.center).sqrMagnitude > 1e-6f ? (p - bounds.center).normalized : Vector3.up);
                    Vector3 n = smoothN.sqrMagnitude > 1e-6f ? smoothN.normalized : fallbackN;
                    Vector2 uv = srcUV != null ? srcUV[vi] : BoxProjectUV(p, fallbackN, 1.0f);

                    float edgeWear = pairCount > 0 ? Mathf.Clamp01(convexSum / Mathf.Max(1f, pairCount * 0.45f)) : 0f;
                    float creviceAO = pairCount > 0 ? Mathf.Clamp01(1f - (concaveSum / Mathf.Max(1f, pairCount * 0.55f)) * 0.85f) : 1f;
                    // Also slightly darken undersides & wheel-arch-like inward-facing areas.
                    float underShade = Mathf.Lerp(0.72f, 1.0f, Mathf.Clamp01(n.y * 0.5f + 0.65f));
                    creviceAO = Mathf.Clamp01(creviceAO * underShade);

                    float bottomDust = 1f - Mathf.Clamp01((p.y - bounds.min.y) / (height * 0.48f));

                    outTris[t * 3 + k] = outVerts.Count;
                    outVerts.Add(p);
                    outNormals.Add(n);
                    outUVs.Add(uv);
                    outColors.Add(new Color(edgeWear, creviceAO, bottomDust, 1f));
                }
            }

            m.Clear();
            m.SetVertices(outVerts);
            m.SetNormals(outNormals);
            m.SetUVs(0, outUVs);
            m.SetColors(outColors);
            m.SetTriangles(outTris, 0);
            m.RecalculateTangents();
            m.RecalculateBounds();

            return SaveMeshAsset(m, $"{RefinedDir}/{outName}.asset");
        }

        public static Mesh BakeDisplacedDesertTerrain()
        {
            EnsureDir();
            // High-detail corridor from X in [-280, 280], Z in [-130, 1380].
            // Non-uniform spacing puts high resolution near highway & canyons while reaching the horizon.
            const int nx = 96;
            const int nz = 128;
            float[] xs = new float[nx + 1];
            float[] zs = new float[nz + 1];

            for (int i = 0; i <= nx; i++)
            {
                float t = (i / (float)nx) * 2f - 1f; // -1..1
                float sign = Mathf.Sign(t);
                float a = Mathf.Abs(t);
                xs[i] = sign * Mathf.Lerp(a * 90f, a * a * 280f, a * 0.85f);
            }
            for (int j = 0; j <= nz; j++)
            {
                float t = j / (float)nz; // 0..1
                zs[j] = Mathf.Lerp(-120f, 1380f, Mathf.Pow(t, 1.35f));
            }

            int vCount = (nx + 1) * (nz + 1);
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var cols = new Color[vCount];
            var tris = new int[nx * nz * 6];

            for (int j = 0; j <= nz; j++)
            {
                float z = zs[j];
                for (int i = 0; i <= nx; i++)
                {
                    float x = xs[i];
                    float absX = Mathf.Abs(x);

                    // Strict flatten mask along the highway corridor, garage apron, mud pit, and crest ramp.
                    float roadClear = SmoothStep01(10.5f, 34f, absX);
                    float mudPitMask = ComputeMudPitWeight(x, z);
                    // Also keep garage/spawn area very flat inside [-22, 22] x [-28, 16]
                    float spawnDist = Mathf.Max(Mathf.Abs(x) - 18f, Mathf.Max(-26f - z, z - 16f));
                    float spawnClear = Mathf.Clamp01(spawnDist / 26f);
                    float flatten = Mathf.Min(roadClear, Mathf.Clamp01(1f - mudPitMask * 1.5f));
                    if (z < 20f && z > -35f) flatten = Mathf.Min(flatten, spawnClear);

                    float dune = (Mathf.PerlinNoise(x * 0.011f + 41.3f, z * 0.011f + 17.9f) - 0.35f) * 9.5f
                               + (Mathf.PerlinNoise(x * 0.032f + 11.1f, z * 0.032f + 93.4f) - 0.5f) * 2.4f;

                    // Stepped sandstone mesas rising outside |X| > 42m.
                    float mesaMask = SmoothStep01(36f, 115f, absX);
                    float mesaNoise = Mathf.PerlinNoise(x * 0.0085f + 7.2f, z * 0.0075f + 53.8f);
                    float stepped = Mathf.Floor(mesaNoise * 5f) / 5f + SmoothStep01(0.65f, 0.95f, (mesaNoise * 5f) % 1f) * 0.2f;
                    float mesaHeight = Mathf.Max(0f, (stepped - 0.28f) * 44f) * mesaMask;

                    // Gentle scenic canyon backdrop behind starter garage (Z < -32).
                    float backCliff = SmoothStep01(-32f, -100f, z) * (12f + Mathf.PerlinNoise(x * 0.02f, z * 0.02f) * 18f);

                    float y = -0.04f + (dune + mesaHeight + backCliff) * flatten;
                    // Recess slightly under the MudPit water patch so water pools cleanly.
                    if (mudPitMask > 0.05f)
                    {
                        y = Mathf.Min(y, -0.06f);
                    }

                    int idx = j * (nx + 1) + i;
                    verts[idx] = new Vector3(x, y, z);
                    uvs[idx] = new Vector2(x * 0.0625f, z * 0.0625f);

                    // Vertex colors: R=MudZone, G=Cavity/AO, B=HeightNorm, A=1
                    float mudR = Mathf.Clamp01(mudPitMask);
                    float aoG = Mathf.Clamp01(1f - Mathf.Abs(Mathf.PerlinNoise(x * 0.04f, z * 0.04f) - 0.5f) * 0.45f);
                    cols[idx] = new Color(mudR, aoG, Mathf.Clamp01(y / 30f), 1f);
                }
            }

            int ti = 0;
            for (int j = 0; j < nz; j++)
            {
                for (int i = 0; i < nx; i++)
                {
                    int a = j * (nx + 1) + i;
                    int b = a + 1;
                    int c = a + (nx + 1);
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }

            var mesh = new Mesh { name = "DisplacedDesertTerrain", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return SaveMeshAsset(mesh, $"{RefinedDir}/DisplacedDesertTerrain.asset");
        }

        public static float SampleTerrainHeight(float x, float z)
        {
            float absX = Mathf.Abs(x);
            float roadClear = SmoothStep01(10.5f, 34f, absX);
            float mudPitMask = ComputeMudPitWeight(x, z);
            float spawnDist = Mathf.Max(Mathf.Abs(x) - 18f, Mathf.Max(-26f - z, z - 16f));
            float spawnClear = Mathf.Clamp01(spawnDist / 26f);
            float flatten = Mathf.Min(roadClear, Mathf.Clamp01(1f - mudPitMask * 1.5f));
            if (z < 20f && z > -35f) flatten = Mathf.Min(flatten, spawnClear);

            float dune = (Mathf.PerlinNoise(x * 0.011f + 41.3f, z * 0.011f + 17.9f) - 0.35f) * 9.5f
                       + (Mathf.PerlinNoise(x * 0.032f + 11.1f, z * 0.032f + 93.4f) - 0.5f) * 2.4f;
            float mesaMask = SmoothStep01(36f, 115f, absX);
            float mesaNoise = Mathf.PerlinNoise(x * 0.0085f + 7.2f, z * 0.0075f + 53.8f);
            float stepped = Mathf.Floor(mesaNoise * 5f) / 5f + SmoothStep01(0.65f, 0.95f, (mesaNoise * 5f) % 1f) * 0.2f;
            float mesaHeight = Mathf.Max(0f, (stepped - 0.28f) * 44f) * mesaMask;
            float backCliff = SmoothStep01(-32f, -100f, z) * (12f + Mathf.PerlinNoise(x * 0.02f, z * 0.02f) * 18f);
            float y = -0.04f + (dune + mesaHeight + backCliff) * flatten;
            if (mudPitMask > 0.05f) y = Mathf.Min(y, -0.06f);
            return y;
        }

        private static float ComputeMudPitWeight(float x, float z)
        {
            float dx = Mathf.Abs(x - 11.5f) - 5.2f;
            float dz = Mathf.Abs(z - 170f) - 134f;
            float d = Mathf.Max(dx, dz);
            return 1f - SmoothStep01(-1.5f, 5.5f, d);
        }

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        public static Mesh BakeDisplacedBoulder(int variantSeed)
        {
            EnsureDir();
            var verts = new List<Vector3>();
            var tris = new List<int>();
            BuildIcosphere(2, verts, tris);

            float sx = variantSeed * 17.3f + 5.1f;
            float sy = variantSeed * 31.7f + 11.9f;
            float sz = variantSeed * 43.1f + 2.3f;

            var cols = new Color[verts.Count];
            var uvs = new Vector2[verts.Count];

            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 d = verts[i].normalized;
                // Stratified rock displacement + angular facet feel.
                float n1 = Mathf.PerlinNoise(d.x * 1.9f + sx, d.z * 1.9f + sz);
                float n2 = Mathf.PerlinNoise(d.y * 3.8f + sy, d.x * 2.4f + sx);
                float strata = Mathf.Sin(d.y * 7.5f + n1 * 2.2f) * 0.08f;
                float r = 0.72f + n1 * 0.34f + n2 * 0.16f + strata;
                Vector3 p = new Vector3(d.x * r * 1.2f, d.y * r * 0.68f, d.z * r);
                // Flatten underside slightly so boulders seat firmly in sand.
                if (p.y < -0.22f) p.y = -0.22f + (p.y + 0.22f) * 0.2f;
                verts[i] = p;
                uvs[i] = new Vector2(d.x * 0.5f + 0.5f, d.z * 0.5f + 0.5f);

                float edge = Mathf.Clamp01(n2 * 1.3f - 0.15f);
                float ao = Mathf.Clamp01(0.45f + (p.y + 0.25f) * 0.9f);
                float dust = Mathf.Clamp01(1f - (p.y + 0.25f) * 1.4f);
                cols[i] = new Color(edge, ao, dust, 1f);
            }

            var mesh = new Mesh { name = $"DisplacedBoulder_{variantSeed}" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return SaveMeshAsset(mesh, $"{RefinedDir}/DisplacedBoulder_{variantSeed}.asset");
        }

        public static Mesh BakeFractalDesertTree(int variantSeed)
        {
            EnsureDir();
            var rng = new System.Random(1000 + variantSeed * 773);

            var barkVerts = new List<Vector3>();
            var barkUVs = new List<Vector2>();
            var barkCols = new List<Color>();
            var barkTris = new List<int>();

            var leafVerts = new List<Vector3>();
            var leafUVs = new List<Vector2>();
            var leafCols = new List<Color>();
            var leafTris = new List<int>();

            float trunkH = 2.4f + (float)rng.NextDouble() * 1.1f;
            float baseR = 0.20f + (float)rng.NextDouble() * 0.06f;

            Vector3 startDir = new Vector3(((float)rng.NextDouble() - 0.5f) * 0.14f, 1f, ((float)rng.NextDouble() - 0.5f) * 0.14f).normalized;
            GrowBranchRecursive(
                Vector3.zero, startDir, trunkH, baseR, depth: 0, maxDepth: 3, rng,
                barkVerts, barkUVs, barkCols, barkTris,
                leafVerts, leafUVs, leafCols, leafTris);

            // Combine into 2-submesh asset (submesh 0 = Bark, submesh 1 = Alpha-masked Canopy Cards).
            int offset = barkVerts.Count;
            var allVerts = new List<Vector3>(barkVerts);
            allVerts.AddRange(leafVerts);
            var allUVs = new List<Vector2>(barkUVs);
            allUVs.AddRange(leafUVs);
            var allCols = new List<Color>(barkCols);
            allCols.AddRange(leafCols);

            var shiftedLeafTris = new int[leafTris.Count];
            for (int i = 0; i < leafTris.Count; i++) shiftedLeafTris[i] = leafTris[i] + offset;

            var mesh = new Mesh { name = $"FractalDesertTree_{variantSeed}" };
            mesh.subMeshCount = 2;
            mesh.SetVertices(allVerts);
            mesh.SetUVs(0, allUVs);
            mesh.SetColors(allCols);
            mesh.SetTriangles(barkTris, 0);
            mesh.SetTriangles(shiftedLeafTris, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return SaveMeshAsset(mesh, $"{RefinedDir}/FractalDesertTree_{variantSeed}.asset");
        }

        private static void GrowBranchRecursive(
            Vector3 origin, Vector3 dir, float length, float radius, int depth, int maxDepth, System.Random rng,
            List<Vector3> bv, List<Vector2> buv, List<Color> bc, List<int> bt,
            List<Vector3> lv, List<Vector2> luv, List<Color> lc, List<int> lt)
        {
            Vector3 mid = origin + dir * (length * 0.5f) + new Vector3(
                ((float)rng.NextDouble() - 0.5f) * length * 0.14f,
                0f,
                ((float)rng.NextDouble() - 0.5f) * length * 0.14f);
            Vector3 end = origin + dir * length;
            float endR = radius * (depth == 0 ? 0.62f : 0.58f);

            int sides = depth == 0 ? 7 : 5;
            AddTaperedTube(origin, mid, radius, Mathf.Lerp(radius, endR, 0.5f), sides, depth == 0, bv, buv, bc, bt);
            AddTaperedTube(mid, end, Mathf.Lerp(radius, endR, 0.5f), endR, sides, false, bv, buv, bc, bt);

            if (depth >= maxDepth)
            {
                // Spawn crossed layered alpha-masked leaf canopy cards at branch tips!
                int cardCount = 5;
                for (int i = 0; i < cardCount; i++)
                {
                    float yaw = (float)rng.NextDouble() * 360f;
                    float pitch = -18f + (float)rng.NextDouble() * 44f;
                    Quaternion rot = Quaternion.Euler(pitch, yaw, ((float)rng.NextDouble() - 0.5f) * 32f);
                    float size = 1.05f + (float)rng.NextDouble() * 0.65f;
                    Vector3 center = end + new Vector3(
                        ((float)rng.NextDouble() - 0.5f) * 0.45f,
                        0.15f + (float)rng.NextDouble() * 0.35f,
                        ((float)rng.NextDouble() - 0.5f) * 0.45f);
                    float tint = (float)rng.NextDouble();
                    AddFoliageCard(center, rot, size, size * 0.95f, tint, 0.85f, lv, luv, lc, lt);
                }
                return;
            }

            int branches = depth == 0 ? 3 : 2 + (rng.Next(2));
            for (int b = 0; b < branches; b++)
            {
                float azim = (b / (float)branches) * Mathf.PI * 2f + ((float)rng.NextDouble() - 0.5f) * 0.8f;
                float spread = depth == 0 ? 0.62f + (float)rng.NextDouble() * 0.25f : 0.45f + (float)rng.NextDouble() * 0.35f;
                Vector3 childDir = (dir * 0.68f + new Vector3(Mathf.Cos(azim) * spread, 0.32f, Mathf.Sin(azim) * spread)).normalized;
                float childLen = length * (depth == 0 ? 0.72f : 0.68f) * (0.85f + (float)rng.NextDouble() * 0.25f);
                GrowBranchRecursive(end, childDir, childLen, endR * 0.9f, depth + 1, maxDepth, rng, bv, buv, bc, bt, lv, luv, lc, lt);
            }
        }

        private static void AddTaperedTube(
            Vector3 p0, Vector3 p1, float r0, float r1, int sides, bool isBase,
            List<Vector3> verts, List<Vector2> uvs, List<Color> cols, List<int> tris)
        {
            Vector3 axis = (p1 - p0).normalized;
            Vector3 up = Mathf.Abs(Vector3.Dot(axis, Vector3.up)) > 0.92f ? Vector3.right : Vector3.up;
            Vector3 right = Vector3.Cross(up, axis).normalized;
            Vector3 fwd = Vector3.Cross(axis, right).normalized;

            int baseIdx = verts.Count;
            for (int s = 0; s <= sides; s++)
            {
                float u = s / (float)sides;
                float ang = u * Mathf.PI * 2f;
                Vector3 radial = right * Mathf.Cos(ang) + fwd * Mathf.Sin(ang);

                verts.Add(p0 + radial * r0);
                uvs.Add(new Vector2(u, 0f));
                cols.Add(new Color(0.25f, isBase ? 0.55f : 0.85f, isBase ? 0.9f : 0.2f, 1f));

                verts.Add(p1 + radial * r1);
                uvs.Add(new Vector2(u, (p1 - p0).magnitude * 0.7f));
                cols.Add(new Color(0.32f, 0.90f, 0.1f, 1f));
            }

            for (int s = 0; s < sides; s++)
            {
                int i = baseIdx + s * 2;
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
                tris.Add(i + 1); tris.Add(i + 2); tris.Add(i + 3);
            }
        }

        public static Mesh BakeDesertFernCluster(int variantSeed)
        {
            EnsureDir();
            var rng = new System.Random(2200 + variantSeed * 307);
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var c = new List<Color>();
            var t = new List<int>();

            int blades = 6;
            for (int i = 0; i < blades; i++)
            {
                float yaw = (i / (float)blades) * 360f + ((float)rng.NextDouble() - 0.5f) * 28f;
                float pitch = 18f + (float)rng.NextDouble() * 34f;
                float w = 0.65f + (float)rng.NextDouble() * 0.35f;
                float h = 0.72f + (float)rng.NextDouble() * 0.40f;
                Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
                AddCurvedFernBlade(Vector3.zero, rot, w, h, (float)rng.NextDouble(), v, uv, c, t);
            }

            var mesh = new Mesh { name = $"DesertFernCluster_{variantSeed}" };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetColors(c);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return SaveMeshAsset(mesh, $"{RefinedDir}/DesertFernCluster_{variantSeed}.asset");
        }

        private static Mesh CombineTwoSubmeshTree(
            string meshName,
            List<Vector3> bv, List<Vector2> buv, List<Color> bc, List<int> bt,
            List<Vector3> lv, List<Vector2> luv, List<Color> lc, List<int> lt)
        {
            int offset = bv.Count;
            var allV = new List<Vector3>(bv); allV.AddRange(lv);
            var allUV = new List<Vector2>(buv); allUV.AddRange(luv);
            var allC = new List<Color>(bc); allC.AddRange(lc);
            var shifted = new int[lt.Count];
            for (int i = 0; i < lt.Count; i++) shifted[i] = lt[i] + offset;

            var mesh = new Mesh { name = meshName };
            if (allV.Count > 60000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.subMeshCount = 2;
            mesh.SetVertices(allV);
            mesh.SetUVs(0, allUV);
            mesh.SetColors(allC);
            mesh.SetTriangles(bt, 0);
            mesh.SetTriangles(shifted, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return SaveMeshAsset(mesh, $"{RefinedDir}/{meshName}.asset");
        }

        /// <summary>
        /// Tall sculpted umbrella acacia with flared root buttress, sweeping angled trunk,
        /// wide horizontal primary limbs, and flat layered parasol foliage canopies.
        /// </summary>
        public static Mesh BakeUmbrellaAcaciaTree(int variantSeed)
        {
            EnsureDir();
            var rng = new System.Random(3100 + variantSeed * 419);
            var bv = new List<Vector3>(); var buv = new List<Vector2>(); var bc = new List<Color>(); var bt = new List<int>();
            var lv = new List<Vector3>(); var luv = new List<Vector2>(); var lc = new List<Color>(); var lt = new List<int>();

            float h = 3.2f + (float)rng.NextDouble() * 0.9f;
            float baseR = 0.25f + (float)rng.NextDouble() * 0.05f;
            Vector3 lean = new Vector3(((float)rng.NextDouble() - 0.5f) * 0.45f, 1f, ((float)rng.NextDouble() - 0.5f) * 0.45f).normalized;

            // Flared buttress root collar
            AddTaperedTube(Vector3.zero, Vector3.up * 0.45f, baseR * 1.48f, baseR, 8, true, bv, buv, bc, bt);
            Vector3 pMid = Vector3.up * 0.45f + lean * (h * 0.52f) + new Vector3(((float)rng.NextDouble() - 0.5f) * 0.35f, 0f, ((float)rng.NextDouble() - 0.5f) * 0.35f);
            Vector3 pTop = pMid + lean * (h * 0.46f);
            AddTaperedTube(Vector3.up * 0.45f, pMid, baseR, baseR * 0.72f, 7, false, bv, buv, bc, bt);
            AddTaperedTube(pMid, pTop, baseR * 0.72f, baseR * 0.48f, 7, false, bv, buv, bc, bt);

            int limbs = 5 + rng.Next(2);
            for (int i = 0; i < limbs; i++)
            {
                float azim = (i / (float)limbs) * Mathf.PI * 2f + ((float)rng.NextDouble() - 0.5f) * 0.42f;
                float reach = 2.0f + (float)rng.NextDouble() * 1.1f;
                float rise = 0.85f + (float)rng.NextDouble() * 0.65f;
                Vector3 dir = new Vector3(Mathf.Cos(azim) * reach, rise, Mathf.Sin(azim) * reach);
                Vector3 joint = pTop + dir * 0.48f + Vector3.up * 0.22f;
                Vector3 tip = pTop + dir;

                float rStart = baseR * 0.38f;
                AddTaperedTube(pTop, joint, rStart, rStart * 0.62f, 5, false, bv, buv, bc, bt);
                AddTaperedTube(joint, tip, rStart * 0.62f, rStart * 0.34f, 5, false, bv, buv, bc, bt);

                // Two forked twigs per limb for a layered flat umbrella crown
                for (int sub = 0; sub < 2; sub++)
                {
                    float sAng = azim + (sub == 0 ? -0.52f : 0.52f) + ((float)rng.NextDouble() - 0.5f) * 0.2f;
                    Vector3 sTip = joint + new Vector3(Mathf.Cos(sAng) * 1.35f, 0.55f + (float)rng.NextDouble() * 0.35f, Mathf.Sin(sAng) * 1.35f);
                    AddTaperedTube(joint, sTip, rStart * 0.45f, rStart * 0.18f, 4, false, bv, buv, bc, bt);
                    SpawnLeafCluster(sTip, 5, 1.30f, 1.05f, 0.85f, true, rng, lv, luv, lc, lt);
                }
                SpawnLeafCluster(tip, 6, 1.45f, 1.10f, 0.90f, true, rng, lv, luv, lc, lt);
            }

            // Central cap canopy cluster
            SpawnLeafCluster(pTop + Vector3.up * 1.15f, 7, 1.55f, 1.15f, 0.95f, true, rng, lv, luv, lc, lt);
            return CombineTwoSubmeshTree($"Tree_UmbrellaAcacia_{variantSeed}", bv, buv, bc, bt, lv, luv, lc, lt);
        }

        /// <summary>
        /// Tall steppe desert pine/cypress with tiered whorls of drooping boughs and layered foliage crown.
        /// </summary>
        public static Mesh BakeDesertPineTree(int variantSeed)
        {
            EnsureDir();
            var rng = new System.Random(4300 + variantSeed * 523);
            var bv = new List<Vector3>(); var buv = new List<Vector2>(); var bc = new List<Color>(); var bt = new List<int>();
            var lv = new List<Vector3>(); var luv = new List<Vector2>(); var lc = new List<Color>(); var lt = new List<int>();

            float totalH = 5.6f + (float)rng.NextDouble() * 1.4f;
            float baseR = 0.23f + (float)rng.NextDouble() * 0.05f;
            const int trunkSegs = 6;
            Vector3[] pts = new Vector3[trunkSegs + 1];
            pts[0] = Vector3.zero;
            float driftX = ((float)rng.NextDouble() - 0.5f) * 0.28f;
            float driftZ = ((float)rng.NextDouble() - 0.5f) * 0.28f;

            for (int s = 1; s <= trunkSegs; s++)
            {
                float t = s / (float)trunkSegs;
                pts[s] = new Vector3(
                    Mathf.Sin(t * Mathf.PI) * driftX,
                    t * totalH,
                    Mathf.Sin(t * Mathf.PI) * driftZ);
                float r0 = s == 1 ? baseR * 1.38f : Mathf.Lerp(baseR, 0.045f, (s - 1) / (float)trunkSegs);
                float r1 = Mathf.Lerp(baseR, 0.045f, t);
                AddTaperedTube(pts[s - 1], pts[s], r0, r1, s <= 2 ? 7 : 5, s == 1, bv, buv, bc, bt);
            }

            // 5 tiered whorls from 36% height up to 92% height
            int tiers = 5;
            for (int ti = 0; ti < tiers; ti++)
            {
                float tNorm = Mathf.Lerp(0.36f, 0.90f, ti / (float)(tiers - 1));
                float yPos = tNorm * totalH;
                Vector3 origin = new Vector3(
                    Mathf.Sin(tNorm * Mathf.PI) * driftX,
                    yPos,
                    Mathf.Sin(tNorm * Mathf.PI) * driftZ);

                int count = ti < 2 ? 5 : (ti < 4 ? 4 : 3);
                float reach = Mathf.Lerp(2.15f, 0.72f, ti / (float)(tiers - 1));
                float baseAng = ti * 0.65f + (float)rng.NextDouble() * 0.4f;

                for (int b = 0; b < count; b++)
                {
                    float az = baseAng + (b / (float)count) * Mathf.PI * 2f + ((float)rng.NextDouble() - 0.5f) * 0.35f;
                    float len = reach * (0.85f + (float)rng.NextDouble() * 0.3f);
                    Vector3 mid = origin + new Vector3(Mathf.Cos(az) * len * 0.55f, -0.14f, Mathf.Sin(az) * len * 0.55f);
                    Vector3 tip = origin + new Vector3(Mathf.Cos(az) * len, -0.02f + ti * 0.08f, Mathf.Sin(az) * len);
                    float rb = Mathf.Lerp(0.095f, 0.04f, ti / (float)(tiers - 1));
                    AddTaperedTube(origin, mid, rb, rb * 0.6f, 4, false, bv, buv, bc, bt);
                    AddTaperedTube(mid, tip, rb * 0.6f, rb * 0.3f, 4, false, bv, buv, bc, bt);

                    float cSize = Mathf.Lerp(1.38f, 0.92f, ti / (float)(tiers - 1));
                    SpawnLeafCluster(tip, 5, cSize, cSize * 0.88f, 0.78f, false, rng, lv, luv, lc, lt);
                    SpawnLeafCluster(mid + Vector3.up * 0.14f, 3, cSize * 0.85f, cSize * 0.78f, 0.55f, false, rng, lv, luv, lc, lt);
                }
            }

            // Sculpted pine spire top
            SpawnLeafCluster(pts[trunkSegs] + Vector3.up * 0.15f, 6, 1.08f, 1.15f, 0.95f, false, rng, lv, luv, lc, lt);
            return CombineTwoSubmeshTree($"Tree_DesertPine_{variantSeed}", bv, buv, bc, bt, lv, luv, lc, lt);
        }

        /// <summary>
        /// Broad gnarled desert oak/olive with thick buttressed trunk, twisting split primary limbs,
        /// and dense billowing dome canopy.
        /// </summary>
        public static Mesh BakeDesertOakTree(int variantSeed)
        {
            EnsureDir();
            var rng = new System.Random(5700 + variantSeed * 613);
            var bv = new List<Vector3>(); var buv = new List<Vector2>(); var bc = new List<Color>(); var bt = new List<int>();
            var lv = new List<Vector3>(); var luv = new List<Vector2>(); var lc = new List<Color>(); var lt = new List<int>();

            float baseR = 0.31f + (float)rng.NextDouble() * 0.06f;
            float trunkH = 2.0f + (float)rng.NextDouble() * 0.5f;
            AddTaperedTube(Vector3.zero, Vector3.up * 0.55f, baseR * 1.45f, baseR, 8, true, bv, buv, bc, bt);
            Vector3 crownHub = new Vector3(((float)rng.NextDouble() - 0.5f) * 0.3f, trunkH, ((float)rng.NextDouble() - 0.5f) * 0.3f);
            AddTaperedTube(Vector3.up * 0.55f, crownHub, baseR, baseR * 0.76f, 7, false, bv, buv, bc, bt);

            int primary = 4 + rng.Next(2);
            for (int i = 0; i < primary; i++)
            {
                float az = (i / (float)primary) * Mathf.PI * 2f + ((float)rng.NextDouble() - 0.5f) * 0.45f;
                float r1 = 1.15f + (float)rng.NextDouble() * 0.5f;
                float y1 = 1.15f + (float)rng.NextDouble() * 0.45f;
                Vector3 elbow = crownHub + new Vector3(Mathf.Cos(az) * r1, y1, Mathf.Sin(az) * r1);
                AddTaperedTube(crownHub, elbow, baseR * 0.56f, baseR * 0.34f, 6, false, bv, buv, bc, bt);

                int sec = 3;
                for (int s = 0; s < sec; s++)
                {
                    float sAz = az + (s - 1) * 0.68f + ((float)rng.NextDouble() - 0.5f) * 0.3f;
                    float sLen = 0.95f + (float)rng.NextDouble() * 0.45f;
                    Vector3 tip = elbow + new Vector3(Mathf.Cos(sAz) * sLen, 0.70f + (float)rng.NextDouble() * 0.55f, Mathf.Sin(sAz) * sLen);
                    AddTaperedTube(elbow, tip, baseR * 0.28f, baseR * 0.12f, 4, false, bv, buv, bc, bt);
                    SpawnLeafCluster(tip, 6, 1.48f, 1.32f, 0.85f, false, rng, lv, luv, lc, lt);
                }
            }

            // Inner upper billowing crown filler
            SpawnLeafCluster(crownHub + Vector3.up * 2.1f, 8, 1.68f, 1.42f, 0.92f, false, rng, lv, luv, lc, lt);
            return CombineTwoSubmeshTree($"Tree_DesertOak_{variantSeed}", bv, buv, bc, bt, lv, luv, lc, lt);
        }

        /// <summary>
        /// Iconic Mojave / Long Drive Joshua tree with crooked fibrous trunk splitting into
        /// upturned candelabra arms crowned by dense spiky rosettes.
        /// </summary>
        public static Mesh BakeJoshuaYuccaTree(int variantSeed)
        {
            EnsureDir();
            var rng = new System.Random(6900 + variantSeed * 709);
            var bv = new List<Vector3>(); var buv = new List<Vector2>(); var bc = new List<Color>(); var bt = new List<int>();
            var lv = new List<Vector3>(); var luv = new List<Vector2>(); var lc = new List<Color>(); var lt = new List<int>();

            float baseR = 0.22f + (float)rng.NextDouble() * 0.04f;
            float stemH = 1.9f + (float)rng.NextDouble() * 0.7f;
            Vector3 p1 = new Vector3(((float)rng.NextDouble() - 0.5f) * 0.35f, stemH * 0.55f, ((float)rng.NextDouble() - 0.5f) * 0.35f);
            Vector3 fork = p1 + new Vector3(((float)rng.NextDouble() - 0.5f) * 0.30f, stemH * 0.48f, ((float)rng.NextDouble() - 0.5f) * 0.30f);

            AddTaperedTube(Vector3.zero, p1, baseR * 1.18f, baseR * 0.95f, 7, true, bv, buv, bc, bt);
            AddTaperedTube(p1, fork, baseR * 0.95f, baseR * 0.86f, 7, false, bv, buv, bc, bt);

            int arms = 3 + rng.Next(3);
            for (int i = 0; i < arms; i++)
            {
                float az = (i / (float)arms) * Mathf.PI * 2f + ((float)rng.NextDouble() - 0.5f) * 0.55f;
                float outR = 0.75f + (float)rng.NextDouble() * 0.65f;
                float armH = 1.0f + (float)rng.NextDouble() * 0.85f;
                Vector3 elbow = fork + new Vector3(Mathf.Cos(az) * outR, 0.30f + (float)rng.NextDouble() * 0.25f, Mathf.Sin(az) * outR);
                Vector3 tip = elbow + new Vector3(Mathf.Cos(az) * 0.22f, armH, Mathf.Sin(az) * 0.22f);

                AddTaperedTube(fork, elbow, baseR * 0.72f, baseR * 0.64f, 6, false, bv, buv, bc, bt);
                AddTaperedTube(elbow, tip, baseR * 0.64f, baseR * 0.56f, 6, false, bv, buv, bc, bt);
                SpawnRosetteCrown(tip, 10, 0.95f, rng, lv, luv, lc, lt);

                if (rng.NextDouble() < 0.45)
                {
                    float subAz = az + (rng.NextDouble() < 0.5 ? -0.9f : 0.9f);
                    Vector3 sElbow = elbow + new Vector3(Mathf.Cos(subAz) * 0.55f, 0.24f, Mathf.Sin(subAz) * 0.55f);
                    Vector3 sTip = sElbow + new Vector3(Mathf.Cos(subAz) * 0.14f, 0.72f, Mathf.Sin(subAz) * 0.14f);
                    AddTaperedTube(elbow, sElbow, baseR * 0.52f, baseR * 0.46f, 5, false, bv, buv, bc, bt);
                    AddTaperedTube(sElbow, sTip, baseR * 0.46f, baseR * 0.40f, 5, false, bv, buv, bc, bt);
                    SpawnRosetteCrown(sTip, 8, 0.82f, rng, lv, luv, lc, lt);
                }
            }

            return CombineTwoSubmeshTree($"Tree_JoshuaYucca_{variantSeed}", bv, buv, bc, bt, lv, luv, lc, lt);
        }

        private static void SpawnLeafCluster(
            Vector3 center, int count, float sizeW, float sizeH, float windTip, bool flattenCrown, System.Random rng,
            List<Vector3> lv, List<Vector2> luv, List<Color> lc, List<int> lt)
        {
            for (int i = 0; i < count; i++)
            {
                float yaw = (float)rng.NextDouble() * 360f;
                float pitch = flattenCrown
                    ? (60f + (float)rng.NextDouble() * 34f)
                    : (-20f + (float)rng.NextDouble() * 48f);
                float roll = ((float)rng.NextDouble() - 0.5f) * (flattenCrown ? 28f : 36f);
                Quaternion rot = Quaternion.Euler(pitch, yaw, roll);
                float jitter = 0.80f + (float)rng.NextDouble() * 0.42f;
                float spreadXZ = flattenCrown ? 0.62f : 0.42f;
                Vector3 pos = center + new Vector3(
                    ((float)rng.NextDouble() - 0.5f) * spreadXZ * sizeW,
                    flattenCrown ? ((float)rng.NextDouble() * 0.28f) : ((float)rng.NextDouble() * 0.42f),
                    ((float)rng.NextDouble() - 0.5f) * spreadXZ * sizeW);
                AddFoliageCard(pos, rot, sizeW * jitter, sizeH * jitter, (float)rng.NextDouble(), windTip, lv, luv, lc, lt);
            }
        }

        private static void SpawnRosetteCrown(
            Vector3 center, int cardCount, float size, System.Random rng,
            List<Vector3> lv, List<Vector2> luv, List<Color> lc, List<int> lt)
        {
            for (int i = 0; i < cardCount; i++)
            {
                float yaw = (i / (float)cardCount) * 360f + ((float)rng.NextDouble() - 0.5f) * 20f;
                float pitch = -15f + (i % 3) * 26f + ((float)rng.NextDouble() - 0.5f) * 14f;
                Quaternion rot = Quaternion.Euler(pitch, yaw, ((float)rng.NextDouble() - 0.5f) * 18f);
                Vector3 off = rot * new Vector3(0f, 0.12f, 0.18f);
                AddFoliageCard(center + off, rot, size * 0.82f, size * 0.96f, (float)rng.NextDouble(), 0.72f, lv, luv, lc, lt);
            }
        }

        /// <summary>
        /// Multi-blade curved desert grass clump mesh (3 distinct silhouettes) with root-to-tip wind weights.
        /// </summary>
        public static Mesh BakeDesertGrassClump(int variantSeed)
        {
            EnsureDir();
            var rng = new System.Random(8100 + variantSeed * 389);
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var c = new List<Color>();
            var t = new List<int>();

            int cardCount = variantSeed == 0 ? 4 : (variantSeed == 1 ? 5 : 6);
            float baseW = variantSeed == 2 ? 1.15f : 0.88f;
            float baseH = variantSeed == 0 ? 1.05f : (variantSeed == 1 ? 0.72f : 0.52f);

            for (int i = 0; i < cardCount; i++)
            {
                float yaw = (i / (float)cardCount) * 180f + ((float)rng.NextDouble() - 0.5f) * 24f;
                float offsetR = variantSeed == 2 ? (0.15f + (float)rng.NextDouble() * 0.28f) : ((float)rng.NextDouble() * 0.12f);
                float offAng = (float)rng.NextDouble() * Mathf.PI * 2f;
                Vector3 root = new Vector3(Mathf.Cos(offAng) * offsetR, 0f, Mathf.Sin(offAng) * offsetR);
                float tilt = ((float)rng.NextDouble() - 0.5f) * 18f;
                float w = baseW * (0.85f + (float)rng.NextDouble() * 0.35f);
                float h = baseH * (0.78f + (float)rng.NextDouble() * 0.44f);
                AddCurvedFernBlade(root, Quaternion.Euler(tilt, yaw, 0f), w, h, (float)rng.NextDouble(), v, uv, c, t);
            }

            var mesh = new Mesh { name = $"DesertGrassClump_{variantSeed}" };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetColors(c);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return SaveMeshAsset(mesh, $"{RefinedDir}/DesertGrassClump_{variantSeed}.asset");
        }

        private static void AddFoliageCard(
            Vector3 center, Quaternion rot, float width, float height, float tintVar, float windTip,
            List<Vector3> v, List<Vector2> uv, List<Color> c, List<int> t)
        {
            int b = v.Count;
            float hw = width * 0.5f;
            float hh = height * 0.5f;
            v.Add(center + rot * new Vector3(-hw, -hh, 0f));
            v.Add(center + rot * new Vector3(hw, -hh, 0f));
            v.Add(center + rot * new Vector3(-hw, hh, 0.08f));
            v.Add(center + rot * new Vector3(hw, hh, 0.08f));

            uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(1f, 0f));
            uv.Add(new Vector2(0f, 1f)); uv.Add(new Vector2(1f, 1f));

            c.Add(new Color(tintVar, 0.62f, 0f, 0.15f));
            c.Add(new Color(tintVar, 0.62f, 0f, 0.15f));
            c.Add(new Color(tintVar, 0.98f, 0f, windTip));
            c.Add(new Color(tintVar, 0.98f, 0f, windTip));

            t.Add(b); t.Add(b + 2); t.Add(b + 1);
            t.Add(b + 1); t.Add(b + 2); t.Add(b + 3);
        }

        private static void AddCurvedFernBlade(
            Vector3 root, Quaternion rot, float width, float height, float tintVar,
            List<Vector3> v, List<Vector2> uv, List<Color> c, List<int> t)
        {
            int b = v.Count;
            float hw = width * 0.5f;
            for (int r = 0; r <= 2; r++)
            {
                float frac = r / 2f;
                float y = frac * height;
                float bendZ = frac * frac * height * 0.42f;
                float ao = Mathf.Lerp(0.45f, 1.0f, frac);
                v.Add(root + rot * new Vector3(-hw, y, bendZ));
                v.Add(root + rot * new Vector3(hw, y, bendZ));
                uv.Add(new Vector2(0f, frac));
                uv.Add(new Vector2(1f, frac));
                c.Add(new Color(tintVar, ao, 0f, frac));
                c.Add(new Color(tintVar, ao, 0f, frac));
            }
            for (int r = 0; r < 2; r++)
            {
                int i = b + r * 2;
                t.Add(i); t.Add(i + 2); t.Add(i + 1);
                t.Add(i + 1); t.Add(i + 2); t.Add(i + 3);
            }
        }

        public static Mesh BakeSculptedCarSeat()
        {
            EnsureDir();
            var builder = new MeshBuilder();
            // Seat base cushion + side bolsters
            builder.AddBeveledBox(new Vector3(0f, -0.20f, 0.16f), new Vector3(0.46f, 0.11f, 0.44f), 0.025f, 0.35f, 0.72f);
            builder.AddBeveledBox(new Vector3(-0.20f, -0.14f, 0.16f), new Vector3(0.08f, 0.09f, 0.42f), 0.02f, 0.55f, 0.85f);
            builder.AddBeveledBox(new Vector3(0.20f, -0.14f, 0.16f), new Vector3(0.08f, 0.09f, 0.42f), 0.02f, 0.55f, 0.85f);
            // Reclined backrest + side wings
            builder.AddBeveledBox(new Vector3(0f, 0.06f, -0.02f), new Vector3(0.44f, 0.50f, 0.11f), 0.025f, 0.45f, 0.80f, Quaternion.Euler(-11f, 0f, 0f));
            builder.AddBeveledBox(new Vector3(-0.20f, 0.04f, 0.03f), new Vector3(0.08f, 0.42f, 0.09f), 0.018f, 0.6f, 0.85f, Quaternion.Euler(-11f, 0f, 0f));
            builder.AddBeveledBox(new Vector3(0.20f, 0.04f, 0.03f), new Vector3(0.08f, 0.42f, 0.09f), 0.018f, 0.6f, 0.85f, Quaternion.Euler(-11f, 0f, 0f));
            // Headrest
            builder.AddBeveledBox(new Vector3(0f, 0.41f, -0.08f), new Vector3(0.22f, 0.16f, 0.08f), 0.022f, 0.55f, 0.90f);
            return SaveMeshAsset(builder.ToMesh("SculptedCarSeat"), $"{RefinedDir}/SculptedCarSeat.asset");
        }

        public static Mesh BakeDetailedRadiator()
        {
            EnsureDir();
            var b = new MeshBuilder();
            // Core fins slab
            b.AddBeveledBox(Vector3.zero, new Vector3(0.56f, 0.24f, 0.052f), 0.004f, 0.25f, 0.65f);
            // Upper & lower header tanks
            b.AddBeveledBox(new Vector3(0f, 0.135f, 0f), new Vector3(0.59f, 0.042f, 0.078f), 0.008f, 0.65f, 0.88f);
            b.AddBeveledBox(new Vector3(0f, -0.135f, 0f), new Vector3(0.59f, 0.036f, 0.074f), 0.008f, 0.60f, 0.62f);
            // Cap neck
            b.AddCylinder(new Vector3(0.18f, 0.165f, 0f), 0.028f, 0.035f, 10, 0.72f, 0.92f);
            // Side brackets
            b.AddBeveledBox(new Vector3(-0.29f, 0f, 0f), new Vector3(0.025f, 0.28f, 0.068f), 0.004f, 0.70f, 0.78f);
            b.AddBeveledBox(new Vector3(0.29f, 0f, 0f), new Vector3(0.025f, 0.28f, 0.068f), 0.004f, 0.70f, 0.78f);
            return SaveMeshAsset(b.ToMesh("DetailedRadiator"), $"{RefinedDir}/DetailedRadiator.asset");
        }

        public static Mesh BakeBeveledWorkbenchTop()
        {
            EnsureDir();
            // Exact bounding box match: (1.0, 0.08, 3.2) centered at origin.
            var b = new MeshBuilder();
            const int planks = 4;
            float gap = 0.006f;
            float pw = (1.0f - gap * (planks - 1)) / planks;
            for (int i = 0; i < planks; i++)
            {
                float x = -0.5f + pw * 0.5f + i * (pw + gap);
                b.AddBeveledBox(new Vector3(x, 0f, 0f), new Vector3(pw, 0.08f, 3.2f), 0.008f, 0.58f, 0.85f);
            }
            return SaveMeshAsset(b.ToMesh("BeveledWorkbenchTop"), $"{RefinedDir}/BeveledWorkbenchTop.asset");
        }

        public static Mesh BakeCarDetailMesh(string kind)
        {
            EnsureDir();
            var b = new MeshBuilder();
            switch (kind)
            {
                case "SideMirror":
                    b.AddBeveledBox(new Vector3(0.03f, 0f, 0f), new Vector3(0.07f, 0.02f, 0.02f), 0.004f, 0.5f, 0.85f);
                    b.AddBeveledBox(new Vector3(0.085f, 0.02f, 0f), new Vector3(0.11f, 0.072f, 0.045f), 0.01f, 0.6f, 0.90f);
                    break;
                case "ExhaustPipe":
                    b.AddCylinder(Vector3.zero, 0.028f, 0.34f, 10, 0.72f, 0.65f, Quaternion.Euler(90f, 0f, 0f));
                    break;
                case "WiperBlade":
                    b.AddBeveledBox(new Vector3(0.16f, 0.015f, 0f), new Vector3(0.34f, 0.012f, 0.014f), 0.002f, 0.45f, 0.80f);
                    b.AddBeveledBox(new Vector3(0.04f, 0.02f, -0.02f), new Vector3(0.10f, 0.009f, 0.010f), 0.001f, 0.4f, 0.8f, Quaternion.Euler(0f, 22f, 0f));
                    break;
                case "LicensePlate":
                    b.AddBeveledBox(Vector3.zero, new Vector3(0.46f, 0.11f, 0.014f), 0.003f, 0.65f, 0.90f);
                    break;
                case "GaugeCluster":
                    b.AddCylinder(new Vector3(-0.07f, 0f, 0f), 0.052f, 0.022f, 14, 0.55f, 0.85f, Quaternion.Euler(90f, 0f, 0f));
                    b.AddCylinder(new Vector3(0.06f, 0f, 0f), 0.044f, 0.022f, 14, 0.55f, 0.85f, Quaternion.Euler(90f, 0f, 0f));
                    break;
            }
            return SaveMeshAsset(b.ToMesh($"CarDetails_{kind}"), $"{RefinedDir}/CarDetails_{kind}.asset");
        }

        public static Mesh BakeVolumetricShaftCone()
        {
            EnsureDir();
            // Open-ended tapered frustum along -Y with UVs along height (0=top, 1=bottom).
            const int segs = 20;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float rTop = 0.7f;
            float rBot = 3.2f;
            float h = 14f;

            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = u * Mathf.PI * 2f;
                float ca = Mathf.Cos(a);
                float sa = Mathf.Sin(a);
                Vector3 n = new Vector3(ca, 0.18f, sa).normalized;

                verts.Add(new Vector3(ca * rTop, 0f, sa * rTop));
                norms.Add(n);
                uvs.Add(new Vector2(u, 0f));

                verts.Add(new Vector3(ca * rBot, -h, sa * rBot));
                norms.Add(n);
                uvs.Add(new Vector2(u, 1f));
            }
            for (int i = 0; i < segs; i++)
            {
                int k = i * 2;
                tris.Add(k); tris.Add(k + 2); tris.Add(k + 1);
                tris.Add(k + 1); tris.Add(k + 2); tris.Add(k + 3);
            }

            var mesh = new Mesh { name = "VolumetricShaftCone" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return SaveMeshAsset(mesh, $"{RefinedDir}/VolumetricShaftCone.asset");
        }

        #region Helpers

        private static void EnsureDir()
        {
            if (!Directory.Exists(RefinedDir))
            {
                Directory.CreateDirectory(RefinedDir);
            }
        }

        private static Mesh LoadFirstMesh(string assetPath)
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is Mesh m) return m;
            }
            return null;
        }

        private static Mesh SaveMeshAsset(Mesh mesh, string path)
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                existing.Clear();
                existing.indexFormat = mesh.indexFormat;
                existing.vertices = mesh.vertices;
                if (mesh.normals != null && mesh.normals.Length == mesh.vertexCount) existing.normals = mesh.normals;
                if (mesh.uv != null && mesh.uv.Length == mesh.vertexCount) existing.uv = mesh.uv;
                if (mesh.colors != null && mesh.colors.Length == mesh.vertexCount) existing.colors = mesh.colors;
                existing.subMeshCount = mesh.subMeshCount;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    existing.SetTriangles(mesh.GetTriangles(s), s);
                }
                existing.RecalculateTangents();
                existing.RecalculateBounds();
                existing.UploadMeshData(false);
                EditorUtility.SetDirty(existing);
                UnityEngine.Object.DestroyImmediate(mesh);
                return existing;
            }
            mesh.UploadMeshData(false);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static Vector3Int Quantize(Vector3 v, float scale)
        {
            return new Vector3Int(Mathf.RoundToInt(v.x * scale), Mathf.RoundToInt(v.y * scale), Mathf.RoundToInt(v.z * scale));
        }

        private static Vector2 BoxProjectUV(Vector3 p, Vector3 n, float scale)
        {
            Vector3 an = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
            if (an.x >= an.y && an.x >= an.z) return new Vector2(p.z, p.y) * scale;
            if (an.y >= an.x && an.y >= an.z) return new Vector2(p.x, p.z) * scale;
            return new Vector2(p.x, p.y) * scale;
        }

        private static void BuildIcosphere(int subdivisions, List<Vector3> verts, List<int> tris)
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            verts.AddRange(new[]
            {
                new Vector3(-1, t, 0).normalized, new Vector3(1, t, 0).normalized,
                new Vector3(-1, -t, 0).normalized, new Vector3(1, -t, 0).normalized,
                new Vector3(0, -1, t).normalized, new Vector3(0, 1, t).normalized,
                new Vector3(0, -1, -t).normalized, new Vector3(0, 1, -t).normalized,
                new Vector3(t, 0, -1).normalized, new Vector3(t, 0, 1).normalized,
                new Vector3(-t, 0, -1).normalized, new Vector3(-t, 0, 1).normalized
            });
            tris.AddRange(new[]
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11,
                1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9,
                4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
            });

            var midCache = new Dictionary<long, int>();
            for (int s = 0; s < subdivisions; s++)
            {
                var nextTris = new List<int>(tris.Count * 4);
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    int ab = GetMid(a, b, verts, midCache);
                    int bc = GetMid(b, c, verts, midCache);
                    int ca = GetMid(c, a, verts, midCache);
                    nextTris.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                tris.Clear();
                tris.AddRange(nextTris);
            }
        }

        private static int GetMid(int i1, int i2, List<Vector3> verts, Dictionary<long, int> cache)
        {
            long key = i1 < i2 ? ((long)i1 << 32) + i2 : ((long)i2 << 32) + i1;
            if (cache.TryGetValue(key, out int idx)) return idx;
            Vector3 mid = (verts[i1] + verts[i2]).normalized;
            idx = verts.Count;
            verts.Add(mid);
            cache[key] = idx;
            return idx;
        }

        private sealed class MeshBuilder
        {
            private readonly List<Vector3> _v = new List<Vector3>();
            private readonly List<Vector2> _uv = new List<Vector2>();
            private readonly List<Color> _c = new List<Color>();
            private readonly List<int> _t = new List<int>();

            public void AddBeveledBox(Vector3 center, Vector3 size, float bevel, float edgeWear, float ao, Quaternion? rot = null)
            {
                Quaternion q = rot ?? Quaternion.identity;
                Vector3 hs = size * 0.5f;
                Vector3 inner = new Vector3(Mathf.Max(0.001f, hs.x - bevel), Mathf.Max(0.001f, hs.y - bevel), Mathf.Max(0.001f, hs.z - bevel));

                // 6 flat faces + subtle darkened bottom AO & edge-wear corners.
                Vector3[] normals = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
                Vector3[] ups = { Vector3.forward, Vector3.back, Vector3.up, Vector3.up, Vector3.up, Vector3.up };
                float[] ex = { hs.x, hs.x, hs.z, hs.z, hs.x, hs.x };
                float[] ey = { hs.z, hs.z, hs.y, hs.y, hs.y, hs.y };
                float[] ez = { hs.y, hs.y, hs.x, hs.x, hs.z, hs.z };

                for (int f = 0; f < 6; f++)
                {
                    Vector3 n = normals[f];
                    Vector3 uDir = ups[f];
                    Vector3 rDir = Vector3.Cross(n, uDir).normalized;
                    Vector3 fc = center + q * (n * ez[f]);
                    Vector3 rw = q * (rDir * ex[f]);
                    Vector3 uw = q * (uDir * ey[f]);
                    float faceAO = n == Vector3.down ? ao * 0.65f : ao;

                    int b = _v.Count;
                    _v.Add(fc - rw - uw);
                    _v.Add(fc + rw - uw);
                    _v.Add(fc - rw + uw);
                    _v.Add(fc + rw + uw);
                    _uv.Add(new Vector2(0, 0)); _uv.Add(new Vector2(ex[f] * 2f, 0));
                    _uv.Add(new Vector2(0, ey[f] * 2f)); _uv.Add(new Vector2(ex[f] * 2f, ey[f] * 2f));
                    Color col = new Color(edgeWear, faceAO, n == Vector3.down ? 0.9f : 0.25f, 1f);
                    _c.Add(col); _c.Add(col); _c.Add(col); _c.Add(col);
                    _t.Add(b); _t.Add(b + 2); _t.Add(b + 1);
                    _t.Add(b + 1); _t.Add(b + 2); _t.Add(b + 3);
                }
                _ = inner;
            }

            public void AddCylinder(Vector3 center, float radius, float height, int sides, float edgeWear, float ao, Quaternion? rot = null)
            {
                Quaternion q = rot ?? Quaternion.identity;
                float hh = height * 0.5f;
                int b = _v.Count;
                for (int i = 0; i <= sides; i++)
                {
                    float u = i / (float)sides;
                    float ang = u * Mathf.PI * 2f;
                    float cx = Mathf.Cos(ang) * radius;
                    float cz = Mathf.Sin(ang) * radius;
                    _v.Add(center + q * new Vector3(cx, -hh, cz));
                    _v.Add(center + q * new Vector3(cx, hh, cz));
                    _uv.Add(new Vector2(u, 0)); _uv.Add(new Vector2(u, 1));
                    Color col = new Color(edgeWear, ao, 0.25f, 1f);
                    _c.Add(col); _c.Add(col);
                }
                for (int i = 0; i < sides; i++)
                {
                    int k = b + i * 2;
                    _t.Add(k); _t.Add(k + 2); _t.Add(k + 1);
                    _t.Add(k + 1); _t.Add(k + 2); _t.Add(k + 3);
                }
                // Caps
                int capTop = _v.Count;
                _v.Add(center + q * new Vector3(0, hh, 0));
                _uv.Add(new Vector2(0.5f, 0.5f));
                _c.Add(new Color(edgeWear, ao, 0.1f, 1f));
                for (int i = 0; i < sides; i++)
                {
                    _t.Add(capTop);
                    _t.Add(b + (i + 1) * 2 + 1);
                    _t.Add(b + i * 2 + 1);
                }
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(_v);
                m.SetUVs(0, _uv);
                m.SetColors(_c);
                m.SetTriangles(_t, 0);
                m.RecalculateNormals();
                m.RecalculateTangents();
                m.RecalculateBounds();
                return m;
            }
        }

        #endregion
    }
}
