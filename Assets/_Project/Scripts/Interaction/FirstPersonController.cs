using System.Collections.Generic;
using RoadTrip.Core;
using RoadTrip.Vehicle;
using UnityEngine;

namespace RoadTrip.Interaction
{
    /// <summary>
    /// Handles OnFoot CharacterController movement, cursor lock management, vehicle mounting/dismounting,
    /// first-person &amp; orbital third-person cameras (both on foot and driving), and camera collision avoidance.
    /// </summary>
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private RoadTripInputReader inputReader;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private ModularVehicle activeVehicle;
        [SerializeField] private VehicleInputBridge vehicleInputBridge;
        [SerializeField] private FloatingOriginManager floatingOrigin;

        [Header("On-Foot Movement")]
        [SerializeField, Min(1f)] private float walkSpeed = 4.2f;
        [SerializeField, Min(1f)] private float sprintSpeed = 7.0f;
        [SerializeField, Min(0.5f)] private float crouchSpeed = 2.4f;
        [SerializeField, Min(0.5f)] private float jumpHeight = 1.25f;
        [SerializeField] private float gravity = -19.62f;
        [SerializeField] private float standingHeight = 1.78f;
        [SerializeField] private float crouchingHeight = 1.15f;
        [SerializeField] private float standingEyeY = 1.62f;
        [SerializeField] private float crouchingEyeY = 1.00f;

        [Header("Look & Interaction")]
        [SerializeField] private float mouseSensitivity = 0.14f;
        [SerializeField, Min(1f)] private float enterVehicleRange = 3.5f;

        [Header("Third-Person Orbital Camera")]
        [SerializeField] private bool startInThirdPerson;
        [SerializeField] private GameObject playerVisualRoot;
        [SerializeField] private float standingPivotY = 1.48f;
        [SerializeField] private float crouchingPivotY = 0.96f;
        [SerializeField] private float thirdPersonShoulderOffset = 0f;
        [SerializeField] private float characterTurnSpeed = 12f;

        [Header("On-Foot Orbit Tuning")]
        [SerializeField, Min(1f)] private float onFootDefaultDistance = 3.8f;
        [SerializeField, Min(1f)] private float onFootMinDistance = 1.8f;
        [SerializeField, Min(2f)] private float onFootMaxDistance = 8.0f;
        [SerializeField] private float onFootZoomStep = 0.45f;
        [SerializeField] private float onFootDefaultPitch = 16f;
        [SerializeField] private float onFootMinPitch = -25f;
        [SerializeField] private float onFootMaxPitch = 78f;

        [Header("Vehicle Orbit Tuning")]
        [SerializeField, Min(2f)] private float vehicleDefaultDistance = 5.8f;
        [SerializeField, Min(2.5f)] private float vehicleMinDistance = 3.2f;
        [SerializeField, Min(4f)] private float vehicleMaxDistance = 12.0f;
        [SerializeField] private float vehicleZoomStep = 0.65f;
        [SerializeField] private float vehicleDefaultPitch = 16f;
        [SerializeField] private float vehicleMinPitch = -15f;
        [SerializeField] private float vehicleMaxPitch = 75f;
        [SerializeField] private float vehicleYawFollowSpeed = 6f;

        [Header("Camera Collision")]
        [SerializeField] private LayerMask cameraCollisionMask = ~0;
        [SerializeField, Min(0.05f)] private float cameraCollisionRadius = 0.22f;
        [SerializeField, Min(0.3f)] private float cameraMinCollisionDistance = 0.65f;

        private CharacterController _cc;
        private ObjectGrabController _grabController;
        private readonly RaycastHit[] _cameraHitBuffer = new RaycastHit[16];
        private readonly List<Material> _runtimeVisualMaterials = new List<Material>(4);

        private float _yaw;
        private float _pitch;
        private float _verticalVelocity;
        private float _cockpitYaw;
        private float _cockpitPitch;
        private float _orbitYaw;
        private float _orbitPitch;
        private float _onFootOrbitDistance;
        private float _smoothedOnFootDistance;
        private float _currentPivotY;
        private float _vehicleOrbitYaw;
        private float _vehicleOrbitPitch;
        private float _vehicleOrbitDistance;
        private float _smoothedVehicleDistance;
        private float _smoothedVehicleYaw;
        private bool _isCursorLocked = true;
        private bool _isThirdPerson;
        private SeatRole _currentSeatRole = SeatRole.Driver;
        private Vector3 _lastVehicleVelocity;
        private Vector3 _targetCameraGForceOffset;
        private Vector3 _cameraGForceOffset;

        public bool IsSeated { get; private set; }
        public SeatRole CurrentSeatRole => _currentSeatRole;
        public bool IsDriverSeat => IsSeated && _currentSeatRole == SeatRole.Driver;
        public bool IsPassengerSeat => IsSeated && _currentSeatRole == SeatRole.Passenger;
        public bool IsThirdPerson => _isThirdPerson;
        public bool IsChaseCamera => _isThirdPerson;
        public bool CanEnterVehicle { get; private set; }
        public ModularVehicle NearbyVehicle { get; private set; }
        public bool IsCursorLocked => _isCursorLocked;
        public float CurrentOrbitDistance => IsSeated ? _smoothedVehicleDistance : _smoothedOnFootDistance;
        public float CurrentPivotY => _currentPivotY;
        public float CrouchHeightNormalized => Mathf.InverseLerp(crouchingHeight, standingHeight, _cc != null ? _cc.height : standingHeight);
        public float HorizontalSpeed { get; private set; }
        public Camera PlayerCamera => playerCamera;
        public ModularVehicle ActiveVehicle => activeVehicle;

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _grabController = GetComponent<ObjectGrabController>();
            _yaw = transform.eulerAngles.y;
            _orbitYaw = _yaw;
            _orbitPitch = onFootDefaultPitch;
            _onFootOrbitDistance = onFootDefaultDistance;
            _smoothedOnFootDistance = onFootDefaultDistance;
            _currentPivotY = standingPivotY;

            _vehicleOrbitYaw = 0f;
            _vehicleOrbitPitch = vehicleDefaultPitch;
            _vehicleOrbitDistance = vehicleDefaultDistance;
            _smoothedVehicleDistance = vehicleDefaultDistance;

            _isThirdPerson = startInThirdPerson;
        }

        private void Start()
        {
            EnsurePlayerVisual();
            UpdatePlayerVisualVisibility();

            SetCursorLocked(true);
            if (floatingOrigin != null)
            {
                floatingOrigin.TrackedTarget = activeVehicle != null ? activeVehicle.transform : transform;
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _runtimeVisualMaterials.Count; i++)
            {
                if (_runtimeVisualMaterials[i] != null)
                {
                    Destroy(_runtimeVisualMaterials[i]);
                }
            }

            _runtimeVisualMaterials.Clear();
        }

        public void ConfigureReferences(
            RoadTripInputReader reader,
            Camera cam,
            ModularVehicle vehicle,
            VehicleInputBridge bridge,
            FloatingOriginManager origin)
        {
            inputReader = reader;
            playerCamera = cam;
            activeVehicle = vehicle;
            vehicleInputBridge = bridge;
            floatingOrigin = origin;
        }

        private void Update()
        {
            if (inputReader == null)
            {
                return;
            }

            if (inputReader.WasToggleCursorPressed())
            {
                SetCursorLocked(!_isCursorLocked);
                AmbientAudioController.Instance?.PlayUiClick();
            }

            if (IsSeated)
            {
                UpdateSeated();
            }
            else
            {
                UpdateOnFoot();
            }
        }

        private void FixedUpdate()
        {
            if (!IsSeated || activeVehicle == null || activeVehicle.Body == null)
            {
                _targetCameraGForceOffset = Vector3.zero;
                return;
            }

            float dt = Time.fixedDeltaTime;
            if (dt <= 0.0001f)
            {
                return;
            }

            Vector3 currentVel = activeVehicle.Body.linearVelocity;
            Vector3 worldAccel = (currentVel - _lastVehicleVelocity) / dt;
            _lastVehicleVelocity = currentVel;

            Vector3 localAccel = activeVehicle.transform.InverseTransformDirection(worldAccel);
            _targetCameraGForceOffset = new Vector3(
                Mathf.Clamp(-localAccel.x * 0.006f, -0.06f, 0.06f),
                Mathf.Clamp(-localAccel.y * 0.003f, -0.04f, 0.04f),
                Mathf.Clamp(-localAccel.z * 0.005f, -0.06f, 0.06f));
        }

        private void LateUpdate()
        {
            if (playerCamera == null)
            {
                return;
            }

            if (IsSeated && activeVehicle != null)
            {
                UpdateVehicleCamera();
            }
            else if (!IsSeated && _isThirdPerson)
            {
                UpdateThirdPersonOnFootCamera();
            }
        }

        public void ToggleCameraMode()
        {
            SetThirdPerson(!_isThirdPerson);
        }

        public void SetThirdPerson(bool enableThirdPerson)
        {
            if (_isThirdPerson == enableThirdPerson)
            {
                return;
            }

            _isThirdPerson = enableThirdPerson;
            AmbientAudioController.Instance?.PlayUiToggle();

            if (IsSeated)
            {
                if (_isThirdPerson && activeVehicle != null)
                {
                    _smoothedVehicleYaw = activeVehicle.transform.eulerAngles.y;
                    _vehicleOrbitYaw = Mathf.Clamp(_cockpitYaw, -180f, 180f);
                    _vehicleOrbitPitch = Mathf.Clamp(vehicleDefaultPitch + _cockpitPitch * 0.5f, vehicleMinPitch, vehicleMaxPitch);
                    _smoothedVehicleDistance = _vehicleOrbitDistance;
                }
                else
                {
                    _cockpitYaw = 0f;
                    _cockpitPitch = 0f;
                }
            }
            else
            {
                if (_isThirdPerson)
                {
                    _orbitYaw = _yaw;
                    _orbitPitch = Mathf.Clamp(_pitch > 1f || _pitch < -1f ? _pitch : onFootDefaultPitch, onFootMinPitch, onFootMaxPitch);
                    _smoothedOnFootDistance = _onFootOrbitDistance;
                }
                else
                {
                    _yaw = _orbitYaw;
                    _pitch = Mathf.Clamp(_orbitPitch, -85f, 85f);
                    transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
                    if (playerCamera != null)
                    {
                        float eyeY = (inputReader != null && inputReader.IsCrouchHeld()) ? crouchingEyeY : standingEyeY;
                        playerCamera.transform.localPosition = new Vector3(0f, eyeY, 0f);
                        playerCamera.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
                    }
                }
            }

            UpdatePlayerVisualVisibility();
        }

        private void UpdateOnFoot()
        {
            if (inputReader.WasToggleCameraPressed())
            {
                ToggleCameraMode();
            }

            bool suppressLook = _grabController != null && (_grabController.IsRotatingHeldObject || _grabController.IsDraggingAnyControl);
            bool isHoldingObject = _grabController != null && _grabController.IsHoldingAnything;

            if (_isCursorLocked && !suppressLook)
            {
                Vector2 lookDelta = inputReader.ReadOnFootLook() * mouseSensitivity;
                if (_isThirdPerson)
                {
                    _orbitYaw = Mathf.Repeat(_orbitYaw + lookDelta.x, 360f);
                    _orbitPitch = Mathf.Clamp(_orbitPitch - lookDelta.y, onFootMinPitch, onFootMaxPitch);
                }
                else
                {
                    _yaw += lookDelta.x;
                    _pitch = Mathf.Clamp(_pitch - lookDelta.y, -85f, 85f);

                    transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
                    if (playerCamera != null)
                    {
                        playerCamera.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
                    }
                }
            }

            if (_isThirdPerson && !isHoldingObject)
            {
                float scrollY = inputReader.ReadScrollY();
                if (Mathf.Abs(scrollY) > 0.01f)
                {
                    _onFootOrbitDistance = Mathf.Clamp(
                        _onFootOrbitDistance - Mathf.Sign(scrollY) * onFootZoomStep,
                        onFootMinDistance,
                        onFootMaxDistance);
                }
            }

            bool crouching = inputReader.IsCrouchHeld();
            float targetHeight = crouching ? crouchingHeight : standingHeight;
            _cc.height = Mathf.Lerp(_cc.height, targetHeight, Time.deltaTime * 12f);
            _cc.center = new Vector3(0f, _cc.height * 0.5f, 0f);

            float targetPivotY = crouching ? crouchingPivotY : standingPivotY;
            _currentPivotY = Mathf.Lerp(_currentPivotY, targetPivotY, Time.deltaTime * 12f);

            if (playerCamera != null && !_isThirdPerson)
            {
                Vector3 camLocal = playerCamera.transform.localPosition;
                camLocal.y = Mathf.Lerp(camLocal.y, crouching ? crouchingEyeY : standingEyeY, Time.deltaTime * 12f);
                playerCamera.transform.localPosition = camLocal;
            }

            if (playerVisualRoot != null && playerVisualRoot.activeSelf)
            {
                float crouchScaleY = Mathf.Lerp(0.66f, 1f, Mathf.InverseLerp(crouchingHeight, standingHeight, _cc.height));
                Vector3 visualScale = playerVisualRoot.transform.localScale;
                visualScale.y = crouchScaleY;
                playerVisualRoot.transform.localScale = visualScale;
            }

            Vector2 move = inputReader.ReadMove();
            float moveSpeed = crouching ? crouchSpeed : (inputReader.IsSprintHeld() ? sprintSpeed : walkSpeed);
            Vector3 moveDir;

            if (_isThirdPerson)
            {
                Quaternion camYawRot = Quaternion.Euler(0f, _orbitYaw, 0f);
                moveDir = (camYawRot * Vector3.right) * move.x + (camYawRot * Vector3.forward) * move.y;
                if (moveDir.sqrMagnitude > 1f)
                {
                    moveDir.Normalize();
                }

                if (moveDir.sqrMagnitude > 0.001f)
                {
                    Quaternion targetBodyRot = Quaternion.LookRotation(moveDir.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(
                        transform.rotation,
                        targetBodyRot,
                        1f - Mathf.Exp(-characterTurnSpeed * Time.deltaTime));
                    _yaw = transform.eulerAngles.y;
                }
            }
            else
            {
                moveDir = transform.right * move.x + transform.forward * move.y;
                if (moveDir.sqrMagnitude > 1f)
                {
                    moveDir.Normalize();
                }
            }

            if (_cc.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }

            if (_cc.isGrounded && inputReader.WasJumpPressed())
            {
                _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }

            _verticalVelocity += gravity * Time.deltaTime;
            Vector3 horizontalVel = moveDir * moveSpeed;
            HorizontalSpeed = horizontalVel.magnitude;
            Vector3 velocity = horizontalVel + Vector3.up * _verticalVelocity;
            _cc.Move(velocity * Time.deltaTime);

            // Sitting is strictly triggered by aiming directly at a VehicleSeatSpot ([E/F]), never proximity!
            NearbyVehicle = FindNearestEnterableVehicle();
            CanEnterVehicle = false;
        }

        private ModularVehicle FindNearestEnterableVehicle()
        {
            var vehicles = ModularVehicle.AllVehicles;
            ModularVehicle best = null;
            float bestDist = enterVehicleRange;
            Vector3 playerPos = transform.position;

            for (int i = 0; i < vehicles.Count; i++)
            {
                ModularVehicle v = vehicles[i];
                if (v == null)
                {
                    continue;
                }

                float d = Vector3.Distance(playerPos, v.transform.position);
                if (v.DriverSeatAnchor != null)
                {
                    d = Mathf.Min(d, Vector3.Distance(playerPos, v.DriverSeatAnchor.position));
                }
                if (v.ExitDoorAnchor != null)
                {
                    d = Mathf.Min(d, Vector3.Distance(playerPos, v.ExitDoorAnchor.position));
                }

                if (d <= bestDist)
                {
                    bestDist = d;
                    best = v;
                }
            }

            if (best == null && activeVehicle != null && Vector3.Distance(playerPos, activeVehicle.transform.position) <= enterVehicleRange)
            {
                return activeVehicle;
            }

            return best;
        }

        private void UpdateThirdPersonOnFootCamera()
        {
            Quaternion camYawRot = Quaternion.Euler(0f, _orbitYaw, 0f);
            Vector3 pivot = transform.position + Vector3.up * _currentPivotY;
            if (Mathf.Abs(thirdPersonShoulderOffset) > 0.001f)
            {
                pivot += camYawRot * Vector3.right * thirdPersonShoulderOffset;
            }

            Quaternion orbitRot = Quaternion.Euler(_orbitPitch, _orbitYaw, 0f);
            Vector3 desiredPos = pivot + orbitRot * new Vector3(0f, 0f, -_onFootOrbitDistance);
            Vector3 resolvedPos = ResolveCameraCollision(pivot, desiredPos, null, ref _smoothedOnFootDistance);

            playerCamera.transform.position = resolvedPos;
            playerCamera.transform.rotation = orbitRot;
        }

        private void UpdateSeated()
        {
            HorizontalSpeed = 0f;
            if (activeVehicle == null)
            {
                ExitVehicle();
                return;
            }

            if (inputReader.WasToggleCameraPressed())
            {
                ToggleCameraMode();
            }

            bool suppressLook = _grabController != null && _grabController.IsDraggingAnyControl;

            if (_isCursorLocked && !suppressLook && !_isThirdPerson)
            {
                Vector2 lookDelta = _currentSeatRole == SeatRole.Driver ? inputReader.ReadDrivingLook() : inputReader.ReadOnFootLook();
                lookDelta *= mouseSensitivity;
                float yawLimit = _currentSeatRole == SeatRole.Passenger ? 130f : 110f;
                float pitchLimit = _currentSeatRole == SeatRole.Passenger ? 60f : 55f;
                _cockpitYaw = Mathf.Clamp(_cockpitYaw + lookDelta.x, -yawLimit, yawLimit);
                _cockpitPitch = Mathf.Clamp(_cockpitPitch - lookDelta.y, -pitchLimit, pitchLimit);
            }
            else if (_isCursorLocked && !suppressLook && _isThirdPerson)
            {
                Vector2 lookDelta = (_currentSeatRole == SeatRole.Driver ? inputReader.ReadDrivingLook() : inputReader.ReadOnFootLook()) * mouseSensitivity;
                _vehicleOrbitYaw = Mathf.Repeat(_vehicleOrbitYaw + lookDelta.x + 180f, 360f) - 180f;
                _vehicleOrbitPitch = Mathf.Clamp(_vehicleOrbitPitch - lookDelta.y, vehicleMinPitch, vehicleMaxPitch);
            }

            if (_isThirdPerson)
            {
                float scrollY = _currentSeatRole == SeatRole.Driver ? inputReader.ReadDrivingScrollY() : inputReader.ReadScrollY();
                if (Mathf.Abs(scrollY) > 0.01f)
                {
                    _vehicleOrbitDistance = Mathf.Clamp(
                        _vehicleOrbitDistance - Mathf.Sign(scrollY) * vehicleZoomStep,
                        vehicleMinDistance,
                        vehicleMaxDistance);
                }
            }

            bool blockExit = _grabController != null && _grabController.IsHoveringDismountablePart;
            if (!blockExit && (_currentSeatRole == SeatRole.Driver ? inputReader.WasExitVehiclePressed() : inputReader.WasDismountKeyPressed()))
            {
                ExitVehicle();
            }
        }

        private void UpdateVehicleCamera()
        {
            if (_isThirdPerson)
            {
                Vector3 pivot = activeVehicle.ChaseCameraPivot != null
                    ? activeVehicle.ChaseCameraPivot.position
                    : activeVehicle.transform.position + Vector3.up * 0.9f;

                _smoothedVehicleYaw = Mathf.LerpAngle(
                    _smoothedVehicleYaw,
                    activeVehicle.transform.eulerAngles.y,
                    1f - Mathf.Exp(-vehicleYawFollowSpeed * Time.deltaTime));

                Quaternion orbitRot = Quaternion.Euler(_vehicleOrbitPitch, _smoothedVehicleYaw + _vehicleOrbitYaw, 0f);
                Vector3 desiredPos = pivot + orbitRot * new Vector3(0f, 0f, -_vehicleOrbitDistance);
                Vector3 resolvedPos = ResolveCameraCollision(pivot, desiredPos, activeVehicle.transform, ref _smoothedVehicleDistance);

                playerCamera.transform.position = resolvedPos;
                playerCamera.transform.rotation = orbitRot;
                return;
            }

            Transform seat = (_currentSeatRole == SeatRole.Passenger && activeVehicle.PassengerSeatAnchor != null)
                ? activeVehicle.PassengerSeatAnchor
                : (activeVehicle.DriverSeatAnchor != null ? activeVehicle.DriverSeatAnchor : activeVehicle.transform);

            // Smoothly follow G-force head sway computed in FixedUpdate (eliminates render/physics step jitter).
            _cameraGForceOffset = Vector3.Lerp(_cameraGForceOffset, _targetCameraGForceOffset, 1f - Mathf.Exp(-10f * Time.deltaTime));
            playerCamera.transform.position = seat.TransformPoint(_cameraGForceOffset);
            playerCamera.transform.rotation = seat.rotation * Quaternion.Euler(_cockpitPitch, _cockpitYaw, 0f);
        }

        private Vector3 ResolveCameraCollision(
            Vector3 pivot,
            Vector3 desiredPos,
            Transform ignoredRoot,
            ref float smoothedDistance)
        {
            Vector3 toCamera = desiredPos - pivot;
            float targetDist = toCamera.magnitude;
            if (targetDist < 0.001f)
            {
                smoothedDistance = 0f;
                return pivot;
            }

            Vector3 dir = toCamera / targetDist;
            float maxSafeDist = targetDist;

            int hitCount = Physics.SphereCastNonAlloc(
                pivot,
                cameraCollisionRadius,
                dir,
                _cameraHitBuffer,
                targetDist,
                cameraCollisionMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = _cameraHitBuffer[i];
                if (hit.collider == null)
                {
                    continue;
                }

                if (ignoredRoot != null && (hit.collider.transform == ignoredRoot || hit.collider.transform.IsChildOf(ignoredRoot)))
                {
                    continue;
                }

                if (hit.collider.transform == transform || hit.collider.transform.IsChildOf(transform))
                {
                    continue;
                }

                if (hit.collider.TryGetComponent<GrabbableProp>(out _))
                {
                    continue;
                }

                if (hit.distance < maxSafeDist)
                {
                    maxSafeDist = Mathf.Max(cameraMinCollisionDistance, hit.distance - 0.05f);
                }
            }

            float lerpRate = maxSafeDist < smoothedDistance ? 24f : 8f;
            smoothedDistance = Mathf.Lerp(smoothedDistance, maxSafeDist, 1f - Mathf.Exp(-lerpRate * Time.deltaTime));
            return pivot + dir * smoothedDistance;
        }

        public void EnterVehicle()
        {
            EnterVehicle(NearbyVehicle != null ? NearbyVehicle : activeVehicle, SeatRole.Driver);
        }

        public void EnterVehicle(ModularVehicle target, SeatRole role)
        {
            if (target == null)
            {
                return;
            }

            activeVehicle = target;
            _grabController?.DropHeldObject();

            IsSeated = true;
            _currentSeatRole = role;
            CanEnterVehicle = false;
            _cockpitYaw = 0f;
            _cockpitPitch = 0f;
            _vehicleOrbitYaw = 0f;
            _vehicleOrbitPitch = vehicleDefaultPitch;
            _smoothedVehicleYaw = activeVehicle.transform.eulerAngles.y;
            _smoothedVehicleDistance = _vehicleOrbitDistance;
            _lastVehicleVelocity = activeVehicle.Body != null ? activeVehicle.Body.linearVelocity : Vector3.zero;
            _targetCameraGForceOffset = Vector3.zero;
            _cameraGForceOffset = Vector3.zero;

            _cc.enabled = false;
            if (playerCamera != null)
            {
                playerCamera.transform.SetParent(null, worldPositionStays: true);
            }

            UpdatePlayerVisualVisibility();

            if (role == SeatRole.Driver)
            {
                inputReader.SetMode(ControlMode.Driving);
                if (vehicleInputBridge != null)
                {
                    vehicleInputBridge.TargetVehicle = activeVehicle;
                    vehicleInputBridge.IsActiveDriver = true;
                }
            }
            else
            {
                // Passenger seat keeps OnFoot controls so WASD never drives the vehicle.
                inputReader.SetMode(ControlMode.OnFoot);
                if (vehicleInputBridge != null)
                {
                    vehicleInputBridge.IsActiveDriver = false;
                }
            }

            if (floatingOrigin != null)
            {
                floatingOrigin.TrackedTarget = activeVehicle.transform;
            }
        }

        public bool EnterVehicleByName(string vehicleName)
        {
            var vehicles = ModularVehicle.AllVehicles;
            for (int i = 0; i < vehicles.Count; i++)
            {
                if (vehicles[i] != null && (vehicles[i].gameObject.name == vehicleName || vehicles[i].DisplayName == vehicleName))
                {
                    NearbyVehicle = vehicles[i];
                    EnterVehicle();
                    return true;
                }
            }
            return false;
        }

        public void ExitVehicle()
        {
            SeatRole exitingRole = _currentSeatRole;
            IsSeated = false;
            _currentSeatRole = SeatRole.Driver;

            if (vehicleInputBridge != null)
            {
                vehicleInputBridge.IsActiveDriver = false;
            }

            activeVehicle?.SetDriverInputs(0f, 0f, 0f, false);

            Vector3 exitPos = transform.position;
            Quaternion exitRot = transform.rotation;

            if (activeVehicle != null && exitingRole == SeatRole.Passenger)
            {
                exitPos = activeVehicle.transform.position + activeVehicle.transform.right * 1.85f + Vector3.up * 0.15f;
                exitRot = Quaternion.Euler(0f, activeVehicle.transform.eulerAngles.y, 0f);
            }
            else if (activeVehicle != null && activeVehicle.ExitDoorAnchor != null)
            {
                exitPos = activeVehicle.ExitDoorAnchor.position;
                exitRot = Quaternion.Euler(0f, activeVehicle.transform.eulerAngles.y, 0f);
            }
            else if (activeVehicle != null)
            {
                exitPos = activeVehicle.transform.position - activeVehicle.transform.right * 1.9f + Vector3.up * 0.2f;
                exitRot = Quaternion.Euler(0f, activeVehicle.transform.eulerAngles.y, 0f);
            }

            transform.SetPositionAndRotation(exitPos, exitRot);
            _yaw = exitRot.eulerAngles.y;
            _pitch = 0f;
            _orbitYaw = _yaw;
            _orbitPitch = onFootDefaultPitch;
            _smoothedOnFootDistance = _onFootOrbitDistance;
            _verticalVelocity = 0f;
            _lastVehicleVelocity = Vector3.zero;
            _targetCameraGForceOffset = Vector3.zero;
            _cameraGForceOffset = Vector3.zero;
            _cc.enabled = true;

            if (playerCamera != null)
            {
                playerCamera.transform.SetParent(transform, worldPositionStays: false);
                if (!_isThirdPerson)
                {
                    playerCamera.transform.localPosition = new Vector3(0f, standingEyeY, 0f);
                    playerCamera.transform.localRotation = Quaternion.identity;
                }
            }

            UpdatePlayerVisualVisibility();
            inputReader.SetMode(ControlMode.OnFoot);
        }

        private void EnsurePlayerVisual()
        {
            if (playerVisualRoot != null)
            {
                return;
            }

            GameObject root = new GameObject("PlayerVisuals");
            root.transform.SetParent(transform, false);

            Material matJacket = CreateRuntimeMaterial("M_PlayerJacket", new Color(0.68f, 0.16f, 0.14f), 0.04f, 0.22f);
            Material matPants = CreateRuntimeMaterial("M_PlayerPants", new Color(0.18f, 0.20f, 0.24f), 0.02f, 0.16f);
            Material matSkin = CreateRuntimeMaterial("M_PlayerSkin", new Color(0.84f, 0.68f, 0.54f), 0.0f, 0.25f);
            Material matCap = CreateRuntimeMaterial("M_PlayerCap", new Color(0.76f, 0.42f, 0.18f), 0.05f, 0.25f);

            CreateVisualPrimitive(PrimitiveType.Cylinder, "Leg_L", root.transform, new Vector3(-0.11f, 0.40f, 0f), new Vector3(0.17f, 0.40f, 0.17f), matPants);
            CreateVisualPrimitive(PrimitiveType.Cylinder, "Leg_R", root.transform, new Vector3(0.11f, 0.40f, 0f), new Vector3(0.17f, 0.40f, 0.17f), matPants);
            CreateVisualPrimitive(PrimitiveType.Capsule, "Torso", root.transform, new Vector3(0f, 1.04f, 0f), new Vector3(0.46f, 0.36f, 0.28f), matJacket);
            CreateVisualPrimitive(PrimitiveType.Sphere, "Head", root.transform, new Vector3(0f, 1.56f, 0f), new Vector3(0.32f, 0.34f, 0.32f), matSkin);
            // Front-facing cap brim makes player orientation unmistakable when orbiting.
            CreateVisualPrimitive(PrimitiveType.Cube, "CapCrown", root.transform, new Vector3(0f, 1.70f, -0.01f), new Vector3(0.30f, 0.10f, 0.32f), matCap);
            CreateVisualPrimitive(PrimitiveType.Cube, "CapVisor", root.transform, new Vector3(0f, 1.66f, 0.17f), new Vector3(0.24f, 0.04f, 0.16f), matCap);

            playerVisualRoot = root;
        }

        private Material CreateRuntimeMaterial(string matName, Color color, float metallic, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(shader) { name = matName };
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }
            else if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", color);
            }

            if (mat.HasProperty("_Metallic"))
            {
                mat.SetFloat("_Metallic", metallic);
            }

            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", smoothness);
            }

            _runtimeVisualMaterials.Add(mat);
            return mat;
        }

        private static void CreateVisualPrimitive(
            PrimitiveType type,
            string partName,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = partName;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;

            if (go.TryGetComponent<Collider>(out var col))
            {
                Destroy(col);
            }

            if (go.TryGetComponent<Renderer>(out var r))
            {
                r.sharedMaterial = mat;
            }
        }

        private void UpdatePlayerVisualVisibility()
        {
            if (playerVisualRoot != null)
            {
                playerVisualRoot.SetActive(_isThirdPerson && !IsSeated);
            }
        }

        private void SetCursorLocked(bool locked)
        {
            _isCursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
