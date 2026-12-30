using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace RoadTrip.World
{
    /// <summary>
    /// Drives global desert wind shader uniforms (_RoadTripWindDir and _RoadTripWindParams)
    /// so trees bend smoothly from their roots and desert grass/ferns sway in rolling gusts.
    /// Runs in both Play Mode and Edit Mode preview.
    /// </summary>
    [ExecuteAlways]
    public sealed class DesertWindController : MonoBehaviour
    {
        [Header("Wind Direction & Strength")]
        [SerializeField, Range(0f, 360f)] private float baseDirectionDeg = 58f;
        [SerializeField, Range(0f, 45f)] private float directionDriftDeg = 18f;
        [SerializeField, Range(0f, 2f)] private float windStrength = 0.88f;
        [SerializeField, Range(0.1f, 3f)] private float windSpeed = 1.15f;

        [Header("Rolling Gust Waves")]
        [SerializeField, Range(0f, 1.5f)] private float gustStrength = 0.65f;
        [SerializeField, Range(0.01f, 0.2f)] private float gustWaveFrequency = 0.055f;
        [SerializeField, Range(0f, 2f)] private float leafFlutterScale = 1.0f;

        [Header("Optional VFX Sync")]
        [SerializeField] private Transform alignWindVfx;

        private static readonly int WindDirId = Shader.PropertyToID("_RoadTripWindDir");
        private static readonly int WindParamsId = Shader.PropertyToID("_RoadTripWindParams");

        private float _accumTime;
        private double _lastEditorTime;

        public float CurrentWindStrength { get; private set; }
        public float CurrentGust01 { get; private set; }
        public Vector2 CurrentWindDirectionXZ { get; private set; } = new Vector2(0.85f, 0.53f);

        public static DesertWindController Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        private void OnEnable()
        {
            Instance = this;
#if UNITY_EDITOR
            _lastEditorTime = EditorApplication.timeSinceStartup;
            if (!Application.isPlaying)
            {
                EditorApplication.update -= EditorTick;
                EditorApplication.update += EditorTick;
            }
#endif
            ApplyGlobals(0f);
        }

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
#if UNITY_EDITOR
            EditorApplication.update -= EditorTick;
#endif
        }

#if UNITY_EDITOR
        private void EditorTick()
        {
            if (this == null || !isActiveAndEnabled || Application.isPlaying)
            {
                return;
            }

            double now = EditorApplication.timeSinceStartup;
            float dt = Mathf.Clamp((float)(now - _lastEditorTime), 0f, 0.1f);
            _lastEditorTime = now;
            ApplyGlobals(dt);
        }
#endif

        private void Update()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            ApplyGlobals(Time.deltaTime);
        }

        private void ApplyGlobals(float dt)
        {
            DesertWeatherController wx = DesertWeatherController.Instance;
            float wStrMult = (Application.isPlaying && wx != null) ? wx.WindStrengthMultiplier : 1.0f;
            float wSpdMult = (Application.isPlaying && wx != null) ? wx.WindSpeedMultiplier : 1.0f;

            _accumTime += dt * windSpeed * wSpdMult;

            float drift = Mathf.Sin(_accumTime * 0.09f) * directionDriftDeg
                        + Mathf.Sin(_accumTime * 0.23f + 1.7f) * (directionDriftDeg * 0.35f);
            float rad = (baseDirectionDeg + drift) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)).normalized;

            float gustWave = 0.5f + 0.5f * Mathf.Sin(_accumTime * 0.42f);
            float gustSpike = Mathf.Pow(Mathf.Clamp01(0.5f + 0.5f * Mathf.Sin(_accumTime * 0.91f + 0.8f)), 2.2f);
            float gust01 = Mathf.Clamp01((gustWave * 0.55f + gustSpike * 0.65f) * gustStrength * Mathf.Lerp(1f, 1.35f, Mathf.Clamp01(wStrMult - 1f)));

            CurrentWindDirectionXZ = dir;
            CurrentGust01 = gust01;
            CurrentWindStrength = windStrength * wStrMult * (0.68f + gust01 * 0.68f);

            Shader.SetGlobalVector(WindDirId, new Vector4(dir.x, dir.y, 0f, gust01));
            Shader.SetGlobalVector(WindParamsId, new Vector4(_accumTime, CurrentWindStrength, gustWaveFrequency, leafFlutterScale));

            if (alignWindVfx != null)
            {
                alignWindVfx.rotation = Quaternion.Euler(0f, baseDirectionDeg + drift, 0f);
            }
        }

        public void Configure(float strength, float speed, Transform windVfx = null)
        {
            windStrength = strength;
            windSpeed = speed;
            if (windVfx != null)
            {
                alignWindVfx = windVfx;
            }
            ApplyGlobals(0f);
        }
    }
}
