using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RoadTrip.Editor
{
    /// <summary>
    /// Fixes both visual issues reported on all vehicles:
    /// 1) Replaces deformed/ribbed seat meshes on Trabant601, Wartburg353_1972, and BarkasB1000_Truck
    ///    with a clean, properly proportioned vintage 1970s bucket seat mesh (cushion, side bolsters,
    ///    reclined backrest, steel headrest posts, rounded headrest).
    /// 2) Generates a custom 1024x1024 UV-mapped tire texture set (smooth matte rubber sidewall with
    ///    subtle concentric molding + realistic tread blocks strictly on the rolling crown) and bakes
    ///    cylindrical UVs into every WheelTire mesh & prefab, disabling triplanar tread smearing.
    /// </summary>
    public static class VehicleSeatAndTireFixer
    {
        private const string RefinedMeshesDir = "Assets/_Project/Art/Meshes/Refined";
        private const string TexturesDir = "Assets/_Project/Textures/Generated";
        private const string MaterialsDir = "Assets/_Project/Materials";
        private const string VehiclePrefabsDir = "Assets/_Project/Prefabs/Vehicles";
        private const string PartPrefabsDir = "Assets/_Project/Prefabs/Parts";

        [MenuItem("Tools/RoadTrip/Fix Car Seats And Custom UV Tires")]
        public static void FixAll()
        {
            EnsureDirs();

            // 1) Bake clean vintage bucket seat mesh.
            Mesh cleanSeatMesh = BakeCleanVintageSeatMesh();

            // 2) Generate custom UV-mapped tire texture set (albedo, normal, roughness).
            GenerateCustomTireTextures(out Texture2D tireAlbedo, out Texture2D tireNormal, out Texture2D tireRough);

            // 3) Update M_TireRubber to use standard UV mapping (disable triplanar smearing!).
            UpdateTireMaterial(tireAlbedo, tireNormal, tireRough);

            // 4) Update all WheelTire prefabs with cylindrical UV-mapped meshes.
            var tireUvCache = new Dictionary<Mesh, Mesh>();
            string[] tirePrefabs =
            {
                $"{PartPrefabsDir}/WheelTire_Trabant.prefab",
                $"{PartPrefabsDir}/WheelTire_Wartburg.prefab",
                $"{PartPrefabsDir}/WheelTire_Barkas.prefab"
            };
            foreach (string path in tirePrefabs)
            {
                if (!File.Exists(path)) continue;
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    ApplyCylindricalTireUVs(root, tireUvCache);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            // 5) Update all 3 vehicle prefabs (replace DriverSeat/PassengerSeat mesh & tire UVs).
            Material matSeatBeige = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_SeatBeige.mat");
            Material matSeatVinyl = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_SeatVinyl.mat");
            Material matBarkasSeat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_BarkasSeat.mat");
            Material matTire = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_TireRubber.mat");

            string[] vehiclePrefabs =
            {
                $"{VehiclePrefabsDir}/Trabant601.prefab",
                $"{VehiclePrefabsDir}/Wartburg353_1972.prefab",
                $"{VehiclePrefabsDir}/BarkasB1000_Truck.prefab"
            };
            foreach (string path in vehiclePrefabs)
            {
                if (!File.Exists(path)) continue;
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    Material seatMat = path.Contains("Barkas") ? (matBarkasSeat ?? matSeatBeige)
                        : (path.Contains("Wartburg") ? matSeatBeige : (matSeatVinyl ?? matSeatBeige));
                    ReplaceSeatsInHierarchy(root, cleanSeatMesh, seatMat);
                    ApplyCylindricalTireUVs(root, tireUvCache, matTire);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            // 6) Also apply directly to active scene instances & spare tires so TestTrack updates immediately.
            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid())
            {
                foreach (GameObject root in active.GetRootGameObjects())
                {
                    if (root.name.Contains("Trabant"))
                    {
                        ReplaceSeatsInHierarchy(root, cleanSeatMesh, matSeatVinyl ?? matSeatBeige);
                        ApplyCylindricalTireUVs(root, tireUvCache, matTire);
                    }
                    else if (root.name.Contains("Wartburg"))
                    {
                        ReplaceSeatsInHierarchy(root, cleanSeatMesh, matSeatBeige);
                        ApplyCylindricalTireUVs(root, tireUvCache, matTire);
                    }
                    else if (root.name.Contains("Barkas"))
                    {
                        ReplaceSeatsInHierarchy(root, cleanSeatMesh, matBarkasSeat ?? matSeatBeige);
                        ApplyCylindricalTireUVs(root, tireUvCache, matTire);
                    }
                    else if (root.name.Contains("Spare"))
                    {
                        ApplyCylindricalTireUVs(root, tireUvCache, matTire);
                    }
                }

                EditorSceneManager.MarkSceneDirty(active);
                AssetDatabase.SaveAssets();
                EditorSceneManager.SaveScene(active);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[VehicleSeatAndTireFixer] Replaced seats on all 3 vehicles with clean vintage bucket seats and baked custom cylindrical-UV tire textures & meshes.");
        }

        private static void EnsureDirs()
        {
            if (!Directory.Exists(RefinedMeshesDir)) Directory.CreateDirectory(RefinedMeshesDir);
            if (!Directory.Exists(TexturesDir)) Directory.CreateDirectory(TexturesDir);
        }

        #region Clean Vintage Car Seat Mesh

        private static Mesh BakeCleanVintageSeatMesh()
        {
            // Clean 1970s Eastern-Bloc bucket seat centered around local X=0, base near Y=0, facing +Z.
            var mb = new SimpleMeshBuilder();

            // Seat pan / bottom cushion
            mb.AddBeveledBox(new Vector3(0f, 0.08f, 0.14f), new Vector3(0.46f, 0.11f, 0.44f), 0.028f);
            // Subtle side bolsters on cushion
            mb.AddBeveledBox(new Vector3(-0.205f, 0.115f, 0.14f), new Vector3(0.085f, 0.08f, 0.42f), 0.022f);
            mb.AddBeveledBox(new Vector3(0.205f, 0.115f, 0.14f), new Vector3(0.085f, 0.08f, 0.42f), 0.022f);

            // Slightly reclined backrest (tilted back ~11 degrees around X)
            Quaternion backTilt = Quaternion.Euler(-11f, 0f, 0f);
            mb.AddBeveledBox(new Vector3(0f, 0.36f, -0.055f), new Vector3(0.45f, 0.50f, 0.11f), 0.028f, backTilt);
            // Gentle backrest side wings
            mb.AddBeveledBox(new Vector3(-0.20f, 0.34f, -0.01f), new Vector3(0.08f, 0.44f, 0.085f), 0.020f, backTilt);
            mb.AddBeveledBox(new Vector3(0.20f, 0.34f, -0.01f), new Vector3(0.08f, 0.44f, 0.085f), 0.020f, backTilt);

            // Twin headrest support posts
            mb.AddBeveledBox(new Vector3(-0.08f, 0.64f, -0.11f), new Vector3(0.022f, 0.12f, 0.022f), 0.004f);
            mb.AddBeveledBox(new Vector3(0.08f, 0.64f, -0.11f), new Vector3(0.022f, 0.12f, 0.022f), 0.004f);

            // Clean rounded headrest
            mb.AddBeveledBox(new Vector3(0f, 0.72f, -0.115f), new Vector3(0.24f, 0.16f, 0.09f), 0.028f, Quaternion.Euler(-5f, 0f, 0f));

            Mesh mesh = mb.ToMesh("VintageCarSeat_Clean");
            return SaveOrUpdateMesh(mesh, $"{RefinedMeshesDir}/VintageCarSeat_Clean.asset");
        }

        private static void ReplaceSeatsInHierarchy(GameObject root, Mesh cleanSeatMesh, Material seatMat)
        {
            var mfs = root.GetComponentsInChildren<MeshFilter>(true);
            foreach (var mf in mfs)
            {
                string n = mf.gameObject.name;
                if (n == "DriverSeat" || n == "PassengerSeat")
                {
                    mf.sharedMesh = cleanSeatMesh;
                    if (mf.TryGetComponent<MeshRenderer>(out var mr) && seatMat != null)
                    {
                        mr.sharedMaterial = seatMat;
                        EditorUtility.SetDirty(mr);
                    }
                    EditorUtility.SetDirty(mf);
                }
            }
        }

        #endregion

        #region Custom UV-Mapped Tire Textures & Cylindrical Unwrap

        private static void GenerateCustomTireTextures(out Texture2D albedoTex, out Texture2D normalTex, out Texture2D roughTex)
        {
            const int size = 1024;
            var albedo = new Color32[size * size];
            var height = new float[size * size];
            var rough = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1); // 0 = inner sidewall, 0.30..0.70 = tread crown, 1.0 = outer sidewall
                float distFromCenter = Mathf.Abs(v - 0.5f); // 0 = center of tread, 0.5 = bead/rim edge

                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1); // 0..1 wraps around circumference
                    float h = 0.5f;
                    float baseVal = 0.14f;
                    float rVal = 0.78f;

                    // Fine rubber grain
                    float grain = (Mathf.PerlinNoise(u * 48f + 3.1f, v * 48f + 7.7f) - 0.5f) * 0.03f;

                    if (distFromCenter <= 0.185f)
                    {
                        // TREAD CROWN ONLY (smoothly bounded so it never touches the sidewalls!)
                        float t = distFromCenter / 0.185f;
                        // 3 circumferential water channels
                        float g0 = Mathf.SmoothStep(0.012f, 0.026f, Mathf.Abs(t - 0.0f));
                        float g1 = Mathf.SmoothStep(0.012f, 0.026f, Mathf.Abs(t - 0.44f));
                        float g2 = Mathf.SmoothStep(0.012f, 0.026f, Mathf.Abs(t - 0.84f));
                        float circumGroove = Mathf.Min(g0, Mathf.Min(g1, g2));

                        // Crisp angled lug sipes wrapping around circumference (28 blocks per tire)
                        float lugPhase = (u * 28f + t * 0.38f) % 1f;
                        float lugGroove = Mathf.SmoothStep(0.08f, 0.18f, Mathf.Min(lugPhase, 1f - lugPhase));

                        float block = circumGroove * Mathf.Lerp(0.35f, 1.0f, lugGroove);
                        h = 0.18f + block * 0.76f + grain * 0.4f;
                        baseVal = Mathf.Lerp(0.06f, 0.15f, block) + grain;
                        rVal = Mathf.Lerp(0.88f, 0.74f, block);
                    }
                    else if (distFromCenter <= 0.23f)
                    {
                        // Shoulder transition blocks tapering neatly into the sidewall
                        float s = (distFromCenter - 0.185f) / 0.045f;
                        float lugPhase = (u * 28f) % 1f;
                        float shoulderLug = Mathf.SmoothStep(0.12f, 0.24f, Mathf.Min(lugPhase, 1f - lugPhase));
                        float taper = 1f - s;
                        h = 0.50f + shoulderLug * taper * 0.25f + grain * 0.3f;
                        baseVal = Mathf.Lerp(0.11f, 0.145f, shoulderLug * taper) + grain;
                        rVal = 0.79f;
                    }
                    else
                    {
                        // SMOOTH MATTE SIDEWALL (realistic concentric bead ring & faint vintage molding)
                        float sw = (distFromCenter - 0.23f) / 0.27f; // 0 = shoulder, 1 = rim bead
                        float ringOuter = Mathf.Exp(-Mathf.Pow((sw - 0.14f) / 0.018f, 2f)) * 0.10f;
                        float ringInner = Mathf.Exp(-Mathf.Pow((sw - 0.84f) / 0.022f, 2f)) * 0.12f;
                        float raisedBand = (sw > 0.38f && sw < 0.58f) ? 0.04f : 0f;

                        // Subtle periodic sidewall dashes (mimicking embossed tire lettering blocks)
                        float letterDash = 0f;
                        if (sw > 0.42f && sw < 0.54f)
                        {
                            float sector = (u * 4f) % 1f;
                            if (sector > 0.12f && sector < 0.42f)
                            {
                                float charPulse = Mathf.Sin(u * 220f);
                                if (charPulse > 0.25f) letterDash = 0.09f;
                            }
                        }

                        // Gentle dusty warmth near outer lower edge
                        h = 0.48f + ringOuter + ringInner + raisedBand + letterDash + grain * 0.5f;
                        baseVal = 0.135f + ringOuter * 0.18f + letterDash * 0.25f + grain;
                        rVal = 0.82f - ringOuter * 0.12f;
                    }

                    byte cR = (byte)Mathf.Clamp(Mathf.RoundToInt((baseVal + 0.008f) * 255f), 0, 255);
                    byte cG = (byte)Mathf.Clamp(Mathf.RoundToInt((baseVal + 0.005f) * 255f), 0, 255);
                    byte cB = (byte)Mathf.Clamp(Mathf.RoundToInt(baseVal * 255f), 0, 255);
                    albedo[y * size + x] = new Color32(cR, cG, cB, 255);
                    height[y * size + x] = h;
                    byte rb = (byte)Mathf.Clamp(Mathf.RoundToInt(rVal * 255f), 0, 255);
                    rough[y * size + x] = new Color32(rb, rb, 0, 255);
                }
            }

            string aPath = $"{TexturesDir}/T_TireCustom_A.png";
            string nPath = $"{TexturesDir}/T_TireCustom_N.png";
            string rPath = $"{TexturesDir}/T_TireCustom_R.png";

            SaveTexture2D(albedo, size, aPath, isSRGB: true, isNormal: false);
            SaveNormalFromHeight(height, size, 3.2f, nPath);
            SaveTexture2D(rough, size, rPath, isSRGB: false, isNormal: false);

            albedoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(aPath);
            normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(nPath);
            roughTex = AssetDatabase.LoadAssetAtPath<Texture2D>(rPath);
        }

        private static void UpdateTireMaterial(Texture2D albedo, Texture2D normal, Texture2D rough)
        {
            string matPath = $"{MaterialsDir}/M_TireRubber.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) return;

            mat.SetFloat("_UseTriplanar", 0f);
            mat.DisableKeyword("_USETRIPLANAR_ON");
            mat.SetTexture("_BaseMap", albedo);
            mat.SetTexture("_BumpMap", normal);
            mat.SetTexture("_RoughnessMap", rough);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_BumpScale", 1.15f);
            mat.SetFloat("_Smoothness", 0.22f);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_EdgeWearStrength", 0.08f);
            mat.SetFloat("_DirtStrength", 0.22f);
            EditorUtility.SetDirty(mat);
        }

        private static void ApplyCylindricalTireUVs(GameObject root, Dictionary<Mesh, Mesh> cache, Material tireMat = null)
        {
            var mfs = root.GetComponentsInChildren<MeshFilter>(true);
            foreach (var mf in mfs)
            {
                if (mf.gameObject.name != "TireMesh" || mf.sharedMesh == null) continue;
                Mesh src = mf.sharedMesh;
                if (!cache.TryGetValue(src, out Mesh uvMesh))
                {
                    uvMesh = BuildCylindricalTireUVMesh(src, root.name);
                    cache[src] = uvMesh;
                }
                mf.sharedMesh = uvMesh;
                EditorUtility.SetDirty(mf);

                if (tireMat != null && mf.TryGetComponent<MeshRenderer>(out var mr))
                {
                    mr.sharedMaterial = tireMat;
                    EditorUtility.SetDirty(mr);
                }
            }
        }

        private static Mesh BuildCylindricalTireUVMesh(Mesh src, string ownerHint)
        {
            Vector3[] verts = src.vertices;
            Vector3[] norms = src.normals;
            int[] tris = src.triangles;
            Bounds b = src.bounds;

            float halfWidth = Mathf.Max(0.02f, b.extents.x);
            float cx = b.center.x;
            float maxR = Mathf.Max(b.extents.y, b.extents.z);

            var uvs = new Vector2[verts.Length];
            var colors = new Color[verts.Length];

            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 p = verts[i];
                Vector3 n = (norms != null && norms.Length == verts.Length) ? norms[i].normalized : Vector3.up;

                // Wrap U cleanly around wheel spin axis (X)
                float ang = Mathf.Atan2(p.z - b.center.z, p.y - b.center.y);
                float u = (ang + Mathf.PI) / (Mathf.PI * 2f);

                // Determine cross-section V:
                // |n.x| high => sidewall face (map radially to outer bands [0..0.28] or [0.72..1.0])
                // |n.x| low  => rolling tread face (map linearly across width to [0.30..0.70])
                float rNorm = Mathf.Clamp01(Mathf.Sqrt((p.y - b.center.y) * (p.y - b.center.y) + (p.z - b.center.z) * (p.z - b.center.z)) / Mathf.Max(0.01f, maxR));
                float xNorm = Mathf.Clamp((p.x - cx) / halfWidth, -1f, 1f); // -1 inner, +1 outer

                float v;
                if (Mathf.Abs(n.x) > 0.45f)
                {
                    // Sidewall: bead at rim (0 or 1), shoulder near tread (0.28 or 0.72)
                    v = (xNorm >= 0f)
                        ? Mathf.Lerp(1.0f, 0.72f, rNorm)
                        : Mathf.Lerp(0.0f, 0.28f, rNorm);
                }
                else
                {
                    // Rolling tread crown: V strictly inside [0.30..0.70]
                    v = Mathf.Lerp(0.30f, 0.70f, (xNorm + 1f) * 0.5f);
                }

                uvs[i] = new Vector2(u, v);
                colors[i] = new Color(0.10f, 0.90f, 0.25f, 1f);
            }

            // Keep asset path stable per mesh bounds rather than volatile instance IDs.
            string sizeTag = $"{Mathf.RoundToInt(maxR * 1000f)}_{Mathf.RoundToInt(halfWidth * 1000f)}";
            string outPath = $"{RefinedMeshesDir}/WheelTire_UV_{sizeTag}.asset";

            Mesh mesh = new Mesh { name = $"WheelTire_UV_{sizeTag}" };
            mesh.vertices = verts;
            mesh.normals = (norms != null && norms.Length == verts.Length) ? norms : null;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            if (mesh.normals == null || mesh.normals.Length != verts.Length) mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return SaveOrUpdateMesh(mesh, outPath);
        }

        #endregion

        #region Texture & Mesh Asset Helpers

        private static void SaveTexture2D(Color32[] pixels, int size, string assetPath, bool isSRGB, bool isNormal)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, !isSRGB);
            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.sRGBTexture = isSRGB;
                importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.wrapModeU = TextureWrapMode.Repeat;
                importer.wrapModeV = TextureWrapMode.Clamp;
                importer.anisoLevel = 8;
                importer.SaveAndReimport();
            }
        }

        private static void SaveNormalFromHeight(float[] height, int size, float strength, string assetPath)
        {
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                int y0 = Mathf.Max(0, y - 1);
                int y1 = Mathf.Min(size - 1, y + 1);
                for (int x = 0; x < size; x++)
                {
                    int x0 = (x - 1 + size) % size; // wrap U seamlessly around tire!
                    int x1 = (x + 1) % size;

                    float dx = (height[y * size + x1] - height[y * size + x0]) * strength;
                    float dy = (height[y1 * size + x] - height[y0 * size + x]) * strength;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    pixels[y * size + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt((n.x * 0.5f + 0.5f) * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt((n.y * 0.5f + 0.5f) * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt((n.z * 0.5f + 0.5f) * 255f), 0, 255),
                        255);
                }
            }
            SaveTexture2D(pixels, size, assetPath, isSRGB: false, isNormal: true);
        }

        private static Mesh SaveOrUpdateMesh(Mesh mesh, string path)
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                existing.Clear();
                existing.vertices = mesh.vertices;
                existing.normals = mesh.normals;
                existing.uv = mesh.uv;
                existing.colors = mesh.colors;
                existing.triangles = mesh.triangles;
                existing.RecalculateTangents();
                existing.RecalculateBounds();
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(mesh);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private sealed class SimpleMeshBuilder
        {
            private readonly List<Vector3> _v = new List<Vector3>();
            private readonly List<Vector2> _uv = new List<Vector2>();
            private readonly List<Color> _c = new List<Color>();
            private readonly List<int> _t = new List<int>();

            public void AddBeveledBox(Vector3 center, Vector3 size, float bevel, Quaternion? rot = null)
            {
                Quaternion q = rot ?? Quaternion.identity;
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Mesh cm = cube.GetComponent<MeshFilter>().sharedMesh;
                Vector3[] cv = cm.vertices;
                Vector2[] cuv = cm.uv;
                int[] ct = cm.triangles;

                Vector3 hs = size * 0.5f;
                int b = _v.Count;
                for (int i = 0; i < cv.Length; i++)
                {
                    Vector3 p = new Vector3(cv[i].x * size.x, cv[i].y * size.y, cv[i].z * size.z);
                    // Gentle rounding inward at corners to mimic padded vintage upholstery
                    Vector3 dir = new Vector3(p.x / Mathf.Max(0.01f, hs.x), p.y / Mathf.Max(0.01f, hs.y), p.z / Mathf.Max(0.01f, hs.z));
                    float cornerMag = dir.magnitude;
                    if (cornerMag > 1.25f)
                    {
                        float pull = bevel * (cornerMag - 1.25f) * 0.65f;
                        p -= dir.normalized * pull;
                    }
                    _v.Add(center + q * p);
                    _uv.Add(cuv[i]);
                    _c.Add(new Color(0.08f, 0.90f, 0.15f, 1f));
                }
                for (int i = 0; i < ct.Length; i++) _t.Add(ct[i] + b);
                Object.DestroyImmediate(cube);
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
