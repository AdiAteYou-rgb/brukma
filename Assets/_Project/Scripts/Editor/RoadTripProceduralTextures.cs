using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RoadTrip.Editor
{
    /// <summary>
    /// Generates deterministic, seamlessly tileable PBR procedural textures (albedo, normal,
    /// roughness/metal/AO mask, multi-octave turbulence, flow map, alpha-masked foliage cards,
    /// and soft dust particle sprite) under Assets/_Project/Textures/Generated/.
    /// </summary>
    public static class RoadTripProceduralTextures
    {
        public const string OutputDir = "Assets/_Project/Textures/Generated";

        public sealed class TextureSet
        {
            public Texture2D CarPaintA, CarPaintN, CarPaintR;
            public Texture2D CastMetalA, CastMetalN, CastMetalR;
            public Texture2D TireTreadA, TireTreadN, TireTreadR;
            public Texture2D AsphaltA, AsphaltN, AsphaltR;
            public Texture2D RoadLineA;
            public Texture2D BrickA, BrickN, BrickR;
            public Texture2D ConcreteA, ConcreteN, ConcreteR;
            public Texture2D WoodA, WoodN, WoodR;
            public Texture2D LeatherA, LeatherN, LeatherR;
            public Texture2D FabricA, FabricN;
            public Texture2D SandA, SandN;
            public Texture2D SandstoneA, SandstoneN;
            public Texture2D DesertMossA, DesertMossN;
            public Texture2D MudA, MudN;
            public Texture2D BarkA, BarkN;
            public Texture2D TurbulenceRGBA;
            public Texture2D WaterFlowMap;
            public Texture2D WaterRipplesN;
            public Texture2D DesertFoliageAlpha;
            public Texture2D DesertFernAlpha;
            public Texture2D DesertGrassAlpha;
            public Texture2D RadiatorFinsA, RadiatorFinsN;
            public Texture2D SoftParticle;
        }

        public static TextureSet GenerateAll(bool forceOverwrite = true)
        {
            if (!Directory.Exists(OutputDir))
            {
                Directory.CreateDirectory(OutputDir);
            }

            var set = new TextureSet();

            // 1. Multi-octave turbulence noise (R=fBM, G=ridged, B=warped fBM, A=fine grain)
            set.TurbulenceRGBA = GenTurbulenceRGBA("T_Turbulence_RGBA", 256, forceOverwrite);

            // 2. Car paint (subtle orange-peel normal + micro-scratch roughness)
            GenerateCarPaint(set, forceOverwrite);

            // 3. Cast metal (engines, chrome, hubs, aluminum)
            GenerateCastMetal(set, forceOverwrite);

            // 4. Tire tread (chevron tread + sidewall ribs)
            GenerateTireTread(set, forceOverwrite);

            // 5. Asphalt & flaking road line
            GenerateAsphalt(set, forceOverwrite);
            GenerateRoadLine(set, forceOverwrite);

            // 6. Brick & Concrete (garage)
            GenerateBrick(set, forceOverwrite);
            GenerateConcrete(set, forceOverwrite);

            // 7. Wood (workbench & crate)
            GenerateWood(set, forceOverwrite);

            // 8. Leather (interior seats/dashboard) & Fabric (player sleeves)
            GenerateLeather(set, forceOverwrite);
            GenerateFabric(set, forceOverwrite);

            // 9. Desert terrain layers: Sand, Stratified Sandstone, Lichen/Moss, Wet Mud
            GenerateSand(set, forceOverwrite);
            GenerateSandstone(set, forceOverwrite);
            GenerateDesertMoss(set, forceOverwrite);
            GenerateMud(set, forceOverwrite);

            // 10. Bark, Radiator Fins, Water Flow + Ripples
            GenerateBark(set, forceOverwrite);
            GenerateRadiatorFins(set, forceOverwrite);
            GenerateWaterMaps(set, forceOverwrite);

            // 11. Alpha-masked Foliage, Fern & Grass cards + Soft Dust Particle
            GenerateDesertFoliageAlpha(set, forceOverwrite);
            GenerateDesertFernAlpha(set, forceOverwrite);
            GenerateDesertGrassAlpha(set, forceOverwrite);
            GenerateSoftParticle(set, forceOverwrite);

            AssetDatabase.SaveAssets();
            return set;
        }

        #region Seamless Hash & Noise Math

        private static float Hash2(int ix, int iy, int seed)
        {
            int n = ix * 374761393 + iy * 668265263 + seed * 1442695041;
            n = (n ^ (n >> 13)) * 1274126177;
            n = n ^ (n >> 16);
            return (n & 0x7FFFFFFF) / 2147483647f;
        }

        private static float ValueNoiseTile(float x, float y, int period, int seed)
        {
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float fx = x - ix;
            float fy = y - iy;
            float ux = fx * fx * (3f - 2f * fx);
            float uy = fy * fy * (3f - 2f * fy);

            int x0 = Mod(ix, period);
            int x1 = Mod(ix + 1, period);
            int y0 = Mod(iy, period);
            int y1 = Mod(iy + 1, period);

            float v00 = Hash2(x0, y0, seed);
            float v10 = Hash2(x1, y0, seed);
            float v01 = Hash2(x0, y1, seed);
            float v11 = Hash2(x1, y1, seed);

            return Mathf.Lerp(Mathf.Lerp(v00, v10, ux), Mathf.Lerp(v01, v11, ux), uy);
        }

        private static float FbmTile(float u, float v, int basePeriod, int octaves, int seed)
        {
            float sum = 0f;
            float amp = 0.5f;
            float norm = 0f;
            int period = basePeriod;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * ValueNoiseTile(u * period, v * period, period, seed + i * 31);
                norm += amp;
                amp *= 0.5f;
                period *= 2;
            }
            return sum / Mathf.Max(norm, 1e-5f);
        }

        private static float RidgedTile(float u, float v, int basePeriod, int octaves, int seed)
        {
            float sum = 0f;
            float amp = 0.5f;
            float norm = 0f;
            int period = basePeriod;
            for (int i = 0; i < octaves; i++)
            {
                float n = ValueNoiseTile(u * period, v * period, period, seed + i * 53);
                n = 1f - Mathf.Abs(n * 2f - 1f);
                sum += amp * n * n;
                norm += amp;
                amp *= 0.5f;
                period *= 2;
            }
            return sum / Mathf.Max(norm, 1e-5f);
        }

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(edge1 - edge0, 1e-6f));
            return t * t * (3f - 2f * t);
        }

        private static int Mod(int x, int m)
        {
            int r = x % m;
            return r < 0 ? r + m : r;
        }

        private static Color[] HeightToNormal(float[] h, int size, float strength)
        {
            var cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int ym = Mod(y - 1, size);
                int yp = Mod(y + 1, size);
                for (int x = 0; x < size; x++)
                {
                    int xm = Mod(x - 1, size);
                    int xp = Mod(x + 1, size);

                    float dx = (h[y * size + xp] - h[y * size + xm]) * strength;
                    float dy = (h[yp * size + x] - h[ym * size + x]) * strength;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    cols[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            return cols;
        }

        private static Texture2D SaveAndImport(
            string fileName,
            int size,
            Color[] pixels,
            bool isNormal,
            bool isSRGB,
            bool clamp,
            bool forceOverwrite)
        {
            string path = $"{OutputDir}/{fileName}.png";
            if (forceOverwrite || !File.Exists(path))
            {
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, !isSRGB);
                tex.SetPixels(pixels);
                tex.Apply();
                byte[] bytes = tex.EncodeToPNG();
                Object.DestroyImmediate(tex);
                File.WriteAllBytes(path, bytes);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }

            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                bool dirty = false;
                var targetType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (imp.textureType != targetType) { imp.textureType = targetType; dirty = true; }
                if (!isNormal && imp.sRGBTexture != isSRGB) { imp.sRGBTexture = isSRGB; dirty = true; }
                var wrap = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                if (imp.wrapMode != wrap) { imp.wrapMode = wrap; dirty = true; }
                if (imp.filterMode != FilterMode.Trilinear) { imp.filterMode = FilterMode.Trilinear; dirty = true; }
                if (imp.anisoLevel != 8) { imp.anisoLevel = 8; dirty = true; }
                if (imp.mipmapEnabled != true) { imp.mipmapEnabled = true; dirty = true; }
                if (imp.alphaIsTransparency != (fileName.Contains("Alpha") || fileName.Contains("Particle")))
                {
                    imp.alphaIsTransparency = fileName.Contains("Alpha") || fileName.Contains("Particle");
                    dirty = true;
                }
                if (imp.textureCompression != TextureImporterCompression.Uncompressed && fileName.Contains("FlowMap"))
                {
                    imp.textureCompression = TextureImporterCompression.Uncompressed;
                    dirty = true;
                }
                if (dirty) imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        #endregion

        #region Texture Generators

        private static Texture2D GenTurbulenceRGBA(string name, int size, bool overwrite)
        {
            var cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float fbm = FbmTile(u, v, 4, 5, 11);
                    float ridged = RidgedTile(u, v, 4, 4, 71);
                    float wx = FbmTile(u + 0.31f, v + 0.17f, 3, 3, 103);
                    float wy = FbmTile(u + 0.73f, v + 0.59f, 3, 3, 149);
                    float warped = FbmTile(u + (wx - 0.5f) * 0.25f, v + (wy - 0.5f) * 0.25f, 4, 4, 211);
                    float fine = FbmTile(u, v, 16, 3, 307);
                    cols[y * size + x] = new Color(fbm, ridged, warped, fine);
                }
            }
            return SaveAndImport(name, size, cols, false, false, false, overwrite);
        }

        private static void GenerateCarPaint(TextureSet set, bool overwrite)
        {
            const int s = 256;
            var a = new Color[s * s];
            var r = new Color[s * s];
            var h = new float[s * s];
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / s;
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / s;
                    float orangePeel = FbmTile(u, v, 24, 3, 17);
                    float mottle = FbmTile(u, v, 4, 4, 29);
                    float scratch = Mathf.Pow(RidgedTile(u * 2f, v * 0.5f, 8, 2, 43), 6f) * 0.35f;
                    float baseVal = Mathf.Lerp(0.92f, 1.04f, mottle) - scratch * 0.08f;
                    a[y * s + x] = new Color(baseVal, baseVal, baseVal, 1f);
                    float rough = Mathf.Clamp01(0.32f + orangePeel * 0.22f + mottle * 0.18f + scratch);
                    r[y * s + x] = new Color(rough, 0.5f, Mathf.Lerp(0.88f, 1f, mottle), 1f);
                    h[y * s + x] = orangePeel * 0.6f - scratch * 0.4f;
                }
            }
            set.CarPaintA = SaveAndImport("T_CarPaint_A", s, a, false, true, false, overwrite);
            set.CarPaintN = SaveAndImport("T_CarPaint_N", s, HeightToNormal(h, s, 1.8f), true, false, false, overwrite);
            set.CarPaintR = SaveAndImport("T_CarPaint_R", s, r, false, false, false, overwrite);
        }

        private static void GenerateCastMetal(TextureSet set, bool overwrite)
        {
            const int s = 256;
            var a = new Color[s * s];
            var r = new Color[s * s];
            var h = new float[s * s];
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / s;
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / s;
                    float grain = FbmTile(u, v, 32, 3, 61);
                    float pits = RidgedTile(u, v, 10, 4, 89);
                    float oil = FbmTile(u, v, 4, 4, 127);
                    float c = Mathf.Lerp(0.76f, 1.06f, grain * 0.55f + (1f - oil) * 0.45f) * (0.86f + pits * 0.16f);
                    a[y * s + x] = new Color(c, c * 0.99f, c * 0.97f, 1f);
                    float rough = Mathf.Clamp01(0.38f + (1f - grain) * 0.35f + (oil > 0.62f ? -0.18f : 0.08f));
                    r[y * s + x] = new Color(rough, Mathf.Clamp01(0.85f - oil * 0.35f), Mathf.Lerp(0.65f, 1f, pits), 1f);
                    h[y * s + x] = grain * 0.55f + pits * 0.45f;
                }
            }
            set.CastMetalA = SaveAndImport("T_CastMetal_A", s, a, false, true, false, overwrite);
            set.CastMetalN = SaveAndImport("T_CastMetal_N", s, HeightToNormal(h, s, 4.5f), true, false, false, overwrite);
            set.CastMetalR = SaveAndImport("T_CastMetal_R", s, r, false, false, false, overwrite);
        }

        private static void GenerateTireTread(TextureSet set, bool overwrite)
        {
            const int s = 256;
            var a = new Color[s * s];
            var r = new Color[s * s];
            var h = new float[s * s];
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / s;
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / s;
                    float micro = FbmTile(u, v, 24, 3, 193);
                    float dust = FbmTile(u, v, 6, 3, 223);
                    // Chevron block tread pattern
                    float groove = Mathf.Abs(Mathf.Sin((u + Mathf.Abs(v - 0.5f) * 1.4f) * Mathf.PI * 10f));
                    float circ = Mathf.Abs(Mathf.Sin(v * Mathf.PI * 5f));
                    float lug = Mathf.Clamp01((groove > 0.25f && circ > 0.22f) ? 1f : 0.1f);
                    float col = Mathf.Lerp(0.62f, 1.02f, lug) * Mathf.Lerp(0.88f, 1.12f, micro);
                    a[y * s + x] = new Color(col, col * Mathf.Lerp(0.95f, 0.99f, lug), col * Mathf.Lerp(0.85f, 0.97f, lug), 1f);
                    float rough = Mathf.Clamp01(0.76f + dust * 0.18f - lug * 0.12f);
                    r[y * s + x] = new Color(rough, 0f, Mathf.Lerp(0.55f, 1f, lug), 1f);
                    h[y * s + x] = lug * 0.8f + micro * 0.2f;
                }
            }
            set.TireTreadA = SaveAndImport("T_TireTread_A", s, a, false, true, false, overwrite);
            set.TireTreadN = SaveAndImport("T_TireTread_N", s, HeightToNormal(h, s, 6.0f), true, false, false, overwrite);
            set.TireTreadR = SaveAndImport("T_TireTread_R", s, r, false, false, false, overwrite);
        }

        private static void GenerateAsphalt(TextureSet set, bool overwrite)
        {
            const int s = 512;
            var a = new Color[s * s];
            var r = new Color[s * s];
            var h = new float[s * s];
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / s;
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / s;
                    float agg = ValueNoiseTile(u * 96f, v * 96f, 96, 311);
                    float stone = FbmTile(u, v, 16, 4, 331);
                    float wear = FbmTile(u, v, 3, 4, 353);
                    float crackField = RidgedTile(u, v, 4, 4, 383);
                    float crack = SmoothStep01(0.90f, 0.97f, crackField);
                    float dust = Mathf.Clamp01((wear - 0.52f) * 2.1f);

                    float lum = Mathf.Lerp(0.68f, 1.18f, agg * 0.5f + stone * 0.5f) * (1f - crack * 0.65f);
                    Color baseC = new Color(lum, lum * 1.01f, lum * 1.03f, 1f);
                    Color sandTint = new Color(1.05f, 0.92f, 0.72f, 1f);
                    a[y * s + x] = Color.Lerp(baseC, sandTint * lum, dust * 0.45f);

                    float rough = Mathf.Clamp01(0.66f + (1f - agg) * 0.25f + crack * 0.25f - (wear < 0.35f ? 0.16f : 0f));
                    r[y * s + x] = new Color(rough, 0f, 1f - crack * 0.7f, 1f);
                    h[y * s + x] = agg * 0.42f + stone * 0.48f - crack * 0.85f;
                }
            }
            set.AsphaltA = SaveAndImport("T_Asphalt_A", s, a, false, true, false, overwrite);
            set.AsphaltN = SaveAndImport("T_Asphalt_N", s, HeightToNormal(h, s, 6.2f), true, false, false, overwrite);
            set.AsphaltR = SaveAndImport("T_Asphalt_R", s, r, false, false, false, overwrite);
        }

        private static void GenerateRoadLine(TextureSet set, bool overwrite)
        {
            const int s = 128;
            var a = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / s;
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / s;
                    float flake = FbmTile(u, v, 8, 4, 409);
                    float lum = flake < 0.34f ? 0.52f : Mathf.Lerp(0.88f, 1.02f, flake);
                    a[y * s + x] = new Color(lum, lum * 0.98f, lum * 0.92f, 1f);
                }
            }
            set.RoadLineA = SaveAndImport("T_RoadLine_A", s, a, false, true, false, overwrite);
        }

        private static void GenerateBrick(TextureSet set, bool overwrite)
        {
            const int s = 512;
            var a = new Color[s * s];
            var r = new Color[s * s];
            var h = new float[s * s];
            const int rows = 8;
            const int colsX = 4;

            for (int y = 0; y < s; y++)
            {
                float v = (float)y / s;
                int row = Mathf.FloorToInt(v * rows);
                float rv = v * rows - row;
                float xShift = (row % 2) * 0.5f;

                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / s;
                    float su = u * colsX + xShift;
                    int col = Mathf.FloorToInt(su);
                    float ru = su - col;

                    float edgeW = Mathf.Min(Mathf.Min(ru, 1f - ru) * 18f, Mathf.Min(rv, 1f - rv) * 10f);
                    float grain = FbmTile(u, v, 16, 4, 449);
                    float brickVar = Hash2(Mod(col, colsX), Mod(row, rows), 467);
                    float mortarMask = Mathf.Clamp01(1f - SmoothStep01(0.18f, 0.52f, edgeW + (grain - 0.5f) * 0.25f));

                    Color brickC = Color.Lerp(new Color(0.84f, 0.72f, 0.64f), new Color(1.08f, 0.95f, 0.86f), brickVar) * Mathf.Lerp(0.82f, 1.12f, grain);
                    Color mortarC = new Color(0.68f, 0.65f, 0.58f) * Mathf.Lerp(0.85f, 1.05f, grain);
                    a[y * s + x] = Color.Lerp(brickC, mortarC, mortarMask);

                    float rough = Mathf.Lerp(0.76f, 0.96f, mortarMask) + (grain - 0.5f) * 0.14f;
                    r[y * s + x] = new Color(Mathf.Clamp01(rough), 0f, Mathf.Lerp(1f, 0.42f, mortarMask), 1f);
                    h[y * s + x] = Mathf.Lerp(0.75f + grain * 0.25f, 0.18f + grain * 0.1f, mortarMask);
                }
            }
            set.BrickA = SaveAndImport("T_Brick_A", s, a, false, true, false, overwrite);
            set.BrickN = SaveAndImport("T_Brick_N", s, HeightToNormal(h, s, 6.5f), true, false, false, overwrite);
            set.BrickR = SaveAndImport("T_Brick_R", s, r, false, false, false, overwrite);
        }

        private static void GenerateConcrete(TextureSet set, bool overwrite)
        {
            const int s = 512;
            var a = new Color[s * s];
            var r = new Color[s * s];
            var h = new float[s * s];
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / s;
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / s;
                    float baseN = FbmTile(u, v, 6, 5, 503);
                    float fine = ValueNoiseTile(u * 64f, v * 64f, 64, 521);
                    float crack = SmoothStep01(0.91f, 0.97f, RidgedTile(u, v, 3, 4, 541));
                    float jointX = Mathf.Min(Mathf.Abs(u - 0.5f), Mathf.Min(u, 1f - u));
                    float jointY = Mathf.Min(Mathf.Abs(v - 0.5f), Mathf.Min(v, 1f - v));
                    float joint = Mathf.Clamp01(1f - SmoothStep01(0.004f, 0.012f, Mathf.Min(jointX, jointY)));
                    float stain = Mathf.Clamp01((FbmTile(u, v, 3, 3, 563) - 0.62f) * 3f);

                    float lum = Mathf.Lerp(0.76f, 1.08f, baseN * 0.7f + fine * 0.3f) * (1f - joint * 0.45f) * (1f - crack * 0.45f) * (1f - stain * 0.25f);
                    a[y * s + x] = new Color(lum, lum * 0.98f, lum * 0.95f, 1f);
                    float rough = Mathf.Clamp01(0.72f + baseN * 0.16f - stain * 0.25f);
                    r[y * s + x] = new Color(rough, 0f, 1f - Mathf.Max(joint, crack) * 0.65f, 1f);
                    h[y * s + x] = baseN * 0.5f + fine * 0.3f - joint * 0.6f - crack * 0.55f;
                }
            }
            set.ConcreteA = SaveAndImport("T_Concrete_A", s, a, false, true, false, overwrite);
            set.ConcreteN = SaveAndImport("T_Concrete_N", s, HeightToNormal(h, s, 4.8f), true, false, false, overwrite);
            set.ConcreteR = SaveAndImport("T_Concrete_R", s, r, false, false, false, overwrite);
        }

        private static void GenerateWood(TextureSet set, bool overwrite)
        {
            const int s = 512;
            var a = new Color[s * s];
            var r = new Color[s * s];
            var h = new float[s * s];
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / s;
                float plankIdx = Mathf.Floor(v * 4f);
                float pv = (v * 4f) - plankIdx;
                float seam = Mathf.Clamp01(1f - SmoothStep01(0.01f, 0.04f, Mathf.Min(pv, 1f - pv)));
                float plankShift = Hash2((int)plankIdx, 7, 601) * 5.0f;
                float plankTone = Mathf.Lerp(0.86f, 1.12f, Hash2((int)plankIdx, 19, 613));

                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / s;
                    float warp = FbmTile(u, v, 3, 4, 631) * 1.4f;
                    float ring = Mathf.Sin((v * 22f + warp + plankShift) * Mathf.PI * 2f) * 0.5f + 0.5f;
                    float fiber = ValueNoiseTile(u * 12f, v * 96f, 96, 653);
                    float grain = Mathf.Lerp(ring, fiber, 0.42f);

                    Color lightWood = new Color(1.08f, 0.96f, 0.80f);
                    Color darkWood = new Color(0.62f, 0.46f, 0.30f);
                    Color c = Color.Lerp(darkWood, lightWood, grain) * plankTone * (1f - seam * 0.55f);
                    a[y * s + x] = c;
                    float rough = Mathf.Clamp01(0.58f + (1f - grain) * 0.25f + seam * 0.2f);
                    r[y * s + x] = new Color(rough, 0f, 1f - seam * 0.7f, 1f);
                    h[y * s + x] = grain * 0.5f + fiber * 0.2f - seam * 0.7f;
                }
            }
            set.WoodA = SaveAndImport("T_Wood_A", s, a, false, true, false, overwrite);
            set.WoodN = SaveAndImport("T_Wood_N", s, HeightToNormal(h, s, 5.0f), true, false, false, overwrite);
            set.WoodR = SaveAndImport("T_Wood_R", s, r, false, false, false, overwrite);
        }

        private static void GenerateLeather(TextureSet set, bool overwrite)
        {
            const int s = 256;
            var a = new Color[s * s];
            var r = new Color[s * s];
            var h = new float[s * s];
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / s;
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / s;
                    float pebble = RidgedTile(u, v, 24, 3, 701);
                    float wear = FbmTile(u, v, 4, 3, 727);
                    float lum = Mathf.Lerp(0.84f, 1.08f, pebble * 0.4f + wear * 0.6f);
                    a[y * s + x] = new Color(lum, lum * 0.96f, lum * 0.90f, 1f);
                    r[y * s + x] = new Color(Mathf.Clamp01(0.52f + (1f - pebble) * 0.30f), 0f, Mathf.Lerp(0.75f, 1f, pebble), 1f);
                    h[y * s + x] = pebble * 0.75f + wear * 0.25f;
                }
            }
            set.LeatherA = SaveAndImport("T_Leather_A", s, a, false, true, false, overwrite);
            set.LeatherN = SaveAndImport("T_Leather_N", s, HeightToNormal(h, s, 3.8f), true, false, false, overwrite);
            set.LeatherR = SaveAndImport("T_Leather_R", s, r, false, false, false, overwrite);
        }

        private static void GenerateFabric(TextureSet set, bool overwrite)
        {
            const int s = 256;
            var a = new Color[s * s];
            var h = new float[s * s];
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / s;
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / s;
                    float warp = Mathf.Sin((u * 48f + v * 24f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                    float weft = Mathf.Sin((v * 48f - u * 12f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                    float weave = warp * 0.6f + weft * 0.4f;
                    float fold = FbmTile(u, v, 4, 3, 757);
                    float lum = Mathf.Lerp(0.84f, 1.08f, weave * 0.5f + fold * 0.5f);
                    a[y * s + x] = new Color(lum, lum, lum, 1f);
                    h[y * s + x] = weave * 0.6f + fold * 0.4f;
                }
            }
            set.FabricA = SaveAndImport("T_Fabric_A", s, a, false, true, false, overwrite);
            set.FabricN = SaveAndImport("T_Fabric_N", s, HeightToNormal(h, s, 3.0f), true, false, false, overwrite);
        }

        private static void GenerateSand(TextureSet set, bool overwrite)
        {
            const int s = 512;
            var a = new Color[s * s];
            var h = new float[s * s];
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / s;
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / s;
                    float warp = FbmTile(u, v, 4, 4, 809) * 0.45f;
                    float ripples = Mathf.Sin((v * 14f + u * 2f + warp * 4f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                    ripples = Mathf.Pow(ripples, 0.85f);
                    float grit = ValueNoiseTile(u * 96f, v * 96f, 96, 827);
                    float pebble = SmoothStep01(0.92f, 0.99f, ValueNoiseTile(u * 48f, v * 48f, 48, 853));
                    float lum = Mathf.Lerp(0.84f, 1.12f, ripples * 0.6f + grit * 0.4f) * (1f - pebble * 0.25f);
                    a[y * s + x] = new Color(lum, lum * 0.97f, lum * 0.90f, 1f);
                    h[y * s + x] = ripples * 0.65f + grit * 0.20f + pebble * 0.4f;
                }
            }
            set.SandA = SaveAndImport("T_Sand_A", s, a, false, true, false, overwrite);
            set.SandN = SaveAndImport("T_Sand_N", s, HeightToNormal(h, s, 4.2f), true, false, false, overwrite);
        }

        private static void GenerateSandstone(TextureSet set, bool overwrite)
        {
            const int s = 512;
            var a = new Color[s * s];
            var h = new float[s * s];
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / s;
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / s;
                    float w = FbmTile(u, v, 4, 4, 877) * 0.28f;
                    float strata = Mathf.Sin((v * 10f + w * 4f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                    float strataFine = Mathf.Sin((v * 28f + w * 8f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                    float crag = RidgedTile(u, v, 6, 5, 907);
                    float lum = Mathf.Lerp(0.62f, 1.18f, strata * 0.45f + strataFine * 0.20f + crag * 0.35f);
                    Color bandTint = Color.Lerp(new Color(0.95f, 0.72f, 0.55f), new Color(1.08f, 0.96f, 0.80f), strata);
                    a[y * s + x] = bandTint * lum;
                    h[y * s + x] = strata * 0.4f + strataFine * 0.15f + crag * 0.45f;
                }
            }
            set.SandstoneA = SaveAndImport("T_Sandstone_A", s, a, false, true, false, overwrite);
            set.SandstoneN = SaveAndImport("T_Sandstone_N", s, HeightToNormal(h, s, 7.5f), true, false, false, overwrite);
        }

        private static void GenerateDesertMoss(TextureSet set, bool overwrite)
        {
            const int s = 256;
            var a = new Color[s * s];
            var h = new float[s * s];
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / s;
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / s;
                    float tuft = FbmTile(u, v, 10, 4, 941);
                    float micro = ValueNoiseTile(u * 48f, v * 48f, 48, 967);
                    Color c = Color.Lerp(new Color(0.62f, 0.64f, 0.44f), new Color(1.05f, 1.00f, 0.72f), tuft * 0.7f + micro * 0.3f);
                    a[y * s + x] = c;
                    h[y * s + x] = tuft * 0.65f + micro * 0.35f;
                }
            }
            set.DesertMossA = SaveAndImport("T_DesertMoss_A", s, a, false, true, false, overwrite);
            set.DesertMossN = SaveAndImport("T_DesertMoss_N", s, HeightToNormal(h, s, 5.2f), true, false, false, overwrite);
        }

        private static void GenerateMud(TextureSet set, bool overwrite)
        {
            const int s = 256;
            var a = new Color[s * s];
            var h = new float[s * s];
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / s;
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / s;
                    float churn = FbmTile(u, v, 5, 4, 991);
                    float rut = RidgedTile(u * 0.5f, v * 2f, 6, 3, 1013);
                    float lum = Mathf.Lerp(0.68f, 1.15f, churn * 0.55f + rut * 0.45f);
                    a[y * s + x] = new Color(lum, lum * 0.90f, lum * 0.78f, 1f);
                    h[y * s + x] = churn * 0.55f + rut * 0.45f;
                }
            }
            set.MudA = SaveAndImport("T_Mud_A", s, a, false, true, false, overwrite);
            set.MudN = SaveAndImport("T_Mud_N", s, HeightToNormal(h, s, 6.0f), true, false, false, overwrite);
        }

        private static void GenerateBark(TextureSet set, bool overwrite)
        {
            const int s = 256;
            var a = new Color[s * s];
            var h = new float[s * s];
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / s;
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / s;
                    float warp = FbmTile(u, v, 4, 3, 1049) * 0.14f;
                    float ridge = RidgedTile(u * 2.5f + warp, v * 0.5f, 8, 4, 1069);
                    float lum = Mathf.Lerp(0.45f, 1.05f, ridge);
                    a[y * s + x] = new Color(lum, lum * 0.88f, lum * 0.72f, 1f);
                    h[y * s + x] = ridge;
                }
            }
            set.BarkA = SaveAndImport("T_Bark_A", s, a, false, true, false, overwrite);
            set.BarkN = SaveAndImport("T_Bark_N", s, HeightToNormal(h, s, 7.0f), true, false, false, overwrite);
        }

        private static void GenerateRadiatorFins(TextureSet set, bool overwrite)
        {
            const int s = 256;
            var a = new Color[s * s];
            var h = new float[s * s];
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / s;
                float slat = Mathf.Abs(Mathf.Sin(v * Mathf.PI * 32f));
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / s;
                    float vert = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 8f)) > 0.12f ? 1f : 0.35f;
                    float fin = slat * vert;
                    float lum = Mathf.Lerp(0.18f, 0.82f, fin);
                    a[y * s + x] = new Color(lum * 0.9f, lum * 0.92f, lum * 0.96f, 1f);
                    h[y * s + x] = fin;
                }
            }
            set.RadiatorFinsA = SaveAndImport("T_RadiatorFins_A", s, a, false, true, false, overwrite);
            set.RadiatorFinsN = SaveAndImport("T_RadiatorFins_N", s, HeightToNormal(h, s, 7.5f), true, false, false, overwrite);
        }

        private static void GenerateWaterMaps(TextureSet set, bool overwrite)
        {
            const int s = 256;
            var flowCols = new Color[s * s];
            var rippleH = new float[s * s];
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / s;
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / s;
                    float fx = FbmTile(u, v, 3, 4, 1103) * 2f - 1f;
                    float fy = FbmTile(u + 0.43f, v + 0.21f, 3, 4, 1129) * 2f - 1f;
                    // Gentle prevailing drift along +Y/+X
                    Vector2 dir = new Vector2(fx * 0.8f + 0.2f, fy * 0.8f + 0.35f);
                    dir = Vector2.ClampMagnitude(dir, 1f);
                    flowCols[y * s + x] = new Color(dir.x * 0.5f + 0.5f, dir.y * 0.5f + 0.5f, 0.5f, 1f);

                    float w0 = FbmTile(u, v, 6, 4, 1151);
                    float w1 = RidgedTile(u, v, 8, 3, 1171);
                    rippleH[y * s + x] = w0 * 0.6f + w1 * 0.4f;
                }
            }
            set.WaterFlowMap = SaveAndImport("T_WaterFlowMap", s, flowCols, false, false, false, overwrite);
            set.WaterRipplesN = SaveAndImport("T_WaterRipples_N", s, HeightToNormal(rippleH, s, 4.5f), true, false, false, overwrite);
        }

        private static void GenerateDesertFoliageAlpha(TextureSet set, bool overwrite)
        {
            const int s = 512;
            var cols = new Color[s * s];
            // Draw crisp branching twigs + clustered elongated acacia leaflets with alpha mask!
            for (int i = 0; i < cols.Length; i++) cols[i] = new Color(0.25f, 0.32f, 0.16f, 0f);

            var rng = new System.Random(1337);
            // Main central stem + 5 paired sub-branches radiating upward
            DrawSegment(cols, s, new Vector2(0.5f, 0.04f), new Vector2(0.5f, 0.90f), 0.014f, new Color(0.32f, 0.24f, 0.16f, 1f));
            for (int b = 0; b < 7; b++)
            {
                float t = 0.16f + b * 0.11f;
                float side = (b % 2 == 0) ? -1f : 1f;
                Vector2 p0 = new Vector2(0.5f, t);
                Vector2 p1 = new Vector2(0.5f + side * (0.28f - t * 0.12f), t + 0.16f + (float)rng.NextDouble() * 0.06f);
                DrawSegment(cols, s, p0, p1, 0.008f, new Color(0.34f, 0.26f, 0.17f, 1f));

                // Scatter slender leaflets along each branch
                int leaflets = 14;
                for (int l = 0; l < leaflets; l++)
                {
                    float lt = 0.18f + (l / (float)(leaflets - 1)) * 0.85f;
                    Vector2 basePt = Vector2.Lerp(p0, p1, lt);
                    for (int sSide = -1; sSide <= 1; sSide += 2)
                    {
                        float angle = Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) + sSide * (0.72f + (float)rng.NextDouble() * 0.35f);
                        float len = 0.065f + (float)rng.NextDouble() * 0.045f;
                        float wid = 0.016f + (float)rng.NextDouble() * 0.009f;
                        float g = Mathf.Lerp(0.42f, 0.62f, (float)rng.NextDouble());
                        Color leafCol = new Color(g * 0.72f, g, g * 0.42f, 1f);
                        DrawLeafEllipse(cols, s, basePt + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (len * 0.65f), angle, len, wid, leafCol);
                    }
                }
            }

            // Crown leaflets at tip
            for (int c = 0; c < 10; c++)
            {
                float angle = Mathf.PI * 0.5f + ((c - 4.5f) * 0.28f);
                float len = 0.075f + (float)rng.NextDouble() * 0.03f;
                DrawLeafEllipse(cols, s, new Vector2(0.5f, 0.88f) + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.045f, angle, len, 0.020f, new Color(0.44f, 0.58f, 0.25f, 1f));
            }

            BleedAlphaColors(cols, s, 4);
            set.DesertFoliageAlpha = SaveAndImport("T_DesertFoliage_Alpha", s, cols, false, true, true, overwrite);
        }

        private static void GenerateDesertFernAlpha(TextureSet set, bool overwrite)
        {
            const int s = 512;
            var cols = new Color[s * s];
            for (int i = 0; i < cols.Length; i++) cols[i] = new Color(0.28f, 0.33f, 0.16f, 0f);

            var rng = new System.Random(4242);
            // Draw 3 graceful desert fern / scrub blades rising from bottom center
            float[] tilts = { -0.34f, 0.0f, 0.32f };
            float[] heights = { 0.78f, 0.94f, 0.76f };
            for (int f = 0; f < tilts.Length; f++)
            {
                Vector2 p0 = new Vector2(0.5f, 0.02f);
                Vector2 pMid = new Vector2(0.5f + tilts[f] * 0.45f, heights[f] * 0.55f);
                Vector2 p1 = new Vector2(0.5f + tilts[f], heights[f]);
                DrawSegment(cols, s, p0, pMid, 0.008f, new Color(0.35f, 0.30f, 0.18f, 1f));
                DrawSegment(cols, s, pMid, p1, 0.005f, new Color(0.38f, 0.36f, 0.20f, 1f));

                int pairs = 15;
                for (int i = 1; i <= pairs; i++)
                {
                    float t = i / (float)(pairs + 1);
                    Vector2 pt = t < 0.5f ? Vector2.Lerp(p0, pMid, t * 2f) : Vector2.Lerp(pMid, p1, (t - 0.5f) * 2f);
                    float sizeFade = Mathf.Sin(t * Mathf.PI);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float ang = Mathf.PI * 0.5f - tilts[f] * 0.65f + side * (0.95f - t * 0.25f);
                        float len = (0.04f + sizeFade * 0.11f) * (0.85f + (float)rng.NextDouble() * 0.3f);
                        float wid = 0.011f + sizeFade * 0.011f;
                        float g = Mathf.Lerp(0.36f, 0.58f, t * 0.6f + (float)rng.NextDouble() * 0.4f);
                        DrawLeafEllipse(cols, s, pt + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (len * 0.68f), ang, len, wid, new Color(g * 0.85f, g * 0.96f, g * 0.44f, 1f));
                    }
                }
            }

            BleedAlphaColors(cols, s, 4);
            set.DesertFernAlpha = SaveAndImport("T_DesertFern_Alpha", s, cols, false, true, true, overwrite);
        }

        public static Texture2D GenerateGrassTextureIfMissing(bool forceOverwrite = false)
        {
            if (!Directory.Exists(OutputDir)) Directory.CreateDirectory(OutputDir);
            var set = new TextureSet();
            GenerateDesertGrassAlpha(set, forceOverwrite);
            AssetDatabase.SaveAssets();
            return set.DesertGrassAlpha;
        }

        private static void GenerateDesertGrassAlpha(TextureSet set, bool overwrite)
        {
            const int s = 512;
            var cols = new Color[s * s];
            for (int i = 0; i < cols.Length; i++) cols[i] = new Color(0.42f, 0.44f, 0.22f, 0f);

            var rng = new System.Random(7331);
            // Draw 18 gracefully arched desert/steppe grass blades rising from the bottom base.
            int blades = 18;
            for (int b = 0; b < blades; b++)
            {
                float rootX = 0.14f + (b / (float)(blades - 1)) * 0.72f + ((float)rng.NextDouble() - 0.5f) * 0.045f;
                float height = 0.44f + (float)rng.NextDouble() * 0.48f;
                // Outer blades arch wider outward for a lush natural bunchgrass silhouette.
                float distFromMid = (rootX - 0.5f) * 2f;
                float lean = distFromMid * (0.16f + (float)rng.NextDouble() * 0.14f) + ((float)rng.NextDouble() - 0.5f) * 0.12f;
                float baseWidth = 0.015f + (float)rng.NextDouble() * 0.010f;
                float dryMix = (float)rng.NextDouble();

                Color rootCol = Color.Lerp(new Color(0.24f, 0.28f, 0.11f, 1f), new Color(0.32f, 0.29f, 0.14f, 1f), dryMix);
                Color midCol = Color.Lerp(new Color(0.42f, 0.47f, 0.19f, 1f), new Color(0.56f, 0.49f, 0.23f, 1f), dryMix);
                Color tipCol = Color.Lerp(new Color(0.64f, 0.61f, 0.28f, 1f), new Color(0.76f, 0.64f, 0.34f, 1f), dryMix * 0.85f);

                const int segs = 14;
                Vector2 prev = new Vector2(rootX, 0.01f);
                for (int k = 1; k <= segs; k++)
                {
                    float t = k / (float)segs;
                    float x = rootX + lean * (t * t) * 1.15f;
                    float y = 0.01f + height * (t - t * t * 0.08f);
                    Vector2 cur = new Vector2(x, y);
                    float w = baseWidth * Mathf.Lerp(1.0f, 0.14f, t * t);
                    Color segCol = t < 0.5f ? Color.Lerp(rootCol, midCol, t * 2f) : Color.Lerp(midCol, tipCol, (t - 0.5f) * 2f);
                    DrawSegment(cols, s, prev, cur, w, segCol);
                    prev = cur;
                }
            }

            BleedAlphaColors(cols, s, 4);
            set.DesertGrassAlpha = SaveAndImport("T_DesertGrass_Alpha", s, cols, false, true, true, overwrite);
        }

        private static void GenerateSoftParticle(TextureSet set, bool overwrite)
        {
            const int s = 128;
            var cols = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                float dy = (y / (float)(s - 1)) * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float dx = (x / (float)(s - 1)) * 2f - 1f;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(1f - dist);
                    alpha = alpha * alpha * (3f - 2f * alpha);
                    cols[y * s + x] = new Color(1f, 0.96f, 0.88f, alpha);
                }
            }
            set.SoftParticle = SaveAndImport("T_SoftParticle", s, cols, false, true, true, overwrite);
        }

        private static void DrawSegment(Color[] cols, int s, Vector2 a, Vector2 b, float radius, Color c)
        {
            Vector2 min = Vector2.Min(a, b) - Vector2.one * (radius + 0.01f);
            Vector2 max = Vector2.Max(a, b) + Vector2.one * (radius + 0.01f);
            int x0 = Mathf.Clamp((int)(min.x * s), 0, s - 1);
            int x1 = Mathf.Clamp((int)(max.x * s), 0, s - 1);
            int y0 = Mathf.Clamp((int)(min.y * s), 0, s - 1);
            int y1 = Mathf.Clamp((int)(max.y * s), 0, s - 1);
            Vector2 ab = b - a;
            float lenSq = Mathf.Max(ab.sqrMagnitude, 1e-6f);

            for (int y = y0; y <= y1; y++)
            {
                float py = y / (float)(s - 1);
                for (int x = x0; x <= x1; x++)
                {
                    float px = x / (float)(s - 1);
                    float t = Mathf.Clamp01(Vector2.Dot(new Vector2(px, py) - a, ab) / lenSq);
                    float d = (new Vector2(px, py) - (a + ab * t)).magnitude;
                    if (d < radius)
                    {
                        cols[y * s + x] = c;
                    }
                }
            }
        }

        private static void DrawLeafEllipse(Color[] cols, int s, Vector2 center, float angle, float halfLen, float halfWid, Color c)
        {
            float cos = Mathf.Cos(-angle);
            float sin = Mathf.Sin(-angle);
            float rBound = Mathf.Max(halfLen, halfWid) + 0.01f;
            int x0 = Mathf.Clamp((int)((center.x - rBound) * s), 0, s - 1);
            int x1 = Mathf.Clamp((int)((center.x + rBound) * s), 0, s - 1);
            int y0 = Mathf.Clamp((int)((center.y - rBound) * s), 0, s - 1);
            int y1 = Mathf.Clamp((int)((center.y + rBound) * s), 0, s - 1);

            for (int y = y0; y <= y1; y++)
            {
                float dy = (y / (float)(s - 1)) - center.y;
                for (int x = x0; x <= x1; x++)
                {
                    float dx = (x / (float)(s - 1)) - center.x;
                    float lx = dx * cos - dy * sin;
                    float ly = dx * sin + dy * cos;
                    float nx = lx / halfLen;
                    // Taper toward tip for crisp botanical leaflet silhouette
                    float taper = Mathf.Lerp(1.15f, 0.35f, Mathf.Clamp01(nx * 0.5f + 0.5f));
                    float ny = ly / (halfWid * taper);
                    float d2 = nx * nx + ny * ny;
                    if (d2 <= 1f)
                    {
                        float vein = 1f - Mathf.Clamp01(Mathf.Abs(ny) * 5f) * 0.14f;
                        float grad = Mathf.Lerp(0.82f, 1.15f, nx * 0.5f + 0.5f) * vein;
                        cols[y * s + x] = new Color(c.r * grad, c.g * grad, c.b * grad, 1f);
                    }
                }
            }
        }

        private static void BleedAlphaColors(Color[] cols, int s, int iterations)
        {
            var copy = new Color[cols.Length];
            for (int it = 0; it < iterations; it++)
            {
                System.Array.Copy(cols, copy, cols.Length);
                for (int y = 0; y < s; y++)
                {
                    for (int x = 0; x < s; x++)
                    {
                        Color cur = copy[y * s + x];
                        if (cur.a > 0.5f) continue;
                        float r = 0, g = 0, b = 0; int cnt = 0;
                        for (int oy = -1; oy <= 1; oy++)
                        {
                            int ny = y + oy;
                            if (ny < 0 || ny >= s) continue;
                            for (int ox = -1; ox <= 1; ox++)
                            {
                                int nx = x + ox;
                                if (nx < 0 || nx >= s) continue;
                                Color nc = copy[ny * s + nx];
                                if (nc.a > 0.5f) { r += nc.r; g += nc.g; b += nc.b; cnt++; }
                            }
                        }
                        if (cnt > 0) cols[y * s + x] = new Color(r / cnt, g / cnt, b / cnt, cur.a);
                    }
                }
            }
        }

        #endregion
    }
}
