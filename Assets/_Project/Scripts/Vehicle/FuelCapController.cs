using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Animates a vehicle's outer hinged fuel filler flap and inner helical twist-off fuel cap.
    /// Plays cap twist open/close audio and exposes CanReceiveFuel for tactile pouring.
    /// </summary>
    public sealed class FuelCapController : MonoBehaviour
    {
        [Header("Target Container & Hierarchy")]
        [SerializeField] private FluidContainer targetContainer;
        [SerializeField] private Transform fuelFlapPivot;
        [SerializeField] private Collider fuelFlapCollider;
        [SerializeField] private Transform capTransform;
        [SerializeField] private Collider capCollider;
        [SerializeField] private Transform fillerNeckAnchor;

        [Header("Flap Animation")]
        [SerializeField] private Vector3 flapHingeAxis = Vector3.up;
        [SerializeField] private float flapOpenAngleDeg = 95f;
        [SerializeField, Min(0.5f)] private float flapAnimSpeed = 4.2f;

        [Header("Twist-Off Cap Animation")]
        [SerializeField] private float capTwistDegrees = 540f;
        [SerializeField] private float capUnscrewPullOutMeters = 0.045f;
        [SerializeField] private Vector3 capRestOffsetLocal = new Vector3(0.06f, -0.065f, 0.075f);
        [SerializeField] private Vector3 capRestEulerLocal = new Vector3(24f, 0f, -35f);
        [SerializeField, Min(0.5f)] private float capAnimSpeed = 1.9f;

        [Header("Audio")]
        [SerializeField] private AudioClip capTwistOpenClip;
        [SerializeField] private AudioClip capTwistCloseClip;
        [SerializeField] private AudioClip flapOpenClip;
        [SerializeField] private AudioClip flapCloseClip;

        private Quaternion _flapRestRot = Quaternion.identity;
        private Vector3 _capRestLocalPos;
        private Quaternion _capRestLocalRot = Quaternion.identity;
        private bool _posesCached;

        private float _flapProgress;
        private float _flapTarget;
        private float _capProgress;
        private float _capTarget;
        private bool _pendingFlapCloseAfterCap;

        private AudioSource _audioSource;

        public FluidContainer TargetContainer => targetContainer;
        public Transform FillerNeckAnchor => fillerNeckAnchor != null ? fillerNeckAnchor : transform;
        public bool IsFlapOpen => _flapTarget > 0.5f;
        public bool IsCapOpen => _capTarget > 0.5f;
        public bool CanReceiveFuel => _flapProgress > 0.7f && _capProgress > 0.8f;
        public float FlapOpenProgress => _flapProgress;
        public float CapOpenProgress => _capProgress;

        private void Awake()
        {
            CacheRestPoses();
            IgnoreParentVehicleCollisions();
            EnsureAudioSource();
        }

        private void CacheRestPoses()
        {
            if (_posesCached)
            {
                return;
            }

            _posesCached = true;
            if (fuelFlapPivot != null)
            {
                _flapRestRot = fuelFlapPivot.localRotation;
            }

            if (capTransform != null)
            {
                _capRestLocalPos = capTransform.localPosition;
                _capRestLocalRot = capTransform.localRotation;
            }
        }

        private void IgnoreParentVehicleCollisions()
        {
            ModularVehicle vehicle = GetComponentInParent<ModularVehicle>();
            if (vehicle == null)
            {
                return;
            }

            Collider[] portCols = GetComponentsInChildren<Collider>(true);
            Collider[] carCols = vehicle.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < portCols.Length; i++)
            {
                Collider pc = portCols[i];
                if (pc == null) continue;
                for (int j = 0; j < carCols.Length; j++)
                {
                    Collider cc = carCols[j];
                    if (cc == null || cc == pc) continue;
                    // Ignore collisions only with non-port vehicle colliders so raycasts still hit flap/cap cleanly.
                    if (!cc.transform.IsChildOf(transform))
                    {
                        Physics.IgnoreCollision(pc, cc, true);
                    }
                }
            }
        }

        private void EnsureAudioSource()
        {
            if (_audioSource != null)
            {
                return;
            }

            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
                _audioSource.playOnAwake = false;
                _audioSource.spatialBlend = 1.0f;
                _audioSource.minDistance = 1.2f;
                _audioSource.maxDistance = 18f;
                _audioSource.rolloffMode = AudioRolloffMode.Logarithmic;
            }
        }

        public void Configure(
            FluidContainer container,
            Transform flapPivot,
            Collider flapCol,
            Transform cap,
            Collider capCol,
            Transform neckAnchor,
            Vector3 hingeAxis,
            float openAngleDeg = 95f)
        {
            targetContainer = container;
            fuelFlapPivot = flapPivot;
            fuelFlapCollider = flapCol;
            capTransform = cap;
            capCollider = capCol;
            fillerNeckAnchor = neckAnchor;
            flapHingeAxis = hingeAxis.sqrMagnitude > 0.001f ? hingeAxis.normalized : Vector3.up;
            flapOpenAngleDeg = openAngleDeg;
            _posesCached = false;
            CacheRestPoses();
        }

        public void ConfigureAudioClips(AudioClip twistOpen, AudioClip twistClose, AudioClip flapOpen, AudioClip flapClose)
        {
            capTwistOpenClip = twistOpen;
            capTwistCloseClip = twistClose;
            flapOpenClip = flapOpen;
            flapCloseClip = flapClose;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            bool dirty = false;

            if (Mathf.Abs(_capProgress - _capTarget) > 0.0005f)
            {
                _capProgress = Mathf.MoveTowards(_capProgress, _capTarget, capAnimSpeed * dt);
                dirty = true;
            }

            if (_pendingFlapCloseAfterCap && _capProgress <= 0.05f)
            {
                _pendingFlapCloseAfterCap = false;
                _flapTarget = 0f;
                PlayOneShot(flapCloseClip, 0.72f);
            }

            if (Mathf.Abs(_flapProgress - _flapTarget) > 0.0005f)
            {
                _flapProgress = Mathf.MoveTowards(_flapProgress, _flapTarget, flapAnimSpeed * dt);
                dirty = true;
            }

            if (dirty)
            {
                ApplyVisualPose();
            }
        }

        public void ToggleInteraction(Collider hitCollider = null)
        {
            if (hitCollider != null && hitCollider == capCollider && _flapProgress > 0.4f)
            {
                SetCapOpen(!IsCapOpen);
                return;
            }

            if (hitCollider != null && hitCollider == fuelFlapCollider)
            {
                if (!IsFlapOpen)
                {
                    SetFlapOpen(true);
                }
                else if (IsCapOpen)
                {
                    // Close cap first, then automatically swing flap closed.
                    _pendingFlapCloseAfterCap = true;
                    SetCapOpen(false);
                }
                else
                {
                    SetFlapOpen(false);
                }
                return;
            }

            // Generic toggle: open flap -> open cap -> close both.
            if (!IsFlapOpen)
            {
                SetFlapOpen(true);
            }
            else if (!IsCapOpen)
            {
                SetCapOpen(true);
            }
            else
            {
                _pendingFlapCloseAfterCap = true;
                SetCapOpen(false);
            }
        }

        public void SetFlapOpen(bool open, bool immediate = false)
        {
            CacheRestPoses();
            if (!open && _capProgress > 0.05f && !immediate)
            {
                _pendingFlapCloseAfterCap = true;
                SetCapOpen(false);
                return;
            }

            _pendingFlapCloseAfterCap = false;
            bool changed = (open ? 1f : 0f) != _flapTarget;
            _flapTarget = open ? 1f : 0f;
            if (immediate)
            {
                _flapProgress = _flapTarget;
                ApplyVisualPose();
            }
            else if (changed)
            {
                PlayOneShot(open ? flapOpenClip : flapCloseClip, 0.72f);
            }
        }

        public void SetCapOpen(bool open, bool immediate = false)
        {
            CacheRestPoses();
            if (open && !IsFlapOpen)
            {
                SetFlapOpen(true, immediate);
            }

            bool changed = (open ? 1f : 0f) != _capTarget;
            _capTarget = open ? 1f : 0f;
            if (immediate)
            {
                _capProgress = _capTarget;
                ApplyVisualPose();
            }
            else if (changed)
            {
                PlayOneShot(open ? capTwistOpenClip : capTwistCloseClip, 0.85f);
            }
        }

        public string GetHoverPrompt(Collider hitCollider)
        {
            if (hitCollider == capCollider && _flapProgress > 0.4f)
            {
                return IsCapOpen ? "[LMB] Screw Fuel Cap On" : "[LMB] Twist Off Fuel Cap";
            }

            if (hitCollider == fuelFlapCollider)
            {
                if (!IsFlapOpen) return "[LMB] Open Fuel Flap";
                return IsCapOpen ? "[LMB] Close Fuel Cap & Flap" : "[LMB] Close Fuel Flap";
            }

            if (!IsFlapOpen) return "[LMB] Open Fuel Flap";
            return IsCapOpen ? "[LMB] Close Fuel Cap & Flap" : "[LMB] Twist Off Fuel Cap";
        }

        private void ApplyVisualPose()
        {
            if (fuelFlapPivot != null)
            {
                float smoothFlap = Mathf.SmoothStep(0f, 1f, _flapProgress);
                fuelFlapPivot.localRotation = _flapRestRot * Quaternion.AngleAxis(flapOpenAngleDeg * smoothFlap, flapHingeAxis);
            }

            if (capTransform != null)
            {
                const float twistEnd = 0.72f;
                if (_capProgress <= twistEnd)
                {
                    float u = Mathf.SmoothStep(0f, 1f, _capProgress / twistEnd);
                    float angle = capTwistDegrees * u;
                    capTransform.localPosition = _capRestLocalPos + Vector3.forward * (capUnscrewPullOutMeters * u);
                    capTransform.localRotation = _capRestLocalRot * Quaternion.AngleAxis(angle, Vector3.forward);
                }
                else
                {
                    float v = Mathf.SmoothStep(0f, 1f, (_capProgress - twistEnd) / (1f - twistEnd));
                    Vector3 unscrewEndPos = _capRestLocalPos + Vector3.forward * capUnscrewPullOutMeters;
                    Quaternion unscrewEndRot = _capRestLocalRot * Quaternion.AngleAxis(capTwistDegrees, Vector3.forward);
                    Vector3 restPos = _capRestLocalPos + capRestOffsetLocal;
                    Quaternion restRot = _capRestLocalRot * Quaternion.Euler(capRestEulerLocal);

                    capTransform.localPosition = Vector3.Lerp(unscrewEndPos, restPos, v);
                    capTransform.localRotation = Quaternion.Slerp(unscrewEndRot, restRot, v);
                }
            }
        }

        private void PlayOneShot(AudioClip clip, float volume)
        {
            if (clip == null)
            {
                return;
            }

            EnsureAudioSource();
            _audioSource.pitch = Random.Range(0.96f, 1.05f);
            _audioSource.PlayOneShot(clip, volume);
        }
    }
}
