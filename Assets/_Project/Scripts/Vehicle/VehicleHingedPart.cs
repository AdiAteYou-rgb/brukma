using UnityEngine;

namespace RoadTrip.Vehicle
{
    public enum HingedPanelKind
    {
        Door,
        Hood,
        Trunk
    }

    /// <summary>
    /// Simulates a hinged vehicle panel (door, hood, trunk lid) under the vehicle's single compound
    /// Rigidbody using a deterministic angular spring-damper model. Supports tactile 3D grab pulling,
    /// latching, prop-strut stay-open detents for hoods/trunks, gravity, and acceleration inertia.
    /// </summary>
    public sealed class VehicleHingedPart : MonoBehaviour
    {
        [Header("Identity")]
        [SerializeField] private string displayName = "Door";
        [SerializeField] private HingedPanelKind panelKind = HingedPanelKind.Door;

        [Header("Hinge Geometry")]
        [SerializeField] private Vector3 localHingeAxis = Vector3.up;
        [SerializeField] private float openAngleDeg = 72f;
        [SerializeField] private Vector3 localCenterOfMass = new Vector3(0f, 0f, -0.36f);

        [Header("Physics Tuning")]
        [SerializeField, Min(0.5f)] private float panelMassKg = 14f;
        [SerializeField, Min(0.1f)] private float momentOfInertia = 2.6f;
        [SerializeField, Min(0f)] private float hingeDamping = 10f;
        [SerializeField, Min(0.2f)] private float latchAngleThresholdDeg = 3f;
        [SerializeField, Min(0.1f)] private float unlatchPopAngleDeg = 0.8f;
        [SerializeField, Min(0f)] private float gravityTorqueScale = 0f;
        [SerializeField, Min(0f)] private float vehicleAccelCoupling = 0.35f;
        [SerializeField, Range(0f, 0.6f)] private float stopBounce = 0.08f;

        private Quaternion _closedLocalRotation;
        private float _currentAngleDeg;
        private float _angularVelocityDeg;
        private bool _isLatched = true;
        private bool _isGrabbed;
        private Vector3 _grabLocalPoint;
        private Vector3 _grabLocalNormal;
        private Rigidbody _vehicleBody;
        private Vector3 _lastVehicleVelocity;
        private bool _hasLastVelocity;

        public string DisplayName => displayName;
        public HingedPanelKind PanelKind => panelKind;
        public float CurrentAngleDeg => _currentAngleDeg;
        public float OpenNormalized => Mathf.Abs(openAngleDeg) > 0.001f
            ? Mathf.Clamp01(_currentAngleDeg / openAngleDeg)
            : 0f;
        public bool IsLatched => _isLatched;
        public bool IsOpen => !_isLatched && OpenNormalized > 0.05f;
        public bool IsGrabbed => _isGrabbed;
        public float AngularVelocityDeg => _angularVelocityDeg;

        public event System.Action<VehicleHingedPart> PanelUnlatched;
        public event System.Action<VehicleHingedPart, float> PanelSlammed;
        public event System.Action<VehicleHingedPart, float> PanelMoved;

        public void Configure(
            string panelName,
            HingedPanelKind kind,
            Vector3 hingeAxis,
            float targetOpenAngleDeg,
            Vector3 comLocalOffset,
            float massKg = 14f,
            float inertia = 2.6f)
        {
            displayName = panelName;
            panelKind = kind;
            localHingeAxis = hingeAxis.sqrMagnitude > 0.0001f ? hingeAxis.normalized : Vector3.up;
            openAngleDeg = targetOpenAngleDeg;
            localCenterOfMass = comLocalOffset;
            panelMassKg = Mathf.Max(0.5f, massKg);
            momentOfInertia = Mathf.Max(0.1f, inertia);
        }

        private void Awake()
        {
            _closedLocalRotation = transform.localRotation;
            if (localHingeAxis.sqrMagnitude > 0.0001f)
            {
                localHingeAxis.Normalize();
            }
            else
            {
                localHingeAxis = Vector3.up;
            }

            ModularVehicle vehicle = GetComponentInParent<ModularVehicle>();
            if (vehicle != null)
            {
                _vehicleBody = vehicle.GetComponent<Rigidbody>();
                IgnoreSelfVehicleCollisions(vehicle.transform);
            }
            else
            {
                _vehicleBody = GetComponentInParent<Rigidbody>();
                if (_vehicleBody != null)
                {
                    IgnoreSelfVehicleCollisions(_vehicleBody.transform);
                }
            }

            if (_vehicleBody != null)
            {
                _lastVehicleVelocity = _vehicleBody.linearVelocity;
                _hasLastVelocity = true;
            }
        }

        public void RecacheClosedRotationAndCollisions()
        {
            _closedLocalRotation = transform.localRotation;
            ModularVehicle vehicle = GetComponentInParent<ModularVehicle>();
            if (vehicle != null)
            {
                _vehicleBody = vehicle.GetComponent<Rigidbody>();
                IgnoreSelfVehicleCollisions(vehicle.transform);
            }
            else
            {
                _vehicleBody = GetComponentInParent<Rigidbody>();
            }
        }

        private void IgnoreSelfVehicleCollisions(Transform vehicleRoot)
        {
            Collider[] panelColliders = GetComponentsInChildren<Collider>(true);
            Collider[] allVehicleColliders = vehicleRoot.GetComponentsInChildren<Collider>(true);

            for (int i = 0; i < panelColliders.Length; i++)
            {
                Collider pc = panelColliders[i];
                if (pc == null)
                {
                    continue;
                }

                for (int j = 0; j < allVehicleColliders.Length; j++)
                {
                    Collider vc = allVehicleColliders[j];
                    if (vc == null || vc == pc)
                    {
                        continue;
                    }

                    Physics.IgnoreCollision(pc, vc, true);
                }
            }
        }

        public void BeginGrab(Vector3 worldHitPoint)
        {
            BeginGrab(worldHitPoint, Vector3.zero);
        }

        public void BeginGrab(Vector3 worldHitPoint, Vector3 worldHitNormal)
        {
            if (_isLatched)
            {
                _isLatched = false;
                float sign = openAngleDeg >= 0f ? 1f : -1f;
                float pop = Mathf.Min(Mathf.Abs(openAngleDeg), unlatchPopAngleDeg);
                _currentAngleDeg = sign * pop;
                ApplyRotation();
                PanelUnlatched?.Invoke(this);
            }

            _angularVelocityDeg = 0f;
            _grabLocalPoint = transform.InverseTransformPoint(worldHitPoint);
            _grabLocalNormal = worldHitNormal.sqrMagnitude > 0.0001f
                ? transform.InverseTransformDirection(worldHitNormal).normalized
                : Vector3.zero;
            _isGrabbed = true;
        }

        public void ApplyMouseDrag(Vector2 mouseDelta, Camera viewCamera, float sensitivityDegPerPixel)
        {
            if (!_isGrabbed || viewCamera == null)
            {
                return;
            }

            float openSign = openAngleDeg >= 0f ? 1f : -1f;
            Vector3 worldAxis = GetWorldHingeAxis();
            Vector3 refLocal = _grabLocalPoint.sqrMagnitude > 0.04f ? _grabLocalPoint : localCenterOfMass;

            Vector3 closedLocalPos = _closedLocalRotation * refLocal;
            Vector3 openLocalPos = (_closedLocalRotation * Quaternion.AngleAxis(openAngleDeg, localHingeAxis)) * refLocal;
            Vector3 chordWorld = transform.parent != null
                ? transform.parent.TransformVector(openLocalPos - closedLocalPos)
                : (openLocalPos - closedLocalPos);
            Vector3 chordDir = chordWorld.sqrMagnitude > 0.0001f ? chordWorld.normalized : Vector3.up;

            Vector3 currentR = transform.TransformVector(refLocal);
            Vector3 instantTangent = Vector3.Cross(worldAxis * openSign, currentR);
            instantTangent = instantTangent.sqrMagnitude > 0.0001f ? instantTangent.normalized : chordDir;

            Vector3 openDir = instantTangent * 0.45f + chordDir * 0.55f;
            openDir = openDir.sqrMagnitude > 0.0001f ? openDir.normalized : chordDir;

            Vector2 screenDir;
            if (panelKind == HingedPanelKind.Hood || panelKind == HingedPanelKind.Trunk)
            {
                screenDir = new Vector2(
                    Vector3.Dot(openDir, viewCamera.transform.right),
                    Vector3.Dot(openDir, viewCamera.transform.up));
                if (screenDir.sqrMagnitude < 0.01f)
                {
                    screenDir = Vector2.up;
                }
                else
                {
                    screenDir.Normalize();
                }
            }
            else
            {
                screenDir = new Vector2(
                    Vector3.Dot(openDir, viewCamera.transform.right),
                    Vector3.Dot(openDir, viewCamera.transform.forward) * 0.65f);
                if (screenDir.sqrMagnitude < 0.01f)
                {
                    screenDir = Vector2.right;
                }
                else
                {
                    screenDir.Normalize();
                }
            }

            float openDeltaDeg = Vector2.Dot(mouseDelta, screenDir) * sensitivityDegPerPixel;
            float prevAngle = _currentAngleDeg;
            float minAngle = Mathf.Min(0f, openAngleDeg);
            float maxAngle = Mathf.Max(0f, openAngleDeg);
            _currentAngleDeg = Mathf.Clamp(_currentAngleDeg + openDeltaDeg * openSign, minAngle, maxAngle);

            float dt = Mathf.Max(0.004f, Time.unscaledDeltaTime);
            float instantVel = Mathf.Clamp((_currentAngleDeg - prevAngle) / dt, -180f, 180f);
            _angularVelocityDeg = Mathf.Lerp(_angularVelocityDeg, instantVel, 0.35f);

            if (Mathf.Abs(_currentAngleDeg - prevAngle) > 0.08f)
            {
                PanelMoved?.Invoke(this, Mathf.Abs(_angularVelocityDeg));
            }

            ApplyRotation();
        }

        public void ApplyDirectAngleDelta(float openDeltaDeg)
        {
            float openSign = openAngleDeg >= 0f ? 1f : -1f;
            float minAngle = Mathf.Min(0f, openAngleDeg);
            float maxAngle = Mathf.Max(0f, openAngleDeg);

            if (_isLatched && openDeltaDeg > 0f)
            {
                _isLatched = false;
            }

            _currentAngleDeg = Mathf.Clamp(_currentAngleDeg + openDeltaDeg * openSign, minAngle, maxAngle);
            _angularVelocityDeg = 0f;
            ApplyRotation();
        }

        public void EndGrab()
        {
            _isGrabbed = false;
            _angularVelocityDeg *= 0.25f;
            if (Mathf.Abs(_currentAngleDeg) <= latchAngleThresholdDeg)
            {
                SnapClosed();
            }
        }

        public Vector3 GetWorldGrabPoint()
        {
            return transform.TransformPoint(_grabLocalPoint);
        }

        public Vector3 GetWorldGrabNormal()
        {
            return _grabLocalNormal.sqrMagnitude > 0.0001f
                ? transform.TransformDirection(_grabLocalNormal).normalized
                : Vector3.zero;
        }

        public void SetOpenNormalized(float normalized01)
        {
            float clamped = Mathf.Clamp01(normalized01);
            _currentAngleDeg = openAngleDeg * clamped;
            _angularVelocityDeg = 0f;
            _isLatched = clamped <= 0.001f;
            ApplyRotation();
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (dt <= 0f)
            {
                return;
            }

            Vector3 vehicleAccel = Vector3.zero;
            if (_vehicleBody != null)
            {
                Vector3 currentVel = _vehicleBody.linearVelocity;
                if (_hasLastVelocity)
                {
                    vehicleAccel = (currentVel - _lastVehicleVelocity) / dt;
                    if (vehicleAccel.sqrMagnitude > 25f * 25f)
                    {
                        vehicleAccel = vehicleAccel.normalized * 25f;
                    }
                }

                _lastVehicleVelocity = currentVel;
                _hasLastVelocity = true;
            }

            if (_isGrabbed || _isLatched)
            {
                return;
            }

            Vector3 worldAxis = GetWorldHingeAxis();
            Vector3 worldComOffset = transform.TransformVector(localCenterOfMass);
            float netTorque = 0f;

            // Optional gravity torque (0 by default so parked panels stay wherever the player leaves them).
            if (gravityTorqueScale > 0f)
            {
                float gravityTorque = Vector3.Dot(Vector3.Cross(worldComOffset, Physics.gravity * panelMassKg), worldAxis) * gravityTorqueScale;
                netTorque += gravityTorque;
            }

            // Couple strong vehicle acceleration (> 1.5 m/s^2) into unlatched panels for authentic inertia.
            if (vehicleAccel.sqrMagnitude > 2.25f && vehicleAccelCoupling > 0f)
            {
                float inertiaTorque = Vector3.Dot(Vector3.Cross(worldComOffset, -vehicleAccel * panelMassKg), worldAxis) * vehicleAccelCoupling;
                netTorque += inertiaTorque;
            }

            _angularVelocityDeg += (netTorque / Mathf.Max(0.1f, momentOfInertia)) * Mathf.Rad2Deg * dt;
            _angularVelocityDeg *= Mathf.Exp(-hingeDamping * dt);
            if (Mathf.Abs(_angularVelocityDeg) < 0.05f)
            {
                _angularVelocityDeg = 0f;
            }

            _currentAngleDeg += _angularVelocityDeg * dt;

            float minAngle = Mathf.Min(0f, openAngleDeg);
            float maxAngle = Mathf.Max(0f, openAngleDeg);

            if (_currentAngleDeg < minAngle)
            {
                _currentAngleDeg = minAngle;
                if (_angularVelocityDeg < 0f)
                {
                    _angularVelocityDeg = -_angularVelocityDeg * stopBounce;
                }
            }
            else if (_currentAngleDeg > maxAngle)
            {
                _currentAngleDeg = maxAngle;
                if (_angularVelocityDeg > 0f)
                {
                    _angularVelocityDeg = -_angularVelocityDeg * stopBounce;
                }
            }

            // Auto-latch when swung gently back into the strike plate.
            if (Mathf.Abs(_currentAngleDeg) <= latchAngleThresholdDeg && Mathf.Abs(_angularVelocityDeg) < 90f)
            {
                SnapClosed();
                return;
            }

            ApplyRotation();
        }

        private void SnapClosed()
        {
            float slamSpeed = Mathf.Abs(_angularVelocityDeg);
            bool wasOpen = !_isLatched;
            _currentAngleDeg = 0f;
            _angularVelocityDeg = 0f;
            _isLatched = true;
            ApplyRotation();
            if (wasOpen)
            {
                PanelSlammed?.Invoke(this, slamSpeed);
            }
        }

        private Vector3 GetWorldHingeAxis()
        {
            return transform.parent != null
                ? transform.parent.TransformDirection(localHingeAxis).normalized
                : transform.TransformDirection(localHingeAxis).normalized;
        }

        private void ApplyRotation()
        {
            transform.localRotation = _closedLocalRotation * Quaternion.AngleAxis(_currentAngleDeg, localHingeAxis);
        }
    }
}
