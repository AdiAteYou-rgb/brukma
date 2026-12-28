using System;
using UnityEngine;

namespace RoadTrip.Vehicle
{
    public enum FluidType
    {
        Gasoline = 0,
        Diesel = 1,
        TwoStrokeOil = 2,
        Water = 3
    }

    /// <summary>
    /// Fractional multi-fluid container supporting Gasoline, Diesel, 2-Stroke Oil, and Water mixing.
    /// Used on both vehicle fuel tanks and portable jerrycans / oil bottles.
    /// </summary>
    public sealed class FluidContainer : MonoBehaviour
    {
        private const int FluidCount = 4;

        [Header("Container Identity")]
        [SerializeField] private string containerDisplayName = "Fuel Container";
        [SerializeField, Min(0.1f)] private float capacityLiters = 20f;
        [SerializeField, Min(0.05f)] private float pourRateLitersPerSec = 1.6f;
        [SerializeField] private Transform pourSpoutAnchor;

        [Header("Initial Contents (Liters)")]
        [SerializeField, Min(0f)] private float initialGasolineLiters;
        [SerializeField, Min(0f)] private float initialDieselLiters;
        [SerializeField, Min(0f)] private float initialTwoStrokeOilLiters;
        [SerializeField, Min(0f)] private float initialWaterLiters;

        [Header("Physics Coupling")]
        [SerializeField] private bool updateRigidbodyMass;
        [SerializeField, Min(0.1f)] private float emptyMassKg = 2.0f;

        private readonly float[] _volumes = new float[FluidCount];
        private bool _initialized;
        private Rigidbody _rb;

        public string DisplayName => containerDisplayName;
        public float CapacityLiters => capacityLiters;
        public float PourRateLitersPerSec => pourRateLitersPerSec;
        public Vector3 PourSpoutWorldPosition => pourSpoutAnchor != null ? pourSpoutAnchor.position : transform.position + transform.up * 0.18f;

        public float TotalLiters
        {
            get
            {
                EnsureInitialized();
                float sum = 0f;
                for (int i = 0; i < FluidCount; i++)
                {
                    sum += _volumes[i];
                }
                return sum;
            }
        }

        public float RemainingCapacityLiters => Mathf.Max(0f, capacityLiters - TotalLiters);
        public float FillNormalized => capacityLiters > 0.001f ? Mathf.Clamp01(TotalLiters / capacityLiters) : 0f;

        public event Action<FluidContainer> ContentsChanged;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            EnsureInitialized();
            ApplyMassIfEnabled();
        }

        private void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            _volumes[(int)FluidType.Gasoline] = Mathf.Max(0f, initialGasolineLiters);
            _volumes[(int)FluidType.Diesel] = Mathf.Max(0f, initialDieselLiters);
            _volumes[(int)FluidType.TwoStrokeOil] = Mathf.Max(0f, initialTwoStrokeOilLiters);
            _volumes[(int)FluidType.Water] = Mathf.Max(0f, initialWaterLiters);
            ClampToCapacity();
        }

        public void Configure(
            string displayName,
            float capacityL,
            float gasL,
            float dieselL,
            float oil2TL,
            float waterL,
            float pourRateLPS = 1.6f,
            Transform spoutAnchor = null,
            bool syncRigidbodyMass = false,
            float dryMassKg = 2.0f)
        {
            containerDisplayName = displayName;
            capacityLiters = Mathf.Max(0.1f, capacityL);
            pourRateLitersPerSec = Mathf.Max(0.05f, pourRateLPS);
            pourSpoutAnchor = spoutAnchor;
            updateRigidbodyMass = syncRigidbodyMass;
            emptyMassKg = Mathf.Max(0.1f, dryMassKg);

            initialGasolineLiters = Mathf.Max(0f, gasL);
            initialDieselLiters = Mathf.Max(0f, dieselL);
            initialTwoStrokeOilLiters = Mathf.Max(0f, oil2TL);
            initialWaterLiters = Mathf.Max(0f, waterL);

            _initialized = true;
            _volumes[(int)FluidType.Gasoline] = initialGasolineLiters;
            _volumes[(int)FluidType.Diesel] = initialDieselLiters;
            _volumes[(int)FluidType.TwoStrokeOil] = initialTwoStrokeOilLiters;
            _volumes[(int)FluidType.Water] = initialWaterLiters;
            ClampToCapacity();
            ApplyMassIfEnabled();
            ContentsChanged?.Invoke(this);
        }

        public void SetFluids(float gasL, float dieselL, float oil2TL, float waterL = 0f)
        {
            _initialized = true;
            _volumes[(int)FluidType.Gasoline] = Mathf.Max(0f, gasL);
            _volumes[(int)FluidType.Diesel] = Mathf.Max(0f, dieselL);
            _volumes[(int)FluidType.TwoStrokeOil] = Mathf.Max(0f, oil2TL);
            _volumes[(int)FluidType.Water] = Mathf.Max(0f, waterL);
            ClampToCapacity();
            ApplyMassIfEnabled();
            ContentsChanged?.Invoke(this);
        }

        public void ClearAll()
        {
            _initialized = true;
            for (int i = 0; i < FluidCount; i++)
            {
                _volumes[i] = 0f;
            }
            ApplyMassIfEnabled();
            ContentsChanged?.Invoke(this);
        }

        public float GetVolume(FluidType type)
        {
            EnsureInitialized();
            return _volumes[(int)type];
        }

        public float GetFraction(FluidType type)
        {
            float total = TotalLiters;
            if (total <= 0.0001f)
            {
                return 0f;
            }
            return _volumes[(int)type] / total;
        }

        public float GetPercent(FluidType type) => GetFraction(type) * 100f;

        public float AddFluid(FluidType type, float liters)
        {
            EnsureInitialized();
            if (liters <= 0f)
            {
                return 0f;
            }

            float added = Mathf.Min(liters, RemainingCapacityLiters);
            if (added <= 0f)
            {
                return 0f;
            }

            _volumes[(int)type] += added;
            ApplyMassIfEnabled();
            ContentsChanged?.Invoke(this);
            return added;
        }

        public float ConsumeLiters(float liters)
        {
            EnsureInitialized();
            float total = TotalLiters;
            if (liters <= 0f || total <= 0f)
            {
                return 0f;
            }

            float consumed = Mathf.Min(liters, total);
            float ratio = consumed / total;
            for (int i = 0; i < FluidCount; i++)
            {
                _volumes[i] = Mathf.Max(0f, _volumes[i] * (1f - ratio));
            }

            if (TotalLiters < 0.0005f)
            {
                for (int i = 0; i < FluidCount; i++)
                {
                    _volumes[i] = 0f;
                }
            }

            ApplyMassIfEnabled();
            ContentsChanged?.Invoke(this);
            return consumed;
        }

        public float PourInto(FluidContainer target, float maxLiters)
        {
            EnsureInitialized();
            if (target == null || target == this || maxLiters <= 0f)
            {
                return 0f;
            }

            float total = TotalLiters;
            if (total <= 0.0001f)
            {
                return 0f;
            }

            float room = target.RemainingCapacityLiters;
            if (room <= 0.0001f)
            {
                return 0f;
            }

            float transfer = Mathf.Min(maxLiters, Mathf.Min(total, room));
            float ratio = transfer / total;

            target.EnsureInitialized();
            for (int i = 0; i < FluidCount; i++)
            {
                float slice = _volumes[i] * ratio;
                _volumes[i] = Mathf.Max(0f, _volumes[i] - slice);
                target._volumes[i] += slice;
            }

            target.ClampToCapacity();
            ApplyMassIfEnabled();
            target.ApplyMassIfEnabled();
            ContentsChanged?.Invoke(this);
            target.ContentsChanged?.Invoke(target);
            return transfer;
        }

        public Color GetPrimaryFluidColor()
        {
            float total = TotalLiters;
            if (total <= 0.0001f)
            {
                return new Color(0.85f, 0.72f, 0.30f, 0.85f);
            }

            Color gasCol = new Color(0.92f, 0.76f, 0.24f, 0.90f);
            Color dieselCol = new Color(0.32f, 0.52f, 0.30f, 0.90f);
            Color oilCol = new Color(0.68f, 0.32f, 0.10f, 0.95f);
            Color waterCol = new Color(0.45f, 0.72f, 0.92f, 0.82f);

            Color blended =
                gasCol * GetFraction(FluidType.Gasoline) +
                dieselCol * GetFraction(FluidType.Diesel) +
                oilCol * GetFraction(FluidType.TwoStrokeOil) +
                waterCol * GetFraction(FluidType.Water);
            blended.a = 0.88f;
            return blended;
        }

        public string FormatMixtureSummary()
        {
            float total = TotalLiters;
            if (total <= 0.005f)
            {
                return $"Empty (0.0 / {capacityLiters:0.#} L)";
            }

            string parts = "";
            AppendFluidPart(ref parts, "Gas", GetPercent(FluidType.Gasoline));
            AppendFluidPart(ref parts, "Diesel", GetPercent(FluidType.Diesel));
            AppendFluidPart(ref parts, "2T Oil", GetPercent(FluidType.TwoStrokeOil));
            AppendFluidPart(ref parts, "Water", GetPercent(FluidType.Water));
            return $"{total:0.0} / {capacityLiters:0.#} L ({parts})";
        }

        private static void AppendFluidPart(ref string buffer, string label, float percent)
        {
            if (percent < 0.4f)
            {
                return;
            }
            if (!string.IsNullOrEmpty(buffer))
            {
                buffer += ", ";
            }
            buffer += $"{percent:0.0}% {label}";
        }

        private void ClampToCapacity()
        {
            float sum = 0f;
            for (int i = 0; i < FluidCount; i++)
            {
                sum += _volumes[i];
            }

            if (sum > capacityLiters && sum > 0.0001f)
            {
                float scale = capacityLiters / sum;
                for (int i = 0; i < FluidCount; i++)
                {
                    _volumes[i] *= scale;
                }
            }
        }

        private void ApplyMassIfEnabled()
        {
            if (!updateRigidbodyMass)
            {
                return;
            }

            if (_rb == null)
            {
                _rb = GetComponent<Rigidbody>();
            }

            if (_rb != null)
            {
                // Average liquid density ~0.78 kg/L (gas ~0.74, diesel ~0.84, 2T oil ~0.88, water ~1.0).
                float fluidMass =
                    _volumes[(int)FluidType.Gasoline] * 0.74f +
                    _volumes[(int)FluidType.Diesel] * 0.84f +
                    _volumes[(int)FluidType.TwoStrokeOil] * 0.88f +
                    _volumes[(int)FluidType.Water] * 1.00f;
                _rb.mass = Mathf.Max(0.2f, emptyMassKg + fluidMass);
            }
        }
    }
}
