using UnityEngine;

namespace RoadTrip.Vehicle
{
    public enum WindowMechanismMode
    {
        SlidingHorizontal,
        CrankVertical
    }

    /// <summary>
    /// Interactive door window controller supporting both Barkas-style horizontal sliding split glass
    /// and classic Wartburg/Trabant rotating crank handles that roll glass down into the door panel.
    /// </summary>
    public sealed class VehicleWindowController : MonoBehaviour
    {
        [Header("Window Configuration")]
        [SerializeField] private string displayName = "Door Window";
        [SerializeField] private WindowMechanismMode mode = WindowMechanismMode.CrankVertical;
        [SerializeField] private Transform glassTransform;
        [SerializeField] private Transform crankHandleTransform;
        [SerializeField] private Vector3 openLocalOffset = new Vector3(0f, -0.38f, 0f);
        [SerializeField] private float crankTotalRotationDeg = 1080f;
        [SerializeField] private Vector3 crankAxis = Vector3.right;

        [Header("Audio")]
        [SerializeField] private AudioClip crankClickClip;

        private Vector3 _closedGlassLocalPos;
        private Quaternion _crankRestLocalRot = Quaternion.identity;
        private bool _posesCached;
        private float _openNormalized;
        private float _clickAccum;
        private bool _isDragging;
        private Vector3 _grabLocalPoint;
        private AudioSource _audioSource;

        public string DisplayName => displayName;
        public WindowMechanismMode Mode => mode;
        public float OpenNormalized => _openNormalized;
        public bool IsDragging => _isDragging;
        public Transform GlassTransform => glassTransform;
        public Transform CrankHandleTransform => crankHandleTransform;

        private void Awake()
        {
            CacheRestPoses();
        }

        private void CacheRestPoses()
        {
            if (_posesCached) return;
            _posesCached = true;
            if (glassTransform != null) _closedGlassLocalPos = glassTransform.localPosition;
            if (crankHandleTransform != null) _crankRestLocalRot = crankHandleTransform.localRotation;
        }

        public void Configure(
            string windowName,
            WindowMechanismMode mechanism,
            Transform glass,
            Transform crankHandle,
            Vector3 openOffset,
            float crankDegrees = 1080f,
            Vector3 axis = default)
        {
            displayName = windowName;
            mode = mechanism;
            glassTransform = glass;
            crankHandleTransform = crankHandle;
            openLocalOffset = openOffset;
            crankTotalRotationDeg = crankDegrees;
            crankAxis = axis.sqrMagnitude > 0.001f ? axis.normalized : Vector3.right;
            _posesCached = false;
            CacheRestPoses();
            ApplyWindowPose();
        }

        public void ConfigureAudio(AudioClip clickClip)
        {
            crankClickClip = clickClip;
        }

        public void BeginDrag(Vector3 worldHitPoint)
        {
            _isDragging = true;
            Transform refT = (mode == WindowMechanismMode.CrankVertical && crankHandleTransform != null)
                ? crankHandleTransform
                : (glassTransform != null ? glassTransform : transform);
            _grabLocalPoint = refT.InverseTransformPoint(worldHitPoint);
        }

        public void ApplyMouseDrag(Vector2 mouseDelta, Camera viewCamera, float sensitivity = 0.0055f)
        {
            if (!_isDragging || viewCamera == null)
            {
                return;
            }

            float delta;
            if (mode == WindowMechanismMode.SlidingHorizontal)
            {
                Vector3 slideWorld = transform.TransformDirection(openLocalOffset.normalized);
                Vector2 screenDir = new Vector2(
                    Vector3.Dot(slideWorld, viewCamera.transform.right),
                    Vector3.Dot(slideWorld, viewCamera.transform.up));
                if (screenDir.sqrMagnitude < 0.01f) screenDir = Vector2.right;
                else screenDir.Normalize();
                delta = Vector2.Dot(mouseDelta, screenDir) * sensitivity;
            }
            else
            {
                // For crank windows, vertical drag down (or clockwise drag) rolls the window down.
                delta = (-mouseDelta.y + mouseDelta.x * 0.35f) * sensitivity;
            }

            float prev = _openNormalized;
            SetOpenNormalized(_openNormalized + delta);

            float moved = Mathf.Abs(_openNormalized - prev);
            if (moved > 0.001f && crankClickClip != null)
            {
                _clickAccum += moved;
                if (_clickAccum >= 0.09f)
                {
                    _clickAccum = 0f;
                    PlayClick();
                }
            }
        }

        public void EndDrag()
        {
            _isDragging = false;
        }

        public void SetOpenNormalized(float value01)
        {
            CacheRestPoses();
            _openNormalized = Mathf.Clamp01(value01);
            ApplyWindowPose();
        }

        public Vector3 GetWorldGrabPoint()
        {
            Transform refT = (mode == WindowMechanismMode.CrankVertical && crankHandleTransform != null)
                ? crankHandleTransform
                : (glassTransform != null ? glassTransform : transform);
            return refT.TransformPoint(_grabLocalPoint);
        }

        public string GetHoverPrompt()
        {
            return mode == WindowMechanismMode.SlidingHorizontal
                ? $"[LMB] + Mouse: Slide {displayName} ({_openNormalized * 100f:0}%)"
                : $"[LMB] + Mouse: Crank {displayName} ({_openNormalized * 100f:0}%)";
        }

        private void ApplyWindowPose()
        {
            if (glassTransform != null)
            {
                glassTransform.localPosition = _closedGlassLocalPos + openLocalOffset * _openNormalized;
            }

            if (mode == WindowMechanismMode.CrankVertical && crankHandleTransform != null)
            {
                crankHandleTransform.localRotation = _crankRestLocalRot *
                    Quaternion.AngleAxis(_openNormalized * crankTotalRotationDeg, crankAxis);
            }
        }

        private void PlayClick()
        {
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
                _audioSource.playOnAwake = false;
                _audioSource.spatialBlend = 0.85f;
                _audioSource.minDistance = 0.8f;
                _audioSource.maxDistance = 8f;
            }
            _audioSource.pitch = Random.Range(0.92f, 1.10f);
            _audioSource.PlayOneShot(crankClickClip, 0.25f);
        }
    }
}
