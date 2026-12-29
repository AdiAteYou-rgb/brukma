using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Animates the 1972 Wartburg 353 interior mechanical controls:
    /// - Floor-hinged organ-style throttle pedal
    /// - Top-hung firewall brake & clutch pedals (auto-clutch during gear changes & launch slip)
    /// - Tunnel-mounted handbrake lever
    /// - 3-stage H-pattern column-mounted gear shifter (Lenkradschaltung: N, 1, 2, 3, 4, R)
    /// Exposes shift-knob grip pose so PlayerHandsController reaches onto the lever while shifting.
    /// </summary>
    public sealed class VehicleCockpitAnimator : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private ModularVehicle vehicle;
        [SerializeField] private Transform throttlePedalPivot;
        [SerializeField] private Transform brakePedalPivot;
        [SerializeField] private Transform clutchPedalPivot;
        [SerializeField] private Transform gearShifterPivot;
        [SerializeField] private Transform shiftKnobGripAnchor;
        [SerializeField] private Transform handbrakePivot;

        [Header("Pedal Throw Tuning (Degrees)")]
        [SerializeField] private float throttleMaxDeg = 24f;
        [SerializeField] private float brakeMaxDeg = 22f;
        [SerializeField] private float clutchMaxDeg = 24f;
        [SerializeField] private float pedalResponseSpeed = 14f;

        [Header("Handbrake Tuning (Degrees)")]
        [SerializeField] private float handbrakePulledDeg = -32f;
        [SerializeField] private float handbrakeSpeed = 12f;

        [Header("Column / Floor Shifter Tuning")]
        [SerializeField] private bool isFloorShifter;
        [SerializeField] private float shiftDurationSeconds = 0.30f;
        [SerializeField] private float handHoldTailSeconds = 0.14f;

        private Quaternion _throttleRestRot = Quaternion.identity;
        private Quaternion _brakeRestRot = Quaternion.identity;
        private Quaternion _clutchRestRot = Quaternion.identity;
        private Quaternion _shifterRestRot = Quaternion.identity;
        private Quaternion _handbrakeRestRot = Quaternion.identity;

        private bool _subscribed;
        private bool _isShifting;
        private float _shiftElapsed;
        private float _handHoldTimer;
        private float _prevGateDeg;
        private float _prevEngageDeg;
        private float _targetGateDeg;
        private float _targetEngageDeg;

        // Read-only telemetry for PlayMode verification and diagnostics.
        public float ThrottlePedalAngleDeg { get; private set; }
        public float BrakePedalAngleDeg { get; private set; }
        public float ClutchPedalAngleDeg { get; private set; }
        public float GearShifterGateDeg { get; private set; }
        public float GearShifterEngageDeg { get; private set; }
        public float HandbrakeAngleDeg { get; private set; }
        public bool IsShiftingGears => _isShifting;

        public void Configure(
            ModularVehicle targetVehicle,
            Transform throttlePivot,
            Transform brakePivot,
            Transform clutchPivot,
            Transform shifterPivot,
            Transform knobGrip,
            Transform handbrakeLeverPivot,
            bool floorShifter = false)
        {
            vehicle = targetVehicle;
            throttlePedalPivot = throttlePivot;
            brakePedalPivot = brakePivot;
            clutchPedalPivot = clutchPivot;
            gearShifterPivot = shifterPivot;
            shiftKnobGripAnchor = knobGrip;
            handbrakePivot = handbrakeLeverPivot;
            isFloorShifter = floorShifter;
            CacheRestRotations();
        }

        private void Awake()
        {
            if (vehicle == null)
            {
                vehicle = GetComponent<ModularVehicle>();
            }

            CacheRestRotations();
        }

        private void OnEnable()
        {
            SubscribeDrivetrain();
        }

        private void Start()
        {
            SubscribeDrivetrain();
            if (vehicle != null && vehicle.Drivetrain != null)
            {
                GetColumnGearAngles(vehicle.Drivetrain.CurrentGear, out _targetGateDeg, out _targetEngageDeg);
                GearShifterGateDeg = _targetGateDeg;
                GearShifterEngageDeg = _targetEngageDeg;
                _prevGateDeg = _targetGateDeg;
                _prevEngageDeg = _targetEngageDeg;
                ApplyShifterTransform();
            }
        }

        private void OnDisable()
        {
            UnsubscribeDrivetrain();
        }

        private void CacheRestRotations()
        {
            if (throttlePedalPivot != null) _throttleRestRot = throttlePedalPivot.localRotation;
            if (brakePedalPivot != null) _brakeRestRot = brakePedalPivot.localRotation;
            if (clutchPedalPivot != null) _clutchRestRot = clutchPedalPivot.localRotation;
            if (gearShifterPivot != null) _shifterRestRot = gearShifterPivot.localRotation;
            if (handbrakePivot != null) _handbrakeRestRot = handbrakePivot.localRotation;
        }

        private void SubscribeDrivetrain()
        {
            if (_subscribed || vehicle == null || vehicle.Drivetrain == null)
            {
                return;
            }

            vehicle.Drivetrain.GearChanged += HandleGearChanged;
            _subscribed = true;
        }

        private void UnsubscribeDrivetrain()
        {
            if (!_subscribed || vehicle == null || vehicle.Drivetrain == null)
            {
                return;
            }

            vehicle.Drivetrain.GearChanged -= HandleGearChanged;
            _subscribed = false;
        }

        private void HandleGearChanged(int prevGear, int nextGear)
        {
            // Continue smoothly from the current animated lever angle if interrupted mid-shift.
            _prevGateDeg = GearShifterGateDeg;
            _prevEngageDeg = GearShifterEngageDeg;
            GetColumnGearAngles(nextGear, out _targetGateDeg, out _targetEngageDeg);
            _shiftElapsed = 0f;
            _isShifting = true;
            _handHoldTimer = shiftDurationSeconds + handHoldTailSeconds;
        }

        /// <summary>
        /// Authentic 1972 Wartburg 353 Lenkradschaltung H-pattern column angles.
        /// Gate = up/down selection around local Z; Engage = fore/aft throw around local Y.
        /// </summary>
        public static void GetColumnGearAngles(int gear, out float gateSelectDeg, out float engageDeg)
        {
            switch (gear)
            {
                case -1: // Reverse
                    gateSelectDeg = 22f;
                    engageDeg = 21f;
                    break;
                case 1:
                    gateSelectDeg = 14f;
                    engageDeg = 17f;
                    break;
                case 2:
                    gateSelectDeg = 14f;
                    engageDeg = -17f;
                    break;
                case 3:
                    gateSelectDeg = -14f;
                    engageDeg = 17f;
                    break;
                case 4:
                    gateSelectDeg = -14f;
                    engageDeg = -17f;
                    break;
                default: // Neutral
                    gateSelectDeg = 0f;
                    engageDeg = 0f;
                    break;
            }
        }

        private void Update()
        {
            if (vehicle == null)
            {
                return;
            }

            float dt = Mathf.Max(0.0001f, Time.deltaTime);

            // 1. Throttle & Brake pedals
            float targetThrottleDeg = Mathf.Clamp01(vehicle.CurrentThrottle) * throttleMaxDeg;
            float targetBrakeDeg = Mathf.Clamp01(vehicle.CurrentBrake) * brakeMaxDeg;

            // 2. Handbrake lever
            float targetHandbrakeDeg = vehicle.IsHandbrakeHeld ? handbrakePulledDeg : 0f;

            // 3. 3-Stage Column Shifter Animation (disengage -> cross gate -> slot next gear)
            float shiftClutchFactor = 0f;
            if (_isShifting)
            {
                _shiftElapsed += dt;
                float u = Mathf.Clamp01(_shiftElapsed / Mathf.Max(0.08f, shiftDurationSeconds));

                if (u < 0.33f)
                {
                    float s = Mathf.SmoothStep(0f, 1f, u / 0.33f);
                    GearShifterGateDeg = _prevGateDeg;
                    GearShifterEngageDeg = Mathf.Lerp(_prevEngageDeg, 0f, s);
                    shiftClutchFactor = Mathf.SmoothStep(0f, 1f, u / 0.25f);
                }
                else if (u < 0.66f)
                {
                    float s = Mathf.SmoothStep(0f, 1f, (u - 0.33f) / 0.33f);
                    GearShifterGateDeg = Mathf.Lerp(_prevGateDeg, _targetGateDeg, s);
                    GearShifterEngageDeg = 0f;
                    shiftClutchFactor = 1f;
                }
                else
                {
                    float s = Mathf.SmoothStep(0f, 1f, (u - 0.66f) / 0.34f);
                    GearShifterGateDeg = _targetGateDeg;
                    GearShifterEngageDeg = Mathf.Lerp(0f, _targetEngageDeg, s);
                    shiftClutchFactor = 1f - Mathf.SmoothStep(0f, 1f, (u - 0.72f) / 0.28f);
                }

                if (u >= 1f)
                {
                    GearShifterGateDeg = _targetGateDeg;
                    GearShifterEngageDeg = _targetEngageDeg;
                    _isShifting = false;
                }
            }
            else if (vehicle.Drivetrain != null)
            {
                GetColumnGearAngles(vehicle.Drivetrain.CurrentGear, out float expectedGate, out float expectedEngage);
                if (Mathf.Abs(expectedGate - _targetGateDeg) > 0.1f || Mathf.Abs(expectedEngage - _targetEngageDeg) > 0.1f)
                {
                    HandleGearChanged(0, vehicle.Drivetrain.CurrentGear);
                }
            }

            if (_handHoldTimer > 0f)
            {
                _handHoldTimer = Mathf.Max(0f, _handHoldTimer - dt);
            }

            // 4. Clutch pedal (auto-depresses during shifts + slight slip on low-speed launch)
            float launchSlip = 0f;
            if (vehicle.IsEngineRunning && vehicle.CurrentGear != 0 && Mathf.Abs(vehicle.SpeedKmh) < 6f && vehicle.CurrentThrottle > 0.12f)
            {
                launchSlip = (1f - Mathf.Clamp01(Mathf.Abs(vehicle.SpeedKmh) / 6f)) * 0.42f;
            }
            float targetClutchDeg = Mathf.Clamp01(Mathf.Max(shiftClutchFactor, launchSlip)) * clutchMaxDeg;

            float pedalLerp = 1f - Mathf.Exp(-pedalResponseSpeed * dt);
            float hbLerp = 1f - Mathf.Exp(-handbrakeSpeed * dt);

            ThrottlePedalAngleDeg = Mathf.Lerp(ThrottlePedalAngleDeg, targetThrottleDeg, pedalLerp);
            BrakePedalAngleDeg = Mathf.Lerp(BrakePedalAngleDeg, targetBrakeDeg, pedalLerp);
            ClutchPedalAngleDeg = Mathf.Lerp(ClutchPedalAngleDeg, targetClutchDeg, pedalLerp * 1.4f);
            HandbrakeAngleDeg = Mathf.Lerp(HandbrakeAngleDeg, targetHandbrakeDeg, hbLerp);

            // Apply rotations:
            // Gas pedal is floor-hinged (+Y blade) -> +X tilts forward toward firewall (+Z).
            if (throttlePedalPivot != null)
            {
                throttlePedalPivot.localRotation = _throttleRestRot * Quaternion.AngleAxis(ThrottlePedalAngleDeg, Vector3.right);
            }

            // Brake & Clutch are top-hung (-Y arms) -> -X tilts forward toward firewall (+Z).
            if (brakePedalPivot != null)
            {
                brakePedalPivot.localRotation = _brakeRestRot * Quaternion.AngleAxis(-BrakePedalAngleDeg, Vector3.right);
            }

            if (clutchPedalPivot != null)
            {
                clutchPedalPivot.localRotation = _clutchRestRot * Quaternion.AngleAxis(-ClutchPedalAngleDeg, Vector3.right);
            }

            // Handbrake lever extends forward-up (+Z/+Y) -> -X lifts tip upward.
            if (handbrakePivot != null)
            {
                handbrakePivot.localRotation = _handbrakeRestRot * Quaternion.AngleAxis(HandbrakeAngleDeg, Vector3.right);
            }

            ApplyShifterTransform();
        }

        private void ApplyShifterTransform()
        {
            if (gearShifterPivot == null)
            {
                return;
            }

            if (isFloorShifter)
            {
                gearShifterPivot.localRotation =
                    _shifterRestRot *
                    Quaternion.AngleAxis(GearShifterGateDeg, Vector3.forward) *
                    Quaternion.AngleAxis(GearShifterEngageDeg, Vector3.right);
            }
            else
            {
                gearShifterPivot.localRotation =
                    _shifterRestRot *
                    Quaternion.AngleAxis(GearShifterGateDeg, Vector3.forward) *
                    Quaternion.AngleAxis(GearShifterEngageDeg, Vector3.up);
            }
        }

        public bool TryGetShiftKnobGripPose(out Vector3 worldPos, out Vector3 worldForward, out Vector3 worldUp)
        {
            if ((_isShifting || _handHoldTimer > 0f) && shiftKnobGripAnchor != null)
            {
                worldPos = shiftKnobGripAnchor.position;
                worldForward = shiftKnobGripAnchor.forward;
                worldUp = shiftKnobGripAnchor.up;
                return true;
            }

            worldPos = Vector3.zero;
            worldForward = Vector3.forward;
            worldUp = Vector3.up;
            return false;
        }
    }
}
