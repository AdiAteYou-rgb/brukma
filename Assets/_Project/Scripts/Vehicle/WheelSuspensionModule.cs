using RoadTrip.Core;
using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Custom zero-GC SphereCast suspension and tire friction module for a single wheel socket.
    /// Supports modular WheelHubSlot -> WheelRimPart -> (TireSlot -> WheelTirePart, HubcapSlot -> HubcapPart),
    /// dynamic radius, grip degradation, rolling resistance, and live tire wear accumulation.
    /// </summary>
    public sealed class WheelSuspensionModule : MonoBehaviour
    {
        [Header("Axle Role")]
        [SerializeField] private bool isFrontAxle = true;
        [SerializeField] private bool isSteerable = true;
        [SerializeField] private bool isDriven = true;
        [SerializeField] private bool isLeftSide = true;

        [Header("Visual Pivots & Modular Hub")]
        [SerializeField] private Transform steerPivot;
        [SerializeField] private Transform spinPivot;
        [SerializeField] private VehiclePartSlot wheelHubSlot;

        private readonly RaycastHit[] _hitBuffer = new RaycastHit[8];
        private float _previousCompression;
        private float _wheelSpinAngleDeg;

        public bool IsFrontAxle => isFrontAxle;
        public bool IsSteerable => isSteerable;
        public bool IsDriven => isDriven;
        public bool IsLeftSide => isLeftSide;
        public VehiclePartSlot WheelHubSlot => wheelHubSlot;

        public WheelRimPart MountedRim => wheelHubSlot != null ? wheelHubSlot.MountedPart as WheelRimPart : null;
        public WheelTirePart MountedTire => MountedRim != null ? MountedRim.MountedTire : null;
        public bool HasRim => MountedRim != null;
        public bool HasTire => MountedTire != null;

        public bool IsGrounded { get; private set; }
        public float Compression { get; private set; }
        public float CompressionNormalized { get; private set; }
        public float NormalLoad { get; private set; }
        public float WheelAngularVelocity { get; private set; }
        public float WheelRadius { get; private set; } = 0.30f;
        public SurfaceType CurrentSurface { get; private set; } = SurfaceType.Asphalt;
        public Vector3 ContactPoint { get; private set; }
        public Vector3 ContactNormal { get; private set; } = Vector3.up;
        public float ForwardVelocity { get; private set; }
        public float LateralSlipSpeed { get; private set; }
        public float CompressionVelocity { get; private set; }
        public float AppliedBrakeTorqueNm { get; private set; }

        public float GetEffectiveWheelRadius(VehiclePhysicsConfig config)
        {
            if (wheelHubSlot != null)
            {
                WheelTirePart tire = MountedTire;
                if (tire != null) return tire.OuterRadius;
                WheelRimPart rim = MountedRim;
                if (rim != null) return rim.RimRadius;
                return 0.13f; // Bare brake drum!
            }
            return config != null ? config.WheelRadius : 0.30f;
        }

        public float GetEffectiveGripMultiplier()
        {
            if (wheelHubSlot == null)
            {
                return 1.0f;
            }

            WheelTirePart tire = MountedTire;
            if (tire != null) return tire.GetGripMultiplier();
            if (MountedRim != null) return 0.22f; // Bare metal rim sparks/slides!
            return 0.15f; // Bare brake drum!
        }

        public float GetEffectiveRollingResistanceBonus()
        {
            if (wheelHubSlot == null)
            {
                return 0f;
            }

            WheelTirePart tire = MountedTire;
            if (tire != null) return tire.GetRollingResistanceBonus();
            if (MountedRim != null) return 0.055f;
            return 0.095f;
        }

        public void ConfigureRole(
            bool front,
            bool steerable,
            bool driven,
            bool left,
            Transform steerTransform,
            Transform spinTransform,
            VehiclePartSlot hubSlot = null)
        {
            isFrontAxle = front;
            isSteerable = steerable;
            isDriven = driven;
            isLeftSide = left;
            steerPivot = steerTransform;
            spinPivot = spinTransform;
            wheelHubSlot = hubSlot;
        }

        public void ConfigureHubSlot(VehiclePartSlot hubSlot)
        {
            wheelHubSlot = hubSlot;
        }

        public void StepSuspension(
            Rigidbody chassisRb,
            VehiclePhysicsConfig config,
            float steerAngleDeg,
            float driveTorqueNm,
            float brakeTorqueNm,
            float fixedDt)
        {
            WheelRadius = GetEffectiveWheelRadius(config);
            float castRadius = Mathf.Clamp(WheelRadius * 0.50f, 0.06f, 0.25f);
            float maxCastDistance = config.RestLength + WheelRadius - castRadius;

            Vector3 hubWorldPos = transform.position;
            Vector3 upAxis = transform.up;
            Vector3 castDir = -upAxis;

            int hitCount = Physics.SphereCastNonAlloc(
                hubWorldPos,
                castRadius,
                castDir,
                _hitBuffer,
                maxCastDistance,
                config.GroundMask,
                QueryTriggerInteraction.Ignore);

            int bestIndex = -1;
            float closestDist = float.MaxValue;

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = _hitBuffer[i].collider;
                if (col == null || col.isTrigger)
                {
                    continue;
                }

                if (col.attachedRigidbody == chassisRb)
                {
                    continue;
                }

                if (_hitBuffer[i].distance > 0f && _hitBuffer[i].distance < closestDist)
                {
                    closestDist = _hitBuffer[i].distance;
                    bestIndex = i;
                }
            }

            float localSteer = isSteerable ? steerAngleDeg : 0f;
            float currentLength = config.RestLength;

            if (bestIndex >= 0)
            {
                RaycastHit hit = _hitBuffer[bestIndex];
                IsGrounded = true;
                ContactPoint = hit.point;
                ContactNormal = hit.normal;

                float contactDistFromHub = hit.distance + castRadius;
                currentLength = Mathf.Clamp(contactDistFromHub - WheelRadius, config.RestLength - config.MaxTravel, config.RestLength);
                Compression = Mathf.Clamp(config.RestLength - currentLength, 0f, config.MaxTravel);
                CompressionNormalized = config.MaxTravel > 0.0001f ? Compression / config.MaxTravel : 0f;

                float compressionVel = Mathf.Clamp((Compression - _previousCompression) / fixedDt, -6f, 6f);
                CompressionVelocity = compressionVel;
                AppliedBrakeTorqueNm = brakeTorqueNm;
                float springForce = Compression * config.SpringStiffness;
                float damperForce = compressionVel * config.DamperStiffness;
                NormalLoad = Mathf.Clamp(springForce + damperForce, 0f, config.MaxSuspensionForce);

                float surfaceGrip = 1f;
                float surfaceRolling = 0.015f;
                CurrentSurface = SurfaceType.Asphalt;

                if (hit.collider.TryGetComponent<RoadSurface>(out var surface))
                {
                    CurrentSurface = surface.SurfaceType;
                    surfaceGrip = surface.GripMultiplier;
                    surfaceRolling = surface.RollingResistance;
                }

                if (NormalLoad > 0f)
                {
                    Vector3 suspForceDir = Vector3.Lerp(hit.normal, upAxis, 0.2f).normalized;
                    chassisRb.AddForceAtPosition(suspForceDir * NormalLoad, hubWorldPos, ForceMode.Force);

                    ApplyTireForces(
                        chassisRb,
                        config,
                        localSteer,
                        driveTorqueNm,
                        brakeTorqueNm,
                        surfaceGrip,
                        surfaceRolling,
                        fixedDt);
                }
            }
            else
            {
                IsGrounded = false;
                Compression = 0f;
                CompressionNormalized = 0f;
                NormalLoad = 0f;
                CompressionVelocity = 0f;
                ForwardVelocity = 0f;
                LateralSlipSpeed = 0f;
                AppliedBrakeTorqueNm = 0f;
                ContactNormal = upAxis;
                currentLength = config.RestLength;
                WheelAngularVelocity = Mathf.Lerp(WheelAngularVelocity, 0f, fixedDt * 1.5f);
            }

            _previousCompression = Compression;
            UpdateVisuals(currentLength, localSteer, fixedDt);
        }

        private void ApplyTireForces(
            Rigidbody chassisRb,
            VehiclePhysicsConfig config,
            float steerAngleDeg,
            float driveTorqueNm,
            float brakeTorqueNm,
            float surfaceGrip,
            float surfaceRolling,
            float fixedDt)
        {
            Quaternion wheelWorldRot = transform.rotation * Quaternion.Euler(0f, steerAngleDeg, 0f);
            Vector3 wheelFwd = Vector3.ProjectOnPlane(wheelWorldRot * Vector3.forward, ContactNormal).normalized;
            if (wheelFwd.sqrMagnitude < 0.001f)
            {
                wheelFwd = transform.forward;
            }

            Vector3 wheelRight = Vector3.Cross(ContactNormal, wheelFwd).normalized;
            Vector3 pointVelocity = chassisRb.GetPointVelocity(ContactPoint);

            float forwardVel = Vector3.Dot(pointVelocity, wheelFwd);
            float lateralVel = Vector3.Dot(pointVelocity, wheelRight);
            ForwardVelocity = forwardVel;
            LateralSlipSpeed = Mathf.Abs(lateralVel);

            WheelAngularVelocity = forwardVel / Mathf.Max(0.05f, WheelRadius);

            float tireGripMult = GetEffectiveGripMultiplier();
            float axleGripBias = isFrontAxle ? config.FrontLateralGripMult : config.RearLateralGripMult;
            float weatherGripMult = RoadSurface.GlobalWeatherGripMultiplier;
            float effectiveRolling = surfaceRolling + GetEffectiveRollingResistanceBonus();
            float maxTireForce = config.BaseGrip * surfaceGrip * weatherGripMult * tireGripMult * NormalLoad;
            float maxLatTireForce = maxTireForce * axleGripBias;

            float desiredLongForce = driveTorqueNm / Mathf.Max(0.05f, WheelRadius);
            float rollingForce = -Mathf.Sign(forwardVel) * Mathf.Min(Mathf.Abs(forwardVel) * 20f, 1f) * effectiveRolling * NormalLoad;
            desiredLongForce += rollingForce;

            if (brakeTorqueNm > 0.01f)
            {
                float maxBrakeForce = brakeTorqueNm / Mathf.Max(0.05f, WheelRadius);
                float stopForce = -forwardVel * (chassisRb.mass * 0.25f) / fixedDt;
                float brakeForce = Mathf.Clamp(stopForce, -maxBrakeForce, maxBrakeForce);
                desiredLongForce += brakeForce;
            }

            float speedMag = Mathf.Max(1.0f, Mathf.Abs(forwardVel));
            float normalizedSlip = Mathf.Clamp01(Mathf.Abs(lateralVel) / speedMag);
            float gripCurveFactor = config.LateralGripCurve != null ? config.LateralGripCurve.Evaluate(normalizedSlip) : normalizedSlip;

            float impulseCancelLatForce = -lateralVel * (chassisRb.mass * 0.25f) / fixedDt;
            float desiredLatForce = -Mathf.Sign(lateralVel) * maxLatTireForce * gripCurveFactor;

            if (Mathf.Abs(desiredLatForce) > Mathf.Abs(impulseCancelLatForce))
            {
                desiredLatForce = impulseCancelLatForce;
            }

            float combinedSq = desiredLongForce * desiredLongForce + desiredLatForce * desiredLatForce;
            float maxSq = maxLatTireForce * maxLatTireForce;
            if (combinedSq > maxSq && combinedSq > 0.0001f)
            {
                float scale = maxLatTireForce / Mathf.Sqrt(combinedSq);
                desiredLongForce *= scale;
                desiredLatForce *= scale;
            }

            Vector3 tireForce = wheelFwd * desiredLongForce + wheelRight * desiredLatForce;
            Vector3 forcePoint = ContactPoint + ContactNormal * 0.06f;
            chassisRb.AddForceAtPosition(tireForce, forcePoint, ForceMode.Force);

            // Accumulate realistic tire wear from distance, surface roughness, skids & hard braking.
            WheelTirePart tire = MountedTire;
            if (tire != null && (Mathf.Abs(forwardVel) > 0.35f || LateralSlipSpeed > 0.4f))
            {
                float distanceKm = Mathf.Abs(forwardVel) * fixedDt / 1000f;
                float surfaceMult = CurrentSurface switch
                {
                    SurfaceType.Asphalt => 1.0f,
                    SurfaceType.Dirt => 1.7f,
                    SurfaceType.Gravel => 2.4f,
                    SurfaceType.Mud => 1.4f,
                    _ => 1.2f
                };
                float brakeLockFactor = (brakeTorqueNm > 600f && Mathf.Abs(forwardVel) > 2f) ? 3.5f : 0f;
                float slipFactor = 1f + LateralSlipSpeed * 1.4f + brakeLockFactor;
                float wearDelta = distanceKm * 0.015f * surfaceMult * slipFactor + LateralSlipSpeed * fixedDt * 0.00045f;
                tire.AccumulateWear(wearDelta);
            }
        }

        private void UpdateVisuals(float currentLength, float localSteerDeg, float fixedDt)
        {
            if (steerPivot != null)
            {
                Vector3 localPos = steerPivot.localPosition;
                localPos.y = -currentLength;
                steerPivot.localPosition = localPos;
                steerPivot.localRotation = Quaternion.Euler(0f, localSteerDeg, 0f);
            }

            if (spinPivot != null)
            {
                _wheelSpinAngleDeg += WheelAngularVelocity * Mathf.Rad2Deg * fixedDt;
                if (_wheelSpinAngleDeg > 3600f || _wheelSpinAngleDeg < -3600f)
                {
                    _wheelSpinAngleDeg %= 360f;
                }

                spinPivot.localRotation = Quaternion.Euler(_wheelSpinAngleDeg, 0f, 0f);
            }
        }
    }
}
