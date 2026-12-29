using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Drives physical 3D dashboard speedometer, fuel gauge, and RPM needles plus warning lamps
    /// from live ModularVehicle and VehicleFuelSystem telemetry.
    /// </summary>
    public sealed class DashboardGaugeCluster : MonoBehaviour
    {
        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");

        [Header("Data Sources")]
        [SerializeField] private ModularVehicle vehicle;
        [SerializeField] private VehicleFuelSystem fuelSystem;

        [Header("Needle Pivots (rotate around local Z)")]
        [SerializeField] private Transform speedNeedlePivot;
        [SerializeField] private Transform fuelNeedlePivot;
        [SerializeField] private Transform rpmNeedlePivot;

        [Header("Calibration")]
        [SerializeField, Min(40f)] private float maxSpeedKmh = 140f;
        [SerializeField] private float speedZeroAngleDeg = 125f;
        [SerializeField] private float speedMaxAngleDeg = -125f;
        [SerializeField] private float fuelEmptyAngleDeg = 65f;
        [SerializeField] private float fuelFullAngleDeg = -65f;
        [SerializeField] private float rpmZeroAngleDeg = 110f;
        [SerializeField] private float rpmMaxAngleDeg = -110f;
        [SerializeField, Min(1f)] private float needleSmoothSpeed = 9f;

        [Header("Warning Lamps")]
        [SerializeField] private MeshRenderer lowFuelLampRenderer;
        [SerializeField] private MeshRenderer mixWarnLampRenderer;
        [SerializeField] private MeshRenderer ignitionLampRenderer;
        [SerializeField] private MeshRenderer lowBeamLampRenderer;
        [SerializeField] private MeshRenderer highBeamLampRenderer;

        private MaterialPropertyBlock _mpb;

        public float CurrentSpeedNeedleDeg { get; private set; }
        public float CurrentFuelNeedleDeg { get; private set; }
        public float CurrentRpmNeedleDeg { get; private set; }
        public bool IsLowFuelLampOn { get; private set; }
        public bool IsFuelMixWarningOn { get; private set; }

        private void Awake()
        {
            if (vehicle == null)
            {
                vehicle = GetComponentInParent<ModularVehicle>();
            }

            if (fuelSystem == null && vehicle != null)
            {
                fuelSystem = vehicle.GetComponent<VehicleFuelSystem>();
            }

            _mpb = new MaterialPropertyBlock();
            CurrentSpeedNeedleDeg = speedZeroAngleDeg;
            CurrentFuelNeedleDeg = fuelEmptyAngleDeg;
            CurrentRpmNeedleDeg = rpmZeroAngleDeg;
        }

        public void Configure(
            ModularVehicle targetVehicle,
            VehicleFuelSystem targetFuel,
            Transform speedNeedle,
            Transform fuelNeedle,
            Transform rpmNeedle,
            float maxKmh,
            MeshRenderer lowFuelLamp,
            MeshRenderer mixWarnLamp,
            MeshRenderer ignitionLamp)
        {
            vehicle = targetVehicle;
            fuelSystem = targetFuel;
            speedNeedlePivot = speedNeedle;
            fuelNeedlePivot = fuelNeedle;
            rpmNeedlePivot = rpmNeedle;
            maxSpeedKmh = Mathf.Max(40f, maxKmh);
            lowFuelLampRenderer = lowFuelLamp;
            mixWarnLampRenderer = mixWarnLamp;
            ignitionLampRenderer = ignitionLamp;
        }

        public void ConfigureLightLamps(MeshRenderer lowBeam, MeshRenderer highBeam)
        {
            lowBeamLampRenderer = lowBeam;
            highBeamLampRenderer = highBeam;
        }

        private void LateUpdate()
        {
            if (vehicle == null)
            {
                return;
            }

            float dt = Mathf.Max(0.001f, Time.deltaTime);
            float lerpFactor = 1f - Mathf.Exp(-needleSmoothSpeed * dt);

            float speedNorm = Mathf.Clamp01(Mathf.Abs(vehicle.SpeedKmh) / Mathf.Max(1f, maxSpeedKmh));
            float targetSpeedDeg = Mathf.Lerp(speedZeroAngleDeg, speedMaxAngleDeg, speedNorm);
            CurrentSpeedNeedleDeg = Mathf.Lerp(CurrentSpeedNeedleDeg, targetSpeedDeg, lerpFactor);
            if (speedNeedlePivot != null)
            {
                speedNeedlePivot.localRotation = Quaternion.Euler(0f, 0f, CurrentSpeedNeedleDeg);
            }

            float fuelNorm = fuelSystem != null ? fuelSystem.FillNormalized : 0f;
            float targetFuelDeg = Mathf.Lerp(fuelEmptyAngleDeg, fuelFullAngleDeg, fuelNorm);
            CurrentFuelNeedleDeg = Mathf.Lerp(CurrentFuelNeedleDeg, targetFuelDeg, lerpFactor);
            if (fuelNeedlePivot != null)
            {
                fuelNeedlePivot.localRotation = Quaternion.Euler(0f, 0f, CurrentFuelNeedleDeg);
            }

            float redline = vehicle.HasEngine ? Mathf.Max(1000f, vehicle.InstalledEngineRedlineRpm) : 6000f;
            float rpmNorm = Mathf.Clamp01(vehicle.CurrentRpm / redline);
            float targetRpmDeg = Mathf.Lerp(rpmZeroAngleDeg, rpmMaxAngleDeg, rpmNorm);
            CurrentRpmNeedleDeg = Mathf.Lerp(CurrentRpmNeedleDeg, targetRpmDeg, lerpFactor);
            if (rpmNeedlePivot != null)
            {
                rpmNeedlePivot.localRotation = Quaternion.Euler(0f, 0f, CurrentRpmNeedleDeg);
            }

            IsLowFuelLampOn = fuelSystem != null && fuelSystem.FillNormalized < 0.16f;
            IsFuelMixWarningOn = fuelSystem != null && fuelSystem.CurrentMixState != FuelMixState.Optimal;
            bool ignOn = vehicle.IsEngineRunning;

            SetLamp(lowFuelLampRenderer, IsLowFuelLampOn, new Color(1.0f, 0.62f, 0.08f), new Color(0.24f, 0.16f, 0.05f));
            SetLamp(mixWarnLampRenderer, IsFuelMixWarningOn, new Color(1.0f, 0.18f, 0.10f), new Color(0.24f, 0.06f, 0.05f));
            SetLamp(ignitionLampRenderer, ignOn, new Color(0.18f, 0.92f, 0.36f), new Color(0.06f, 0.22f, 0.08f));

            HeadlightBeamMode hlMode = vehicle.HeadlightMode;
            SetLamp(lowBeamLampRenderer, hlMode == HeadlightBeamMode.Short || hlMode == HeadlightBeamMode.Long, new Color(0.22f, 0.95f, 0.36f), new Color(0.06f, 0.18f, 0.08f));
            SetLamp(highBeamLampRenderer, hlMode == HeadlightBeamMode.Long, new Color(0.24f, 0.54f, 1.0f), new Color(0.06f, 0.10f, 0.20f));
        }

        private void SetLamp(MeshRenderer r, bool on, Color onColor, Color offColor)
        {
            if (r == null)
            {
                return;
            }

            if (_mpb == null)
            {
                _mpb = new MaterialPropertyBlock();
            }

            Color col = on ? onColor : offColor;
            Color em = on ? onColor * 2.1f : Color.black;
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor(BaseColorProp, col);
            _mpb.SetColor(EmissionColorProp, em);
            r.SetPropertyBlock(_mpb);
        }
    }
}
