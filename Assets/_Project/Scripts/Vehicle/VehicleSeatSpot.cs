using UnityEngine;

namespace RoadTrip.Vehicle
{
    public enum SeatRole
    {
        Driver,
        Passenger
    }

    /// <summary>
    /// Marks a vehicle seat as interactive:
    ///   - [E / F]: Sit in this seat (Driver or Passenger; Passenger has NO keyboard driving controls).
    ///   - [LMB] + Mouse: Drag the seat forward and backward along its floor rail!
    /// </summary>
    public sealed class VehicleSeatSpot : MonoBehaviour
    {
        [SerializeField] private SeatRole seatRole = SeatRole.Driver;
        [SerializeField] private ModularVehicle ownerVehicle;
        [SerializeField] private Transform seatAnchor;

        [Header("Rail Slide Tuning (Meters)")]
        [SerializeField] private float minSlideMeters = -0.16f;
        [SerializeField] private float maxSlideMeters = 0.16f;
        [SerializeField] private AudioClip ratchetClickClip;

        private Vector3 _seatRestLocalPos;
        private Vector3 _anchorRestLocalPos;
        private bool _restCached;
        private float _currentSlideMeters;
        private float _ratchetAccum;
        private bool _isDragging;
        private Vector3 _grabLocalPoint;
        private AudioSource _audioSource;

        public SeatRole Role => seatRole;
        public ModularVehicle OwnerVehicle => ownerVehicle != null ? ownerVehicle : GetComponentInParent<ModularVehicle>();
        public Transform SeatAnchor => seatAnchor;
        public float CurrentSlideMeters => _currentSlideMeters;
        public float SlideNormalized => Mathf.InverseLerp(minSlideMeters, maxSlideMeters, _currentSlideMeters);
        public bool IsDragging => _isDragging;

        private void Awake()
        {
            CacheRest();
        }

        private void CacheRest()
        {
            if (_restCached) return;
            _restCached = true;
            _seatRestLocalPos = transform.localPosition;
            if (seatAnchor != null) _anchorRestLocalPos = seatAnchor.localPosition;
        }

        public void Configure(SeatRole role, ModularVehicle vehicle, Transform anchor, float minSlide = -0.16f, float maxSlide = 0.16f)
        {
            seatRole = role;
            ownerVehicle = vehicle;
            seatAnchor = anchor;
            minSlideMeters = minSlide;
            maxSlideMeters = maxSlide;
            _restCached = false;
            CacheRest();
        }

        public void ConfigureAudio(AudioClip ratchetClip)
        {
            ratchetClickClip = ratchetClip;
        }

        public void BeginDrag(Vector3 worldHitPoint)
        {
            CacheRest();
            _isDragging = true;
            _grabLocalPoint = transform.InverseTransformPoint(worldHitPoint);
        }

        public void ApplyMouseDrag(Vector2 mouseDelta, Camera viewCamera, float sensitivity = 0.0022f)
        {
            if (!_isDragging || viewCamera == null) return;

            Vector3 railDirWorld = transform.parent != null
                ? transform.parent.TransformDirection(Vector3.forward)
                : transform.forward;
            Vector2 screenDir = new Vector2(
                Vector3.Dot(railDirWorld, viewCamera.transform.right),
                Vector3.Dot(railDirWorld, viewCamera.transform.up));
            if (screenDir.sqrMagnitude < 0.01f)
            {
                screenDir = new Vector2(0f, 1f);
            }
            else
            {
                screenDir.Normalize();
            }

            float delta = Vector2.Dot(mouseDelta, screenDir) * sensitivity;
            float prev = _currentSlideMeters;
            SetSlideMeters(_currentSlideMeters + delta);

            float moved = Mathf.Abs(_currentSlideMeters - prev);
            if (moved > 0.0005f && ratchetClickClip != null)
            {
                _ratchetAccum += moved;
                if (_ratchetAccum >= 0.035f)
                {
                    _ratchetAccum = 0f;
                    PlayRatchet();
                }
            }
        }

        public void EndDrag()
        {
            _isDragging = false;
        }

        public void SetSlideMeters(float meters)
        {
            CacheRest();
            _currentSlideMeters = Mathf.Clamp(meters, minSlideMeters, maxSlideMeters);
            ApplySlide();
        }

        public void SetSlideNormalized(float norm01)
        {
            SetSlideMeters(Mathf.Lerp(minSlideMeters, maxSlideMeters, Mathf.Clamp01(norm01)));
        }

        public Vector3 GetWorldGrabPoint()
        {
            return transform.TransformPoint(_grabLocalPoint);
        }

        private void ApplySlide()
        {
            ModularVehicle v = OwnerVehicle;
            if (seatRole == SeatRole.Driver && v != null && v.DriverSeat != null)
            {
                v.DriverSeat.SetSeatTarget(_currentSlideMeters, v.DriverSeat.CurrentHeightMeters, immediate: true);
                return;
            }

            transform.localPosition = _seatRestLocalPos + new Vector3(0f, 0f, _currentSlideMeters);
            if (seatAnchor != null)
            {
                seatAnchor.localPosition = _anchorRestLocalPos + new Vector3(0f, 0f, _currentSlideMeters);
            }
        }

        public string GetHoverPrompt()
        {
            return seatRole == SeatRole.Driver
                ? "[E / F] Sit in Driver Seat  |  [LMB] + Mouse: Slide Seat"
                : "[E / F] Sit in Passenger Seat  |  [LMB] + Mouse: Slide Seat";
        }

        private void PlayRatchet()
        {
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
                _audioSource.playOnAwake = false;
                _audioSource.spatialBlend = 0.85f;
                _audioSource.minDistance = 0.8f;
                _audioSource.maxDistance = 8f;
            }
            _audioSource.pitch = Random.Range(0.92f, 1.08f);
            _audioSource.PlayOneShot(ratchetClickClip, 0.35f);
        }
    }
}
