using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Authoring-time chassis, suspension, and tire tuning parameters for a modular vehicle.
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
        [SerializeField, Range(5f, 50f)] private float maxSteerAngle = 32f;
        [SerializeField, Range(0.15f, 1f)] private float highSpeedSteerFactor = 0.38f;
        [SerializeField, Min(1f)] private float steerResponseSpeed = 6.5f;
        [SerializeField] private LayerMask groundMask = ~0;

        public float ChassisMassKg => chassisMassKg;
        public Vector3 CenterOfMassOffset => centerOfMassOffset;
        public float AeroDragArea => aeroDragArea;
        public float AirDensity => airDensity;
        public float DownforceCoefficient => downforceCoefficient;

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
        public float MaxSteerAngle => maxSteerAngle;
        public float HighSpeedSteerFactor => highSpeedSteerFactor;
        public float SteerResponseSpeed => steerResponseSpeed;
        public LayerMask GroundMask => groundMask;

        public static AnimationCurve DefaultLateralGripCurve()
        {
            return new AnimationCurve(
                new Keyframe(0.0f, 0.0f, 0f, 4.5f),
                new Keyframe(0.20f, 0.85f, 2.0f, 0.8f),
                new Keyframe(0.45f, 1.00f, 0.0f, -0.3f),
                new Keyframe(1.0f, 0.78f, -0.25f, 0f)
            );
        }

        public void ResetDefaults()
        {
            lateralGripCurve = DefaultLateralGripCurve();
        }
    }
}
