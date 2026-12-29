using System.Collections.Generic;
using RoadTrip.Core;
using UnityEngine;

namespace RoadTrip.World
{
    /// <summary>
    /// Streams seed-based infinite curving/hilly desert highway chunks ahead of the player/camera
    /// and cleanly despawns old chunks behind them. Designed as a drop-in prefab component for both
    /// TestTrack and the future main map.
    /// </summary>
    [DefaultExecutionOrder(-450)]
    [ExecuteAlways]
    public sealed class InfiniteRoadManager : MonoBehaviour
    {
        private const string EditorPreviewRootName = "__EditorPreview";

        [Header("Profile & Seed")]
        [SerializeField] private InfiniteRoadProfile profile;
        [SerializeField] private bool overrideSeed;
        [SerializeField] private int seedOverride = 202604;

        [Header("Streaming Tracking")]
        [SerializeField] private Transform trackedTarget;
        [SerializeField] private FloatingOriginManager floatingOrigin;

        [Header("Optional Atmosphere Follow")]
        [SerializeField] private Transform followWindVfx;
        [SerializeField] private ReflectionProbe followReflectionProbe;

        [Header("Editor Preview")]
        [SerializeField] private bool previewInEditMode = true;
        [SerializeField, Range(1, 8)] private int editorPreviewChunksAhead = 4;

        private readonly Dictionary<int, RoadChunkInstance> _loadedChunks = new Dictionary<int, RoadChunkInstance>(16);
        private readonly List<int> _removalBuffer = new List<int>(8);

        private RoadSplineChain _spline;
        private GameObject _runtimeContainer;
        private GameObject _previewContainer;
        private bool _previewDirty;
        private int _lastProbeChunk = int.MinValue;

        public InfiniteRoadProfile Profile => profile;
        public RoadSplineChain Spline => _spline;
        public int ActiveSeed => overrideSeed ? seedOverride : (profile != null ? profile.DefaultSeed : 202604);
        public int CurrentChunkIndex { get; private set; }
        public int MinLoadedChunkIndex { get; private set; }
        public int MaxLoadedChunkIndex { get; private set; }
        public int LoadedChunkCount => _loadedChunks.Count;
        public float CurrentRoadGradePercent { get; private set; }
        public float CurrentRoadElevation { get; private set; }
        public float CurrentRoadDistanceMeters { get; private set; }

        private void OnValidate()
        {
            if (!Application.isPlaying && previewInEditMode)
            {
                _previewDirty = true;
            }
        }

        private void OnEnable()
        {
            if (floatingOrigin != null)
            {
                floatingOrigin.OnOriginShifted += HandleOriginShifted;
            }

            if (!Application.isPlaying && previewInEditMode)
            {
                _previewDirty = true;
            }
        }

        private void Awake()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (floatingOrigin == null)
            {
                floatingOrigin = FindAnyObjectByType<FloatingOriginManager>();
            }

            ClearPreviewContainer();
            InitializeAndSpawnInitial();
        }

        private void OnDisable()
        {
            if (floatingOrigin != null)
            {
                floatingOrigin.OnOriginShifted -= HandleOriginShifted;
            }

            DisposeAllChunks(!Application.isPlaying);
            ClearPreviewContainer();
        }

        private void OnDestroy()
        {
            if (floatingOrigin != null)
            {
                floatingOrigin.OnOriginShifted -= HandleOriginShifted;
            }

            DisposeAllChunks(!Application.isPlaying);
            ClearPreviewContainer();
        }

        private void Update()
        {
            if (profile == null)
            {
                return;
            }

            if (!Application.isPlaying)
            {
                if (_previewDirty && previewInEditMode)
                {
                    _previewDirty = false;
                    RebuildEditorPreviewNow();
                }
                else if (!previewInEditMode && _previewContainer != null)
                {
                    ClearPreviewContainer();
                }
                return;
            }

            if (_spline == null)
            {
                InitializeAndSpawnInitial();
                return;
            }

            Vector3 localPos = GetTrackedLocalPosition();
            Vector3 originOff = GetOriginOffset();
            double worldX = localPos.x + originOff.x;
            double worldZ = localPos.z + originOff.z;

            int closestChunk = _spline.FindClosestChunk(worldX, worldZ, CurrentChunkIndex, out RoadSample closestSample);
            CurrentChunkIndex = closestChunk;
            CurrentRoadGradePercent = closestSample.Grade * 100f;
            CurrentRoadElevation = (float)closestSample.Y;
            CurrentRoadDistanceMeters = (float)closestSample.ArcLength;

            int effectiveCenter = Mathf.Max(0, CurrentChunkIndex);
            int desiredMin = Mathf.Max(0, effectiveCenter - profile.ChunksBehind);
            int desiredMax = effectiveCenter + profile.ChunksAhead;
            bool wantBackstop = profile.GenerateStarterBackstop && effectiveCenter <= profile.ChunksBehind + 1;

            // Despawn chunks outside streaming window.
            _removalBuffer.Clear();
            foreach (var kv in _loadedChunks)
            {
                int idx = kv.Key;
                bool keep = (idx == -1 && wantBackstop) || (idx >= desiredMin && idx <= desiredMax);
                if (!keep)
                {
                    _removalBuffer.Add(idx);
                }
            }

            for (int i = 0; i < _removalBuffer.Count; i++)
            {
                int idx = _removalBuffer[i];
                if (_loadedChunks.TryGetValue(idx, out var inst))
                {
                    inst.Dispose(false);
                    _loadedChunks.Remove(idx);
                }
            }

            // Spawn missing chunks (1 per frame normally, or immediately if dangerously close to the road end).
            bool urgent = MaxLoadedChunkIndex <= effectiveCenter + 1;
            int spawnedThisFrame = 0;

            if (wantBackstop && !_loadedChunks.ContainsKey(-1))
            {
                SpawnChunk(-1, originOff, includeColliders: true, isEditorPreview: false, _runtimeContainer.transform);
                spawnedThisFrame++;
            }

            for (int idx = desiredMin; idx <= desiredMax; idx++)
            {
                if (_loadedChunks.ContainsKey(idx))
                {
                    continue;
                }

                SpawnChunk(idx, originOff, includeColliders: true, isEditorPreview: false, _runtimeContainer.transform);
                spawnedThisFrame++;

                if (!urgent && spawnedThisFrame >= 1)
                {
                    break;
                }
            }

            UpdateLoadedBounds();
            _spline.PruneCacheOutside(desiredMin, desiredMax);
            UpdateAtmosphereFollow(closestSample, originOff);
        }

        [ContextMenu("Rebuild Editor Preview")]
        public void RebuildEditorPreviewNow()
        {
            if (profile == null)
            {
                return;
            }

            DisposeAllChunks(true);
            ClearPreviewContainer();

            _previewContainer = new GameObject(EditorPreviewRootName)
            {
                hideFlags = HideFlags.DontSave
            };
            _previewContainer.transform.SetParent(transform, false);

            _spline = new RoadSplineChain(profile, ActiveSeed);
            if (profile.GenerateStarterBackstop)
            {
                SpawnChunk(-1, Vector3.zero, includeColliders: false, isEditorPreview: true, _previewContainer.transform);
            }

            int ahead = Mathf.Clamp(editorPreviewChunksAhead, 1, 8);
            for (int c = 0; c <= ahead; c++)
            {
                SpawnChunk(c, Vector3.zero, includeColliders: false, isEditorPreview: true, _previewContainer.transform);
            }

            UpdateLoadedBounds();
        }

        public void RegenerateWithSeed(int newSeed)
        {
            overrideSeed = true;
            seedOverride = newSeed;
            _lastProbeChunk = int.MinValue;

            if (!Application.isPlaying)
            {
                RebuildEditorPreviewNow();
                return;
            }

            DisposeAllChunks(false);
            _spline = new RoadSplineChain(profile, ActiveSeed);

            if (_runtimeContainer == null)
            {
                _runtimeContainer = new GameObject("LoadedChunks");
                _runtimeContainer.transform.SetParent(transform, false);
            }

            Vector3 localPos = GetTrackedLocalPosition();
            Vector3 originOff = GetOriginOffset();
            int center = Mathf.Max(0, _spline.FindClosestChunk(localPos.x + originOff.x, localPos.z + originOff.z, 0, out RoadSample sample));
            CurrentChunkIndex = center;
            CurrentRoadGradePercent = sample.Grade * 100f;
            CurrentRoadElevation = (float)sample.Y;
            CurrentRoadDistanceMeters = (float)sample.ArcLength;

            if (profile.GenerateStarterBackstop && center <= profile.ChunksBehind + 1)
            {
                SpawnChunk(-1, originOff, includeColliders: true, isEditorPreview: false, _runtimeContainer.transform);
            }

            int minC = Mathf.Max(0, center - profile.ChunksBehind);
            int maxC = center + profile.ChunksAhead;
            for (int c = minC; c <= maxC; c++)
            {
                SpawnChunk(c, originOff, includeColliders: true, isEditorPreview: false, _runtimeContainer.transform);
            }

            UpdateLoadedBounds();
            Physics.SyncTransforms();
        }

        public void ConfigureReferences(
            InfiniteRoadProfile roadProfile,
            FloatingOriginManager origin,
            Transform target = null,
            Transform windVfx = null,
            ReflectionProbe probe = null)
        {
            profile = roadProfile;
            floatingOrigin = origin;
            trackedTarget = target;
            followWindVfx = windVfx;
            followReflectionProbe = probe;
            if (!Application.isPlaying && previewInEditMode)
            {
                _previewDirty = true;
            }
        }

        private void InitializeAndSpawnInitial()
        {
            if (profile == null)
            {
                Debug.LogWarning("[InfiniteRoadManager] No InfiniteRoadProfile assigned.");
                return;
            }

            DisposeAllChunks(false);
            _spline = new RoadSplineChain(profile, ActiveSeed);

            if (_runtimeContainer == null)
            {
                _runtimeContainer = new GameObject("LoadedChunks");
                _runtimeContainer.transform.SetParent(transform, false);
            }

            Vector3 originOff = GetOriginOffset();
            if (profile.GenerateStarterBackstop)
            {
                SpawnChunk(-1, originOff, includeColliders: true, isEditorPreview: false, _runtimeContainer.transform);
            }

            for (int c = 0; c <= profile.ChunksAhead; c++)
            {
                SpawnChunk(c, originOff, includeColliders: true, isEditorPreview: false, _runtimeContainer.transform);
            }

            CurrentChunkIndex = 0;
            UpdateLoadedBounds();
            Physics.SyncTransforms();
        }

        private void SpawnChunk(int chunkIndex, Vector3 originOffset, bool includeColliders, bool isEditorPreview, Transform parent)
        {
            RoadChunkInstance inst = RoadChunkBuilder.BuildChunk(
                chunkIndex,
                _spline,
                profile,
                originOffset,
                parent,
                includeColliders,
                isEditorPreview);
            _loadedChunks[chunkIndex] = inst;
        }

        private void HandleOriginShifted(Vector3 delta)
        {
            // FloatingOriginManager already shifts all root GameObjects (including LoadedChunks).
            // UpdateAtmosphereFollow and SpawnChunk read the updated OriginOffset automatically.
        }

        private void UpdateAtmosphereFollow(in RoadSample closestSample, Vector3 originOff)
        {
            if (followWindVfx != null)
            {
                Vector3 ahead = new Vector3(
                    (float)(closestSample.X - originOff.x) + closestSample.Forward.x * 28f,
                    (float)(closestSample.Y - originOff.y) + 0.45f,
                    (float)(closestSample.Z - originOff.z) + closestSample.Forward.z * 28f);
                followWindVfx.position = ahead;
                followWindVfx.rotation = Quaternion.Euler(0f, closestSample.YawRad * Mathf.Rad2Deg, 0f);
            }

            if (followReflectionProbe != null && CurrentChunkIndex != _lastProbeChunk)
            {
                _lastProbeChunk = CurrentChunkIndex;
                followReflectionProbe.transform.position = new Vector3(
                    (float)(closestSample.X - originOff.x),
                    (float)(closestSample.Y - originOff.y) + 3.0f,
                    (float)(closestSample.Z - originOff.z));
                followReflectionProbe.RenderProbe();
            }
        }

        private Vector3 GetTrackedLocalPosition()
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                return cam.transform.position;
            }

            if (trackedTarget != null)
            {
                return trackedTarget.position;
            }

            return Vector3.zero;
        }

        private Vector3 GetOriginOffset()
        {
            if (floatingOrigin == null)
            {
                return Vector3.zero;
            }

            return new Vector3(
                (float)floatingOrigin.OriginOffsetX,
                (float)floatingOrigin.OriginOffsetY,
                (float)floatingOrigin.OriginOffsetZ);
        }

        private void UpdateLoadedBounds()
        {
            if (_loadedChunks.Count == 0)
            {
                MinLoadedChunkIndex = 0;
                MaxLoadedChunkIndex = 0;
                return;
            }

            int min = int.MaxValue;
            int max = int.MinValue;
            foreach (var key in _loadedChunks.Keys)
            {
                if (key < min) min = key;
                if (key > max) max = key;
            }

            MinLoadedChunkIndex = min;
            MaxLoadedChunkIndex = max;
        }

        private void DisposeAllChunks(bool immediate)
        {
            foreach (var kv in _loadedChunks)
            {
                kv.Value?.Dispose(immediate);
            }
            _loadedChunks.Clear();
            MinLoadedChunkIndex = 0;
            MaxLoadedChunkIndex = 0;

            if (_runtimeContainer != null)
            {
                if (immediate) DestroyImmediate(_runtimeContainer);
                else Destroy(_runtimeContainer);
                _runtimeContainer = null;
            }
        }

        private void ClearPreviewContainer()
        {
            if (_previewContainer != null)
            {
                if (Application.isPlaying) Destroy(_previewContainer);
                else DestroyImmediate(_previewContainer);
                _previewContainer = null;
            }

            Transform orphan = transform.Find(EditorPreviewRootName);
            while (orphan != null)
            {
                if (Application.isPlaying) Destroy(orphan.gameObject);
                else DestroyImmediate(orphan.gameObject);
                orphan = transform.Find(EditorPreviewRootName);
            }
        }
    }
}
