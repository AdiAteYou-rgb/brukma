using RoadTrip.Core;
using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Full procedural/layered vehicle audio controller for ModularVehicle:
    /// - 4-band RPM crossfaded engine loops + rev limiter flutter (pitch/tone adapted to 2-Stroke, I4, V8, Diesel)
    /// - Ignition start/fail/stop, gear shift clunks, backfire pops, handbrake ratchet, dual-tone horn
    /// - Speeding wind rush (low + high) &amp; surface-aware tire rolling/skidding/chirps (Asphalt, Dirt, Gravel, Mud)
    /// - Suspension soft/hard bumps, chassis impacts &amp; underbody scraping
    /// - Dynamic cabin low-pass muffling when seated with doors closed
    /// - Hinged panel latches, rusty hinge creaks, soft closes, and velocity-scaled slams
    /// </summary>
    [RequireComponent(typeof(ModularVehicle))]
    public sealed class VehicleAudioController : MonoBehaviour
    {
        [Header("Engine Loops")]
        [SerializeField] private AudioClip engineIdleLoop;
        [SerializeField] private AudioClip engineLowLoop;
        [SerializeField] private AudioClip engineMidLoop;
        [SerializeField] private AudioClip engineHighLoop;
        [SerializeField] private AudioClip engineRevLimiterLoop;

        [Header("Engine & Controls One-Shots")]
        [SerializeField] private AudioClip engineStartCrank;
        [SerializeField] private AudioClip engineStartFail;
        [SerializeField] private AudioClip engineStop;
        [SerializeField] private AudioClip engineGearShift;
        [SerializeField] private AudioClip engineGearGrind;
        [SerializeField] private AudioClip engineBackfirePop;
        [SerializeField] private AudioClip ignitionClick;
        [SerializeField] private AudioClip handbrakePull;
        [SerializeField] private AudioClip handbrakeRelease;
        [SerializeField] private AudioClip hornClip;

        [Header("Wind & Road Loops")]
        [SerializeField] private AudioClip windLowLoop;
        [SerializeField] private AudioClip windHighLoop;
        [SerializeField] private AudioClip tireRollAsphaltLoop;
        [SerializeField] private AudioClip tireRollDirtLoop;
        [SerializeField] private AudioClip tireRollGravelLoop;
        [SerializeField] private AudioClip tireRollMudLoop;

        [Header("Skids, Suspension & Impacts")]
        [SerializeField] private AudioClip tireSkidAsphaltLoop;
        [SerializeField] private AudioClip tireSkidGravelLoop;
        [SerializeField] private AudioClip tireSkidMudLoop;
        [SerializeField] private AudioClip[] tireSkidChirps = new AudioClip[0];
        [SerializeField] private AudioClip suspensionBumpSoft;
        [SerializeField] private AudioClip suspensionBumpHard;
        [SerializeField] private AudioClip vehicleScrapeLoop;
        [SerializeField] private AudioClip vehicleImpactSoft;
        [SerializeField] private AudioClip vehicleImpactHard;

        [Header("Doors, Hood & Trunk")]
        [SerializeField] private AudioClip doorOpenLatch;
        [SerializeField] private AudioClip doorCloseSoft;
        [SerializeField] private AudioClip[] doorSlams = new AudioClip[0];
        [SerializeField] private AudioClip[] doorCreaks = new AudioClip[0];
        [SerializeField] private AudioClip hoodOpenLatch;
        [SerializeField] private AudioClip hoodSlam;
        [SerializeField] private AudioClip trunkOpenLatch;
        [SerializeField] private AudioClip trunkSlam;

        [Header("Part Mounting")]
        [SerializeField] private AudioClip engineMountHeavy;
        [SerializeField] private AudioClip partSnapLatch;

        [Header("Mix Levels")]
        [SerializeField, Range(0f, 1.5f)] private float masterVolume = 0.90f;
        [SerializeField, Range(0f, 1f)] private float engineVolume = 0.72f;
        [SerializeField, Range(0f, 1f)] private float windVolume = 0.55f;
        [SerializeField, Range(0f, 1f)] private float roadVolume = 0.58f;
        [SerializeField, Range(0f, 1f)] private float skidVolume = 0.65f;
        [SerializeField, Range(0f, 1f)] private float panelVolume = 0.85f;
        [SerializeField, Range(0f, 1f)] private float impactVolume = 0.85f;

        [Header("Spatial")]
        [SerializeField, Min(1f)] private float minDistance = 3.5f;
        [SerializeField, Min(10f)] private float maxDistance = 75f;

        private ModularVehicle _vehicle;
        private VehicleHingedPart[] _hingedPanels = new VehicleHingedPart[0];

        // Continuous audio sources
        private AudioSource _engIdle;
        private AudioSource _engLow;
        private AudioSource _engMid;
        private AudioSource _engHigh;
        private AudioSource _engLimiter;
        private AudioLowPassFilter _engLowPass;

        private AudioSource _windLow;
        private AudioSource _windHigh;
        private AudioSource _rollAsphalt;
        private AudioSource _rollDirt;
        private AudioSource _rollGravel;
        private AudioSource _rollMud;

        private AudioSource _skidAsphalt;
        private AudioSource _skidGravel;
        private AudioSource _skidMud;
        private AudioSource _scrapeSource;
        private AudioSource _hornSource;

        // One-shot emitter sources
        private AudioSource _engineSfx;
        private AudioSource _chassisSfx;
        private AudioSource _panelSfx;

        // Runtime tracking state
        private float _spawnGraceTime;
        private bool _prevHandbrake;
        private bool _wasSkidding;
        private bool _hornHeld;
        private float _prevThrottle;
        private float _prevRpmNorm;
        private float _lastBackfireTime = -10f;
        private float _lastBumpTime = -10f;
        private float _lastImpactTime = -10f;
        private float _lastCreakTime = -10f;
        private float _scrapeTargetVol;
        private float _smoothedEngGain;
        private float _cabinCutoff = 22000f;
        private bool _eventsSubscribed;

        private void Awake()
        {
            _vehicle = GetComponent<ModularVehicle>();
            _hingedPanels = GetComponentsInChildren<VehicleHingedPart>(true);
            _spawnGraceTime = Time.time + 0.55f;

            Transform engAnchor = _vehicle.EngineSlot != null ? _vehicle.EngineSlot.transform : transform;

            _engIdle = Create3DSource("Audio_EngIdle", engAnchor, engineIdleLoop, loop: true);
            _engLow = Create3DSource("Audio_EngLow", engAnchor, engineLowLoop, loop: true);
            _engMid = Create3DSource("Audio_EngMid", engAnchor, engineMidLoop, loop: true);
            _engHigh = Create3DSource("Audio_EngHigh", engAnchor, engineHighLoop, loop: true);
            _engLimiter = Create3DSource("Audio_EngLimiter", engAnchor, engineRevLimiterLoop, loop: true);
            _engLowPass = _engIdle.gameObject.AddComponent<AudioLowPassFilter>();
            _engLowPass.cutoffFrequency = 22000f;

            _engineSfx = Create3DSource("Audio_EngineSfx", engAnchor, null, loop: false);
            _chassisSfx = Create3DSource("Audio_ChassisSfx", transform, null, loop: false);
            _panelSfx = Create3DSource("Audio_PanelSfx", transform, null, loop: false);

            _windLow = Create3DSource("Audio_WindLow", transform, windLowLoop, loop: true);
            _windHigh = Create3DSource("Audio_WindHigh", transform, windHighLoop, loop: true);

            _rollAsphalt = Create3DSource("Audio_RollAsphalt", transform, tireRollAsphaltLoop, loop: true);
            _rollDirt = Create3DSource("Audio_RollDirt", transform, tireRollDirtLoop, loop: true);
            _rollGravel = Create3DSource("Audio_RollGravel", transform, tireRollGravelLoop, loop: true);
            _rollMud = Create3DSource("Audio_RollMud", transform, tireRollMudLoop, loop: true);

            _skidAsphalt = Create3DSource("Audio_SkidAsphalt", transform, tireSkidAsphaltLoop, loop: true);
            _skidGravel = Create3DSource("Audio_SkidGravel", transform, tireSkidGravelLoop, loop: true);
            _skidMud = Create3DSource("Audio_SkidMud", transform, tireSkidMudLoop, loop: true);

            _scrapeSource = Create3DSource("Audio_Scrape", transform, vehicleScrapeLoop, loop: true);
            _hornSource = Create3DSource("Audio_Horn", engAnchor, hornClip, loop: true);
            _hornSource.minDistance = 6f;
            _hornSource.maxDistance = 120f;
        }

        private void Start()
        {
            StartLoopIfReady(_engIdle);
            StartLoopIfReady(_engLow);
            StartLoopIfReady(_engMid);
            StartLoopIfReady(_engHigh);
            StartLoopIfReady(_engLimiter);
            StartLoopIfReady(_windLow);
            StartLoopIfReady(_windHigh);
            StartLoopIfReady(_rollAsphalt);
            StartLoopIfReady(_rollDirt);
            StartLoopIfReady(_rollGravel);
            StartLoopIfReady(_rollMud);
            StartLoopIfReady(_skidAsphalt);
            StartLoopIfReady(_skidGravel);
            StartLoopIfReady(_skidMud);
            StartLoopIfReady(_scrapeSource);

            SubscribeEvents();
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void SubscribeEvents()
        {
            if (_eventsSubscribed || _vehicle == null)
            {
                return;
            }

            _eventsSubscribed = true;

            if (_vehicle.Drivetrain != null)
            {
                _vehicle.Drivetrain.GearChanged += HandleGearChanged;
                _vehicle.Drivetrain.EngineRunningChanged += HandleEngineRunningChanged;
                _vehicle.Drivetrain.IgnitionDenied += HandleIgnitionDenied;
            }

            if (_vehicle.EngineSlot != null)
            {
                _vehicle.EngineSlot.PartMounted += HandleEngineMounted;
                _vehicle.EngineSlot.PartDetached += HandleEngineDetached;
            }

            for (int i = 0; i < _hingedPanels.Length; i++)
            {
                VehicleHingedPart p = _hingedPanels[i];
                if (p == null)
                {
                    continue;
                }

                p.PanelUnlatched += HandlePanelUnlatched;
                p.PanelSlammed += HandlePanelSlammed;
                p.PanelMoved += HandlePanelMoved;
            }
        }

        private void UnsubscribeEvents()
        {
            if (!_eventsSubscribed || _vehicle == null)
            {
                return;
            }

            _eventsSubscribed = false;

            if (_vehicle.Drivetrain != null)
            {
                _vehicle.Drivetrain.GearChanged -= HandleGearChanged;
                _vehicle.Drivetrain.EngineRunningChanged -= HandleEngineRunningChanged;
                _vehicle.Drivetrain.IgnitionDenied -= HandleIgnitionDenied;
            }

            if (_vehicle.EngineSlot != null)
            {
                _vehicle.EngineSlot.PartMounted -= HandleEngineMounted;
                _vehicle.EngineSlot.PartDetached -= HandleEngineDetached;
            }

            for (int i = 0; i < _hingedPanels.Length; i++)
            {
                VehicleHingedPart p = _hingedPanels[i];
                if (p == null)
                {
                    continue;
                }

                p.PanelUnlatched -= HandlePanelUnlatched;
                p.PanelSlammed -= HandlePanelSlammed;
                p.PanelMoved -= HandlePanelMoved;
            }
        }

        public void SetHornHeld(bool held)
        {
            _hornHeld = held;
        }

        private void Update()
        {
            if (_vehicle == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            float absSpeed = Mathf.Abs(_vehicle.SpeedMs);
            float speedKmh = absSpeed * 3.6f;

            UpdateCabinMuffling(dt);
            UpdateEngineLoops(dt);
            UpdateHandbrake();
            UpdateHorn(dt);
            UpdateWindAndRoadLoops(speedKmh, dt);
            UpdateSkidsAndBumps(absSpeed, dt);

            if (_scrapeSource != null)
            {
                _scrapeSource.volume = Mathf.MoveTowards(_scrapeSource.volume, _scrapeTargetVol * masterVolume, dt * 6f);
                _scrapeTargetVol = Mathf.MoveTowards(_scrapeTargetVol, 0f, dt * 3f);
            }
        }

        public void RefreshHingedPanels()
        {
            if (_eventsSubscribed)
            {
                for (int i = 0; i < _hingedPanels.Length; i++)
                {
                    VehicleHingedPart p = _hingedPanels[i];
                    if (p == null) continue;
                    p.PanelUnlatched -= HandlePanelUnlatched;
                    p.PanelSlammed -= HandlePanelSlammed;
                    p.PanelMoved -= HandlePanelMoved;
                }
            }

            _hingedPanels = GetComponentsInChildren<VehicleHingedPart>(true);

            if (_eventsSubscribed)
            {
                for (int i = 0; i < _hingedPanels.Length; i++)
                {
                    VehicleHingedPart p = _hingedPanels[i];
                    if (p == null) continue;
                    p.PanelUnlatched += HandlePanelUnlatched;
                    p.PanelSlammed += HandlePanelSlammed;
                    p.PanelMoved += HandlePanelMoved;
                }
            }
        }

        private bool IsCabinOpen()
        {
            for (int i = 0; i < _hingedPanels.Length; i++)
            {
                if (_hingedPanels[i] != null && _hingedPanels[i].OpenNormalized > 0.12f)
                {
                    return true;
                }
            }
            VehicleWindowController[] windows = GetComponentsInChildren<VehicleWindowController>(true);
            for (int i = 0; i < windows.Length; i++)
            {
                if (windows[i] != null && windows[i].OpenNormalized > 0.12f)
                {
                    return true;
                }
            }
            return false;
        }

        private void UpdateCabinMuffling(float dt)
        {
            bool anyOpen = IsCabinOpen();
            float targetCutoff = (_vehicle.IsDriverSeated && !anyOpen) ? 2800f : 22000f;
            _cabinCutoff = Mathf.Lerp(_cabinCutoff, targetCutoff, dt * 7f);
            if (_engLowPass != null)
            {
                _engLowPass.cutoffFrequency = _cabinCutoff;
            }
        }

        private void UpdateEngineLoops(float dt)
        {
            bool running = _vehicle.HasEngine && _vehicle.IsEngineRunning;
            EngineSpecConfig spec = _vehicle.Drivetrain != null ? _vehicle.Drivetrain.Spec : null;

            float redline = spec != null ? Mathf.Max(1500f, spec.RedlineRpm) : 5000f;
            float idle = spec != null ? spec.IdleRpm : 900f;
            float rpm = _vehicle.CurrentRpm;
            float rpmNorm = Mathf.Clamp01((rpm - idle * 0.6f) / Mathf.Max(500f, redline - idle * 0.6f));

            // Adapt pitch & character dynamically to each of the 4 swappable engines!
            float enginePitchBase = 1.0f;
            float volBoost = 1.0f;
            if (spec != null)
            {
                if (spec.FuelType == EngineFuelType.Diesel || spec.DisplacementLiters > 7f)
                {
                    enginePitchBase = 0.56f;
                    volBoost = 1.2f;
                }
                else if (spec.DisplacementLiters > 4f)
                {
                    // Big-block V8 rumble
                    enginePitchBase = 0.68f;
                    volBoost = 1.18f;
                }
                else if (spec.DisplacementLiters > 1.2f)
                {
                    // Smooth 1.8L Inline-4
                    enginePitchBase = 0.90f;
                    volBoost = 1.05f;
                }
            }

            float targetGain = running ? (engineVolume * masterVolume * volBoost * (0.72f + 0.28f * _vehicle.CurrentThrottle)) : 0f;
            _smoothedEngGain = Mathf.MoveTowards(_smoothedEngGain, targetGain, dt * (running ? 4.5f : 6.0f));

            // Smooth 4-band triangular crossfade across RPM range.
            float wIdle = Mathf.Clamp01(1f - rpmNorm * 3.0f);
            float wLow = Mathf.Clamp01(1f - Mathf.Abs(rpmNorm - 0.30f) / 0.32f);
            float wMid = Mathf.Clamp01(1f - Mathf.Abs(rpmNorm - 0.62f) / 0.32f);
            float wHigh = Mathf.Clamp01((rpmNorm - 0.68f) / 0.32f);

            float sum = wIdle + wLow + wMid + wHigh;
            if (sum > 0.001f)
            {
                wIdle /= sum;
                wLow /= sum;
                wMid /= sum;
                wHigh /= sum;
            }

            float pitchScale = rpm / Mathf.Max(500f, idle);
            if (_engIdle != null)
            {
                _engIdle.volume = _smoothedEngGain * wIdle;
                _engIdle.pitch = Mathf.Clamp(enginePitchBase * Mathf.Lerp(0.88f, 1.45f, rpmNorm * 2.2f), 0.45f, 2.2f);
            }
            if (_engLow != null)
            {
                _engLow.volume = _smoothedEngGain * wLow;
                _engLow.pitch = Mathf.Clamp(enginePitchBase * (0.55f + pitchScale * 0.22f), 0.45f, 2.3f);
            }
            if (_engMid != null)
            {
                _engMid.volume = _smoothedEngGain * wMid;
                _engMid.pitch = Mathf.Clamp(enginePitchBase * (0.62f + rpmNorm * 0.68f), 0.48f, 2.4f);
            }
            if (_engHigh != null)
            {
                _engHigh.volume = _smoothedEngGain * wHigh;
                _engHigh.pitch = Mathf.Clamp(enginePitchBase * (0.70f + rpmNorm * 0.56f), 0.52f, 2.5f);
            }
            if (_engLimiter != null)
            {
                bool limiter = running && _vehicle.Drivetrain != null && _vehicle.Drivetrain.IsRevLimiterActive;
                float targetLim = limiter ? (engineVolume * masterVolume * 0.9f) : 0f;
                _engLimiter.volume = Mathf.MoveTowards(_engLimiter.volume, targetLim, dt * 14f);
                _engLimiter.pitch = Mathf.Clamp(enginePitchBase * 1.05f, 0.5f, 1.4f);
            }

            // Occasional overrun backfire pop when lifting sharply off high RPM.
            if (running && engineBackfirePop != null && _prevThrottle > 0.65f && _vehicle.CurrentThrottle < 0.08f && _prevRpmNorm > 0.72f)
            {
                if (Time.time - _lastBackfireTime > 2.2f && Random.value < 0.45f)
                {
                    _lastBackfireTime = Time.time;
                    _engineSfx.pitch = Random.Range(0.90f, 1.08f);
                    _engineSfx.PlayOneShot(engineBackfirePop, masterVolume * 0.68f);
                }
            }

            _prevThrottle = _vehicle.CurrentThrottle;
            _prevRpmNorm = rpmNorm;
        }

        private void UpdateHandbrake()
        {
            bool hb = _vehicle.IsHandbrakeHeld;
            if (hb == _prevHandbrake)
            {
                return;
            }

            _prevHandbrake = hb;
            AudioClip clip = hb ? handbrakePull : handbrakeRelease;
            if (clip != null && _chassisSfx != null)
            {
                _chassisSfx.pitch = Random.Range(0.96f, 1.05f);
                _chassisSfx.PlayOneShot(clip, masterVolume * 0.55f);
            }
        }

        private void UpdateHorn(float dt)
        {
            if (_hornSource == null || hornClip == null)
            {
                return;
            }

            bool active = _vehicle.IsDriverSeated && _hornHeld;
            if (active && !_hornSource.isPlaying)
            {
                _hornSource.volume = masterVolume * 0.72f;
                _hornSource.Play();
            }
            else if (!active && _hornSource.isPlaying)
            {
                _hornSource.volume = Mathf.MoveTowards(_hornSource.volume, 0f, dt * 18f);
                if (_hornSource.volume <= 0.01f)
                {
                    _hornSource.Stop();
                }
            }
        }

        private void UpdateWindAndRoadLoops(float speedKmh, float dt)
        {
            float speed01 = Mathf.Clamp01(speedKmh / 115f);
            float openWindBoost = IsCabinOpen() ? 1.45f : 1.0f;

            if (_windLow != null)
            {
                float target = Mathf.Clamp01(speedKmh / 45f) * (1f - speed01 * 0.45f) * windVolume * masterVolume * openWindBoost;
                _windLow.volume = Mathf.Lerp(_windLow.volume, target, dt * 5f);
                _windLow.pitch = Mathf.Lerp(0.82f, 1.15f, speed01);
            }

            if (_windHigh != null)
            {
                float target = Mathf.Pow(Mathf.Clamp01((speedKmh - 28f) / 90f), 1.35f) * windVolume * masterVolume * openWindBoost;
                _windHigh.volume = Mathf.Lerp(_windHigh.volume, target, dt * 5f);
                _windHigh.pitch = Mathf.Lerp(0.88f, 1.28f, speed01);
            }

            // Aggregate grounded wheel surface weights.
            WheelSuspensionModule[] wheels = _vehicle.Wheels;
            float wAsph = 0f, wDirt = 0f, wGrav = 0f, wMud = 0f;
            int grounded = 0;

            if (wheels != null)
            {
                for (int i = 0; i < wheels.Length; i++)
                {
                    WheelSuspensionModule w = wheels[i];
                    if (w == null || !w.IsGrounded)
                    {
                        continue;
                    }

                    grounded++;
                    switch (w.CurrentSurface)
                    {
                        case SurfaceType.Asphalt: wAsph += 1f; break;
                        case SurfaceType.Gravel: wGrav += 1f; break;
                        case SurfaceType.Mud: wMud += 1f; break;
                        default: wDirt += 1f; break;
                    }
                }
            }

            float inv = grounded > 0 ? 1f / grounded : 0f;
            float rollSpeedGain = Mathf.Clamp01(speedKmh / 40f) * roadVolume * masterVolume;
            float rollPitch = Mathf.Lerp(0.76f, 1.32f, speed01);

            LerpLoop(_rollAsphalt, rollSpeedGain * wAsph * inv, rollPitch, dt);
            LerpLoop(_rollDirt, rollSpeedGain * wDirt * inv, rollPitch, dt);
            LerpLoop(_rollGravel, rollSpeedGain * wGrav * inv, rollPitch, dt);
            LerpLoop(_rollMud, rollSpeedGain * wMud * inv, rollPitch * 0.92f, dt);
        }

        private void UpdateSkidsAndBumps(float absSpeedMs, float dt)
        {
            WheelSuspensionModule[] wheels = _vehicle.Wheels;
            if (wheels == null || wheels.Length == 0)
            {
                return;
            }

            float maxSkid = 0f;
            SurfaceType skidSurface = SurfaceType.Asphalt;
            float maxBumpVel = 0f;

            for (int i = 0; i < wheels.Length; i++)
            {
                WheelSuspensionModule w = wheels[i];
                if (w == null || !w.IsGrounded)
                {
                    continue;
                }

                float latSkid = Mathf.InverseLerp(2.1f, 7.5f, w.LateralSlipSpeed);
                float lockupSkid = (absSpeedMs > 3.0f && w.AppliedBrakeTorqueNm > 700f)
                    ? Mathf.Clamp01((absSpeedMs - 2.0f) / 10f) * 0.85f
                    : 0f;
                float wheelSkid = Mathf.Max(latSkid, lockupSkid);
                if (wheelSkid > maxSkid)
                {
                    maxSkid = wheelSkid;
                    skidSurface = w.CurrentSurface;
                }

                if (w.CompressionVelocity > maxBumpVel)
                {
                    maxBumpVel = w.CompressionVelocity;
                }
            }

            float skidGain = maxSkid * skidVolume * masterVolume;
            LerpLoop(_skidAsphalt, skidSurface == SurfaceType.Asphalt ? skidGain : 0f, Mathf.Lerp(0.92f, 1.18f, maxSkid), dt, 10f);
            LerpLoop(_skidGravel, (skidSurface == SurfaceType.Gravel || skidSurface == SurfaceType.Dirt || skidSurface == SurfaceType.Grass) ? skidGain : 0f, Mathf.Lerp(0.90f, 1.12f, maxSkid), dt, 10f);
            LerpLoop(_skidMud, skidSurface == SurfaceType.Mud ? skidGain : 0f, Mathf.Lerp(0.92f, 1.15f, maxSkid), dt, 10f);

            bool skiddingNow = maxSkid > 0.35f && skidSurface == SurfaceType.Asphalt;
            if (skiddingNow && !_wasSkidding && tireSkidChirps != null && tireSkidChirps.Length > 0 && _chassisSfx != null)
            {
                AudioClip chirp = tireSkidChirps[Random.Range(0, tireSkidChirps.Length)];
                if (chirp != null)
                {
                    _chassisSfx.pitch = Random.Range(0.93f, 1.09f);
                    _chassisSfx.PlayOneShot(chirp, skidVolume * masterVolume * 0.55f);
                }
            }
            _wasSkidding = skiddingNow;

            // Suspension compression thumps (skip initial spawn drop settle).
            if (Time.time > _spawnGraceTime && maxBumpVel > 0.85f && Time.time - _lastBumpTime > 0.16f && _chassisSfx != null)
            {
                _lastBumpTime = Time.time;
                bool hard = maxBumpVel > 2.35f;
                AudioClip clip = hard ? suspensionBumpHard : suspensionBumpSoft;
                if (clip != null)
                {
                    float norm = Mathf.Clamp01(Mathf.InverseLerp(0.85f, 3.8f, maxBumpVel));
                    _chassisSfx.pitch = Random.Range(0.92f, 1.08f);
                    _chassisSfx.PlayOneShot(clip, Mathf.Lerp(0.32f, 0.90f, norm) * impactVolume * masterVolume);
                }
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (Time.time < _spawnGraceTime || Time.time - _lastImpactTime < 0.14f || _chassisSfx == null)
            {
                return;
            }

            float speed = collision.relativeVelocity.magnitude;
            if (speed < 1.2f)
            {
                return;
            }

            _lastImpactTime = Time.time;
            bool hard = speed >= 6.0f;
            AudioClip clip = hard ? vehicleImpactHard : vehicleImpactSoft;
            if (clip != null)
            {
                float vol = Mathf.Clamp01(Mathf.InverseLerp(1.2f, 14.0f, speed));
                _chassisSfx.pitch = Random.Range(0.90f, 1.08f);
                _chassisSfx.PlayOneShot(clip, Mathf.Lerp(0.28f, 1.0f, vol) * impactVolume * masterVolume);
            }
        }

        private void OnCollisionStay(Collision collision)
        {
            if (Time.time < _spawnGraceTime)
            {
                return;
            }

            float speed = collision.relativeVelocity.magnitude;
            if (speed > 2.2f)
            {
                _scrapeTargetVol = Mathf.Clamp01(Mathf.InverseLerp(2.2f, 12.0f, speed)) * 0.55f;
            }
        }

        private void HandleGearChanged(int prevGear, int nextGear)
        {
            if (Time.time < _spawnGraceTime || _engineSfx == null || engineGearShift == null)
            {
                return;
            }

            _engineSfx.pitch = Random.Range(0.93f, 1.08f);
            _engineSfx.PlayOneShot(engineGearShift, masterVolume * 0.62f);
        }

        private void HandleEngineRunningChanged(bool isRunning)
        {
            if (Time.time < _spawnGraceTime || _engineSfx == null)
            {
                return;
            }

            if (ignitionClick != null)
            {
                _engineSfx.pitch = Random.Range(0.97f, 1.04f);
                _engineSfx.PlayOneShot(ignitionClick, masterVolume * 0.55f);
            }

            AudioClip clip = isRunning ? engineStartCrank : engineStop;
            if (clip != null)
            {
                _engineSfx.pitch = GetEngineSfxPitch();
                _engineSfx.PlayOneShot(clip, masterVolume * 0.85f);
            }
        }

        private void HandleIgnitionDenied()
        {
            if (_engineSfx == null)
            {
                return;
            }

            if (ignitionClick != null)
            {
                _engineSfx.pitch = 1.0f;
                _engineSfx.PlayOneShot(ignitionClick, masterVolume * 0.65f);
            }

            if (engineStartFail != null)
            {
                _engineSfx.pitch = 1.0f;
                _engineSfx.PlayOneShot(engineStartFail, masterVolume * 0.60f);
            }
        }

        private void HandleEngineMounted(VehiclePartSlot slot, VehiclePart part)
        {
            if (Time.time < _spawnGraceTime || _engineSfx == null)
            {
                return;
            }

            if (engineMountHeavy != null)
            {
                _engineSfx.pitch = Mathf.Lerp(1.08f, 0.78f, Mathf.InverseLerp(40f, 240f, part.MassKg));
                _engineSfx.PlayOneShot(engineMountHeavy, masterVolume * 0.78f);
            }

            if (partSnapLatch != null)
            {
                _engineSfx.pitch = 1.0f;
                _engineSfx.PlayOneShot(partSnapLatch, masterVolume * 0.65f);
            }
        }

        private void HandleEngineDetached(VehiclePartSlot slot, VehiclePart part)
        {
            if (Time.time < _spawnGraceTime || _engineSfx == null || partSnapLatch == null)
            {
                return;
            }

            _engineSfx.pitch = 0.88f;
            _engineSfx.PlayOneShot(partSnapLatch, masterVolume * 0.60f);
        }

        private void HandlePanelUnlatched(VehicleHingedPart panel)
        {
            if (_panelSfx == null)
            {
                return;
            }

            AudioClip clip = panel.PanelKind switch
            {
                HingedPanelKind.Hood => hoodOpenLatch,
                HingedPanelKind.Trunk => trunkOpenLatch,
                _ => doorOpenLatch
            };

            if (clip != null)
            {
                _panelSfx.transform.position = panel.transform.position;
                _panelSfx.pitch = Random.Range(0.94f, 1.06f);
                _panelSfx.PlayOneShot(clip, panelVolume * masterVolume);
            }
        }

        private void HandlePanelSlammed(VehicleHingedPart panel, float angularSpeedDeg)
        {
            if (_panelSfx == null)
            {
                return;
            }

            bool hard = angularSpeedDeg > 55f;
            AudioClip clip;
            if (panel.PanelKind == HingedPanelKind.Hood)
            {
                clip = hoodSlam;
            }
            else if (panel.PanelKind == HingedPanelKind.Trunk)
            {
                clip = trunkSlam;
            }
            else if (hard && doorSlams != null && doorSlams.Length > 0)
            {
                clip = doorSlams[Random.Range(0, doorSlams.Length)];
            }
            else
            {
                clip = doorCloseSoft;
            }

            if (clip != null)
            {
                float vol = Mathf.Lerp(0.45f, 1.0f, Mathf.InverseLerp(12f, 130f, angularSpeedDeg));
                _panelSfx.transform.position = panel.transform.position;
                _panelSfx.pitch = Random.Range(0.94f, 1.06f);
                _panelSfx.PlayOneShot(clip, vol * panelVolume * masterVolume);
            }
        }

        private void HandlePanelMoved(VehicleHingedPart panel, float angularSpeedDeg)
        {
            if (_panelSfx == null || doorCreaks == null || doorCreaks.Length == 0)
            {
                return;
            }

            if (angularSpeedDeg < 18f || Time.time - _lastCreakTime < 0.72f)
            {
                return;
            }

            if (Random.value > 0.35f)
            {
                return;
            }

            _lastCreakTime = Time.time;
            AudioClip creak = doorCreaks[Random.Range(0, doorCreaks.Length)];
            if (creak != null)
            {
                _panelSfx.transform.position = panel.transform.position;
                _panelSfx.pitch = Random.Range(0.88f, 1.12f);
                _panelSfx.PlayOneShot(creak, 0.28f * panelVolume * masterVolume);
            }
        }

        private float GetEngineSfxPitch()
        {
            EngineSpecConfig spec = _vehicle.Drivetrain != null ? _vehicle.Drivetrain.Spec : null;
            if (spec == null)
            {
                return 1f;
            }

            if (spec.FuelType == EngineFuelType.Diesel || spec.DisplacementLiters > 7f) return 0.72f;
            if (spec.DisplacementLiters > 4f) return 0.82f;
            if (spec.DisplacementLiters > 1.2f) return 0.96f;
            return 1.0f;
        }

        private AudioSource Create3DSource(string childName, Transform parent, AudioClip clip, bool loop)
        {
            GameObject go = new GameObject(childName);
            go.transform.SetParent(parent, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = loop;
            src.playOnAwake = false;
            src.spatialBlend = 1.0f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = minDistance;
            src.maxDistance = maxDistance;
            src.dopplerLevel = loop ? 0.35f : 0.1f;
            src.volume = loop ? 0f : 1f;
            return src;
        }

        private static void StartLoopIfReady(AudioSource src)
        {
            if (src != null && src.clip != null && !src.isPlaying)
            {
                src.volume = 0f;
                src.Play();
            }
        }

        private static void LerpLoop(AudioSource src, float targetVol, float targetPitch, float dt, float rate = 6f)
        {
            if (src == null || src.clip == null)
            {
                return;
            }

            src.volume = Mathf.Lerp(src.volume, targetVol, dt * rate);
            src.pitch = Mathf.Lerp(src.pitch, targetPitch, dt * rate);
        }
    }
}
