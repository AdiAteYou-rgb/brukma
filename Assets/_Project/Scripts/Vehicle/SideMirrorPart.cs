using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Modular, rotatable, WORKING side mirror using a dedicated RenderTexture camera.
    /// Automatically flips arm geometry for left-side door slots while keeping mirror glass
    /// oriented rearward (-Z) with positive scale. Proximity-culled for crisp URP performance.
    /// </summary>
    public sealed class SideMirrorPart : VehiclePart
    {
        [Header("Mirror Rig")]
        [SerializeField] private Transform armPivot;
        [SerializeField] private Transform mirrorHeadPivot;
        [SerializeField] private MeshRenderer mirrorGlassRenderer;

        [Header("Adjustment Limits (Degrees)")]
        [SerializeField] private Vector2 yawLimitsDeg = new Vector2(-42f, 42f);
        [SerializeField] private Vector2 pitchLimitsDeg = new Vector2(-28f, 28f);

        [Header("Live Reflection")]
        [SerializeField] private int renderTextureSize = 256;
        [SerializeField] private float activeDistanceMeters = 9.0f;

        private float _currentYawDeg;
        private float _currentPitchDeg;
        private bool _isLeftMounted;
        private bool _isAdjusting;
        private Vector3 _adjustLocalPoint;

        private RenderTexture _mirrorRT;
        private Camera _mirrorCamera;
        private Material _mirrorMaterial;
        private int _frameCounter;

        public float CurrentYawDeg => _currentYawDeg;
        public float CurrentPitchDeg => _currentPitchDeg;
        public bool IsAdjusting => _isAdjusting;
        public RenderTexture ReflectionTexture => _mirrorRT;
        public bool IsMirrorCameraActive => _mirrorCamera != null && _mirrorCamera.enabled;

        private void Awake()
        {
            EnsureReflectionResources();
            ApplyHeadRotation();
        }

        private void OnDestroy()
        {
            if (_mirrorCamera != null)
            {
                _mirrorCamera.targetTexture = null;
            }

            if (_mirrorRT != null)
            {
                _mirrorRT.Release();
                if (Application.isPlaying) Destroy(_mirrorRT); else DestroyImmediate(_mirrorRT);
                _mirrorRT = null;
            }

            if (_mirrorMaterial != null)
            {
                if (Application.isPlaying) Destroy(_mirrorMaterial); else DestroyImmediate(_mirrorMaterial);
                _mirrorMaterial = null;
            }
        }

        public void ConfigureMirror(
            string displayName,
            float massKg,
            Transform arm,
            Transform head,
            MeshRenderer glassRenderer,
            int rtSize = 256)
        {
            ConfigurePart(VehiclePartType.SideMirror, displayName, massKg);
            armPivot = arm;
            mirrorHeadPivot = head;
            mirrorGlassRenderer = glassRenderer;
            renderTextureSize = Mathf.Clamp(rtSize, 128, 512);
            ApplyHeadRotation();
        }

        public void BeginAdjust(Vector3 worldHitPoint)
        {
            _isAdjusting = true;
            Transform refT = mirrorHeadPivot != null ? mirrorHeadPivot : transform;
            _adjustLocalPoint = refT.InverseTransformPoint(worldHitPoint);
        }

        public void ApplyMouseDrag(Vector2 mouseDelta, float sensitivity = 0.28f)
        {
            if (!_isAdjusting)
            {
                return;
            }

            SetMirrorAngles(
                _currentYawDeg + mouseDelta.x * sensitivity,
                _currentPitchDeg - mouseDelta.y * sensitivity);
        }

        public void EndAdjust()
        {
            _isAdjusting = false;
        }

        public void SetMirrorAngles(float yawDeg, float pitchDeg)
        {
            _currentYawDeg = Mathf.Clamp(yawDeg, yawLimitsDeg.x, yawLimitsDeg.y);
            _currentPitchDeg = Mathf.Clamp(pitchDeg, pitchLimitsDeg.x, pitchLimitsDeg.y);
            ApplyHeadRotation();
        }

        public Vector3 GetWorldAdjustPoint()
        {
            Transform refT = mirrorHeadPivot != null ? mirrorHeadPivot : transform;
            return refT.TransformPoint(_adjustLocalPoint);
        }

        public override string GetSpecsSummary()
        {
            return $"Mirror (Yaw {_currentYawDeg:+0;-0;0}°, Pitch {_currentPitchDeg:+0;-0;0}°)";
        }

        internal override void OnAttachedToSlot(VehiclePartSlot slot)
        {
            _isLeftMounted = slot != null && slot.IsLeftSideSlot;
            if (armPivot != null)
            {
                armPivot.localRotation = _isLeftMounted ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            }
            ApplyHeadRotation();
        }

        internal override void OnDetachedFromSlot(VehiclePartSlot oldSlot)
        {
            _isLeftMounted = false;
            if (armPivot != null)
            {
                armPivot.localRotation = Quaternion.identity;
            }
            ApplyHeadRotation();
        }

        private void ApplyHeadRotation()
        {
            if (mirrorHeadPivot == null)
            {
                return;
            }

            // When armPivot is rotated 180 deg for a left-side slot, counter-rotate head 180 deg so
            // the mirror glass still faces rearward (-Z) with positive scale.
            float baseYaw = _isLeftMounted ? 180f : 0f;
            mirrorHeadPivot.localRotation = Quaternion.Euler(_currentPitchDeg, baseYaw + _currentYawDeg, 0f);
        }

        private void EnsureReflectionResources()
        {
            if (mirrorGlassRenderer == null)
            {
                return;
            }

            if (_mirrorRT == null)
            {
                int size = Mathf.Clamp(renderTextureSize, 128, 512);
                _mirrorRT = new RenderTexture(size, size, 16, RenderTextureFormat.Default)
                {
                    name = $"RT_Mirror_{name}",
                    hideFlags = HideFlags.DontSave,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    useMipMap = false,
                    autoGenerateMips = false
                };
                _mirrorRT.Create();
            }

            if (_mirrorMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
                _mirrorMaterial = new Material(shader)
                {
                    name = $"M_LiveMirror_{name}",
                    hideFlags = HideFlags.DontSave
                };
                if (_mirrorMaterial.HasProperty("_BaseMap"))
                {
                    _mirrorMaterial.SetTexture("_BaseMap", _mirrorRT);
                    // Sculta mirror glass OBJs already carry mirror-flipped planar UVs.
                    _mirrorMaterial.SetTextureScale("_BaseMap", Vector2.one);
                    _mirrorMaterial.SetTextureOffset("_BaseMap", Vector2.zero);
                }
                if (_mirrorMaterial.HasProperty("_MainTex"))
                {
                    _mirrorMaterial.SetTexture("_MainTex", _mirrorRT);
                    _mirrorMaterial.SetTextureScale("_MainTex", Vector2.one);
                    _mirrorMaterial.SetTextureOffset("_MainTex", Vector2.zero);
                }
                if (_mirrorMaterial.HasProperty("_BaseColor"))
                {
                    _mirrorMaterial.SetColor("_BaseColor", new Color(0.92f, 0.96f, 0.98f, 1f));
                }
                mirrorGlassRenderer.sharedMaterial = _mirrorMaterial;
            }

            if (_mirrorCamera == null)
            {
                Transform existing = mirrorGlassRenderer.transform.Find("MirrorReflectionCamera");
                GameObject camGo = existing != null ? existing.gameObject : new GameObject("MirrorReflectionCamera");
                camGo.transform.SetParent(mirrorGlassRenderer.transform, false);
                camGo.hideFlags = HideFlags.DontSave;
                _mirrorCamera = camGo.GetComponent<Camera>();
                if (_mirrorCamera == null) _mirrorCamera = camGo.AddComponent<Camera>();
                _mirrorCamera.targetTexture = _mirrorRT;
                _mirrorCamera.fieldOfView = 52f;
                _mirrorCamera.nearClipPlane = 0.08f;
                _mirrorCamera.farClipPlane = 240f;
                _mirrorCamera.allowHDR = false;
                _mirrorCamera.allowMSAA = false;
                _mirrorCamera.useOcclusionCulling = false;
                _mirrorCamera.depth = -20f;
                _mirrorCamera.enabled = false;
            }
        }

        private void LateUpdate()
        {
            if (_mirrorCamera == null || mirrorGlassRenderer == null)
            {
                return;
            }

            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                _mirrorCamera.enabled = false;
                return;
            }

            Vector3 glassPos = mirrorGlassRenderer.transform.position;
            Vector3 toViewer = mainCam.transform.position - glassPos;
            float distSq = toViewer.sqrMagnitude;
            float maxDist = activeDistanceMeters;

            // Mirror glass faces -forward (rearward in vehicle space).
            Vector3 mirrorNormal = mirrorHeadPivot != null ? -mirrorHeadPivot.forward : -transform.forward;
            bool inFront = Vector3.Dot(mirrorNormal, toViewer) > -0.15f;
            bool nearEnough = distSq <= maxDist * maxDist;

            // Always active when close enough & facing the camera, or when owner vehicle is actively driven.
            ModularVehicle owner = CurrentSlot != null ? CurrentSlot.OwnerVehicle : null;
            bool shouldRender = nearEnough && inFront && (owner == null || owner.IsDriverSeated || distSq < 36f);

            if (!shouldRender)
            {
                _mirrorCamera.enabled = false;
                return;
            }

            // Throttle distant non-driven mirrors to every 2nd frame for extra headroom.
            _frameCounter++;
            if (owner != null && !owner.IsDriverSeated && (_frameCounter & 1) == 1)
            {
                _mirrorCamera.enabled = false;
                return;
            }

            Vector3 viewDir = (glassPos - mainCam.transform.position).normalized;
            Vector3 reflectedDir = Vector3.Reflect(viewDir, mirrorNormal).normalized;
            // Blend gently with normal so adjusting yaw/pitch clearly steers what you see behind.
            Vector3 lookDir = Vector3.Slerp(mirrorNormal, reflectedDir, 0.55f).normalized;
            Vector3 upRef = mirrorHeadPivot != null ? mirrorHeadPivot.up : Vector3.up;

            _mirrorCamera.transform.position = glassPos + mirrorNormal * 0.045f;
            _mirrorCamera.transform.rotation = Quaternion.LookRotation(lookDir, upRef);
            _mirrorCamera.enabled = true;
        }
    }
}
