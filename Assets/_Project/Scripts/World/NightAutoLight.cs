using UnityEngine;

namespace RoadTrip.World
{
    /// <summary>
    /// Automatically turns on lights and emissive signs at dusk/night based on DayNightCycleController.
    /// Used on Jalopy-inspired gas station canopies, neon signs, and roadside lamps.
    /// </summary>
    public sealed class NightAutoLight : MonoBehaviour
    {
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private Light[] targetLights = new Light[0];
        [SerializeField] private float[] baseLightIntensities = new float[0];
        [SerializeField] private MeshRenderer[] emissiveRenderers = new MeshRenderer[0];
        [SerializeField] private Color emissionColor = new Color(1.0f, 0.88f, 0.62f);
        [SerializeField] private float emissionIntensity = 2.6f;

        private MaterialPropertyBlock _mpb;
        private float _lastFactor = -1f;

        public void Configure(Light[] lights, MeshRenderer[] renderers, Color emColor, float emIntensity = 2.6f)
        {
            targetLights = lights ?? new Light[0];
            baseLightIntensities = new float[targetLights.Length];
            for (int i = 0; i < targetLights.Length; i++)
            {
                baseLightIntensities[i] = targetLights[i] != null ? targetLights[i].intensity : 1f;
            }
            emissiveRenderers = renderers ?? new MeshRenderer[0];
            emissionColor = emColor;
            emissionIntensity = emIntensity;
        }

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            if (targetLights != null && (baseLightIntensities == null || baseLightIntensities.Length != targetLights.Length))
            {
                baseLightIntensities = new float[targetLights.Length];
                for (int i = 0; i < targetLights.Length; i++)
                {
                    baseLightIntensities[i] = targetLights[i] != null ? targetLights[i].intensity : 1f;
                }
            }
            ApplyFactor(DayNightCycleController.Instance != null ? DayNightCycleController.Instance.NightFactor01 : 0f);
        }

        private void Update()
        {
            float nf = DayNightCycleController.Instance != null ? DayNightCycleController.Instance.NightFactor01 : 0f;
            if (Mathf.Abs(nf - _lastFactor) > 0.02f)
            {
                ApplyFactor(nf);
            }
        }

        private void ApplyFactor(float nightFactor)
        {
            _lastFactor = nightFactor;
            float lampWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.18f, 0.65f, nightFactor));
            bool active = lampWeight > 0.02f;

            if (targetLights != null)
            {
                for (int i = 0; i < targetLights.Length; i++)
                {
                    Light l = targetLights[i];
                    if (l == null) continue;
                    l.enabled = active;
                    float baseInt = (baseLightIntensities != null && i < baseLightIntensities.Length) ? baseLightIntensities[i] : 8f;
                    l.intensity = baseInt * lampWeight;
                }
            }

            if (emissiveRenderers != null)
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                Color em = emissionColor * (emissionIntensity * Mathf.Lerp(0.15f, 1.0f, lampWeight));
                for (int i = 0; i < emissiveRenderers.Length; i++)
                {
                    MeshRenderer mr = emissiveRenderers[i];
                    if (mr == null) continue;
                    mr.GetPropertyBlock(_mpb);
                    _mpb.SetColor(EmissionColorProp, em);
                    mr.SetPropertyBlock(_mpb);
                }
            }
        }
    }
}
