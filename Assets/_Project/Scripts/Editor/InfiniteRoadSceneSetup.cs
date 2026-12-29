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
