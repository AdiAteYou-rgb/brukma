using System;
using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Simulates engine RPM, torque curve lookup, manual/automatic transmission shifting,
    /// and torque distribution across driven wheels.
    /// </summary>
    [Serializable]
    public sealed class DrivetrainController
    {
        [SerializeField] private EngineSpecConfig spec;
        [SerializeField] private bool startEngineRunning = true;
        [SerializeField] private bool startAutomatic = true;

        private float _shiftTimer;

        public EngineSpecConfig Spec => spec;
        public bool IsEngineRunning { get; private set; }
        public bool IsAutomatic { get; private set; }
        public int CurrentGear { get; private set; } = 1; // -1 = R, 0 = N, 1..N = forward
        public float CurrentRpm { get; private set; }
        public float EngineTorqueNm { get; private set; }

        public string GearDisplay => CurrentGear switch
        {
            -1 => "R",
            0 => "N",
            _ => CurrentGear.ToString()
        };

        public void Initialize(EngineSpecConfig overrideSpec = null)
        {
            if (overrideSpec != null)
            {
                spec = overrideSpec;
            }

            IsEngineRunning = startEngineRunning;
            IsAutomatic = startAutomatic;
            CurrentGear = 1;
            CurrentRpm = spec != null ? spec.IdleRpm : 900f;
            EngineTorqueNm = 0f;
            _shiftTimer = 0f;
        }

        public void ToggleIgnition()
        {
            IsEngineRunning = !IsEngineRunning;
            if (!IsEngineRunning)
            {
                EngineTorqueNm = 0f;
            }
        }

        public void ToggleTransmissionMode()
        {
            IsAutomatic = !IsAutomatic;
        }

        public void ShiftUp()
        {
            if (spec == null)
            {
                return;
            }

            int maxGear = spec.GearRatios.Length;
            if (CurrentGear < maxGear)
            {
                CurrentGear++;
                _shiftTimer = spec.ShiftCooldown;
            }
        }

        public void ShiftDown()
        {
            if (CurrentGear > -1)
            {
                CurrentGear--;
                _shiftTimer = spec != null ? spec.ShiftCooldown : 0.4f;
            }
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
            out float totalDrivenWheelTorqueNm,
            out float serviceBrakeInput)
        {
            totalDrivenWheelTorqueNm = 0f;
            serviceBrakeInput = rawBrake;

            if (spec == null)
            {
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
                    }

                    if (rawBrake > 0.25f && rawThrottle < 0.1f && forwardSpeedMs < 0.5f && _shiftTimer <= 0f)
                    {
                        CurrentGear = -1;
                        _shiftTimer = spec.ShiftCooldown * 0.6f;
                        effectiveThrottle = rawBrake;
                        serviceBrakeInput = 0f;
                    }
                }
            }

            float gearRatio = spec.GetGearRatio(CurrentGear);
            float combinedRatio = gearRatio * spec.FinalDriveRatio;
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
                if (CurrentRpm >= spec.UpshiftRpm && CurrentGear < spec.GearRatios.Length && effectiveThrottle > 0.15f)
                {
                    CurrentGear++;
                    _shiftTimer = spec.ShiftCooldown;
                }
                else if (CurrentRpm <= spec.DownshiftRpm && CurrentGear > 1)
                {
                    CurrentGear--;
                    _shiftTimer = spec.ShiftCooldown;
                }
            }

            if (!IsEngineRunning || CurrentGear == 0)
            {
                EngineTorqueNm = 0f;
                return;
            }

            float rpmNorm = Mathf.Clamp01(CurrentRpm / Mathf.Max(1f, spec.RedlineRpm));
            float curveMult = spec.TorqueCurve != null ? spec.TorqueCurve.Evaluate(rpmNorm) : 1f;
            float peakTorque = spec.PeakTorqueNm * curveMult;

            // Gentle rev limiter roll-off near redline.
            float revLimiter = CurrentRpm >= spec.RedlineRpm * 0.97f ? 0.15f : 1f;
            if (effectiveThrottle > 0.02f)
            {
                EngineTorqueNm = peakTorque * effectiveThrottle * revLimiter;
            }
            else
            {
                EngineTorqueNm = -Mathf.Sign(CurrentGear) * spec.EngineBrakingTorque * Mathf.Clamp01(Mathf.Abs(forwardSpeedMs) * 0.4f);
            }

            totalDrivenWheelTorqueNm = EngineTorqueNm * combinedRatio * spec.DrivetrainEfficiency;
        }
    }
}
