using UnityEngine;
using UnityEngine.InputSystem;

namespace RoadTrip.World
{
    /// <summary>
    /// Full 24-hour procedural Day/Night Cycle controlling sun &amp; moon orbit, skybox colors,
    /// night stars, directional light color/intensity, ambient bounce, and horizon fog.
    /// Keys: [F6] skip +3 hours (instant dusk/night test), [F7] toggle 10x time-lapse speed.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class DayNightCycleController : MonoBehaviour
    {
        private static readonly int ZenithColorProp = Shader.PropertyToID("_ZenithColor");
        private static readonly int HorizonColorProp = Shader.PropertyToID("_HorizonColor");
        private static readonly int GroundColorProp = Shader.PropertyToID("_GroundColor");
        private static readonly int SunColorProp = Shader.PropertyToID("_SunColor");
        private static readonly int SunHaloColorProp = Shader.PropertyToID("_SunHaloColor");
        private static readonly int SunDirectionProp = Shader.PropertyToID("_SunDirection");
        private static readonly int CloudColorProp = Shader.PropertyToID("_CloudColor");
        private static readonly int CloudOpacityProp = Shader.PropertyToID("_CloudOpacity");
        private static readonly int StormFlashProp = Shader.PropertyToID("_StormFlash");
        private static readonly int ExposureProp = Shader.PropertyToID("_Exposure");
        private static readonly int NightBlendProp = Shader.PropertyToID("_NightBlend");
        private static readonly int MoonDirectionProp = Shader.PropertyToID("_MoonDirection");
        private static readonly int StarIntensityProp = Shader.PropertyToID("_StarIntensity");

        public static DayNightCycleController Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        [Header("Scene References")]
        [SerializeField] private Light sunLight;
        [SerializeField] private Material skyboxMaterial;

        [Header("Clock Settings")]
        [SerializeField, Range(0f, 24f)] private float timeOfDayHours = 16.5f;
        [SerializeField, Min(0.5f)] private float dayLengthMinutes = 10f;
        [SerializeField] private bool autoAdvance = true;
        [SerializeField] private float sunAzimuthYawDeg = -38f;

        private bool _fastTime;
        private Material _runtimeSkyMat;

        public float TimeOfDayHours => timeOfDayHours;
        public float NightFactor01 { get; private set; }
        public bool IsNight => NightFactor01 > 0.55f;
        public bool IsFastTime => _fastTime;

        public string FormattedClock
        {
            get
            {
                int totalMinutes = Mathf.FloorToInt((timeOfDayHours % 24f) * 60f);
                if (totalMinutes < 0) totalMinutes += 1440;
                int h = (totalMinutes / 60) % 24;
                int m = totalMinutes % 60;
                return $"{h:00}:{m:00}";
            }
        }

        public string PhaseName
        {
            get
            {
                if (timeOfDayHours < 5.5f || timeOfDayHours >= 20.5f) return "Night";
                if (timeOfDayHours < 7.5f) return "Dawn";
                if (timeOfDayHours < 11f) return "Morning";
                if (timeOfDayHours < 15.5f) return "Midday";
                if (timeOfDayHours < 18.0f) return "Late Afternoon";
                return "Dusk";
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (sunLight == null)
            {
                sunLight = RenderSettings.sun;
                if (sunLight == null)
                {
                    GameObject go = GameObject.Find("Directional Light");
                    if (go != null) sunLight = go.GetComponent<Light>();
                }
            }

            if (skyboxMaterial == null)
            {
                skyboxMaterial = RenderSettings.skybox;
            }

            if (skyboxMaterial != null && Application.isPlaying)
            {
                _runtimeSkyMat = Instantiate(skyboxMaterial);
                RenderSettings.skybox = _runtimeSkyMat;
            }

            ApplyLightingState();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            if (_runtimeSkyMat != null)
            {
                Destroy(_runtimeSkyMat);
                _runtimeSkyMat = null;
            }
        }

        public void Configure(Light directionalLight, Material skyMat, float startHour = 16.5f)
        {
            sunLight = directionalLight;
            skyboxMaterial = skyMat;
            timeOfDayHours = Mathf.Repeat(startHour, 24f);
            ApplyLightingState();
        }

        public void SetTimeOfDay(float hour)
        {
            timeOfDayHours = Mathf.Repeat(hour, 24f);
            ApplyLightingState();
        }

        public void AdvanceHours(float hours)
        {
            timeOfDayHours = Mathf.Repeat(timeOfDayHours + hours, 24f);
            ApplyLightingState();
        }

        private void Update()
        {
            if (Keyboard.current != null)
            {
                if (Keyboard.current.f6Key.wasPressedThisFrame)
                {
                    AdvanceHours(3f);
                }
                if (Keyboard.current.f7Key.wasPressedThisFrame)
                {
                    _fastTime = !_fastTime;
                }
            }

            if (autoAdvance)
            {
                float speedMult = _fastTime ? 10f : 1f;
                float hoursPerSec = 24f / Mathf.Max(30f, dayLengthMinutes * 60f);
                timeOfDayHours = Mathf.Repeat(timeOfDayHours + hoursPerSec * speedMult * Time.deltaTime, 24f);
            }

            ApplyLightingState();
        }

        private void ApplyLightingState()
        {
            // 6:00 = sunrise (0 deg), 12:00 = zenith (90 deg), 18:00 = sunset (180 deg), 0:00 = nadir (-90 deg)
            float sunPitchDeg = (timeOfDayHours - 6f) * 15f;
            float sunSin = Mathf.Sin(sunPitchDeg * Mathf.Deg2Rad);
            float dayFactor = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.18f, 0.28f, sunSin));
            float duskFactor = Mathf.Clamp01(1f - Mathf.Abs(sunSin - 0.06f) / 0.24f);
            NightFactor01 = 1f - dayFactor;

            Quaternion sunRot = Quaternion.Euler(sunPitchDeg, sunAzimuthYawDeg, 0f);
            Vector3 toSun = -(sunRot * Vector3.forward).normalized;
            Vector3 toMoon = -toSun;
            if (toMoon.y < 0.08f && NightFactor01 > 0.2f)
            {
                // Keep moon gently visible above horizon during night arc
                toMoon = new Vector3(-toSun.x, Mathf.Max(0.22f, -toSun.y), -toSun.z).normalized;
            }

            DesertWeatherController wx = DesertWeatherController.Instance;
            float storm01 = wx != null ? wx.Storminess01 : 0f;
            float cloud01 = wx != null ? wx.CloudCover01 : 0f;
            float fogBoost01 = wx != null ? wx.FogBoost01 : 0f;
            float flash01 = wx != null ? wx.LightningFlash01 : 0f;

            if (sunLight != null)
            {
                if (sunSin > -0.08f)
                {
                    sunLight.transform.rotation = sunRot;
                    Color daySun = new Color(1.00f, 0.92f, 0.78f);
                    Color sunsetSun = new Color(1.00f, 0.56f, 0.28f);
                    Color stormSun = new Color(0.56f, 0.62f, 0.70f);
                    Color c = Color.Lerp(daySun, sunsetSun, duskFactor * 0.82f);
                    sunLight.color = Color.Lerp(c, stormSun, storm01 * 0.78f);
                    sunLight.intensity = Mathf.Lerp(0.14f, 1.68f, dayFactor) * Mathf.Lerp(1f, 0.34f, storm01);
                }
                else
                {
                    sunLight.transform.rotation = Quaternion.LookRotation(-toMoon, Vector3.up);
                    sunLight.color = new Color(0.46f, 0.58f, 0.82f);
                    sunLight.intensity = Mathf.Lerp(0.12f, 0.24f, NightFactor01) * Mathf.Lerp(1f, 0.45f, storm01);
                }
            }

            Material activeSky = _runtimeSkyMat != null ? _runtimeSkyMat : skyboxMaterial;
            if (activeSky != null)
            {
                Color dayZenith = new Color(0.31f, 0.49f, 0.72f);
                Color duskZenith = new Color(0.26f, 0.24f, 0.42f);
                Color nightZenith = new Color(0.025f, 0.038f, 0.085f);
                Color stormZenith = new Color(0.10f, 0.13f, 0.17f);
                Color zenith = Color.Lerp(nightZenith, dayZenith, dayFactor);
                zenith = Color.Lerp(zenith, duskZenith, duskFactor * 0.65f);
                zenith = Color.Lerp(zenith, stormZenith, storm01 * 0.85f);

                Color dayHorizon = new Color(0.85f, 0.76f, 0.60f);
                Color duskHorizon = new Color(0.92f, 0.48f, 0.25f);
                Color nightHorizon = new Color(0.055f, 0.075f, 0.14f);
                Color stormHorizon = new Color(0.22f, 0.25f, 0.30f);
                Color horizon = Color.Lerp(nightHorizon, dayHorizon, dayFactor);
                horizon = Color.Lerp(horizon, duskHorizon, duskFactor * 0.75f);
                horizon = Color.Lerp(horizon, stormHorizon, storm01 * 0.82f);

                Color dayGround = new Color(0.45f, 0.36f, 0.25f);
                Color nightGround = new Color(0.025f, 0.03f, 0.045f);
                Color ground = Color.Lerp(nightGround, dayGround, dayFactor * Mathf.Lerp(1f, 0.55f, storm01));

                Color dayCloud = new Color(0.98f, 0.92f, 0.82f);
                Color duskCloud = new Color(1.00f, 0.62f, 0.38f);
                Color nightCloud = new Color(0.10f, 0.13f, 0.20f);
                Color stormCloud = new Color(0.17f, 0.20f, 0.24f);
                Color cloudCol = Color.Lerp(nightCloud, dayCloud, dayFactor);
                cloudCol = Color.Lerp(cloudCol, duskCloud, duskFactor * 0.68f);
                cloudCol = Color.Lerp(cloudCol, stormCloud, storm01 * 0.88f);

                if (activeSky.HasProperty(ZenithColorProp)) activeSky.SetColor(ZenithColorProp, zenith);
                if (activeSky.HasProperty(HorizonColorProp)) activeSky.SetColor(HorizonColorProp, horizon);
                if (activeSky.HasProperty(GroundColorProp)) activeSky.SetColor(GroundColorProp, ground);
                if (activeSky.HasProperty(SunDirectionProp)) activeSky.SetVector(SunDirectionProp, new Vector4(toSun.x, toSun.y, toSun.z, 0f));
                if (activeSky.HasProperty(MoonDirectionProp)) activeSky.SetVector(MoonDirectionProp, new Vector4(toMoon.x, toMoon.y, toMoon.z, 0f));
                if (activeSky.HasProperty(SunHaloColorProp)) activeSky.SetColor(SunHaloColorProp, Color.Lerp(new Color(0.95f, 0.45f, 0.22f), new Color(1.0f, 0.78f, 0.48f), dayFactor * (1f - duskFactor * 0.5f)) * Mathf.Lerp(1f, 0.25f, storm01));
                if (activeSky.HasProperty(CloudColorProp)) activeSky.SetColor(CloudColorProp, cloudCol);
                if (activeSky.HasProperty(CloudOpacityProp)) activeSky.SetFloat(CloudOpacityProp, Mathf.Lerp(Mathf.Lerp(0.16f, 0.30f, dayFactor), 0.94f, cloud01));
                if (activeSky.HasProperty(StormFlashProp)) activeSky.SetFloat(StormFlashProp, flash01 * 1.65f);
                if (activeSky.HasProperty(ExposureProp)) activeSky.SetFloat(ExposureProp, Mathf.Lerp(0.75f, 1.08f, dayFactor) * Mathf.Lerp(1f, 0.62f, storm01) + flash01 * 0.35f);
                if (activeSky.HasProperty(NightBlendProp)) activeSky.SetFloat(NightBlendProp, NightFactor01);
                if (activeSky.HasProperty(StarIntensityProp)) activeSky.SetFloat(StarIntensityProp, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.90f, NightFactor01)) * 1.45f * (1f - cloud01));
            }

            RenderSettings.ambientIntensity = Mathf.Lerp(0.22f, 1.05f, dayFactor) * Mathf.Lerp(1f, 0.58f, storm01) + flash01 * 0.65f;

            Color dayFog = new Color(0.79f, 0.72f, 0.60f);
            Color duskFog = new Color(0.68f, 0.42f, 0.28f);
            Color nightFog = new Color(0.03f, 0.04f, 0.075f);
            Color stormFog = new Color(0.24f, 0.27f, 0.32f);
            Color fogCol = Color.Lerp(nightFog, dayFog, dayFactor);
            fogCol = Color.Lerp(fogCol, duskFog, duskFactor * 0.65f);
            fogCol = Color.Lerp(fogCol, stormFog, storm01 * 0.85f);
            RenderSettings.fogColor = fogCol;
            RenderSettings.fogDensity = Mathf.Lerp(Mathf.Lerp(0.0014f, 0.00085f, dayFactor), 0.0052f, fogBoost01);
        }
    }
}
