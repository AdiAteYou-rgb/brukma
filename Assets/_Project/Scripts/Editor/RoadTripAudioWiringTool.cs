using System.IO;
using RoadTrip.Core;
using RoadTrip.Interaction;
using RoadTrip.Vehicle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RoadTrip.Editor
{
    /// <summary>
    /// Idempotent Editor tool that optimizes AudioClip import settings and wires all 73 procedural
    /// WAV clips onto Volks601_Prototype.prefab, Engine prefabs, GrabbableProps, PlayerRig, and WorldAudioManager.
    /// </summary>
    public static class RoadTripAudioWiringTool
    {
        private const string AudioRoot = "Assets/_Project/Audio";
        private const string VehiclePrefabsDir = "Assets/_Project/Prefabs/Vehicles";
        private const string EnginePrefabsDir = "Assets/_Project/Prefabs/Engines";
        private const string TestTrackScenePath = "Assets/_Project/Scenes/TestTrack.unity";

        [MenuItem("Tools/RoadTrip/Wire All Audio Assets")]
        public static void WireAllAudio()
        {
            int importUpdated = ConfigureAllAudioImporters();
            WireVehiclePrefabs();
            WireEnginePrefabs();
            WireActiveScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[AudioWiring] Done! Updated {importUpdated} audio importers and wired all vehicle prefabs, fuel caps, seat ratchets, engine prefabs, props, player footsteps, and world ambience.");
        }

        private static int ConfigureAllAudioImporters()
        {
            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { AudioRoot });
            int updated = 0;

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (path.Contains("/Radio/")) continue; // Preserve stereo Streaming radio MP3s & podcast WAV!
                AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (importer == null)
                {
                    continue;
                }

                bool isStereoAmbience = path.EndsWith("ambience_desert_day_loop.wav");
                bool isLoop = path.Contains("_loop.wav") || path.Contains("flutter.wav") || path.EndsWith("vehicle_horn.wav");

                bool desiredForceMono = !isStereoAmbience;
                AudioClipLoadType desiredLoadType = isLoop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                AudioCompressionFormat desiredFormat = AudioCompressionFormat.Vorbis;
                float desiredQuality = isLoop ? 0.82f : 0.88f;

                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                bool changed = importer.forceToMono != desiredForceMono
                    || settings.loadType != desiredLoadType
                    || settings.compressionFormat != desiredFormat
                    || Mathf.Abs(settings.quality - desiredQuality) > 0.01f;

                if (changed)
                {
                    importer.forceToMono = desiredForceMono;
                    settings.loadType = desiredLoadType;
                    settings.compressionFormat = desiredFormat;
                    settings.quality = desiredQuality;
                    settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                    importer.defaultSampleSettings = settings;
                    importer.SaveAndReimport();
                    updated++;
                }
            }

            return updated;
        }

        public static void WireSingleVehiclePrefab(GameObject root)
        {
            if (root == null) return;
            VehicleAudioController vac = root.GetComponent<VehicleAudioController>();
            if (vac == null)
            {
                vac = root.AddComponent<VehicleAudioController>();
            }
            AssignVehicleAudioClips(vac);
            WireVehicleSubAudio(root);
        }

        private static void WireVehiclePrefabs()
        {
            if (!Directory.Exists(VehiclePrefabsDir))
            {
                Debug.LogWarning($"[AudioWiring] Vehicle prefabs directory not found at {VehiclePrefabsDir}");
                return;
            }

            string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { VehiclePrefabsDir });
            for (int i = 0; i < prefabGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(prefabGuids[i]);
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    VehicleAudioController vac = root.GetComponent<VehicleAudioController>();
                    if (vac == null)
                    {
                        vac = root.AddComponent<VehicleAudioController>();
                    }

                    AssignVehicleAudioClips(vac);
                    WireVehicleSubAudio(root);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        private static void WireVehicleSubAudio(GameObject root)
        {
            AudioClip capOpen = LoadClip("DoorsAndCaps/cap_twist_open.wav");
            AudioClip capClose = LoadClip("DoorsAndCaps/cap_twist_close.wav");
            AudioClip flapOpen = LoadClip("DoorsAndCaps/door_open_latch.wav");
            AudioClip flapClose = LoadClip("DoorsAndCaps/cap_slam_metal.wav");
            FuelCapController[] caps = root.GetComponentsInChildren<FuelCapController>(true);
            for (int i = 0; i < caps.Length; i++)
            {
                caps[i].ConfigureAudioClips(capOpen, capClose, flapOpen, flapClose);
                EditorUtility.SetDirty(caps[i]);
            }

            AudioClip clickClip = LoadClip("Engine/vehicle_ignition_click.wav");
            VehicleLightingController vlc = root.GetComponent<VehicleLightingController>();
            if (vlc != null)
            {
                vlc.ConfigureAudio(clickClip);
                EditorUtility.SetDirty(vlc);
            }

            VehicleWindowController[] wins = root.GetComponentsInChildren<VehicleWindowController>(true);
            for (int i = 0; i < wins.Length; i++)
            {
                wins[i].ConfigureAudio(clickClip);
                EditorUtility.SetDirty(wins[i]);
            }

            AudioClip seatRatchet = LoadClip("DoorsAndCaps/door_open_latch.wav");
            VehicleSeatSpot[] seatSpots = root.GetComponentsInChildren<VehicleSeatSpot>(true);
            for (int i = 0; i < seatSpots.Length; i++)
            {
                seatSpots[i].ConfigureAudio(seatRatchet);
                EditorUtility.SetDirty(seatSpots[i]);
            }

            VehicleInteractiveControl[] ctrls = root.GetComponentsInChildren<VehicleInteractiveControl>(true);
            for (int i = 0; i < ctrls.Length; i++)
            {
                // Keep existing vehicle reference & kind; audio is played via VehicleAudioController or UI click.
                EditorUtility.SetDirty(ctrls[i]);
            }

            DriverSeatController seat = root.GetComponent<DriverSeatController>();
            if (seat != null)
            {
                seat.ConfigureAudio(LoadClip("AmbienceAndUI/ui_click.wav"));
                EditorUtility.SetDirty(seat);
            }
        }

        private static void AssignVehicleAudioClips(VehicleAudioController vac)
        {
            SerializedObject so = new SerializedObject(vac);

            SetClip(so, "engineIdleLoop", "Engine/engine_idle_loop.wav");
            SetClip(so, "engineLowLoop", "Engine/engine_low_loop.wav");
            SetClip(so, "engineMidLoop", "Engine/engine_mid_loop.wav");
            SetClip(so, "engineHighLoop", "Engine/engine_high_loop.wav");
            SetClip(so, "engineRevLimiterLoop", "Engine/engine_rev_limiter_flutter.wav");

            SetClip(so, "engineStartCrank", "Engine/engine_start_crank.wav");
            SetClip(so, "engineStartFail", "Engine/engine_start_fail.wav");
            SetClip(so, "engineStop", "Engine/engine_stop.wav");
            SetClip(so, "engineGearShift", "Engine/engine_gear_shift.wav");
            SetClip(so, "engineGearGrind", "Engine/engine_gear_grind.wav");
            SetClip(so, "engineBackfirePop", "Engine/engine_backfire_pop.wav");
            SetClip(so, "ignitionClick", "Engine/vehicle_ignition_click.wav");
            SetClip(so, "handbrakePull", "Engine/vehicle_handbrake_pull.wav");
            SetClip(so, "handbrakeRelease", "Engine/vehicle_handbrake_release.wav");
            SetClip(so, "hornClip", "Driving/vehicle_horn.wav");

            SetClip(so, "windLowLoop", "Driving/wind_speed_low_loop.wav");
            SetClip(so, "windHighLoop", "Driving/wind_speed_high_loop.wav");
            SetClip(so, "tireRollAsphaltLoop", "Driving/tire_roll_asphalt_loop.wav");
            SetClip(so, "tireRollDirtLoop", "Driving/tire_roll_dirt_loop.wav");
            SetClip(so, "tireRollGravelLoop", "Driving/tire_roll_gravel_loop.wav");
            SetClip(so, "tireRollMudLoop", "Driving/tire_roll_mud_loop.wav");

            SetClip(so, "tireSkidAsphaltLoop", "Driving/tire_skid_asphalt_loop.wav");
            SetClip(so, "tireSkidGravelLoop", "Driving/tire_skid_gravel_loop.wav");
            SetClip(so, "tireSkidMudLoop", "Driving/tire_skid_mud_loop.wav");
            SetClipArray(so, "tireSkidChirps", "Driving/tire_skid_chirp_01.wav", "Driving/tire_skid_chirp_02.wav");

            SetClip(so, "suspensionBumpSoft", "Driving/suspension_bump_soft.wav");
            SetClip(so, "suspensionBumpHard", "Driving/suspension_bump_hard.wav");
            SetClip(so, "vehicleScrapeLoop", "Driving/vehicle_scrape_loop.wav");
            SetClip(so, "vehicleImpactSoft", "Driving/vehicle_impact_soft.wav");
            SetClip(so, "vehicleImpactHard", "Driving/vehicle_impact_hard.wav");

            SetClip(so, "doorOpenLatch", "DoorsAndCaps/door_open_latch.wav");
            SetClip(so, "doorCloseSoft", "DoorsAndCaps/door_close_soft.wav");
            SetClipArray(so, "doorSlams", "DoorsAndCaps/door_slam_01.wav", "DoorsAndCaps/door_slam_02.wav");
            SetClipArray(so, "doorCreaks", "DoorsAndCaps/door_creak_01.wav", "DoorsAndCaps/door_creak_02.wav");
            SetClip(so, "hoodOpenLatch", "DoorsAndCaps/hood_open_latch.wav");
            SetClip(so, "hoodSlam", "DoorsAndCaps/hood_slam.wav");
            SetClip(so, "trunkOpenLatch", "DoorsAndCaps/trunk_open_latch.wav");
            SetClip(so, "trunkSlam", "DoorsAndCaps/trunk_slam.wav");

            SetClip(so, "engineMountHeavy", "Props/prop_drop_engine_heavy.wav");
            SetClip(so, "partSnapLatch", "DoorsAndCaps/cap_slam_metal.wav");

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WireEnginePrefabs()
        {
            if (!Directory.Exists(EnginePrefabsDir))
            {
                return;
            }

            string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { EnginePrefabsDir });
            for (int i = 0; i < prefabGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(prefabGuids[i]);
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (root.GetComponent<GrabbableProp>() != null)
                    {
                        EnsureAndConfigurePropAudio(root, PropSoundMaterial.Engine);
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        private static void WireActiveScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != TestTrackScenePath)
            {
                scene = EditorSceneManager.OpenScene(TestTrackScenePath, OpenSceneMode.Single);
            }

            // 1. Ensure VehicleAudioController exists and is configured on scene vehicle instances.
            ModularVehicle[] vehicles = Object.FindObjectsByType<ModularVehicle>(FindObjectsInactive.Include);
            for (int i = 0; i < vehicles.Length; i++)
            {
                VehicleAudioController vac = vehicles[i].GetComponent<VehicleAudioController>();
                if (vac == null)
                {
                    vac = vehicles[i].gameObject.AddComponent<VehicleAudioController>();
                }

                AssignVehicleAudioClips(vac);
                WireVehicleSubAudio(vehicles[i].gameObject);
                EditorUtility.SetDirty(vac);
            }

            // 2. Wire PropImpactAudio on every GrabbableProp in the scene.
            GrabbableProp[] props = Object.FindObjectsByType<GrabbableProp>(FindObjectsInactive.Include);
            for (int i = 0; i < props.Length; i++)
            {
                PropSoundMaterial mat = InferPropMaterial(props[i].gameObject.name);
                EnsureAndConfigurePropAudio(props[i].gameObject, mat);
                EditorUtility.SetDirty(props[i].gameObject);
            }

            // 3. Wire FirstPersonFootstepAudio on PlayerRig.
            FirstPersonController fps = Object.FindAnyObjectByType<FirstPersonController>(FindObjectsInactive.Include);
            if (fps != null)
            {
                FirstPersonFootstepAudio steps = fps.GetComponent<FirstPersonFootstepAudio>();
                if (steps == null)
                {
                    steps = fps.gameObject.AddComponent<FirstPersonFootstepAudio>();
                }

                steps.ConfigureClips(
                    LoadClips("AmbienceAndUI/footstep_asphalt_01.wav", "AmbienceAndUI/footstep_asphalt_02.wav", "AmbienceAndUI/footstep_asphalt_03.wav"),
                    LoadClips("AmbienceAndUI/footstep_dirt_01.wav", "AmbienceAndUI/footstep_dirt_02.wav", "AmbienceAndUI/footstep_dirt_03.wav"),
                    LoadClips("AmbienceAndUI/footstep_concrete_01.wav", "AmbienceAndUI/footstep_concrete_02.wav"));
                EditorUtility.SetDirty(steps);

                ObjectGrabController grabber = fps.GetComponent<ObjectGrabController>();
                if (grabber != null)
                {
                    grabber.ConfigurePourAudio(LoadClip("Props/fuel_pour_glug_loop.wav"));
                    EditorUtility.SetDirty(grabber);
                }
            }

            // 4. Wire AmbientAudioController on WorldAudioManager.
            AmbientAudioController amb = Object.FindAnyObjectByType<AmbientAudioController>(FindObjectsInactive.Include);
            if (amb == null)
            {
                GameObject ambGo = new GameObject("WorldAudioManager");
                amb = ambGo.AddComponent<AmbientAudioController>();
            }

            Bounds garageBounds = new Bounds(new Vector3(0f, 2f, -12f), new Vector3(9.4f, 4.5f, 10.2f));
            GameObject garageGo = GameObject.Find("StarterGarage");
            if (garageGo != null)
            {
                garageBounds = new Bounds(garageGo.transform.position + new Vector3(0f, 2f, 0f), new Vector3(9.4f, 4.5f, 10.2f));
            }

            amb.ConfigureClips(
                LoadClip("AmbienceAndUI/ambience_desert_day_loop.wav"),
                LoadClip("AmbienceAndUI/ambience_garage_roomtone_loop.wav"),
                LoadClip("AmbienceAndUI/ui_click.wav"),
                LoadClip("AmbienceAndUI/ui_toggle.wav"),
                garageBounds);
            EditorUtility.SetDirty(amb);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static PropSoundMaterial InferPropMaterial(string objName)
        {
            string n = objName.ToLowerInvariant();
            if (n.Contains("jerrycan") || n.Contains("fuelcan") || n.Contains("gasoline") || n.Contains("diesel") || n.Contains("mixing")) return PropSoundMaterial.Jerrycan;
            if (n.Contains("oilbottle") || n.Contains("oil")) return PropSoundMaterial.Plastic;
            if (n.Contains("crate") || n.Contains("box") || n.Contains("wood")) return PropSoundMaterial.Crate;
            if (n.Contains("engine")) return PropSoundMaterial.Engine;
            if (n.Contains("tire") || n.Contains("wheel")) return PropSoundMaterial.Tire;
            if (n.Contains("cap")) return PropSoundMaterial.Cap;
            if (n.Contains("glass") || n.Contains("bottle")) return PropSoundMaterial.Glass;
            if (n.Contains("plastic")) return PropSoundMaterial.Plastic;
            if (n.Contains("bumper") || n.Contains("hood") || n.Contains("door")) return PropSoundMaterial.MetalHeavy;
            return PropSoundMaterial.MetalSmall;
        }

        private static void EnsureAndConfigurePropAudio(GameObject go, PropSoundMaterial mat)
        {
            PropImpactAudio pia = go.GetComponent<PropImpactAudio>();
            if (pia == null)
            {
                pia = go.AddComponent<PropImpactAudio>();
            }

            AudioClip pickup = LoadClip("Props/prop_pickup_generic.wav");
            AudioClip scrape = LoadClip("Props/prop_collision_scrape_soft.wav");
            AudioClip[] impacts = mat switch
            {
                PropSoundMaterial.Jerrycan => LoadClips("Props/prop_drop_jerrycan_01.wav", "Props/prop_drop_jerrycan_02.wav"),
                PropSoundMaterial.Crate => LoadClips("Props/prop_drop_crate_01.wav", "Props/prop_drop_crate_02.wav"),
                PropSoundMaterial.Engine => LoadClips("Props/prop_drop_engine_heavy.wav"),
                PropSoundMaterial.Tire => LoadClips("Props/prop_drop_tire_01.wav", "Props/prop_drop_tire_02.wav"),
                PropSoundMaterial.Cap => LoadClips("DoorsAndCaps/cap_drop_metal.wav"),
                PropSoundMaterial.Glass => LoadClips("Props/prop_drop_glass_clink.wav"),
                PropSoundMaterial.Plastic => LoadClips("Props/prop_drop_plastic_01.wav", "Props/prop_drop_plastic_02.wav"),
                PropSoundMaterial.MetalHeavy => LoadClips("Props/prop_drop_metal_heavy.wav"),
                _ => LoadClips("Props/prop_drop_metal_small_01.wav", "Props/prop_drop_metal_small_02.wav")
            };

            pia.Configure(mat, pickup, impacts, scrape, mat == PropSoundMaterial.Engine ? 0.95f : 0.85f);
            EditorUtility.SetDirty(pia);
        }

        private static AudioClip LoadClip(string relPath)
        {
            string full = $"{AudioRoot}/{relPath}";
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(full);
            if (clip == null)
            {
                Debug.LogWarning($"[AudioWiring] Missing clip: {full}");
            }
            return clip;
        }

        private static AudioClip[] LoadClips(params string[] relPaths)
        {
            AudioClip[] clips = new AudioClip[relPaths.Length];
            for (int i = 0; i < relPaths.Length; i++)
            {
                clips[i] = LoadClip(relPaths[i]);
            }
            return clips;
        }

        private static void SetClip(SerializedObject so, string propName, string relPath)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null)
            {
                prop.objectReferenceValue = LoadClip(relPath);
            }
        }

        private static void SetClipArray(SerializedObject so, string propName, params string[] relPaths)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null)
            {
                return;
            }

            prop.arraySize = relPaths.Length;
            for (int i = 0; i < relPaths.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = LoadClip(relPaths[i]);
            }
        }
    }
}
