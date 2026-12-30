using RoadTrip.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RoadTrip.World
{
    public enum DesertWeatherType
    {
        Clear = 0,
        WindyOvercast = 1,
        Rain = 2,
        Thunderstorm = 3,
        Hailstorm = 4
    }

    /// <summary>
    /// Dynamic rare desert weather system supporting Clear, Windy Overcast, Rain,
    /// Thunderstorm (with jagged 3D lightning bolts, double-flicker sky flash &amp; rolling thunder),
    /// and Hailstorm (with bouncing physics hailstones &amp; high winds).
    /// Drives global road grip, wind multipliers, sky/fog overrides, and procedural audio.
    /// Hotkeys: [F9] cycle weather, [F10] trigger immediate lightning strike.
    /// </summary>
    [DefaultExecutionOrder(-180)]
    public sealed class DesertWeatherController : MonoBehaviour
    {
        public static DesertWeatherController Instance { get; private set; }

        /// <summary>
        /// Global wet-road tire grip multiplier read by WheelSuspensionModule.
        /// 1.0 in clear/windy weather, lower during rain/thunderstorm/hail.
        /// </summary>
        public static float CurrentRoadGripMultiplier { get; private set; } = 1.0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
            CurrentRoadGripMultiplier = 1.0f;
        }

        [Header("Schedule & Seed")]
        [SerializeField] private int weatherSeed = 202604;
        [SerializeField] private bool autoCycleWeather = true;
        [SerializeField] private float minTransitionIntervalSec = 150f;
        [SerializeField] private float maxTransitionIntervalSec = 300f;
        [SerializeField] private float transitionBlendSec = 12f;

        [Header("Current State")]
        [SerializeField] private DesertWeatherType currentWeather = DesertWeatherType.Clear;

        private DesertWeatherType _targetWeather = DesertWeatherType.Clear;
        private System.Random _rng;
        private float _nextRollTimer;
        private float _nextLightningTimer;

        // Smoothly blended weather telemetry (0..1)
        public DesertWeatherType CurrentWeather => currentWeather;
        public DesertWeatherType TargetWeather => _targetWeather;
        public float Storminess01 { get; private set; }
        public float CloudCover01 { get; private set; }
        public float FogBoost01 { get; private set; }
        public float RainIntensity01 { get; private set; }
        public float HailIntensity01 { get; private set; }
        public float WindStrengthMultiplier { get; private set; } = 1.0f;
        public float WindSpeedMultiplier { get; private set; } = 1.0f;
        public float LightningFlash01 { get; private set; }

        public string DisplayName => _targetWeather switch
        {
            DesertWeatherType.Clear => "Clear",
            DesertWeatherType.WindyOvercast => "Windy",
            DesertWeatherType.Rain => "Rain",
            DesertWeatherType.Thunderstorm => "Thunderstorm",
            DesertWeatherType.Hailstorm => "Hailstorm",
            _ => "Clear"
        };

        // Procedural visuals & audio
        private Transform _followRoot;
        private ParticleSystem _rainPs;
        private ParticleSystem _hailPs;
        private LineRenderer _boltLine;
        private Light _flashLight;
        private Material _rainMat;
        private Material _hailMat;
        private Material _boltMat;
        private Texture2D _streakTex;

        private AudioSource _rainAudio;
        private AudioSource _windAudio;
        private AudioSource _hailAudio;
        private AudioSource _thunderAudio;
        private AudioClip _rainClip;
        private AudioClip _windClip;
        private AudioClip _hailClip;
        private AudioClip _thunderClip;

        private float _boltVisibleTimer;
        private float _flashDecayTimer;
        private float _flashPhase;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _rng = new System.Random(weatherSeed ^ 0x51F7);
            ScheduleNextWeatherRoll();

            if (Application.isPlaying)
            {
                BuildProceduralWeatherVisuals();
                BuildProceduralWeatherAudio();
            }

            ApplyInstantTargets(currentWeather);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                CurrentRoadGripMultiplier = 1.0f;
                RoadSurface.GlobalWeatherGripMultiplier = 1.0f;
            }
            CleanupRuntimeAssets();
        }

        public void SetSeed(int seed)
        {
            weatherSeed = seed;
            _rng = new System.Random(seed ^ 0x51F7);
            SetWeather(DesertWeatherType.Clear, immediate: true);
            ScheduleNextWeatherRoll();
        }

        public void SetWeather(DesertWeatherType type, bool immediate = false)
        {
            _targetWeather = type;
            currentWeather = type;
            if (immediate)
            {
                ApplyInstantTargets(type);
            }
            ScheduleNextWeatherRoll();
            if (type == DesertWeatherType.Thunderstorm || type == DesertWeatherType.Hailstorm)
            {
                _nextLightningTimer = 2.0f + (float)(_rng?.NextDouble() ?? 0.5) * 4.5f;
            }
        }

        public void CycleWeather()
        {
            int next = ((int)_targetWeather + 1) % 5;
            SetWeather((DesertWeatherType)next, immediate: false);
        }

        [ContextMenu("Trigger Lightning Strike")]
        public void TriggerLightningStrikeNow()
        {
            Vector3 anchor = GetCameraOrPlayerPos();
            float dist = 55f + (float)(_rng?.NextDouble() ?? 0.5) * 110f;
            float ang = (float)(_rng?.NextDouble() ?? 0.25) * Mathf.PI * 2f;
            Vector3 strikeBase = new Vector3(
                anchor.x + Mathf.Cos(ang) * dist,
                anchor.y - 2f,
                anchor.z + Mathf.Sin(ang) * dist);

            if (_boltLine != null)
            {
                const int segs = 14;
                _boltLine.positionCount = segs;
                float topY = strikeBase.y + 135f;
                for (int i = 0; i < segs; i++)
                {
                    float t = i / (float)(segs - 1);
                    float y = Mathf.Lerp(topY, strikeBase.y, t);
                    float jag = (i == 0 || i == segs - 1) ? 0f : (1f - t * 0.35f) * 14f;
                    float jx = (float)((_rng?.NextDouble() ?? 0.5) - 0.5) * 2f * jag;
                    float jz = (float)((_rng?.NextDouble() ?? 0.5) - 0.5) * 2f * jag;
                    _boltLine.SetPosition(i, new Vector3(strikeBase.x + jx, y, strikeBase.z + jz));
                }
                _boltLine.enabled = true;
            }

            if (_flashLight != null)
            {
                Vector3 toBolt = (strikeBase + Vector3.up * 60f - anchor).normalized;
                _flashLight.transform.rotation = Quaternion.LookRotation(-toBolt, Vector3.up);
                _flashLight.enabled = true;
            }

            _boltVisibleTimer = 0.22f;
            _flashDecayTimer = 0.42f;
            _flashPhase = 0f;
            LightningFlash01 = 1.0f;

            if (_thunderAudio != null && _thunderClip != null)
            {
                _thunderAudio.volume = 0.65f + Mathf.Clamp01(1f - dist / 200f) * 0.30f;
                _thunderAudio.pitch = 0.85f + (float)(_rng?.NextDouble() ?? 0.5) * 0.25f;
                _thunderAudio.PlayOneShot(_thunderClip);
            }
        }

        private void ScheduleNextWeatherRoll()
        {
            if (_rng == null) _rng = new System.Random(weatherSeed ^ 0x51F7);
            _nextRollTimer = Mathf.Lerp(minTransitionIntervalSec, maxTransitionIntervalSec, (float)_rng.NextDouble());
        }

        private void RollNextWeather()
        {
            if (_rng == null) _rng = new System.Random(weatherSeed ^ 0x51F7);
            double r = _rng.NextDouble();
            // Rare authentic desert storms: 72% Clear, 14% WindyOvercast, 7% Rain, 4.5% Thunderstorm, 2.5% Hailstorm
            if (r < 0.72) _targetWeather = DesertWeatherType.Clear;
            else if (r < 0.86) _targetWeather = DesertWeatherType.WindyOvercast;
            else if (r < 0.93) _targetWeather = DesertWeatherType.Rain;
            else if (r < 0.975) _targetWeather = DesertWeatherType.Thunderstorm;
            else _targetWeather = DesertWeatherType.Hailstorm;
            currentWeather = _targetWeather;
            ScheduleNextWeatherRoll();
        }

        private void GetTargets(
            DesertWeatherType type,
            out float storm, out float cloud, out float fog,
            out float rain, out float hail,
            out float windStr, out float windSpd, out float grip)
        {
            switch (type)
            {
                case DesertWeatherType.WindyOvercast:
                    storm = 0.22f; cloud = 0.72f; fog = 0.28f; rain = 0f; hail = 0f; windStr = 1.68f; windSpd = 1.48f; grip = 0.98f;
                    break;
                case DesertWeatherType.Rain:
                    storm = 0.58f; cloud = 0.88f; fog = 0.55f; rain = 0.80f; hail = 0f; windStr = 1.38f; windSpd = 1.28f; grip = 0.87f;
                    break;
                case DesertWeatherType.Thunderstorm:
                    storm = 0.92f; cloud = 0.98f; fog = 0.82f; rain = 1.0f; hail = 0.12f; windStr = 2.35f; windSpd = 1.85f; grip = 0.80f;
                    break;
                case DesertWeatherType.Hailstorm:
                    storm = 0.84f; cloud = 0.96f; fog = 0.76f; rain = 0.55f; hail = 1.0f; windStr = 2.05f; windSpd = 1.72f; grip = 0.76f;
                    break;
                default:
                    storm = 0f; cloud = 0f; fog = 0f; rain = 0f; hail = 0f; windStr = 1.0f; windSpd = 1.0f; grip = 1.0f;
                    break;
            }
        }

        private void ApplyInstantTargets(DesertWeatherType type)
        {
            GetTargets(type, out float st, out float cl, out float fg, out float rn, out float hl, out float ws, out float wsp, out float gr);
            Storminess01 = st;
            CloudCover01 = cl;
            FogBoost01 = fg;
            RainIntensity01 = rn;
            HailIntensity01 = hl;
            WindStrengthMultiplier = ws;
            WindSpeedMultiplier = wsp;
            CurrentRoadGripMultiplier = gr;
            RoadSurface.GlobalWeatherGripMultiplier = gr;
            UpdateParticlesAndAudio();
        }

        private void Update()
        {
            if (Keyboard.current != null)
            {
                if (Keyboard.current.f9Key.wasPressedThisFrame)
                {
                    CycleWeather();
                }
                if (Keyboard.current.f10Key.wasPressedThisFrame)
                {
                    TriggerLightningStrikeNow();
                }
            }

            float dt = Time.deltaTime;
            if (autoCycleWeather)
            {
                _nextRollTimer -= dt;
                if (_nextRollTimer <= 0f)
                {
                    RollNextWeather();
                }
            }

            GetTargets(_targetWeather, out float tSt, out float tCl, out float tFg, out float tRn, out float tHl, out float tWs, out float tWsp, out float tGr);
            float blend = Mathf.Clamp01(dt / Mathf.Max(0.5f, transitionBlendSec) * 3.0f);

            Storminess01 = Mathf.Lerp(Storminess01, tSt, blend);
            CloudCover01 = Mathf.Lerp(CloudCover01, tCl, blend);
            FogBoost01 = Mathf.Lerp(FogBoost01, tFg, blend);
            RainIntensity01 = Mathf.Lerp(RainIntensity01, tRn, blend);
            HailIntensity01 = Mathf.Lerp(HailIntensity01, tHl, blend);
            WindStrengthMultiplier = Mathf.Lerp(WindStrengthMultiplier, tWs, blend);
            WindSpeedMultiplier = Mathf.Lerp(WindSpeedMultiplier, tWsp, blend);
            CurrentRoadGripMultiplier = Mathf.Lerp(CurrentRoadGripMultiplier, tGr, blend);
            RoadSurface.GlobalWeatherGripMultiplier = CurrentRoadGripMultiplier;

            // Lightning scheduler during storms
            if (_targetWeather == DesertWeatherType.Thunderstorm || (_targetWeather == DesertWeatherType.Hailstorm && Storminess01 > 0.55f))
            {
                _nextLightningTimer -= dt;
                if (_nextLightningTimer <= 0f)
                {
                    TriggerLightningStrikeNow();
                    float baseGap = _targetWeather == DesertWeatherType.Thunderstorm ? 5.5f : 11f;
                    _nextLightningTimer = baseGap + (float)(_rng?.NextDouble() ?? 0.5) * (baseGap * 1.4f);
                }
            }

            // Bolt visibility & realistic double-flicker flash decay
            if (_boltVisibleTimer > 0f)
            {
                _boltVisibleTimer -= dt;
                if (_boltVisibleTimer <= 0f && _boltLine != null)
                {
                    _boltLine.enabled = false;
                }
            }

            if (_flashDecayTimer > 0f)
            {
                _flashDecayTimer -= dt;
                _flashPhase += dt;
                float norm = Mathf.Clamp01(_flashDecayTimer / 0.42f);
                float flicker = (_flashPhase > 0.08f && _flashPhase < 0.14f) ? 0.35f : 1.0f;
                LightningFlash01 = norm * norm * flicker;
                if (_flashLight != null)
                {
                    _flashLight.intensity = LightningFlash01 * 5.2f;
                    if (_flashDecayTimer <= 0f) _flashLight.enabled = false;
                }
            }
            else
            {
                LightningFlash01 = 0f;
            }

            UpdateParticlesAndAudio();
        }

        private void UpdateParticlesAndAudio()
        {
            Vector3 anchor = GetCameraOrPlayerPos();
            Vector2 wDir = DesertWindController.Instance != null ? DesertWindController.Instance.CurrentWindDirectionXZ : new Vector2(0.8f, 0.5f);

            if (_followRoot != null)
            {
                _followRoot.position = anchor + Vector3.up * 22f;
            }

            if (_rainPs != null)
            {
                var em = _rainPs.emission;
                em.rateOverTime = RainIntensity01 * 620f;
                var vel = _rainPs.velocityOverLifetime;
                vel.enabled = true;
                float push = 4.2f * WindStrengthMultiplier;
                vel.x = wDir.x * push;
                vel.y = -28f;
                vel.z = wDir.y * push;
            }

            if (_hailPs != null)
            {
                var em = _hailPs.emission;
                em.rateOverTime = HailIntensity01 * 240f;
                var vel = _hailPs.velocityOverLifetime;
                vel.enabled = true;
                float push = 5.0f * WindStrengthMultiplier;
                vel.x = wDir.x * push;
                vel.y = -21f;
                vel.z = wDir.y * push;
            }

            if (_rainAudio != null) _rainAudio.volume = RainIntensity01 * 0.42f;
            if (_hailAudio != null) _hailAudio.volume = HailIntensity01 * 0.38f;
            if (_windAudio != null) _windAudio.volume = Mathf.Clamp01((WindStrengthMultiplier - 1.0f) * 0.45f) * 0.55f;
        }

        private Vector3 GetCameraOrPlayerPos()
        {
            Camera cam = Camera.main;
            if (cam != null) return cam.transform.position;
            return transform.position;
        }

        private void BuildProceduralWeatherVisuals()
        {
            var rootGo = new GameObject("WeatherFX");
            rootGo.transform.SetParent(transform, false);
            _followRoot = rootGo.transform;

            _streakTex = BuildRainStreakTexture();
            Shader partShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? partShader;

            // Rain ParticleSystem
            _rainMat = new Material(partShader);
            if (_rainMat.HasProperty("_BaseMap")) _rainMat.SetTexture("_BaseMap", _streakTex);
            if (_rainMat.HasProperty("_BaseColor")) _rainMat.SetColor("_BaseColor", new Color(0.78f, 0.84f, 0.92f, 0.42f));
            if (_rainMat.HasProperty("_Surface")) _rainMat.SetFloat("_Surface", 1f);
            _rainMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _rainMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _rainMat.SetInt("_ZWrite", 0);
            _rainMat.renderQueue = 3000;

            var rainGo = new GameObject("RainParticles");
            rainGo.transform.SetParent(_followRoot, false);
            _rainPs = rainGo.AddComponent<ParticleSystem>();
            var rMain = _rainPs.main;
            rMain.maxParticles = 1400;
            rMain.startLifetime = 1.25f;
            rMain.startSpeed = 0f;
            rMain.startSize = 0.14f;
            rMain.simulationSpace = ParticleSystemSimulationSpace.World;
            var rShape = _rainPs.shape;
            rShape.shapeType = ParticleSystemShapeType.Box;
            rShape.scale = new Vector3(48f, 2f, 48f);
            var rRend = rainGo.GetComponent<ParticleSystemRenderer>();
            rRend.sharedMaterial = _rainMat;
            rRend.renderMode = ParticleSystemRenderMode.Stretch;
            rRend.lengthScale = 6.2f;
            rRend.velocityScale = 0.08f;
            rRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Hail ParticleSystem (bouncing white spheres off world & car roofs!)
            _hailMat = new Material(partShader);
            if (_hailMat.HasProperty("_BaseColor")) _hailMat.SetColor("_BaseColor", new Color(0.92f, 0.96f, 1.0f, 0.92f));
            var hailGo = new GameObject("HailParticles");
            hailGo.transform.SetParent(_followRoot, false);
            _hailPs = hailGo.AddComponent<ParticleSystem>();
            var hMain = _hailPs.main;
            hMain.maxParticles = 600;
            hMain.startLifetime = 2.4f;
            hMain.startSpeed = 0f;
            hMain.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.115f);
            hMain.gravityModifier = 0.45f;
            hMain.simulationSpace = ParticleSystemSimulationSpace.World;
            var hShape = _hailPs.shape;
            hShape.shapeType = ParticleSystemShapeType.Box;
            hShape.scale = new Vector3(38f, 2f, 38f);
            var hCol = _hailPs.collision;
            hCol.enabled = true;
            hCol.type = ParticleSystemCollisionType.World;
            hCol.bounce = 0.48f;
            hCol.dampen = 0.25f;
            hCol.lifetimeLoss = 0.22f;
            var hRend = hailGo.GetComponent<ParticleSystemRenderer>();
            hRend.sharedMaterial = _hailMat;
            hRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 3D Jagged Lightning Bolt LineRenderer
            _boltMat = new Material(unlitShader);
            if (_boltMat.HasProperty("_BaseColor")) _boltMat.SetColor("_BaseColor", new Color(0.92f, 0.97f, 1.0f, 1f));
            var boltGo = new GameObject("LightningBolt");
            boltGo.transform.SetParent(transform, false);
            _boltLine = boltGo.AddComponent<LineRenderer>();
            _boltLine.sharedMaterial = _boltMat;
            _boltLine.startWidth = 1.65f;
            _boltLine.endWidth = 0.55f;
            _boltLine.useWorldSpace = true;
            _boltLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _boltLine.enabled = false;

            // Transient Lightning Sky Flash Light
            var flashGo = new GameObject("LightningFlashLight");
            flashGo.transform.SetParent(transform, false);
            _flashLight = flashGo.AddComponent<Light>();
            _flashLight.type = LightType.Directional;
            _flashLight.color = new Color(0.84f, 0.92f, 1.0f);
            _flashLight.intensity = 0f;
            _flashLight.shadows = LightShadows.None;
            _flashLight.enabled = false;
        }

        private static Texture2D BuildRainStreakTexture()
        {
            const int w = 8, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var cols = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float vy = Mathf.Sin((y / (float)(h - 1)) * Mathf.PI);
                for (int x = 0; x < w; x++)
                {
                    float vx = 1f - Mathf.Abs((x / (float)(w - 1)) * 2f - 1f);
                    cols[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(vx * vx * vy));
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            return tex;
        }

        private void BuildProceduralWeatherAudio()
        {
            _rainClip = MakeFilteredNoiseClip("ProcRainLoop", 3.0f, 0.14f, 0.0f, 143);
            _windClip = MakeFilteredNoiseClip("ProcStormWindLoop", 4.0f, 0.05f, 1.0f, 271);
            _hailClip = MakeHailClip("ProcHailLoop", 2.5f, 511);
            _thunderClip = MakeThunderClip("ProcThunderBoom", 3.8f, 991);

            _rainAudio = CreateLoopSource("Audio_Rain", _rainClip);
            _windAudio = CreateLoopSource("Audio_StormWind", _windClip);
            _hailAudio = CreateLoopSource("Audio_Hail", _hailClip);

            var tGo = new GameObject("Audio_Thunder");
            tGo.transform.SetParent(transform, false);
            _thunderAudio = tGo.AddComponent<AudioSource>();
            _thunderAudio.spatialBlend = 0f;
            _thunderAudio.playOnAwake = false;
        }

        private AudioSource CreateLoopSource(string name, AudioClip clip)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.volume = 0f;
            src.spatialBlend = 0f;
            src.Play();
            return src;
        }

        private static AudioClip MakeFilteredNoiseClip(string name, float seconds, float alpha, float howlMode, int seed)
        {
            const int sr = 22050;
            int n = Mathf.RoundToInt(sr * seconds);
            var data = new float[n];
            var rng = new System.Random(seed);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (white - lp) * alpha;
                lp2 += (lp - lp2) * (alpha * 0.7f);
                float sample = lp2 * 1.8f;
                if (howlMode > 0.5f)
                {
                    float t = i / (float)sr;
                    float mod = 0.55f + 0.45f * Mathf.Sin(t * (2f * Mathf.PI / seconds) * 2f);
                    sample = sample * 1.4f * mod;
                }
                data[i] = Mathf.Clamp(sample, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeHailClip(string name, float seconds, int seed)
        {
            const int sr = 22050;
            int n = Mathf.RoundToInt(sr * seconds);
            var data = new float[n];
            var rng = new System.Random(seed);
            for (int i = 0; i < 420; i++)
            {
                int pos = rng.Next(0, n - 180);
                float amp = 0.25f + (float)rng.NextDouble() * 0.55f;
                float freq = 900f + (float)rng.NextDouble() * 1900f;
                for (int k = 0; k < 160; k++)
                {
                    float env = Mathf.Exp(-k / 24f);
                    data[pos + k] += Mathf.Sin(k * freq * 2f * Mathf.PI / sr) * env * amp;
                }
            }
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(data[i], -0.95f, 0.95f);
            var clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeThunderClip(string name, float seconds, int seed)
        {
            const int sr = 22050;
            int n = Mathf.RoundToInt(sr * seconds);
            var data = new float[n];
            var rng = new System.Random(seed);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 1.15f) * (0.65f + 0.35f * Mathf.Sin(t * 7.5f));
                if (t < 0.06f) env *= t / 0.06f;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (white - lp) * 0.045f;
                lp2 += (lp - lp2) * 0.032f;
                float crack = t < 0.22f ? white * Mathf.Exp(-t * 16f) * 0.6f : 0f;
                data[i] = Mathf.Clamp((lp2 * 4.8f + crack) * env, -0.98f, 0.98f);
            }
            var clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void CleanupRuntimeAssets()
        {
            if (_rainMat != null) Destroy(_rainMat);
            if (_hailMat != null) Destroy(_hailMat);
            if (_boltMat != null) Destroy(_boltMat);
            if (_streakTex != null) Destroy(_streakTex);
            if (_rainClip != null) Destroy(_rainClip);
            if (_windClip != null) Destroy(_windClip);
            if (_hailClip != null) Destroy(_hailClip);
            if (_thunderClip != null) Destroy(_thunderClip);
        }
    }
}
