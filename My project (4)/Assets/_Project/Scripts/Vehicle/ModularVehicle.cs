using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Root vehicle simulation controller using a single compound Rigidbody + custom
    /// SphereCast wheel modules, anti-roll bars, aero drag, and drivetrain simulation.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class ModularVehicle : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private VehiclePhysicsConfig physicsConfig;
        [SerializeField] private DrivetrainController drivetrain = new DrivetrainController();
        [SerializeField] private WheelSuspensionModule[] wheels = new WheelSuspensionModule[0];

        [Header("Anchors")]
        [SerializeField] private Transform driverSeatAnchor;
        [SerializeField] private Transform exitDoorAnchor;
        [SerializeField] private Transform chaseCameraPivot;

        private Rigidbody _rb;
        private float _throttleInput;
        private float _brakeInput;
        private float _steerInput;
        private bool _handbrakeInput;
        private float _smoothedSteerAngleDeg;

        public VehiclePhysicsConfig PhysicsConfig => physicsConfig;
        public DrivetrainController Drivetrain => drivetrain;
        public WheelSuspensionModule[] Wheels => wheels;
        public Transform DriverSeatAnchor => driverSeatAnchor;
        public Transform ExitDoorAnchor => exitDoorAnchor;
        public Transform ChaseCameraPivot => chaseCameraPivot;
        public Rigidbody Body => _rb;

        // Read-only telemetry for HUD and automated PlayMode verification.
        public float SpeedMs { get; private set; }
        public float SpeedKmh => SpeedMs * 3.6f;
        public int GroundedWheelCount { get; private set; }
        public float CurrentRpm => drivetrain != null ? drivetrain.CurrentRpm : 0f;
        public int CurrentGear => drivetrain != null ? drivetrain.CurrentGear : 0;
        public string GearDisplay => drivetrain != null ? drivetrain.GearDisplay : "N";
        public bool IsEngineRunning => drivetrain != null && drivetrain.IsEngineRunning;
        public bool IsAutomatic => drivetrain != null && drivetrain.IsAutomatic;
        public float ChassisHeightY => transform.position.y;
        public float CurrentSteerAngleDeg => _smoothedSteerAngleDeg;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rb.linearDamping = 0.03f;
            _rb.angularDamping = 0.12f;

            drivetrain.Initialize();
            RecalculateMassProperties();
        }

        public void ConfigureReferences(
            VehiclePhysicsConfig config,
            EngineSpecConfig engineSpec,
            WheelSuspensionModule[] wheelModules,
            Transform seatAnchor,
            Transform exitAnchor,
            Transform chasePivot)
        {
            physicsConfig = config;
            drivetrain.Initialize(engineSpec);
            wheels = wheelModules;
            driverSeatAnchor = seatAnchor;
            exitDoorAnchor = exitAnchor;
            chaseCameraPivot = chasePivot;
        }

        public void RecalculateMassProperties()
        {
            if (_rb == null)
            {
                _rb = GetComponent<Rigidbody>();
            }

            if (physicsConfig != null)
            {
                _rb.mass = physicsConfig.ChassisMassKg;
                _rb.centerOfMass = physicsConfig.CenterOfMassOffset;
                _rb.ResetInertiaTensor();
            }
        }

        public void SetDriverInputs(float throttle, float brake, float steer, bool handbrake)
        {
            _throttleInput = Mathf.Clamp01(throttle);
            _brakeInput = Mathf.Clamp01(brake);
            _steerInput = Mathf.Clamp(steer, -1f, 1f);
            _handbrakeInput = handbrake;
        }

        // Scriptable test helpers used by Unity Skills play_scenario assertions.
        public void ApplyTestThrottle(float value)
        {
            SetDriverInputs(value, 0f, 0f, false);
        }

        public void ReleaseTestInputs()
        {
            SetDriverInputs(0f, 0f, 0f, false);
        }

        public void ToggleIgnition() => drivetrain.ToggleIgnition();
        public void ToggleTransmissionMode() => drivetrain.ToggleTransmissionMode();
        public void ShiftUp() => drivetrain.ShiftUp();
        public void ShiftDown() => drivetrain.ShiftDown();

        private void FixedUpdate()
        {
            if (physicsConfig == null || wheels == null || wheels.Length == 0)
            {
                return;
            }

            float dt = Time.fixedDeltaTime;
            Vector3 velocity = _rb.linearVelocity;
            float forwardSpeed = Vector3.Dot(velocity, transform.forward);
            SpeedMs = forwardSpeed;

            // Count driven wheels and compute average angular speed for RPM coupling.
            int drivenCount = 0;
            float drivenAngVelSum = 0f;
            for (int i = 0; i < wheels.Length; i++)
            {
                WheelSuspensionModule w = wheels[i];
                if (w != null && w.IsDriven)
                {
                    drivenCount++;
                    drivenAngVelSum += w.WheelAngularVelocity;
                }
            }

            float avgDrivenAngVel = drivenCount > 0 ? drivenAngVelSum / drivenCount : 0f;

            drivetrain.Step(
                _throttleInput,
                _brakeInput,
                avgDrivenAngVel,
                forwardSpeed,
                dt,
                out float totalDriveTorqueNm,
                out float serviceBrakeInput);

            float perDrivenWheelTorque = drivenCount > 0 ? totalDriveTorqueNm / drivenCount : 0f;

            // Speed-sensitive steering limit so 120 km/h highway driving stays composed.
            float speedFactor = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / 35f);
            float effectiveMaxSteer = physicsConfig.MaxSteerAngle * Mathf.Lerp(1f, physicsConfig.HighSpeedSteerFactor, speedFactor);
            float targetSteerAngle = _steerInput * effectiveMaxSteer;
            _smoothedSteerAngleDeg = Mathf.MoveTowards(
                _smoothedSteerAngleDeg,
                targetSteerAngle,
                physicsConfig.SteerResponseSpeed * physicsConfig.MaxSteerAngle * dt);

            float serviceBrakeTorque = drivetrain.Spec != null ? serviceBrakeInput * drivetrain.Spec.MaxBrakeTorquePerWheel : 0f;
            float handbrakeTorque = (_handbrakeInput && drivetrain.Spec != null) ? drivetrain.Spec.HandbrakeTorquePerWheel : 0f;

            int grounded = 0;
            for (int i = 0; i < wheels.Length; i++)
            {
                WheelSuspensionModule wheel = wheels[i];
                if (wheel == null)
                {
                    continue;
                }

                float wheelDrive = wheel.IsDriven ? perDrivenWheelTorque : 0f;
                float wheelBrake = serviceBrakeTorque + (!wheel.IsFrontAxle ? handbrakeTorque : 0f);

                wheel.StepSuspension(_rb, physicsConfig, _smoothedSteerAngleDeg, wheelDrive, wheelBrake, dt);
                if (wheel.IsGrounded)
                {
                    grounded++;
                }
            }

            GroundedWheelCount = grounded;

            ApplyAntiRollBar(isFrontAxle: true);
            ApplyAntiRollBar(isFrontAxle: false);
            ApplyAerodynamics(velocity);
        }

        private void ApplyAntiRollBar(bool isFrontAxle)
        {
            WheelSuspensionModule left = null;
            WheelSuspensionModule right = null;

            for (int i = 0; i < wheels.Length; i++)
            {
                WheelSuspensionModule w = wheels[i];
                if (w == null || w.IsFrontAxle != isFrontAxle)
                {
                    continue;
                }

                if (w.IsLeftSide)
                {
                    left = w;
                }
                else
                {
                    right = w;
                }
            }

            if (left == null || right == null)
            {
                return;
            }

            float travelL = left.IsGrounded ? left.Compression : 0f;
            float travelR = right.IsGrounded ? right.Compression : 0f;
            float antiRollForce = (travelL - travelR) * physicsConfig.AntiRollStiffness;

            if (left.IsGrounded)
            {
                _rb.AddForceAtPosition(left.transform.up * antiRollForce, left.transform.position, ForceMode.Force);
            }

            if (right.IsGrounded)
            {
                _rb.AddForceAtPosition(right.transform.up * -antiRollForce, right.transform.position, ForceMode.Force);
            }
        }

        private void ApplyAerodynamics(Vector3 velocity)
        {
            float speedSq = velocity.sqrMagnitude;
            if (speedSq < 0.01f)
            {
                return;
            }

            float speed = Mathf.Sqrt(speedSq);
            float dragMag = 0.5f * physicsConfig.AirDensity * physicsConfig.AeroDragArea * speedSq;
            _rb.AddForce((-velocity / speed) * dragMag, ForceMode.Force);

            if (physicsConfig.DownforceCoefficient > 0f && GroundedWheelCount > 0)
            {
                float downforce = physicsConfig.DownforceCoefficient * speedSq;
                _rb.AddForce(-transform.up * downforce, ForceMode.Force);
            }
        }
    }
}
