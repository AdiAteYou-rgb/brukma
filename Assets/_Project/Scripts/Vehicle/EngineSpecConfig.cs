using UnityEngine;

namespace RoadTrip.Vehicle
{
    public enum DriveType
    {
        FrontWheelDrive,
        RearWheelDrive,
        AllWheelDrive
    }

    public enum EngineFuelType
    {
        TwoStrokeMix,
        Gasoline,
        Diesel
    }

    public enum EngineCoolingType
    {
        AirCooled,
        WaterCooled
    }

    /// <summary>
    /// Authoring-time engine specification inspired by The Long Drive:
    /// torque curve, RPM range, shift points, cooling, fuel, oil capacity, and weight.
    /// </summary>
    [CreateAssetMenu(fileName = "EngineSpecConfig", menuName = "RoadTrip/Vehicle/Engine Spec Config")]
    public sealed class EngineSpecConfig : ScriptableObject
    {
        [Header("Engine Identity")]
        [SerializeField] private string engineName = "Trabant 601 2-Stroke Twin (0.6L)";
        [SerializeField] private DriveType driveType = DriveType.FrontWheelDrive;

        [Header("The Long Drive Specs")]
        [SerializeField] private EngineFuelType fuelType = EngineFuelType.TwoStrokeMix;
        [SerializeField] private EngineCoolingType coolingType = EngineCoolingType.AirCooled;
        [SerializeField, Min(0.05f)] private float displacementLiters = 0.6f;
        [SerializeField, Min(1f)] private float horsepowerHp = 23f;
        [SerializeField, Min(0.5f)] private float fuelConsumptionLPer100Km = 7.5f;
        [SerializeField, Min(0f)] private float oilCapacityLiters = 0f;
        [SerializeField, Min(5f)] private float engineWeightKg = 42f;

        [Header("RPM & Torque Curve")]
        [SerializeField, Min(400f)] private float idleRpm = 950f;
        [SerializeField, Min(2000f)] private float redlineRpm = 4800f;
        [SerializeField, Min(10f)] private float peakTorqueNm = 58f;
        [SerializeField] private AnimationCurve torqueCurve = DefaultTorqueCurve();

        [Header("Fallback Transmission (overridden by VehiclePhysicsConfig)")]
        [SerializeField] private float[] gearRatios = { 3.9f, 2.35f, 1.52f, 0.92f };
        [SerializeField] private float reverseGearRatio = -3.6f;
        [SerializeField, Min(1f)] private float finalDriveRatio = 3.7f;
        [SerializeField, Range(0.5f, 1f)] private float drivetrainEfficiency = 0.88f;

        [Header("Auto-Shift")]
        [SerializeField] private float upshiftRpm = 4100f;
        [SerializeField] private float downshiftRpm = 1600f;
        [SerializeField, Min(0.1f)] private float shiftCooldown = 0.45f;

        [Header("Braking")]
        [SerializeField, Min(50f)] private float maxBrakeTorquePerWheel = 950f;
        [SerializeField, Min(50f)] private float handbrakeTorquePerWheel = 1400f;
        [SerializeField, Min(0f)] private float engineBrakingTorque = 22f;

        public string EngineName => engineName;
        public DriveType DriveType => driveType;
        public EngineFuelType FuelType => fuelType;
        public EngineCoolingType CoolingType => coolingType;
        public float DisplacementLiters => displacementLiters;
        public float HorsepowerHp => horsepowerHp;
        public float FuelConsumptionLPer100Km => fuelConsumptionLPer100Km;
        public float OilCapacityLiters => oilCapacityLiters;
        public float EngineWeightKg => engineWeightKg;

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

        public string FormatSpecsLine()
        {
            string coolingLabel = coolingType == EngineCoolingType.AirCooled ? "Air-Cooled" : "Water-Cooled";
            string fuelLabel = fuelType switch
            {
                EngineFuelType.TwoStrokeMix => "2-Stroke Mix",
                EngineFuelType.Gasoline => "Gasoline",
                EngineFuelType.Diesel => "Diesel",
                _ => fuelType.ToString()
            };

            return $"{displacementLiters:0.0}L | {horsepowerHp:0} HP | {peakTorqueNm:0} Nm | {redlineRpm:0} RPM | {coolingLabel} | {fuelLabel}";
        }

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

        public void Configure(
            string displayName,
            EngineFuelType fuel,
            EngineCoolingType cooling,
            float displacementL,
            float hp,
            float torqueNm,
            float idle,
            float redline,
            float upshift,
            float downshift,
            float fuelL100Km,
            float oilL,
            float weightKg,
            float engineBrakeNm,
            AnimationCurve curve)
        {
            engineName = displayName;
            fuelType = fuel;
            coolingType = cooling;
            displacementLiters = Mathf.Max(0.05f, displacementL);
            horsepowerHp = Mathf.Max(1f, hp);
            peakTorqueNm = Mathf.Max(10f, torqueNm);
            idleRpm = Mathf.Max(400f, idle);
            redlineRpm = Mathf.Max(2000f, redline);
            upshiftRpm = Mathf.Clamp(upshift, idleRpm + 200f, redlineRpm);
            downshiftRpm = Mathf.Clamp(downshift, idleRpm, upshiftRpm - 200f);
            fuelConsumptionLPer100Km = Mathf.Max(0.5f, fuelL100Km);
            oilCapacityLiters = Mathf.Max(0f, oilL);
            engineWeightKg = Mathf.Max(5f, weightKg);
            engineBrakingTorque = Mathf.Max(0f, engineBrakeNm);
            torqueCurve = curve ?? DefaultTorqueCurve();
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
