using System;
using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Simulates engine RPM, torque curve lookup, manual/automatic transmission shifting,
    /// and torque distribution across driven wheels. Supports hot-swapping or removing the engine.
    /// </summary>
    [Serializable]
    public sealed class DrivetrainController
    {
        [SerializeField] private EngineSpecConfig spec;
        [SerializeField] private bool startEngineRunning = true;
        [SerializeField] private bool startAutomatic = true;

        private float _shiftTimer;
        private int _maxForwardGears = 4;
        private float _lastThrottleNoticeTime = -10f;

        public EngineSpecConfig Spec => spec;
        public bool HasEngine => spec != null;
        public bool IsEngineRunning { get; private set; }
        public bool IsAutomatic { get; private set; }
        public int CurrentGear { get; private set; } = 1; // -1 = R, 0 = N, 1..N = forward
        public float CurrentRpm { get; private set; }
        public float EngineTorqueNm { get; private set; }
        public bool IsRevLimiterActive { get; private set; }
        public string LastStatusMessage { get; private set; } = string.Empty;
        public float LastStatusMessageTime { get; private set; } = -100f;

        public event Action<int, int> GearChanged;
        public event Action<bool> EngineRunningChanged;
        public event Action IgnitionDenied;

        public string GearDisplay => CurrentGear switch
        {
            -1 => "R",
            0 => "N",
            _ => CurrentGear.ToString()
        };

        public void Initialize(EngineSpecConfig overrideSpec = null, bool? runOverride = null, bool clearSpecIfNull = false)
        {
            if (overrideSpec != null || clearSpecIfNull)
            {
                spec = overrideSpec;
            }

            IsAutomatic = startAutomatic;
            CurrentGear = 1;
            EngineTorqueNm = 0f;
            _shiftTimer = 0f;

            if (spec == null)
            {
                IsEngineRunning = false;
                CurrentRpm = 0f;
            }
            else
            {
                IsEngineRunning = runOverride ?? startEngineRunning;
                CurrentRpm = IsEngineRunning ? spec.IdleRpm : 0f;
            }
        }

        public void SetEngineSpec(EngineSpecConfig newSpec, bool startRunning = false)
        {
            spec = newSpec;
            EngineTorqueNm = 0f;
            _shiftTimer = 0f;

            if (spec == null)
            {
                IsEngineRunning = false;
                CurrentRpm = 0f;
                SetStatusMessage("Engine removed");
            }
            else
            {
                IsEngineRunning = startRunning;
                CurrentRpm = startRunning ? spec.IdleRpm : 0f;
                SetStatusMessage($"Mounted {spec.EngineName}");
            }
        }

        public void ClearEngineSpec()
        {
            SetEngineSpec(null, false);
        }

        public bool TryStartEngine()
        {
            if (spec == null)
            {
                IsEngineRunning = false;
                EngineTorqueNm = 0f;
                SetStatusMessage("Cannot start: No engine installed!");
                IgnitionDenied?.Invoke();
                return false;
            }

            bool wasRunning = IsEngineRunning;
            IsEngineRunning = true;
            CurrentRpm = Mathf.Max(CurrentRpm, spec.IdleRpm);
            SetStatusMessage($"Started {spec.EngineName}");
            if (!wasRunning)
            {
                EngineRunningChanged?.Invoke(true);
            }
            return true;
        }

        public void ToggleIgnition()
        {
            if (spec == null)
            {
                IsEngineRunning = false;
                EngineTorqueNm = 0f;
                SetStatusMessage("Cannot start: No engine installed!");
                IgnitionDenied?.Invoke();
                return;
            }

            IsEngineRunning = !IsEngineRunning;
            if (!IsEngineRunning)
            {
                EngineTorqueNm = 0f;
                SetStatusMessage("Engine stopped");
            }
            else
            {
                CurrentRpm = Mathf.Max(CurrentRpm, spec.IdleRpm);
                SetStatusMessage("Engine started");
            }

            EngineRunningChanged?.Invoke(IsEngineRunning);
        }

        public void DenyIgnition(string reason)
        {
            IsEngineRunning = false;
            EngineTorqueNm = 0f;
            SetStatusMessage(reason);
            IgnitionDenied?.Invoke();
        }

        public void ForceStall(string reason)
        {
            bool wasRunning = IsEngineRunning;
            IsEngineRunning = false;
            EngineTorqueNm = 0f;
            SetStatusMessage(reason);
            if (wasRunning)
            {
                EngineRunningChanged?.Invoke(false);
            }
        }

        public void ToggleTransmissionMode()
        {
            IsAutomatic = !IsAutomatic;
        }

        public void ShiftUp()
        {
            if (CurrentGear < _maxForwardGears)
            {
                int prev = CurrentGear;
                CurrentGear++;
                _shiftTimer = spec != null ? spec.ShiftCooldown : 0.4f;
                GearChanged?.Invoke(prev, CurrentGear);
            }
        }

        public void ShiftDown()
        {
            if (CurrentGear > -1)
            {
                int prev = CurrentGear;
                CurrentGear--;
                _shiftTimer = spec != null ? spec.ShiftCooldown : 0.4f;
                GearChanged?.Invoke(prev, CurrentGear);
            }
        }

        private void SetStatusMessage(string msg)
        {
            LastStatusMessage = msg;
            LastStatusMessageTime = Time.unscaledTime;
        }

        /// <summary>
        /// Steps RPM and gearbox logic, returning total torque delivered to ALL driven wheels combined (Nm)
        /// along with effective braking intensity (0..1) when throttle/brake oppose travel direction.
        /// </summary>
        public void Step(
            float rawThrottle,
            float rawBrake,
            float avgDrivenWheelRadPerSec,
            float forwardSpeedMs,
            float fixedDt,
            VehiclePhysicsConfig chassisConfig,
            out float totalDrivenWheelTorqueNm,
            out float serviceBrakeInput,
            float fuelPowerMultiplier = 1f)
        {
            totalDrivenWheelTorqueNm = 0f;
            serviceBrakeInput = rawBrake;

            bool useChassisGears = chassisConfig != null && chassisConfig.GearRatios != null && chassisConfig.GearRatios.Length > 0;
            if (useChassisGears)
            {
                _maxForwardGears = chassisConfig.GearRatios.Length;
            }
            else if (spec != null && spec.GearRatios != null && spec.GearRatios.Length > 0)
            {
                _maxForwardGears = spec.GearRatios.Length;
            }

            if (spec == null)
            {
                IsEngineRunning = false;
                CurrentRpm = Mathf.Lerp(CurrentRpm, 0f, fixedDt * 8f);
                if (CurrentRpm < 1f)
                {
                    CurrentRpm = 0f;
                }

                EngineTorqueNm = 0f;
                if (rawThrottle > 0.25f && (Time.unscaledTime - _lastThrottleNoticeTime) > 1.5f)
                {
                    _lastThrottleNoticeTime = Time.unscaledTime;
                    SetStatusMessage("No engine installed!");
                }

                return;
            }

            if (_shiftTimer > 0f)
            {
                _shiftTimer -= fixedDt;
            }

            float effectiveThrottle = rawThrottle;

            if (IsAutomatic)
            {
                // Intuitive auto-reverse: holding brake while stopped engages reverse,
                // pressing throttle while stopped/reversing shifts back to 1st.
                if (CurrentGear == -1)
                {
                    if (rawThrottle > 0.1f && forwardSpeedMs > -0.6f)
                    {
                        CurrentGear = 1;
                        _shiftTimer = spec.ShiftCooldown * 0.6f;
                        GearChanged?.Invoke(-1, 1);
                    }
                    else
                    {
                        effectiveThrottle = rawBrake;
                        serviceBrakeInput = rawThrottle;
                    }
                }
                else
                {
                    if (CurrentGear == 0 && rawThrottle > 0.1f)
                    {
                        CurrentGear = 1;
                        GearChanged?.Invoke(0, 1);
                    }

                    if (rawBrake > 0.25f && rawThrottle < 0.1f && forwardSpeedMs < 0.5f && _shiftTimer <= 0f)
                    {
                        int prev = CurrentGear;
                        CurrentGear = -1;
                        _shiftTimer = spec.ShiftCooldown * 0.6f;
                        effectiveThrottle = rawBrake;
                        serviceBrakeInput = 0f;
                        GearChanged?.Invoke(prev, -1);
                    }
                }
            }

            float gearRatio = useChassisGears ? chassisConfig.GetGearRatio(CurrentGear) : spec.GetGearRatio(CurrentGear);
            float finalDrive = useChassisGears ? chassisConfig.FinalDriveRatio : spec.FinalDriveRatio;
            float efficiency = useChassisGears ? chassisConfig.DrivetrainEfficiency : spec.DrivetrainEfficiency;
            float combinedRatio = gearRatio * finalDrive;
            float wheelRpm = avgDrivenWheelRadPerSec * 60f / (2f * Mathf.PI);

            float targetRpm = IsEngineRunning ? spec.IdleRpm : 0f;
            if (IsEngineRunning && CurrentGear != 0)
            {
                float coupledRpm = Mathf.Abs(wheelRpm * combinedRatio);
                // Smooth clutch slip floor near launch so small 2-stroke engines pull cleanly off the line.
                float launchFloor = Mathf.Lerp(spec.IdleRpm, spec.IdleRpm + 1250f, effectiveThrottle);
                targetRpm = Mathf.Max(coupledRpm, launchFloor);
            }
            else if (IsEngineRunning && CurrentGear == 0)
            {
                targetRpm = Mathf.Lerp(spec.IdleRpm, spec.RedlineRpm * 0.92f, effectiveThrottle);
            }

            CurrentRpm = Mathf.Lerp(CurrentRpm, Mathf.Clamp(targetRpm, 0f, spec.RedlineRpm), fixedDt * 10f);

            if (IsAutomatic && IsEngineRunning && _shiftTimer <= 0f && CurrentGear >= 1)
            {
                if (CurrentRpm >= spec.UpshiftRpm && CurrentGear < _maxForwardGears && effectiveThrottle > 0.15f)
                {
                    int prev = CurrentGear;
                    CurrentGear++;
                    _shiftTimer = spec.ShiftCooldown;
                    GearChanged?.Invoke(prev, CurrentGear);
                }
                else if (CurrentRpm <= spec.DownshiftRpm && CurrentGear > 1)
                {
                    int prev = CurrentGear;
                    CurrentGear--;
                    _shiftTimer = spec.ShiftCooldown;
                    GearChanged?.Invoke(prev, CurrentGear);
                }
            }

            if (!IsEngineRunning || CurrentGear == 0)
            {
                EngineTorqueNm = 0f;
                IsRevLimiterActive = false;
                return;
            }

            float rpmNorm = Mathf.Clamp01(CurrentRpm / Mathf.Max(1f, spec.RedlineRpm));
            float curveMult = spec.TorqueCurve != null ? spec.TorqueCurve.Evaluate(rpmNorm) : 1f;
            float peakTorque = spec.PeakTorqueNm * curveMult;

            // Gentle rev limiter roll-off near redline.
            IsRevLimiterActive = CurrentRpm >= spec.RedlineRpm * 0.97f && effectiveThrottle > 0.1f;
            float revLimiter = CurrentRpm >= spec.RedlineRpm * 0.97f ? 0.15f : 1f;
            float powerScale = Mathf.Clamp01(fuelPowerMultiplier);
            if (effectiveThrottle > 0.02f)
            {
                EngineTorqueNm = peakTorque * effectiveThrottle * revLimiter * powerScale;
                totalDrivenWheelTorqueNm = EngineTorqueNm * combinedRatio * efficiency;
            }
            else
            {
                float speedMag = Mathf.Abs(forwardSpeedMs);
                if (speedMag > 0.05f)
                {
                    float brakeMag = spec.EngineBrakingTorque * Mathf.Clamp01(speedMag * 0.4f);
                    EngineTorqueNm = -brakeMag;
                    // Engine braking must ALWAYS oppose actual travel direction (forward OR reverse).
                    totalDrivenWheelTorqueNm = -Mathf.Sign(forwardSpeedMs) * brakeMag * Mathf.Abs(combinedRatio) * efficiency;
                }
                else
                {
                    EngineTorqueNm = 0f;
                    totalDrivenWheelTorqueNm = 0f;
                }
            }

            if (powerScale < 0.85f && effectiveThrottle > 0.1f)
            {
                CurrentRpm = Mathf.Lerp(CurrentRpm, CurrentRpm * Mathf.Lerp(0.72f, 1.0f, powerScale / 0.85f), fixedDt * 6f);
            }
        }
    }
}
