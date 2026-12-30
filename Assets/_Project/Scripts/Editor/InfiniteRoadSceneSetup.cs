using System.IO;
using RoadTrip.Core;
using RoadTrip.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RoadTrip.Editor
{
    /// <summary>
    /// Idempotent Editor tool that creates/updates DesertHighwayProfile.asset and InfiniteHighway.prefab
    /// (drop-in reusable for the future main map), updates M_DesertTerrainSplat for curved roads,
    /// and replaces only the finite straight road/terrain geometry inside the active scene.
    /// </summary>
    public static class InfiniteRoadSceneSetup
    {
        private const string WorldDataDir = "Assets/_Project/Data/World";
        private const string WorldPrefabDir = "Assets/_Project/Prefabs/World";
        private const string MaterialsDir = "Assets/_Project/Materials";
        private const string RefinedMeshesDir = "Assets/_Project/Art/Meshes/Refined";

        public const string ProfilePath = WorldDataDir + "/DesertHighwayProfile.asset";
        public const string PrefabPath = WorldPrefabDir + "/InfiniteHighway.prefab";

        [MenuItem("Tools/RoadTrip/Setup Infinite Highway In Active Scene")]
        public static void SetupInActiveScene()
        {
            EnsureFolders();

            // 1) Enable curved-road vertex shoulder mask & relative mesa height on terrain splat material.
            Material terrainMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_DesertTerrainSplat.mat");
            if (terrainMat != null && terrainMat.HasProperty("_UseVertexRoadMask"))
            {
                terrainMat.SetFloat("_UseVertexRoadMask", 1.0f);
                EditorUtility.SetDirty(terrainMat);
            }

            // 2) Create or update reusable DesertHighwayProfile.asset.
            InfiniteRoadProfile profile = GetOrCreateProfile(terrainMat);

            // 3) Create or update reusable InfiniteHighway.prefab (for TestTrack & future Main Map).
            GameObject prefab = CreateOrUpdatePrefab(profile);

            // 4) Wire into active scene cleanly.
            Scene activeScene = SceneManager.GetActiveScene();
            Transform worldRoot = FindRootOrChild(activeScene, "TestTrackWorld");

            if (worldRoot != null)
            {
                RemoveFiniteRoadChildren(worldRoot);
            }

            FloatingOriginManager floatingOrigin = Object.FindAnyObjectByType<FloatingOriginManager>(FindObjectsInactive.Include);
            Transform windVfx = worldRoot != null ? worldRoot.Find("DesertAtmosphereVFX/RoadWindWisps") : null;
            Transform probeTr = worldRoot != null ? worldRoot.Find("ReflectionProbes/Probe_Highway") : null;
            ReflectionProbe highwayProbe = probeTr != null ? probeTr.GetComponent<ReflectionProbe>() : null;

            GameObject existingGo = FindRoot(activeScene, "InfiniteHighway");
            GameObject highwayGo;
            if (existingGo != null)
            {
                highwayGo = existingGo;
            }
            else
            {
                highwayGo = (GameObject)PrefabUtility.InstantiatePrefab(prefab, activeScene);
                highwayGo.name = "InfiniteHighway";
            }

            highwayGo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            highwayGo.transform.localScale = Vector3.one;

            InfiniteRoadManager manager = highwayGo.GetComponent<InfiniteRoadManager>();
            if (manager == null)
            {
                manager = highwayGo.AddComponent<InfiniteRoadManager>();
            }

            manager.ConfigureReferences(profile, floatingOrigin, null, windVfx, highwayProbe);
            EditorUtility.SetDirty(manager);
            manager.RebuildEditorPreviewNow();

            EditorSceneManager.MarkSceneDirty(activeScene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(activeScene);

            Debug.Log($"[InfiniteRoadSceneSetup] Configured InfiniteHighway ({profile.name}, seed={manager.ActiveSeed}) in scene '{activeScene.name}'.");
        }

        [MenuItem("Tools/RoadTrip/Setup Flora Wind And Branching Roads")]
        public static void SetupFloraWindAndBranchingRoads()
        {
            EnsureFolders();

            // 1) Generate procedural desert grass texture if missing.
            Texture2D grassTex = RoadTripProceduralTextures.GenerateGrassTextureIfMissing(forceOverwrite: false);
            Texture2D sandTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/Generated/T_Sand_A.png");
            Texture2D mudNorm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/Generated/T_Mud_N.png");
            Texture2D concreteRough = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/Generated/T_Concrete_R.png");
            Texture2D turbTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/Generated/T_Turbulence_RGBA.png");

            // 2) Bake 4 brand-new high-craft tree species (8 variants) + 3 grass clump silhouettes.
            var allTrees = new System.Collections.Generic.List<Mesh>();
            allTrees.AddRange(LoadMeshArray("FractalDesertTree", 3));
            allTrees.Add(MeshDetailBaker.BakeUmbrellaAcaciaTree(0));
            allTrees.Add(MeshDetailBaker.BakeUmbrellaAcaciaTree(1));
            allTrees.Add(MeshDetailBaker.BakeDesertPineTree(0));
            allTrees.Add(MeshDetailBaker.BakeDesertPineTree(1));
            allTrees.Add(MeshDetailBaker.BakeDesertOakTree(0));
            allTrees.Add(MeshDetailBaker.BakeDesertOakTree(1));
            allTrees.Add(MeshDetailBaker.BakeJoshuaYuccaTree(0));
            allTrees.Add(MeshDetailBaker.BakeJoshuaYuccaTree(1));

            Mesh[] grassMeshes =
            {
                MeshDetailBaker.BakeDesertGrassClump(0),
                MeshDetailBaker.BakeDesertGrassClump(1),
                MeshDetailBaker.BakeDesertGrassClump(2)
            };

            // 3) Configure wind bending on existing tree bark, canopy & fern materials.
            Material treeBark = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_TreeBark.mat");
            if (treeBark != null)
            {
                if (treeBark.HasProperty("_TreeWindBend")) treeBark.SetFloat("_TreeWindBend", 0.44f);
                if (treeBark.HasProperty("_TreeWindHeight")) treeBark.SetFloat("_TreeWindHeight", 5.2f);
                EditorUtility.SetDirty(treeBark);
            }

            Material canopy = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_FoliageCanopy.mat");
            if (canopy != null)
            {
                if (canopy.HasProperty("_TreeWindBend")) canopy.SetFloat("_TreeWindBend", 0.44f);
                if (canopy.HasProperty("_TreeWindHeight")) canopy.SetFloat("_TreeWindHeight", 5.2f);
                if (canopy.HasProperty("_GrassWindWave")) canopy.SetFloat("_GrassWindWave", 0.0f);
                if (canopy.HasProperty("_WindStrength")) canopy.SetFloat("_WindStrength", 0.09f);
                EditorUtility.SetDirty(canopy);
            }

            Material fern = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_FoliageFern.mat");
            if (fern != null)
            {
                if (fern.HasProperty("_TreeWindBend")) fern.SetFloat("_TreeWindBend", 0.0f);
                if (fern.HasProperty("_GrassWindWave")) fern.SetFloat("_GrassWindWave", 0.92f);
                if (fern.HasProperty("_WindStrength")) fern.SetFloat("_WindStrength", 0.14f);
                EditorUtility.SetDirty(fern);
            }

            // 4) Create/update M_DesertGrass, M_DirtRoad, and M_RoadSign materials.
            Shader sFoliage = Shader.Find("RoadTrip/URP_FoliageSSS");
            Shader sPbr = Shader.Find("RoadTrip/URP_WeatheredPBR");

            Material grassMat = GetOrCreateMaterial($"{MaterialsDir}/M_DesertGrass.mat", sFoliage);
            if (grassTex != null) grassMat.SetTexture("_BaseMap", grassTex);
            grassMat.SetColor("_BaseColor", new Color(0.84f, 0.80f, 0.50f, 1f));
            grassMat.SetColor("_SSSColor", new Color(0.95f, 0.88f, 0.36f, 1f));
            grassMat.SetFloat("_SSSStrength", 1.25f);
            grassMat.SetFloat("_Cutoff", 0.34f);
            grassMat.SetFloat("_TreeWindBend", 0.0f);
            grassMat.SetFloat("_GrassWindWave", 1.20f);
            grassMat.SetFloat("_WindStrength", 0.19f);
            grassMat.SetFloat("_WindSpeed", 1.35f);
            EditorUtility.SetDirty(grassMat);

            Material dirtRoadMat = GetOrCreateMaterial($"{MaterialsDir}/M_DirtRoad.mat", sPbr);
            if (sandTex != null) dirtRoadMat.SetTexture("_BaseMap", sandTex);
            if (mudNorm != null) dirtRoadMat.SetTexture("_BumpMap", mudNorm);
            if (concreteRough != null) dirtRoadMat.SetTexture("_RoughnessMap", concreteRough);
            if (turbTex != null) dirtRoadMat.SetTexture("_TurbulenceMap", turbTex);
            dirtRoadMat.SetColor("_BaseColor", new Color(0.56f, 0.43f, 0.29f, 1f));
            dirtRoadMat.SetFloat("_Metallic", 0.0f);
            dirtRoadMat.SetFloat("_Smoothness", 0.14f);
            dirtRoadMat.SetFloat("_BumpScale", 0.95f);
            dirtRoadMat.SetFloat("_UseTriplanar", 1f);
            dirtRoadMat.SetFloat("_TriplanarWorldSpace", 1f);
            dirtRoadMat.SetFloat("_TriplanarScale", 0.25f);
            dirtRoadMat.SetFloat("_EdgeWearStrength", 0.0f);
            dirtRoadMat.SetFloat("_GrimeStrength", 0.48f);
            dirtRoadMat.SetFloat("_DirtStrength", 0.25f);
            dirtRoadMat.SetFloat("_TreeWindBend", 0.0f);
            EditorUtility.SetDirty(dirtRoadMat);

            Material signMat = GetOrCreateMaterial($"{MaterialsDir}/M_RoadSign.mat", sPbr);
            signMat.SetColor("_BaseColor", new Color(0.86f, 0.68f, 0.16f, 1f));
            signMat.SetFloat("_Metallic", 0.12f);
            signMat.SetFloat("_Smoothness", 0.42f);
            signMat.SetFloat("_UseTriplanar", 1f);
            signMat.SetFloat("_EdgeWearStrength", 0.22f);
            signMat.SetFloat("_TreeWindBend", 0.0f);
            EditorUtility.SetDirty(signMat);

            // 5) Update DesertHighwayProfile.asset with branch roads, 11 tree meshes, 3 grass meshes & wide variety.
            InfiniteRoadProfile profile = AssetDatabase.LoadAssetAtPath<InfiniteRoadProfile>(ProfilePath);
            if (profile != null)
            {
                profile.ConfigureBranchAndFlora(
                    enableBranches: true,
                    spawnChance: 0.78f,
                    dirtRoadMat: dirtRoadMat,
                    roadSignMat: signMat,
                    grassMat: grassMat,
                    trees: allTrees.ToArray(),
                    grass: grassMeshes,
                    crossHalfCount: 26,
                    maxCurvature: 0.0044f,
                    maxGrade: 0.115f,
                    straightChance: 0.18f);
                EditorUtility.SetDirty(profile);
            }

            // 6) Attach DesertWindController, InfiniteExpanseTerrain, WorldSeedManager & DesertWeatherController to InfiniteHighway prefab and scene.
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab != null)
            {
                GameObject pRoot = PrefabUtility.LoadPrefabContents(PrefabPath);
                try
                {
                    DesertWindController wc = pRoot.GetComponent<DesertWindController>();
                    if (wc == null) wc = pRoot.AddComponent<DesertWindController>();
                    wc.Configure(0.92f, 1.18f);
                    if (pRoot.GetComponent<InfiniteExpanseTerrain>() == null) pRoot.AddComponent<InfiniteExpanseTerrain>();
                    if (pRoot.GetComponent<WorldSeedManager>() == null) pRoot.AddComponent<WorldSeedManager>();
                    if (pRoot.GetComponent<DesertWeatherController>() == null) pRoot.AddComponent<DesertWeatherController>();
                    PrefabUtility.SaveAsPrefabAsset(pRoot, PrefabPath);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(pRoot);
                }
            }

            Scene activeScene = SceneManager.GetActiveScene();
            Transform worldRoot = FindRootOrChild(activeScene, "TestTrackWorld");
            Transform windVfx = worldRoot != null ? worldRoot.Find("DesertAtmosphereVFX/RoadWindWisps") : null;
            GameObject highwayGo = FindRoot(activeScene, "InfiniteHighway");
            if (highwayGo != null)
            {
                DesertWindController wc = highwayGo.GetComponent<DesertWindController>();
                if (wc == null) wc = highwayGo.AddComponent<DesertWindController>();
                wc.Configure(0.92f, 1.18f, windVfx);
                EditorUtility.SetDirty(wc);

                if (highwayGo.GetComponent<InfiniteExpanseTerrain>() == null) highwayGo.AddComponent<InfiniteExpanseTerrain>();
                if (highwayGo.GetComponent<WorldSeedManager>() == null) highwayGo.AddComponent<WorldSeedManager>();
                if (highwayGo.GetComponent<DesertWeatherController>() == null) highwayGo.AddComponent<DesertWeatherController>();

                InfiniteRoadManager mgr = highwayGo.GetComponent<InfiniteRoadManager>();
                if (mgr != null) mgr.RebuildEditorPreviewNow();
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            Debug.Log($"[InfiniteRoadSceneSetup] Configured {allTrees.Count} tree meshes, {grassMeshes.Length} grass meshes, DesertWindController, and branching roads!");
        }

        private static Material GetOrCreateMaterial(string path, Shader shader)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }
            return mat;
        }

        private static void EnsureFolders()
        {
            if (!Directory.Exists(WorldDataDir)) Directory.CreateDirectory(WorldDataDir);
            if (!Directory.Exists(WorldPrefabDir)) Directory.CreateDirectory(WorldPrefabDir);
        }

        private static InfiniteRoadProfile GetOrCreateProfile(Material terrainMat)
        {
            InfiniteRoadProfile profile = AssetDatabase.LoadAssetAtPath<InfiniteRoadProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<InfiniteRoadProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }

            Material roadAsphalt = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_RoadAsphalt.mat");
            Material roadLine = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_RoadLine.mat");
            Material treeBark = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_TreeBark.mat");
            Material foliageCanopy = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_FoliageCanopy.mat");
            Material foliageFern = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_FoliageFern.mat");
            Material boulderMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_SandstoneRock.mat");
            Material markerPost = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_MarkerPost.mat");
            Material sunbeam = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/M_VolumetricSunbeam.mat");

            Mesh[] trees = LoadMeshArray("FractalDesertTree", 3);
            Mesh[] boulders = LoadMeshArray("DisplacedBoulder", 3);
            Mesh[] ferns = LoadMeshArray("DesertFernCluster", 2);
            Mesh shaftCone = AssetDatabase.LoadAssetAtPath<Mesh>($"{RefinedMeshesDir}/VolumetricShaftCone.asset");

            profile.ConfigureAssets(
                roadAsphalt,
                roadLine,
                terrainMat,
                treeBark,
                foliageCanopy,
                foliageFern,
                boulderMat,
                markerPost,
                sunbeam,
                trees,
                boulders,
                ferns,
                shaftCone);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static Mesh[] LoadMeshArray(string prefix, int count)
        {
            var list = new System.Collections.Generic.List<Mesh>(count);
            for (int i = 0; i < count; i++)
            {
                Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>($"{RefinedMeshesDir}/{prefix}_{i}.asset");
                if (m != null) list.Add(m);
            }
            return list.ToArray();
        }

        private static GameObject CreateOrUpdatePrefab(InfiniteRoadProfile profile)
        {
            GameObject temp = new GameObject("InfiniteHighway");
            InfiniteRoadManager manager = temp.AddComponent<InfiniteRoadManager>();
            manager.ConfigureReferences(profile, null);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, PrefabPath);
            Object.DestroyImmediate(temp);
            return saved;
        }

        private static void RemoveFiniteRoadChildren(Transform worldRoot)
        {
            string[] toRemove =
            {
                "DesertGround",
                "HighwayAsphalt",
                "RoadMarkings",
                "DistanceMarkers",
                "DesertTerrainVisual",
                "EnvironmentFoliageAndRocks",
                "SuspensionGauntlet",
                "MudPit",
                "CrestRamp"
            };

            for (int i = 0; i < toRemove.Length; i++)
            {
                Transform child = worldRoot.Find(toRemove[i]);
                if (child != null)
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }

            // Remove old finite mud-oasis pool (preserve GarageApronPuddle & RoadTripPlanarReflection!).
            Transform mudPool = worldRoot.Find("DesertOasisWater/MudOasisPool");
            if (mudPool != null)
            {
                Object.DestroyImmediate(mudPool.gameObject);
            }

            // Remove old far oasis sunbeam (preserve Sunbeam_0..2 around garage, car, and workbench).
            Transform sunbeam3 = worldRoot.Find("VolumetricSunbeams/Sunbeam_3");
            if (sunbeam3 != null)
            {
                Object.DestroyImmediate(sunbeam3.gameObject);
            }
        }

        private static GameObject FindRoot(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == name) return root;
            }
            return null;
        }

        private static Transform FindRootOrChild(Scene scene, string name)
        {
            GameObject go = FindRoot(scene, name);
            return go != null ? go.transform : null;
        }
    }
}
