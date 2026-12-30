using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Authoring-time chassis, suspension, tire, transmission, and braking tuning parameters.
    /// Transmission and brakes live on the chassis so swapping engines or removing them keeps
    /// gearing and braking consistent, matching The Long Drive.
    /// </summary>
    [CreateAssetMenu(fileName = "VehiclePhysicsConfig", menuName = "RoadTrip/Vehicle/Physics Config")]
    public sealed class VehiclePhysicsConfig : ScriptableObject
    {
        [Header("Chassis Mass & Aero")]
        [SerializeField, Min(100f)] private float chassisMassKg = 720f;
        [SerializeField] private Vector3 centerOfMassOffset = new Vector3(0f, 0.28f, 0.12f);
        [SerializeField, Min(0.1f)] private float aeroDragArea = 0.95f;
        [SerializeField, Min(0.1f)] private float airDensity = 1.225f;
        [SerializeField, Min(0f)] private float downforceCoefficient = 0.15f;

        [Header("Chassis Transmission & Braking")]
        [SerializeField] private float[] gearRatios = { 3.9f, 2.35f, 1.52f, 0.92f };
        [SerializeField] private float reverseGearRatio = -3.6f;
        [SerializeField, Min(1f)] private float finalDriveRatio = 3.7f;
        [SerializeField, Range(0.5f, 1f)] private float drivetrainEfficiency = 0.88f;
        [SerializeField, Min(50f)] private float maxBrakeTorquePerWheel = 950f;
        [SerializeField, Min(50f)] private float handbrakeTorquePerWheel = 1400f;

        [Header("SphereCast Suspension")]
        [SerializeField, Min(0.05f)] private float restLength = 0.34f;
        [SerializeField, Min(0.05f)] private float maxTravel = 0.22f;
        [SerializeField, Min(0.1f)] private float wheelRadius = 0.30f;
        [SerializeField, Min(0.05f)] private float wheelWidth = 0.22f;
        [SerializeField, Min(500f)] private float springStiffness = 18600f;
        [SerializeField, Min(50f)] private float damperStiffness = 1750f;
        [SerializeField, Min(0f)] private float antiRollStiffness = 5500f;
        [SerializeField, Min(1000f)] private float maxSuspensionForce = 18000f;

        [Header("Tire Grip & Steering")]
        [SerializeField, Range(0.2f, 2.0f)] private float baseGrip = 1.05f;
        [SerializeField] private AnimationCurve lateralGripCurve = DefaultLateralGripCurve();
        [SerializeField, Range(0.5f, 1.8f)] private float frontLateralGripMult = 1.0f;
        [SerializeField, Range(0.5f, 1.8f)] private float rearLateralGripMult = 1.08f;
        [SerializeField, Range(0f, 6f)] private float yawStabilityDamping = 1.5f;
        [SerializeField, Range(0f, 0.8f)] private float counterSteerAssist = 0.28f;
        [SerializeField, Range(0.05f, 1.5f)] private float chassisAngularDamping = 0.28f;
        [SerializeField, Range(0.06f, 0.6f)] private float minCenterOfMassY = 0.14f;
        [SerializeField, Range(5f, 50f)] private float maxSteerAngle = 32f;
        [SerializeField, Range(0.15f, 1f)] private float highSpeedSteerFactor = 0.38f;
        [SerializeField, Min(1f)] private float steerResponseSpeed = 6.5f;
        [SerializeField] private LayerMask groundMask = ~0;

        public float ChassisMassKg => chassisMassKg;
        public Vector3 CenterOfMassOffset => centerOfMassOffset;
        public float AeroDragArea => aeroDragArea;
        public float AirDensity => airDensity;
        public float DownforceCoefficient => downforceCoefficient;

        public float[] GearRatios => gearRatios;
        public float ReverseGearRatio => reverseGearRatio;
        public float FinalDriveRatio => finalDriveRatio;
        public float DrivetrainEfficiency => drivetrainEfficiency;
        public float MaxBrakeTorquePerWheel => maxBrakeTorquePerWheel;
        public float HandbrakeTorquePerWheel => handbrakeTorquePerWheel;

        public float RestLength => restLength;
        public float MaxTravel => maxTravel;
        public float WheelRadius => wheelRadius;
        public float WheelWidth => wheelWidth;
        public float SpringStiffness => springStiffness;
        public float DamperStiffness => damperStiffness;
        public float AntiRollStiffness => antiRollStiffness;
        public float MaxSuspensionForce => maxSuspensionForce;

        public float BaseGrip => baseGrip;
        public AnimationCurve LateralGripCurve => lateralGripCurve;
        public float FrontLateralGripMult => frontLateralGripMult;
        public float RearLateralGripMult => rearLateralGripMult;
        public float YawStabilityDamping => yawStabilityDamping;
        public float CounterSteerAssist => counterSteerAssist;
        public float ChassisAngularDamping => chassisAngularDamping;
        public float MinCenterOfMassY => minCenterOfMassY;
        public float MaxSteerAngle => maxSteerAngle;
        public float HighSpeedSteerFactor => highSpeedSteerFactor;
        public float SteerResponseSpeed => steerResponseSpeed;
        public LayerMask GroundMask => groundMask;

        public float GetGearRatio(int gear)
        {
            if (gear == -1)
            {
                return reverseGearRatio;
            }

            if (gearRatios != null && gear >= 1 && gear <= gearRatios.Length)
            {
                return gearRatios[gear - 1];
            }

            return 0f;
        }

        public void ConfigureTransmission(float[] ratios, float reverseRatio, float finalDrive, float efficiency)
        {
            gearRatios = ratios;
            reverseGearRatio = reverseRatio;
            finalDriveRatio = Mathf.Max(1f, finalDrive);
            drivetrainEfficiency = Mathf.Clamp(efficiency, 0.5f, 1f);
        }

        public void ConfigureChassisAndSuspension(
            float massKg,
            Vector3 comOffset,
            float spring,
            float damper,
            float antiRoll,
            float maxForce,
            float restLen,
            float travel,
            float radius,
            float width)
        {
            chassisMassKg = Mathf.Max(100f, massKg);
            centerOfMassOffset = comOffset;
            springStiffness = Mathf.Max(500f, spring);
            damperStiffness = Mathf.Max(50f, damper);
            antiRollStiffness = Mathf.Max(0f, antiRoll);
            maxSuspensionForce = Mathf.Max(1000f, maxForce);
            restLength = Mathf.Max(0.05f, restLen);
            maxTravel = Mathf.Max(0.05f, travel);
            wheelRadius = Mathf.Max(0.1f, radius);
            wheelWidth = Mathf.Max(0.05f, width);
        }

        public void ConfigureBrakesAndGrip(float maxBrakePerWheel, float handbrakePerWheel, float grip, float maxSteer = 32f)
        {
            maxBrakeTorquePerWheel = Mathf.Max(50f, maxBrakePerWheel);
            handbrakeTorquePerWheel = Mathf.Max(50f, handbrakePerWheel);
            baseGrip = Mathf.Clamp(grip, 0.2f, 2.0f);
            maxSteerAngle = Mathf.Clamp(maxSteer, 5f, 50f);
        }

        public void ConfigureHandlingProfile(
            float frontLatGrip,
            float rearLatGrip,
            float yawStability,
            float counterSteer,
            float downforce,
            float aeroDrag,
            float highSpeedSteer,
            float steerResponse,
            float angDamp,
            float minComY)
        {
            frontLateralGripMult = Mathf.Clamp(frontLatGrip, 0.5f, 1.8f);
            rearLateralGripMult = Mathf.Clamp(rearLatGrip, 0.5f, 1.8f);
            yawStabilityDamping = Mathf.Clamp(yawStability, 0f, 6f);
            counterSteerAssist = Mathf.Clamp(counterSteer, 0f, 0.8f);
            downforceCoefficient = Mathf.Max(0f, downforce);
            aeroDragArea = Mathf.Max(0.1f, aeroDrag);
            highSpeedSteerFactor = Mathf.Clamp(highSpeedSteer, 0.15f, 1f);
            steerResponseSpeed = Mathf.Max(1f, steerResponse);
            chassisAngularDamping = Mathf.Clamp(angDamp, 0.05f, 1.5f);
            minCenterOfMassY = Mathf.Clamp(minComY, 0.06f, 0.6f);
        }

        public static AnimationCurve DefaultLateralGripCurve()
        {
            return new AnimationCurve(
                new Keyframe(0.0f, 0.0f, 0f, 4.8f),
                new Keyframe(0.18f, 0.86f, 1.8f, 0.7f),
                new Keyframe(0.45f, 1.00f, 0.0f, -0.18f),
                new Keyframe(1.0f, 0.88f, -0.14f, 0f)
            );
        }

        public void ResetDefaults()
        {
            lateralGripCurve = DefaultLateralGripCurve();
        }
    }
}
