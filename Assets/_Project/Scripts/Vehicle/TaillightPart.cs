using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Replaceable rear taillight assembly mountable on any vehicle's TaillightSlot_L/R.
    /// Glows at running intensity when lights are on, brightens on braking, and supports
    /// per-car brightness profiles &amp; standalone toggling when loose/held.
    /// </summary>
    public sealed class TaillightPart : VehiclePart
    {
        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");

        [Header("Taillight Components")]
        [SerializeField] private Light tailLight;
        [SerializeField] private MeshRenderer lensRenderer;
        [SerializeField] private bool isLit;
        [SerializeField] private bool isBraking;

        [Header("Brightness Profile")]
        [SerializeField] private string brightnessRating = "Standard";
        [SerializeField] private float normalIntensity = 1.6f;
        [SerializeField] private float brakeIntensity = 4.2f;
        [SerializeField] private float lightRange = 6.5f;
        [SerializeField] private Color lensColor = new Color(0.92f, 0.10f, 0.06f);
        [SerializeField] private float normalEmission = 1.6f;
        [SerializeField] private float brakeEmission = 4.5f;

        private MaterialPropertyBlock _mpb;
        private bool _standaloneLit;

        public bool IsLit => isLit;
        public bool IsBraking => isBraking;
        public string BrightnessRating => brightnessRating;
        public float NormalIntensity => normalIntensity;
        public float BrakeIntensity => brakeIntensity;

        private void Awake()
        {
            if (tailLight == null)
            {
                tailLight = GetComponentInChildren<Light>(true);
            }

            ApplyTailState(isLit, isBraking);
        }

        public void ConfigureTaillightProfile(
            string displayName,
            float massKg,
            Light lightRef,
            MeshRenderer lensRef,
            string rating,
            float normalInt,
            float brakeInt,
            float range,
            Color col,
            float normalEm,
            float brakeEm)
        {
            ConfigurePart(VehiclePartType.Taillight, displayName, massKg);
            tailLight = lightRef;
            lensRenderer = lensRef;
            brightnessRating = string.IsNullOrEmpty(rating) ? "Standard" : rating;
            normalIntensity = normalInt;
            brakeIntensity = brakeInt;
            lightRange = range;
            lensColor = col;
            normalEmission = normalEm;
            brakeEmission = brakeEm;
            ApplyTailState(isLit, isBraking);
        }

        public void ApplyTailState(bool lightsOn, bool braking)
        {
            isLit = lightsOn;
            isBraking = braking;

            bool active = lightsOn || braking;
            if (tailLight != null)
            {
                tailLight.enabled = active;
                tailLight.type = LightType.Point;
                tailLight.color = lensColor;
                tailLight.range = braking ? lightRange * 1.35f : lightRange;
                tailLight.intensity = braking ? brakeIntensity : (lightsOn ? normalIntensity : 0f);
            }

            if (lensRenderer != null)
            {
                if (_mpb == null)
                {
                    _mpb = new MaterialPropertyBlock();
                }

                float em = braking ? brakeEmission : (lightsOn ? normalEmission : 0f);
                lensRenderer.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorProp, active ? lensColor : lensColor * 0.65f);
                _mpb.SetColor(EmissionColorProp, lensColor * em);
                lensRenderer.SetPropertyBlock(_mpb);
            }
        }

        public void ToggleStandalone()
        {
            if (IsMounted && CurrentSlot != null && CurrentSlot.OwnerVehicle != null &&
                CurrentSlot.OwnerVehicle.LightingController != null)
            {
                CurrentSlot.OwnerVehicle.LightingController.CycleHeadlights();
                return;
            }

            _standaloneLit = !_standaloneLit;
            ApplyTailState(_standaloneLit, false);
        }

        public override string GetSpecsSummary()
        {
            string state = isBraking ? "BRAKE" : (isLit ? "ON" : "OFF");
            return $"{brightnessRating} | Run {normalIntensity:0.0} / Brake {brakeIntensity:0.0} ({state}) | {MassKg:0.0} kg";
        }

        internal override void OnAttachedToSlot(VehiclePartSlot slot)
        {
            if (slot != null && slot.OwnerVehicle != null && slot.OwnerVehicle.LightingController != null)
            {
                VehicleLightingController lc = slot.OwnerVehicle.LightingController;
                ApplyTailState(lc.CurrentMode != HeadlightBeamMode.Off, lc.IsBraking);
            }
        }

        internal override void OnDetachedFromSlot(VehiclePartSlot oldSlot)
        {
            _standaloneLit = isLit;
        }
    }
}
