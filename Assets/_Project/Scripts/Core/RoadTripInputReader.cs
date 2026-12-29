using UnityEngine;
using UnityEngine.InputSystem;

namespace RoadTrip.Core
{
    public enum ControlMode
    {
        OnFoot,
        Driving
    }

    /// <summary>
    /// Centralized runtime wrapper over RoadTrip_InputActions.inputactions.
    /// Clones the asset per instance so enabling/disabling action maps never mutates
    /// shared asset state across Fast Enter Play Mode (Domain Reload disabled).
    /// </summary>
    public sealed class RoadTripInputReader : MonoBehaviour
    {
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private ControlMode initialMode = ControlMode.OnFoot;

        private InputActionAsset _runtimeActions;
        private InputActionMap _onFootMap;
        private InputActionMap _drivingMap;
        private InputActionMap _globalMap;

        // OnFoot actions
        private InputAction _moveAction;
        private InputAction _onFootLookAction;
        private InputAction _sprintAction;
        private InputAction _jumpAction;
        private InputAction _crouchAction;
        private InputAction _interactAction;
        private InputAction _grabAction;
        private InputAction _altAction;
        private InputAction _rotateHoldAction;
        private InputAction _scrollDistanceAction;
        private InputAction _onFootToggleCameraAction;

        // Driving actions
        private InputAction _throttleAction;
        private InputAction _brakeAction;
        private InputAction _steerAction;
        private InputAction _handbrakeAction;
        private InputAction _drivingLookAction;
        private InputAction _exitVehicleAction;
        private InputAction _shiftUpAction;
        private InputAction _shiftDownAction;
        private InputAction _toggleTransmissionAction;
        private InputAction _toggleIgnitionAction;
        private InputAction _toggleCameraAction;
        private InputAction _drivingScrollZoomAction;
        private InputAction _drivingGrabAction;
        private InputAction _seatHeightAction;
        private InputAction _seatForeAftAction;
        private InputAction _resetSeatAction;

        // Global actions
        private InputAction _toggleHudAction;
        private InputAction _toggleCursorAction;

        public ControlMode CurrentMode { get; private set; }
        public bool IsInitialized => _runtimeActions != null;

        private void Awake()
        {
            if (inputActions == null)
            {
                Debug.LogError($"{nameof(RoadTripInputReader)} on {name} has no InputActionAsset assigned.", this);
                return;
            }

            _runtimeActions = Instantiate(inputActions);
            CacheActions();
            CurrentMode = initialMode;
        }

        private void OnEnable()
        {
            if (_runtimeActions == null)
            {
                return;
            }

            _globalMap?.Enable();
            ApplyMode(CurrentMode);
        }

        private void OnDisable()
        {
            _onFootMap?.Disable();
            _drivingMap?.Disable();
            _globalMap?.Disable();
        }

        private void OnDestroy()
        {
            if (_runtimeActions != null)
            {
                Destroy(_runtimeActions);
                _runtimeActions = null;
            }
        }

        public void SetMode(ControlMode mode)
        {
            CurrentMode = mode;
            if (isActiveAndEnabled && _runtimeActions != null)
            {
                ApplyMode(mode);
            }
        }

        private void CacheActions()
        {
            _onFootMap = _runtimeActions.FindActionMap("OnFoot", throwIfNotFound: true);
            _drivingMap = _runtimeActions.FindActionMap("Driving", throwIfNotFound: true);
            _globalMap = _runtimeActions.FindActionMap("Global", throwIfNotFound: true);

            _moveAction = _onFootMap.FindAction("Move", true);
            _onFootLookAction = _onFootMap.FindAction("Look", true);
            _sprintAction = _onFootMap.FindAction("Sprint", true);
            _jumpAction = _onFootMap.FindAction("Jump", true);
            _crouchAction = _onFootMap.FindAction("Crouch", true);
            _interactAction = _onFootMap.FindAction("Interact", true);
            _grabAction = _onFootMap.FindAction("Grab", true);
            _altAction = _onFootMap.FindAction("AltAction", true);
            _rotateHoldAction = _onFootMap.FindAction("RotateHold", true);
            _scrollDistanceAction = _onFootMap.FindAction("ScrollDistance", true);
            _onFootToggleCameraAction = _onFootMap.FindAction("ToggleCamera", throwIfNotFound: false);

            _throttleAction = _drivingMap.FindAction("Throttle", true);
            _brakeAction = _drivingMap.FindAction("Brake", true);
            _steerAction = _drivingMap.FindAction("Steer", true);
            _handbrakeAction = _drivingMap.FindAction("Handbrake", true);
            _drivingLookAction = _drivingMap.FindAction("Look", true);
            _exitVehicleAction = _drivingMap.FindAction("ExitVehicle", true);
            _shiftUpAction = _drivingMap.FindAction("ShiftUp", true);
            _shiftDownAction = _drivingMap.FindAction("ShiftDown", true);
            _toggleTransmissionAction = _drivingMap.FindAction("ToggleTransmission", true);
            _toggleIgnitionAction = _drivingMap.FindAction("ToggleIgnition", true);
            _toggleCameraAction = _drivingMap.FindAction("ToggleCamera", true);
            _drivingScrollZoomAction = _drivingMap.FindAction("ScrollZoom", throwIfNotFound: false);
            _drivingGrabAction = _drivingMap.FindAction("Grab", throwIfNotFound: false);
            _seatHeightAction = _drivingMap.FindAction("SeatHeight", throwIfNotFound: false);
            _seatForeAftAction = _drivingMap.FindAction("SeatForeAft", throwIfNotFound: false);
            _resetSeatAction = _drivingMap.FindAction("ResetSeat", throwIfNotFound: false);

            _toggleHudAction = _globalMap.FindAction("ToggleHud", true);
            _toggleCursorAction = _globalMap.FindAction("ToggleCursor", true);
        }

        private void ApplyMode(ControlMode mode)
        {
            if (mode == ControlMode.OnFoot)
            {
                _drivingMap?.Disable();
                _onFootMap?.Enable();
            }
            else
            {
                _onFootMap?.Disable();
                _drivingMap?.Enable();
            }
        }

        // OnFoot polling
        public Vector2 ReadMove() => _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
        public Vector2 ReadOnFootLook() => _onFootLookAction != null ? _onFootLookAction.ReadValue<Vector2>() : Vector2.zero;
        public bool IsSprintHeld() => _sprintAction != null && _sprintAction.IsPressed();
        public bool WasJumpPressed() => _jumpAction != null && _jumpAction.WasPressedThisFrame();
        public bool IsCrouchHeld() => _crouchAction != null && _crouchAction.IsPressed();
        public bool WasInteractPressed() => _interactAction != null && _interactAction.WasPressedThisFrame();
        public bool WasGrabPressed()
        {
            return (_grabAction != null && _grabAction.WasPressedThisFrame()) ||
                   (_drivingGrabAction != null && _drivingGrabAction.WasPressedThisFrame());
        }
        public bool WasGrabReleased()
        {
            return (_grabAction != null && _grabAction.WasReleasedThisFrame()) ||
                   (_drivingGrabAction != null && _drivingGrabAction.WasReleasedThisFrame());
        }
        public bool IsGrabHeld()
        {
            return (_grabAction != null && _grabAction.IsPressed()) ||
                   (_drivingGrabAction != null && _drivingGrabAction.IsPressed());
        }
        public bool IsAltActionHeld() => _altAction != null && _altAction.IsPressed();
        public bool IsRotateHeld() => _rotateHoldAction != null && _rotateHoldAction.IsPressed();
        public float ReadScrollY() => _scrollDistanceAction != null ? _scrollDistanceAction.ReadValue<Vector2>().y : 0f;

        // Driving polling
        public float ReadThrottle() => _throttleAction != null ? _throttleAction.ReadValue<float>() : 0f;
        public float ReadBrake() => _brakeAction != null ? _brakeAction.ReadValue<float>() : 0f;
        public float ReadSteer() => _steerAction != null ? _steerAction.ReadValue<float>() : 0f;
        public bool IsHandbrakeHeld() => _handbrakeAction != null && _handbrakeAction.IsPressed();
        public Vector2 ReadDrivingLook() => _drivingLookAction != null ? _drivingLookAction.ReadValue<Vector2>() : Vector2.zero;
        public bool WasExitVehiclePressed() => _exitVehicleAction != null && _exitVehicleAction.WasPressedThisFrame();
        public bool WasShiftUpPressed() => _shiftUpAction != null && _shiftUpAction.WasPressedThisFrame();
        public bool WasShiftDownPressed() => _shiftDownAction != null && _shiftDownAction.WasPressedThisFrame();
        public bool WasToggleTransmissionPressed() => _toggleTransmissionAction != null && _toggleTransmissionAction.WasPressedThisFrame();
        public bool WasToggleIgnitionPressed() => _toggleIgnitionAction != null && _toggleIgnitionAction.WasPressedThisFrame();
        public bool WasToggleCameraPressed()
        {
            return (_toggleCameraAction != null && _toggleCameraAction.WasPressedThisFrame()) ||
                   (_onFootToggleCameraAction != null && _onFootToggleCameraAction.WasPressedThisFrame());
        }
        public float ReadDrivingScrollY() => _drivingScrollZoomAction != null ? _drivingScrollZoomAction.ReadValue<Vector2>().y : 0f;
        public float ReadSeatHeight() => _seatHeightAction != null ? _seatHeightAction.ReadValue<float>() : 0f;
        public float ReadSeatForeAft() => _seatForeAftAction != null ? _seatForeAftAction.ReadValue<float>() : 0f;
        public bool WasResetSeatPressed() => _resetSeatAction != null && _resetSeatAction.WasPressedThisFrame();
        public bool IsHornHeld() => Keyboard.current != null && Keyboard.current.hKey.isPressed;
        public bool WasToggleHeadlightsPressed() => Keyboard.current != null && Keyboard.current.lKey.wasPressedThisFrame;
        public bool WasDismountKeyPressed() => Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame;
        public bool WasSitKeyPressed() => Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
        public float ReadAnyScrollY()
        {
            float onFoot = ReadScrollY();
            float driving = ReadDrivingScrollY();
            return Mathf.Abs(driving) > Mathf.Abs(onFoot) ? driving : onFoot;
        }
        public bool IsAltActionHeldAny()
        {
            if (_altAction != null && _altAction.IsPressed()) return true;
            return UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.rightButton.isPressed;
        }
        public bool WasAltActionPressedAny()
        {
            if (_altAction != null && _altAction.WasPressedThisFrame()) return true;
            return UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.rightButton.wasPressedThisFrame;
        }

        // Global polling
        public bool WasToggleHudPressed() => _toggleHudAction != null && _toggleHudAction.WasPressedThisFrame();
        public bool WasToggleCursorPressed() => _toggleCursorAction != null && _toggleCursorAction.WasPressedThisFrame();
    }
}
