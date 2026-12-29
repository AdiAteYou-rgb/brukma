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
    /// Supports Off, Short (Low Beam), and Long (High Beam) modes, and standalone toggling when loose/held.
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
        [SerializeField] private float shortRange = 34f;
        [SerializeField] private float shortSpotAngle = 60f;
        [SerializeField] private float shortIntensity = 38f;
        [SerializeField] private float longRange = 88f;
        [SerializeField] private float longSpotAngle = 72f;
        [SerializeField] private float longIntensity = 105f;

        private MaterialPropertyBlock _mpb;
        private HeadlightBeamMode _standaloneMode = HeadlightBeamMode.Off;

        public HeadlightBeamMode CurrentMode => currentMode;
        public Light SpotLight => spotLight;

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
                        spotLight.color = new Color(1.0f, 0.94f, 0.80f);
                        spotLight.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
                        break;
                    case HeadlightBeamMode.Long:
                        spotLight.enabled = true;
                        spotLight.range = longRange;
                        spotLight.spotAngle = longSpotAngle;
                        spotLight.innerSpotAngle = longSpotAngle * 0.625f;
                        spotLight.intensity = longIntensity;
                        spotLight.color = new Color(1.0f, 0.97f, 0.88f);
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
                    HeadlightBeamMode.Short => 1.8f,
                    HeadlightBeamMode.Long => 4.2f,
                    _ => 0.0f
                };

                lensRenderer.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorProp, mode == HeadlightBeamMode.Off ? new Color(0.86f, 0.86f, 0.82f) : new Color(1.0f, 0.97f, 0.88f));
                _mpb.SetColor(EmissionColorProp, new Color(1.0f, 0.95f, 0.78f) * em);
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

            _standaloneMode = currentMode == HeadlightBeamMode.Off ? HeadlightBeamMode.Short : HeadlightBeamMode.Off;
            ApplyBeamMode(_standaloneMode);
        }

        public override string GetSpecsSummary()
        {
            return $"Headlight ({currentMode}) | {MassKg:0.0} kg";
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
