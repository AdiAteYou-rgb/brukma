using RoadTrip.Core;
using RoadTrip.Vehicle;
using UnityEngine;

namespace RoadTrip.Interaction
{
    /// <summary>
    /// Handles OnFoot CharacterController movement, cursor lock management, vehicle mounting/dismounting,
    /// cockpit first-person camera with G-force sway, and optional chase camera toggle.
    /// </summary>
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

        private CharacterController _cc;
        private ObjectGrabController _grabController;

        private float _yaw;
        private float _pitch;
        private float _verticalVelocity;
        private float _cockpitYaw;
        private float _cockpitPitch;
        private bool _isCursorLocked = true;
        private bool _isChaseCamera;
        private Vector3 _lastVehicleVelocity;
        private Vector3 _cameraGForceOffset;

        public bool IsSeated { get; private set; }
        public bool IsChaseCamera => _isChaseCamera;
        public bool CanEnterVehicle { get; private set; }
        public bool IsCursorLocked => _isCursorLocked;
        public Camera PlayerCamera => playerCamera;
        public ModularVehicle ActiveVehicle => activeVehicle;

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _grabController = GetComponent<ObjectGrabController>();
            _yaw = transform.eulerAngles.y;
        }

        private void Start()
        {
            SetCursorLocked(true);
            if (floatingOrigin != null)
            {
                floatingOrigin.TrackedTarget = activeVehicle != null ? activeVehicle.transform : transform;
            }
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

        private void LateUpdate()
        {
            if (IsSeated && activeVehicle != null && playerCamera != null)
            {
                UpdateVehicleCamera();
            }
        }

        private void UpdateOnFoot()
        {
            bool suppressLook = _grabController != null && _grabController.IsRotatingHeldObject;

            if (_isCursorLocked && !suppressLook)
            {
                Vector2 lookDelta = inputReader.ReadOnFootLook() * mouseSensitivity;
                _yaw += lookDelta.x;
                _pitch = Mathf.Clamp(_pitch - lookDelta.y, -85f, 85f);

                transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
                if (playerCamera != null)
                {
                    playerCamera.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
                }
            }

            bool crouching = inputReader.IsCrouchHeld();
            float targetHeight = crouching ? crouchingHeight : standingHeight;
            _cc.height = Mathf.Lerp(_cc.height, targetHeight, Time.deltaTime * 12f);
            _cc.center = new Vector3(0f, _cc.height * 0.5f, 0f);

            if (playerCamera != null)
            {
                Vector3 camLocal = playerCamera.transform.localPosition;
                camLocal.y = Mathf.Lerp(camLocal.y, crouching ? crouchingEyeY : standingEyeY, Time.deltaTime * 12f);
                playerCamera.transform.localPosition = camLocal;
            }

            Vector2 move = inputReader.ReadMove();
            float moveSpeed = crouching ? crouchSpeed : (inputReader.IsSprintHeld() ? sprintSpeed : walkSpeed);
            Vector3 moveDir = transform.right * move.x + transform.forward * move.y;

            if (_cc.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }

            if (_cc.isGrounded && inputReader.WasJumpPressed())
            {
                _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }

            _verticalVelocity += gravity * Time.deltaTime;
            Vector3 velocity = moveDir * moveSpeed + Vector3.up * _verticalVelocity;
            _cc.Move(velocity * Time.deltaTime);

            CanEnterVehicle = activeVehicle != null &&
                Vector3.Distance(transform.position, activeVehicle.transform.position) <= enterVehicleRange;

            if (CanEnterVehicle && inputReader.WasInteractPressed())
            {
                EnterVehicle();
            }
        }

        private void UpdateSeated()
        {
            if (activeVehicle == null)
            {
                ExitVehicle();
                return;
            }

            if (inputReader.WasToggleCameraPressed())
            {
                _isChaseCamera = !_isChaseCamera;
            }

            if (_isCursorLocked && !_isChaseCamera)
            {
                Vector2 lookDelta = inputReader.ReadDrivingLook() * mouseSensitivity;
                _cockpitYaw = Mathf.Clamp(_cockpitYaw + lookDelta.x, -110f, 110f);
                _cockpitPitch = Mathf.Clamp(_cockpitPitch - lookDelta.y, -55f, 55f);
            }
            else if (_isCursorLocked && _isChaseCamera)
            {
                Vector2 lookDelta = inputReader.ReadDrivingLook() * mouseSensitivity;
                _cockpitYaw = Mathf.Clamp(_cockpitYaw + lookDelta.x, -160f, 160f);
                _cockpitPitch = Mathf.Clamp(_cockpitPitch - lookDelta.y, -20f, 55f);
            }

            if (inputReader.WasExitVehiclePressed())
            {
                ExitVehicle();
            }
        }

        private void UpdateVehicleCamera()
        {
            if (_isChaseCamera)
            {
                Transform pivot = activeVehicle.ChaseCameraPivot != null ? activeVehicle.ChaseCameraPivot : activeVehicle.transform;
                Quaternion orbitRot = Quaternion.Euler(14f + _cockpitPitch * 0.4f, activeVehicle.transform.eulerAngles.y + _cockpitYaw * 0.5f, 0f);
                Vector3 desiredPos = pivot.position + orbitRot * new Vector3(0f, 0.8f, -5.6f);
                desiredPos.y = Mathf.Max(desiredPos.y, activeVehicle.transform.position.y + 0.7f);

                playerCamera.transform.position = Vector3.Lerp(playerCamera.transform.position, desiredPos, Time.deltaTime * 10f);
                playerCamera.transform.LookAt(pivot.position + Vector3.up * 0.55f);
                return;
            }

            Transform seat = activeVehicle.DriverSeatAnchor != null ? activeVehicle.DriverSeatAnchor : activeVehicle.transform;

            // Compute subtle G-force head sway inside the cabin.
            Vector3 currentVel = activeVehicle.Body != null ? activeVehicle.Body.linearVelocity : Vector3.zero;
            Vector3 worldAccel = (currentVel - _lastVehicleVelocity) / Mathf.Max(0.005f, Time.deltaTime);
            _lastVehicleVelocity = currentVel;

            Vector3 localAccel = activeVehicle.transform.InverseTransformDirection(worldAccel);
            Vector3 targetOffset = new Vector3(
                Mathf.Clamp(-localAccel.x * 0.006f, -0.06f, 0.06f),
                Mathf.Clamp(-localAccel.y * 0.003f, -0.04f, 0.04f),
                Mathf.Clamp(-localAccel.z * 0.005f, -0.06f, 0.06f));

            _cameraGForceOffset = Vector3.Lerp(_cameraGForceOffset, targetOffset, Time.deltaTime * 8f);
            playerCamera.transform.position = seat.TransformPoint(_cameraGForceOffset);
            playerCamera.transform.rotation = seat.rotation * Quaternion.Euler(_cockpitPitch, _cockpitYaw, 0f);
        }

        public void EnterVehicle()
        {
            if (activeVehicle == null)
            {
                return;
            }

            _grabController?.DropHeldObject();

            IsSeated = true;
            CanEnterVehicle = false;
            _cockpitYaw = 0f;
            _cockpitPitch = 0f;
            _lastVehicleVelocity = activeVehicle.Body != null ? activeVehicle.Body.linearVelocity : Vector3.zero;
            _cameraGForceOffset = Vector3.zero;

            _cc.enabled = false;
            if (playerCamera != null)
            {
                playerCamera.transform.SetParent(null, worldPositionStays: true);
            }

            inputReader.SetMode(ControlMode.Driving);

            if (vehicleInputBridge != null)
            {
                vehicleInputBridge.TargetVehicle = activeVehicle;
                vehicleInputBridge.IsActiveDriver = true;
            }

            if (floatingOrigin != null)
            {
                floatingOrigin.TrackedTarget = activeVehicle.transform;
            }
        }

        public void ExitVehicle()
        {
            IsSeated = false;
            _isChaseCamera = false;

            if (vehicleInputBridge != null)
            {
                vehicleInputBridge.IsActiveDriver = false;
            }

            activeVehicle?.SetDriverInputs(0f, 0f, 0f, false);

            Vector3 exitPos = transform.position;
            Quaternion exitRot = transform.rotation;

            if (activeVehicle != null && activeVehicle.ExitDoorAnchor != null)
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
            _verticalVelocity = 0f;
            _cc.enabled = true;

            if (playerCamera != null)
            {
                playerCamera.transform.SetParent(transform, worldPositionStays: false);
                playerCamera.transform.localPosition = new Vector3(0f, standingEyeY, 0f);
                playerCamera.transform.localRotation = Quaternion.identity;
            }

            inputReader.SetMode(ControlMode.OnFoot);
        }

        private void SetCursorLocked(bool locked)
        {
            _isCursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
