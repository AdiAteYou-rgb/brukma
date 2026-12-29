using UnityEngine;

namespace RoadTrip.Vehicle
{
    public enum HeadlightBeamMode
    {
        Off = 0,
        Short = 1,
        Long = 2
    }

    /// <summary>
    /// Replaceable headlight assembly mountable on any vehicle's HeadlightSlot_L/R.
    /// Supports Off, Short (Low Beam), and Long (High Beam) modes, per-car brightness/color/range
    /// profiles, and standalone toggling when loose/held.
    /// </summary>
    public sealed class HeadlightPart : VehiclePart
    {
        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");

        [Header("Headlight Components")]
        [SerializeField] private Light spotLight;
        [SerializeField] private MeshRenderer lensRenderer;
        [SerializeField] private HeadlightBeamMode currentMode = HeadlightBeamMode.Off;

        [Header("Beam Tuning")]
        [SerializeField] private string brightnessRating = "Standard";
        [SerializeField] private float shortRange = 34f;
        [SerializeField] private float shortSpotAngle = 60f;
        [SerializeField] private float shortIntensity = 38f;
        [SerializeField] private Color shortColor = new Color(1.0f, 0.94f, 0.80f);
        [SerializeField] private float shortLensEmission = 1.8f;

        [SerializeField] private float longRange = 88f;
        [SerializeField] private float longSpotAngle = 72f;
        [SerializeField] private float longIntensity = 105f;
        [SerializeField] private Color longColor = new Color(1.0f, 0.97f, 0.88f);
        [SerializeField] private float longLensEmission = 4.2f;

        private MaterialPropertyBlock _mpb;
        private HeadlightBeamMode _standaloneMode = HeadlightBeamMode.Off;

        public HeadlightBeamMode CurrentMode => currentMode;
        public Light SpotLight => spotLight;
        public string BrightnessRating => brightnessRating;
        public float ShortIntensity => shortIntensity;
        public float LongIntensity => longIntensity;

        private void Awake()
        {
            if (spotLight == null)
            {
                spotLight = GetComponentInChildren<Light>(true);
            }

            ApplyBeamMode(currentMode);
        }

        public void ConfigureHeadlight(string displayName, float massKg, Light lightRef, MeshRenderer lensRef)
        {
            ConfigurePart(VehiclePartType.Headlight, displayName, massKg);
            spotLight = lightRef;
            lensRenderer = lensRef;
            ApplyBeamMode(currentMode);
        }

        public void ConfigureHeadlightProfile(
            string displayName,
            float massKg,
            Light lightRef,
            MeshRenderer lensRef,
            string rating,
            float sRange,
            float sAngle,
            float sInt,
            Color sCol,
            float sEm,
            float lRange,
            float lAngle,
            float lInt,
            Color lCol,
            float lEm)
        {
            ConfigurePart(VehiclePartType.Headlight, displayName, massKg);
            spotLight = lightRef;
            lensRenderer = lensRef;
            brightnessRating = string.IsNullOrEmpty(rating) ? "Standard" : rating;
            shortRange = sRange;
            shortSpotAngle = sAngle;
            shortIntensity = sInt;
            shortColor = sCol;
            shortLensEmission = sEm;
            longRange = lRange;
            longSpotAngle = lAngle;
            longIntensity = lInt;
            longColor = lCol;
            longLensEmission = lEm;
            ApplyBeamMode(currentMode);
        }

        public void ApplyBeamMode(HeadlightBeamMode mode)
        {
            currentMode = mode;

            if (spotLight != null)
            {
                switch (mode)
                {
                    case HeadlightBeamMode.Short:
                        spotLight.enabled = true;
                        spotLight.range = shortRange;
                        spotLight.spotAngle = shortSpotAngle;
                        spotLight.innerSpotAngle = shortSpotAngle * 0.6f;
                        spotLight.intensity = shortIntensity;
                        spotLight.color = shortColor;
                        spotLight.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
                        break;
                    case HeadlightBeamMode.Long:
                        spotLight.enabled = true;
                        spotLight.range = longRange;
                        spotLight.spotAngle = longSpotAngle;
                        spotLight.innerSpotAngle = longSpotAngle * 0.625f;
                        spotLight.intensity = longIntensity;
                        spotLight.color = longColor;
                        spotLight.transform.localRotation = Quaternion.Euler(1f, 0f, 0f);
                        break;
                    default:
                        spotLight.enabled = false;
                        break;
                }
            }

            if (lensRenderer != null)
            {
                if (_mpb == null)
                {
                    _mpb = new MaterialPropertyBlock();
                }

                float em = mode switch
                {
                    HeadlightBeamMode.Short => shortLensEmission,
                    HeadlightBeamMode.Long => longLensEmission,
                    _ => 0.0f
                };

                Color activeCol = mode == HeadlightBeamMode.Long ? longColor : shortColor;
                lensRenderer.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorProp, mode == HeadlightBeamMode.Off ? new Color(0.86f, 0.86f, 0.82f) : activeCol);
                _mpb.SetColor(EmissionColorProp, activeCol * em);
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

            _standaloneMode = _standaloneMode switch
            {
                HeadlightBeamMode.Off => HeadlightBeamMode.Short,
                HeadlightBeamMode.Short => HeadlightBeamMode.Long,
                _ => HeadlightBeamMode.Off
            };
            ApplyBeamMode(_standaloneMode);
        }

        public override string GetSpecsSummary()
        {
            return $"{brightnessRating} | Low {shortIntensity:0} / High {longIntensity:0} ({currentMode}) | {MassKg:0.0} kg";
        }

        internal override void OnAttachedToSlot(VehiclePartSlot slot)
        {
            if (slot != null && slot.OwnerVehicle != null && slot.OwnerVehicle.LightingController != null)
            {
                ApplyBeamMode(slot.OwnerVehicle.LightingController.CurrentMode);
            }
        }

        internal override void OnDetachedFromSlot(VehiclePartSlot oldSlot)
        {
            _standaloneMode = currentMode;
        }
    }
}
