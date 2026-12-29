using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Modular rubber tire that mounts onto any WheelRimPart's TireSlot.
    /// Accumulates tread wear (0 = fresh, 1 = bald/blown) from distance, skidding,
    /// hard braking lockup, and rough off-road surfaces.
    /// </summary>
    public sealed class WheelTirePart : VehiclePart
    {
        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int BumpScaleProp = Shader.PropertyToID("_BumpScale");
        private static readonly int SmoothnessProp = Shader.PropertyToID("_Smoothness");

        [Header("Tire Specification")]
        [SerializeField, Min(0.15f)] private float outerRadius = 0.31f;
        [SerializeField, Min(0.08f)] private float tireWidth = 0.20f;
        [SerializeField, Range(0.5f, 1.5f)] private float baseGripMultiplier = 1.05f;
        [SerializeField, Min(0.1f)] private float wearRateMultiplier = 1.0f;
        [SerializeField, Range(0f, 1f)] private float wear01;
        [SerializeField] private MeshRenderer tireRenderer;

        private MaterialPropertyBlock _mpb;
        private Color _freshBaseColor = new Color(0.11f, 0.12f, 0.13f, 1f);
        private bool _hasBaseColor;

        public float OuterRadius => outerRadius;
        public float TireWidth => tireWidth;
        public float Wear01 => wear01;
        public float TreadPercent => Mathf.Clamp((1f - wear01) * 100f, 0f, 100f);
        public bool IsBlown => wear01 >= 0.98f;

        private void Awake()
        {
            if (tireRenderer == null)
            {
                tireRenderer = GetComponentInChildren<MeshRenderer>();
            }

            CacheBaseColor();
            ApplyWearVisuals();
        }

        public void ConfigureTire(
            string displayName,
            float massKg,
            float radius,
            float width,
            float gripMult = 1.05f,
            float wearRate = 1.0f,
            float initialWear01 = 0f,
            MeshRenderer rendererRef = null)
        {
            ConfigurePart(VehiclePartType.Tire, displayName, massKg);
            outerRadius = Mathf.Max(0.15f, radius);
            tireWidth = Mathf.Max(0.08f, width);
            baseGripMultiplier = Mathf.Clamp(gripMult, 0.5f, 1.5f);
            wearRateMultiplier = Mathf.Max(0.1f, wearRate);
            wear01 = Mathf.Clamp01(initialWear01);
            tireRenderer = rendererRef != null ? rendererRef : GetComponentInChildren<MeshRenderer>();
            CacheBaseColor();
            ApplyWearVisuals();
        }

        public float GetGripMultiplier()
        {
            if (IsBlown)
            {
                return 0.25f;
            }

            return Mathf.Lerp(baseGripMultiplier, 0.42f, Mathf.Pow(wear01, 0.85f));
        }

        public float GetRollingResistanceBonus()
        {
            if (IsBlown)
            {
                return 0.045f;
            }

            return Mathf.Lerp(0f, 0.018f, wear01 * wear01);
        }

        public void AccumulateWear(float deltaWear01)
        {
            if (deltaWear01 <= 0f || IsBlown)
            {
                return;
            }

            float prev = wear01;
            wear01 = Mathf.Clamp01(wear01 + deltaWear01 * wearRateMultiplier);
            if (Mathf.Abs(wear01 - prev) > 0.002f || (wear01 >= 0.98f && prev < 0.98f))
            {
                ApplyWearVisuals();
            }
        }

        public void SetWear(float newWear01)
        {
            wear01 = Mathf.Clamp01(newWear01);
            ApplyWearVisuals();
        }

        public string GetConditionLabel()
        {
            if (IsBlown) return "BLOWN";
            if (wear01 < 0.25f) return "Fresh";
            if (wear01 < 0.55f) return "Good";
            if (wear01 < 0.82f) return "Worn";
            return "Bald";
        }

        internal override void OnAttachedToSlot(VehiclePartSlot slot)
        {
            // When mounted on a vehicle, let SphereCast suspension support the car instead of rigid tread boxes.
            SetMountedTriggerMode(slot != null && slot.OwnerVehicle != null);
        }

        internal override void OnDetachedFromSlot(VehiclePartSlot oldSlot)
        {
            SetMountedTriggerMode(false);
        }

        public override string GetSpecsSummary()
        {
            return $"Tread: {TreadPercent:0}% ({GetConditionLabel()}) | R: {outerRadius:0.00}m | Grip: {GetGripMultiplier():0.00}x";
        }

        private void CacheBaseColor()
        {
            if (_hasBaseColor || tireRenderer == null || tireRenderer.sharedMaterial == null)
            {
                return;
            }

            if (tireRenderer.sharedMaterial.HasProperty(BaseColorProp))
            {
                _freshBaseColor = tireRenderer.sharedMaterial.GetColor(BaseColorProp);
                _hasBaseColor = true;
            }
        }

        private void ApplyWearVisuals()
        {
            if (tireRenderer == null)
            {
                return;
            }

            if (_mpb == null)
            {
                _mpb = new MaterialPropertyBlock();
            }

            CacheBaseColor();
            Color wornColor = new Color(0.27f, 0.24f, 0.20f, 1f);
            Color targetColor = Color.Lerp(_freshBaseColor, wornColor, wear01 * 0.85f);
            float targetBump = Mathf.Lerp(1.35f, 0.15f, wear01);
            float targetSmooth = Mathf.Lerp(0.14f, 0.34f, wear01);

            tireRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(BaseColorProp, targetColor);
            _mpb.SetFloat(BumpScaleProp, targetBump);
            _mpb.SetFloat(SmoothnessProp, targetSmooth);
            tireRenderer.SetPropertyBlock(_mpb);
        }
    }
}
