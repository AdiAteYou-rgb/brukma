using UnityEngine;

namespace RoadTrip.Vehicle
{
    public enum FuelMixState
    {
        Empty,
        Optimal,
        TooLeanOil,
        TooRichOil,
        WrongFuel
    }

    /// <summary>
    /// Simulates fuel consumption, 2-stroke gas + oil mixture quality, wrong-fuel penalties,
    /// and oil-rich blue-white exhaust smoke for a ModularVehicle.
    /// </summary>
    [RequireComponent(typeof(FluidContainer))]
    public sealed class VehicleFuelSystem : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private FluidContainer fuelTank;
        [SerializeField] private FuelCapController fuelCap;
        [SerializeField] private ParticleSystem exhaustSmokeParticles;

        [Header("Consumption Tuning")]
        [SerializeField, Min(0.1f)] private float consumptionScale = 1.0f;

        private ModularVehicle _vehicle;

        public FluidContainer FuelTank => fuelTank;
        public FuelCapController FuelCap => fuelCap;
        public FuelMixState CurrentMixState { get; private set; } = FuelMixState.Optimal;
        public float CurrentPowerMultiplier { get; private set; } = 1f;
        public float CurrentSmokeIntensity { get; private set; }
        public float CurrentSputterIntensity { get; private set; }
        public string LastFuelWarning { get; private set; } = string.Empty;

        public float FillNormalized => fuelTank != null ? fuelTank.FillNormalized : 0f;
        public float TotalLiters => fuelTank != null ? fuelTank.TotalLiters : 0f;
        public float CapacityLiters => fuelTank != null ? fuelTank.CapacityLiters : 0f;
        public float TwoStrokeOilPercent => fuelTank != null ? fuelTank.GetPercent(FluidType.TwoStrokeOil) : 0f;
        public float GasolinePercent => fuelTank != null ? fuelTank.GetPercent(FluidType.Gasoline) : 0f;
        public float DieselPercent => fuelTank != null ? fuelTank.GetPercent(FluidType.Diesel) : 0f;

        private void Awake()
        {
            _vehicle = GetComponent<ModularVehicle>();
            if (fuelTank == null)
            {
                fuelTank = GetComponent<FluidContainer>();
            }

            if (fuelCap == null)
            {
                fuelCap = GetComponentInChildren<FuelCapController>(true);
            }

            if (fuelTank != null)
            {
                fuelTank.ContentsChanged += HandleContentsChanged;
            }

            RefreshEvaluation();
        }

        private void OnDestroy()
        {
            if (fuelTank != null)
            {
                fuelTank.ContentsChanged -= HandleContentsChanged;
            }
        }

        public void Configure(FluidContainer tank, FuelCapController cap, ParticleSystem exhaustSmoke = null)
        {
            fuelTank = tank;
            fuelCap = cap;
            exhaustSmokeParticles = exhaustSmoke;
            RefreshEvaluation();
        }

        private void HandleContentsChanged(FluidContainer _)
        {
            RefreshEvaluation();
        }

        private void RefreshEvaluation()
        {
            EngineSpecConfig spec = (_vehicle != null && _vehicle.Drivetrain != null) ? _vehicle.Drivetrain.Spec : null;
            EngineFuelType req = spec != null ? spec.FuelType : EngineFuelType.TwoStrokeMix;
            EvaluateMixture(req, out _, out float powerMult, out float smoke, out float sputter, out string warning);
            CurrentPowerMultiplier = powerMult;
            CurrentSmokeIntensity = smoke;
            CurrentSputterIntensity = sputter;
            LastFuelWarning = warning;
        }

        public FuelMixState EvaluateMixture(
            EngineFuelType requiredFuel,
            out bool canRun,
            out float powerMult,
            out float smoke,
            out float sputter,
            out string warning)
        {
            canRun = false;
            powerMult = 0f;
            smoke = 0f;
            sputter = 0f;
            warning = string.Empty;

            if (fuelTank == null || fuelTank.TotalLiters <= 0.005f)
            {
                warning = "Out of fuel!";
                CurrentMixState = FuelMixState.Empty;
                return CurrentMixState;
            }

            float gas = fuelTank.GetFraction(FluidType.Gasoline);
            float diesel = fuelTank.GetFraction(FluidType.Diesel);
            float oil = fuelTank.GetFraction(FluidType.TwoStrokeOil);
            float water = fuelTank.GetFraction(FluidType.Water);

            if (water > 0.25f)
            {
                warning = "Water contaminated fuel!";
                CurrentMixState = FuelMixState.WrongFuel;
                return CurrentMixState;
            }

            if (requiredFuel == EngineFuelType.TwoStrokeMix)
            {
                if (diesel > 0.20f || gas < 0.60f)
                {
                    warning = "Wrong fuel! 2-Stroke needs Gas + 2-4% 2T Oil";
                    CurrentMixState = FuelMixState.WrongFuel;
                    return CurrentMixState;
                }

                if (oil > 0.25f)
                {
                    warning = "Too much 2T oil! Cannot ignite";
                    CurrentMixState = FuelMixState.WrongFuel;
                    return CurrentMixState;
                }

                if (oil < 0.015f)
                {
                    canRun = true;
                    powerMult = Mathf.Lerp(0.58f, 0.88f, oil / 0.015f);
                    smoke = 0.45f;
                    sputter = 0.35f;
                    warning = "LOW 2T OIL! Mix 2-4% 2T Oil into Gas";
                    CurrentMixState = FuelMixState.TooLeanOil;
                    return CurrentMixState;
                }

                if (oil <= 0.055f)
                {
                    canRun = true;
                    powerMult = 1.0f;
                    smoke = 0.22f;
                    sputter = 0f;
                    CurrentMixState = FuelMixState.Optimal;
                    return CurrentMixState;
                }

                canRun = true;
                float richT = Mathf.Clamp01((oil - 0.055f) / 0.195f);
                powerMult = Mathf.Lerp(0.88f, 0.48f, richT);
                smoke = Mathf.Lerp(0.60f, 1.0f, richT);
                sputter = 0.25f;
                warning = "RICH 2T OIL! Heavy smoke / fouled plugs";
                CurrentMixState = FuelMixState.TooRichOil;
                return CurrentMixState;
            }

            if (requiredFuel == EngineFuelType.Gasoline)
            {
                if (gas >= 0.80f && diesel < 0.15f)
                {
                    canRun = true;
                    powerMult = Mathf.Lerp(1.0f, 0.86f, Mathf.Clamp01(oil * 4f));
                    smoke = Mathf.Clamp01(0.06f + oil * 3.0f);
                    CurrentMixState = oil > 0.08f ? FuelMixState.TooRichOil : FuelMixState.Optimal;
                    if (oil > 0.08f) warning = "Too much 2T oil in 4-stroke!";
                    return CurrentMixState;
                }

                warning = "Wrong fuel! Engine requires Gasoline";
                CurrentMixState = FuelMixState.WrongFuel;
                return CurrentMixState;
            }

            // Diesel
            if (diesel >= 0.80f && gas < 0.15f)
            {
                canRun = true;
                powerMult = 1.0f;
                smoke = 0.25f;
                CurrentMixState = FuelMixState.Optimal;
                return CurrentMixState;
            }

            warning = "Wrong fuel! Engine requires Diesel";
            CurrentMixState = FuelMixState.WrongFuel;
            return CurrentMixState;
        }

        public bool CanStartEngine(EngineSpecConfig spec, out string failReason)
        {
            if (spec == null)
            {
                failReason = "No engine installed!";
                return false;
            }

            EvaluateMixture(spec.FuelType, out bool canRun, out float powerMult, out float smoke, out float sputter, out string warning);
            CurrentPowerMultiplier = powerMult;
            CurrentSmokeIntensity = smoke;
            CurrentSputterIntensity = sputter;
            LastFuelWarning = warning;
            failReason = canRun ? string.Empty : (string.IsNullOrEmpty(warning) ? "Cannot start engine!" : warning);
            return canRun;
        }

        public void StepFuelConsumption(
            EngineSpecConfig spec,
            bool isRunning,
            float rpm,
            float throttle,
            float fixedDt,
            out bool shouldStall,
            out string stallReason)
        {
            shouldStall = false;
            stallReason = string.Empty;

            if (spec == null)
            {
                CurrentPowerMultiplier = 0f;
                CurrentSmokeIntensity = 0f;
                CurrentSputterIntensity = 0f;
                UpdateExhaustSmoke(false, 0f, 0f);
                return;
            }

            EvaluateMixture(spec.FuelType, out bool canRun, out float powerMult, out float smoke, out float sputter, out string warning);
            CurrentPowerMultiplier = powerMult;
            CurrentSmokeIntensity = smoke;
            CurrentSputterIntensity = sputter;
            LastFuelWarning = warning;

            if (!isRunning)
            {
                UpdateExhaustSmoke(false, 0f, 0f);
                return;
            }

            if (!canRun)
            {
                shouldStall = true;
                stallReason = string.IsNullOrEmpty(warning) ? "Fuel problem!" : warning;
                UpdateExhaustSmoke(false, 0f, 0f);
                return;
            }

            float rpmNorm = Mathf.Clamp01(rpm / Mathf.Max(500f, spec.RedlineRpm));
            float loadFactor = Mathf.Lerp(0.14f, 1.75f, 0.35f * rpmNorm + 0.65f * Mathf.Clamp01(throttle));
            float litersPerSec = (spec.FuelConsumptionLPer100Km / 3600f) * loadFactor * consumptionScale;
            fuelTank.ConsumeLiters(litersPerSec * fixedDt);

            if (fuelTank.TotalLiters <= 0.005f)
            {
                CurrentMixState = FuelMixState.Empty;
                LastFuelWarning = "Out of fuel!";
                shouldStall = true;
                stallReason = "Out of fuel!";
            }

            UpdateExhaustSmoke(true, smoke, throttle);
        }

        private void UpdateExhaustSmoke(bool running, float smokeIntensity, float throttle)
        {
            if (exhaustSmokeParticles == null)
            {
                return;
            }

            var emission = exhaustSmokeParticles.emission;
            if (!running)
            {
                emission.rateOverTime = 0f;
                return;
            }

            float rate = Mathf.Lerp(3f, 38f, Mathf.Clamp01(smokeIntensity * (0.55f + 0.65f * throttle)));
            emission.rateOverTime = rate;

            var main = exhaustSmokeParticles.main;
            // Iconic pale blue-grey 2-stroke smoke when oil-rich!
            main.startColor = smokeIntensity > 0.5f
                ? new Color(0.68f, 0.78f, 0.88f, 0.55f)
                : new Color(0.76f, 0.77f, 0.79f, 0.30f);
        }

        // Scriptable helpers for PlayMode verification.
        public void SetTankFluids(float gasL, float dieselL, float oil2TL, float waterL = 0f)
        {
            if (fuelTank != null)
            {
                fuelTank.SetFluids(gasL, dieselL, oil2TL, waterL);
                RefreshEvaluation();
            }
        }

        public void DrainTank()
        {
            if (fuelTank != null)
            {
                fuelTank.ClearAll();
                RefreshEvaluation();
            }
        }

        public void SetFuelCapOpen(bool open)
        {
            fuelCap?.SetCapOpen(open);
        }
    }
}
