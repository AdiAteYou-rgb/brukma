using UnityEngine;

namespace RoadTrip.Vehicle
{
    public enum DriveType
    {
        FrontWheelDrive,
        RearWheelDrive,
        AllWheelDrive
    }

    /// <summary>
    /// Authoring-time engine torque curve, gearbox ratios, and braking spec.
    /// </summary>
    [CreateAssetMenu(fileName = "EngineSpecConfig", menuName = "RoadTrip/Vehicle/Engine Spec Config")]
    public sealed class EngineSpecConfig : ScriptableObject
    {
        [Header("Engine Identity")]
        [SerializeField] private string engineName = "Volks-601 2-Stroke 600cc";
        [SerializeField] private DriveType driveType = DriveType.FrontWheelDrive;

        [Header("RPM & Torque Curve")]
        [SerializeField, Min(400f)] private float idleRpm = 950f;
        [SerializeField, Min(2000f)] private float redlineRpm = 5500f;
        [SerializeField, Min(10f)] private float peakTorqueNm = 76f;
        [SerializeField] private AnimationCurve torqueCurve = DefaultTorqueCurve();

        [Header("Transmission")]
        [SerializeField] private float[] gearRatios = { 3.9f, 2.35f, 1.52f, 1.05f };
        [SerializeField] private float reverseGearRatio = -3.6f;
        [SerializeField, Min(1f)] private float finalDriveRatio = 4.1f;
        [SerializeField, Range(0.5f, 1f)] private float drivetrainEfficiency = 0.88f;

        [Header("Auto-Shift")]
        [SerializeField] private float upshiftRpm = 4400f;
        [SerializeField] private float downshiftRpm = 1700f;
        [SerializeField, Min(0.1f)] private float shiftCooldown = 0.45f;

        [Header("Braking")]
        [SerializeField, Min(50f)] private float maxBrakeTorquePerWheel = 950f;
        [SerializeField, Min(50f)] private float handbrakeTorquePerWheel = 1400f;
        [SerializeField, Min(0f)] private float engineBrakingTorque = 24f;

        public string EngineName => engineName;
        public DriveType DriveType => driveType;
        public float IdleRpm => idleRpm;
        public float RedlineRpm => redlineRpm;
        public float PeakTorqueNm => peakTorqueNm;
        public AnimationCurve TorqueCurve => torqueCurve;
        public float[] GearRatios => gearRatios;
        public float ReverseGearRatio => reverseGearRatio;
        public float FinalDriveRatio => finalDriveRatio;
        public float DrivetrainEfficiency => drivetrainEfficiency;
        public float UpshiftRpm => upshiftRpm;
        public float DownshiftRpm => downshiftRpm;
        public float ShiftCooldown => shiftCooldown;
        public float MaxBrakeTorquePerWheel => maxBrakeTorquePerWheel;
        public float HandbrakeTorquePerWheel => handbrakeTorquePerWheel;
        public float EngineBrakingTorque => engineBrakingTorque;

        public static AnimationCurve DefaultTorqueCurve()
        {
            return new AnimationCurve(
                new Keyframe(0.0f, 0.35f, 0f, 1.2f),
                new Keyframe(0.25f, 0.72f, 1.1f, 0.8f),
                new Keyframe(0.55f, 1.00f, 0.1f, -0.15f),
                new Keyframe(0.85f, 0.86f, -0.5f, -0.9f),
                new Keyframe(1.0f, 0.58f, -1.3f, 0f)
            );
        }

        public float GetGearRatio(int gear)
        {
            if (gear == -1)
            {
                return reverseGearRatio;
            }

            if (gear >= 1 && gear <= gearRatios.Length)
            {
                return gearRatios[gear - 1];
            }

            return 0f;
        }

        public void ResetDefaults()
        {
            torqueCurve = DefaultTorqueCurve();
        }
    }
}
