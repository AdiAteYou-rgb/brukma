using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Allows the seated driver to adjust both seat height (up/down) and fore/aft rail slide
    /// (forward/backward), smoothly moving both the 3D seat mesh and DriverSeatAnchor (camera + IK).
    /// </summary>
    public sealed class DriverSeatController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform seatVisualTransform;
        [SerializeField] private Transform driverSeatAnchor;

        [Header("Adjustment Bounds (Meters)")]
        [SerializeField] private float minForeAftMeters = -0.16f;
        [SerializeField] private float maxForeAftMeters = 0.14f;
        [SerializeField] private float minHeightMeters = -0.07f;
        [SerializeField] private float maxHeightMeters = 0.10f;

        [Header("Speed & Audio")]
        [SerializeField, Min(0.05f)] private float foreAftSpeed = 0.28f;
        [SerializeField, Min(0.05f)] private float heightSpeed = 0.22f;
        [SerializeField, Min(1f)] private float smoothSpeed = 14f;
        [SerializeField] private AudioClip ratchetClickClip;

        private Vector3 _seatRestLocalPos;
        private Vector3 _anchorRestLocalPos;
        private bool _restCached;
        private float _targetForeAft;
        private float _targetHeight;
        private float _currentForeAft;
        private float _currentHeight;
        private float _ratchetAccum;
        private AudioSource _audioSource;

        public float CurrentForeAftMeters => _currentForeAft;
        public float CurrentHeightMeters => _currentHeight;
        public float TargetForeAftMeters => _targetForeAft;
        public float TargetHeightMeters => _targetHeight;
        public float LastAdjustTime { get; private set; } = -100f;

        private void Awake()
        {
            CacheRestPositions();
            EnsureAudioSource();
        }

        private void CacheRestPositions()
        {
            if (_restCached)
            {
                return;
            }

            _restCached = true;
            if (seatVisualTransform != null)
            {
                _seatRestLocalPos = seatVisualTransform.localPosition;
            }

            if (driverSeatAnchor != null)
            {
                _anchorRestLocalPos = driverSeatAnchor.localPosition;
            }
        }

        private void EnsureAudioSource()
        {
            if (_audioSource != null)
            {
                return;
            }

            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null && seatVisualTransform != null)
            {
                _audioSource = seatVisualTransform.gameObject.AddComponent<AudioSource>();
                _audioSource.playOnAwake = false;
                _audioSource.spatialBlend = 0.85f;
                _audioSource.minDistance = 0.8f;
                _audioSource.maxDistance = 8f;
            }
        }

        public void Configure(
            Transform seatVisual,
            Transform seatAnchor,
            float minSlide = -0.16f,
            float maxSlide = 0.14f,
            float minHeight = -0.07f,
            float maxHeight = 0.10f)
        {
            seatVisualTransform = seatVisual;
            driverSeatAnchor = seatAnchor;
            minForeAftMeters = minSlide;
            maxForeAftMeters = maxSlide;
            minHeightMeters = minHeight;
            maxHeightMeters = maxHeight;
            _restCached = false;
            CacheRestPositions();
        }

        public void ConfigureAudio(AudioClip ratchetClick)
        {
            ratchetClickClip = ratchetClick;
        }

        public void ApplyAdjustmentInput(float foreAftAxis, float heightAxis, float dt)
        {
            if (Mathf.Abs(foreAftAxis) < 0.01f && Mathf.Abs(heightAxis) < 0.01f)
            {
                return;
            }

            float prevSlide = _targetForeAft;
            float prevHeight = _targetHeight;

            _targetForeAft = Mathf.Clamp(_targetForeAft + foreAftAxis * foreAftSpeed * dt, minForeAftMeters, maxForeAftMeters);
            _targetHeight = Mathf.Clamp(_targetHeight + heightAxis * heightSpeed * dt, minHeightMeters, maxHeightMeters);

            float delta = Mathf.Abs(_targetForeAft - prevSlide) + Mathf.Abs(_targetHeight - prevHeight);
            if (delta > 0.0001f)
            {
                LastAdjustTime = Time.unscaledTime;
                _ratchetAccum += delta;
                if (_ratchetAccum >= 0.035f)
                {
                    _ratchetAccum = 0f;
                    PlayRatchet();
                }
            }
        }

        public void SetSeatTarget(float foreAftMeters, float heightMeters, bool immediate = false)
        {
            CacheRestPositions();
            _targetForeAft = Mathf.Clamp(foreAftMeters, minForeAftMeters, maxForeAftMeters);
            _targetHeight = Mathf.Clamp(heightMeters, minHeightMeters, maxHeightMeters);
            LastAdjustTime = Time.unscaledTime;

            if (immediate)
            {
                _currentForeAft = _targetForeAft;
                _currentHeight = _targetHeight;
                ApplyPositions();
            }
            else
            {
                PlayRatchet();
            }
        }

        public void ResetSeat(bool immediate = false)
        {
            SetSeatTarget(0f, 0f, immediate);
        }

        private void Update()
        {
            if (Mathf.Abs(_currentForeAft - _targetForeAft) < 0.0002f &&
                Mathf.Abs(_currentHeight - _targetHeight) < 0.0002f)
            {
                return;
            }

            float t = 1f - Mathf.Exp(-smoothSpeed * Time.deltaTime);
            _currentForeAft = Mathf.Lerp(_currentForeAft, _targetForeAft, t);
            _currentHeight = Mathf.Lerp(_currentHeight, _targetHeight, t);
            ApplyPositions();
        }

        private void ApplyPositions()
        {
            Vector3 offset = new Vector3(0f, _currentHeight, _currentForeAft);
            if (seatVisualTransform != null)
            {
                seatVisualTransform.localPosition = _seatRestLocalPos + offset;
            }

            if (driverSeatAnchor != null)
            {
                driverSeatAnchor.localPosition = _anchorRestLocalPos + offset;
            }
        }

        private void PlayRatchet()
        {
            if (ratchetClickClip == null)
            {
                return;
            }

            EnsureAudioSource();
            if (_audioSource != null)
            {
                _audioSource.pitch = Random.Range(0.92f, 1.08f);
                _audioSource.PlayOneShot(ratchetClickClip, 0.35f);
            }
        }
    }
}
