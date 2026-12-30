using RoadTrip.Core;
using RoadTrip.Vehicle;
using UnityEngine;

namespace RoadTrip.Interaction
{
    /// <summary>
    /// Tactile spring-damper 3D object, hinged panel, and modular vehicle part slot grabber
    /// inspired by The Long Drive.
    /// Props/Parts: LMB Pick up/Detach/Mount/Drop | F/E Mount when snapped | Scroll Push/Pull | MMB/R Rotate.
    /// Doors/Hood/Trunk: LMB Hold &amp; Drag (or quick tap) | Scroll Push/Pull.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public sealed class ObjectGrabController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private RoadTripInputReader inputReader;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private FirstPersonController fpsController;

        [Header("Grab Tuning")]
        [SerializeField, Min(1f)] private float reachDistance = 2.8f;
        [SerializeField, Min(0.4f)] private float minHoldDistance = 0.75f;
        [SerializeField, Min(1f)] private float maxHoldDistance = 2.4f;
        [SerializeField] private float scrollStep = 0.08f;
        [SerializeField] private float springStrength = 140f;
        [SerializeField] private float dampingStrength = 18f;
        [SerializeField] private float maxForceNewtons = 600f;
        [SerializeField] private float rotateSpeed = 0.25f;

        [Header("Hinged Panel Tuning")]
        [SerializeField, Min(0.05f)] private float panelDragSensitivity = 0.32f;

        [Header("Slot Snapping Tuning")]
        [SerializeField, Min(0.3f)] private float slotOverlapRadius = 0.95f;

        [Header("Audio")]
        [SerializeField] private AudioClip pourLoopClip;

        private GrabbableProp _hoveredProp;
        private GrabbableProp _heldProp;
        private VehicleHingedPart _hoveredPanel;
        private VehicleHingedPart _heldPanel;
        private FuelCapController _hoveredFuelCap;
        private Collider _hoveredFuelCollider;
        private SideMirrorPart _hoveredMirror;
        private SideMirrorPart _heldMirror;
        private VehicleWindowController _hoveredWindow;
        private VehicleWindowController _heldWindow;
        private VehicleInteractiveControl _hoveredControl;
        private VehicleInteractiveControl _heldHornControl;
        private CarRadioPart _hoveredRadio;
        private Collider _hoveredRadioCollider;
        private HeadlightPart _hoveredHeadlight;
        private TaillightPart _hoveredTaillight;
        private IWorldInteractable _hoveredWorldInteractable;
        private VehicleSeatSpot _hoveredSeatSpot;
        private VehicleSeatSpot _heldSeat;
        private VehiclePart _hoveredDismountablePart;
        private FluidContainer _heldFluidContainer;
        private bool _isPouring;
        private FluidContainer _pourTargetContainer;
        private Vector3 _pourTargetWorldPos;
        private LineRenderer _pourStreamRenderer;
        private Material _pourStreamMaterial;
        private AudioSource _pourAudioSource;
        private bool _isScriptedPanelGrab;
        private VehiclePartSlot _candidateSlot;
        private string _blockedDetachMessage;
        private string _blockedSlotMessage;
        private Vector3 _hoveredHitPoint;
        private Vector3 _hoveredHitNormal;
        private Vector3 _heldPropLocalGrabPoint;
        private Vector3 _heldPropLocalGrabNormal;
        private Collider _heldPropCollider;
        private readonly RaycastHit[] _hoverHitBuffer = new RaycastHit[16];
        private readonly Collider[] _slotOverlapBuffer = new Collider[24];
        private float _holdDistance = 1.5f;
        private float _originalLinearDamping;
        private float _originalAngularDamping;
        private Quaternion _heldRotationOffset;

        private GameObject _ghostPreviewRoot;
        private MeshFilter _ghostMeshFilter;
        private Material _ghostMaterial;
        private VehiclePart _ghostSourcePart;

        public bool IsHoldingObject => _heldProp != null;
        public bool IsHoldingPanel => _heldPanel != null;
        public bool IsHoldingMirror => _heldMirror != null;
        public bool IsHoldingWindow => _heldWindow != null;
        public bool IsHoldingSeat => _heldSeat != null;
        public bool IsDraggingAnyControl => _heldPanel != null || _heldMirror != null || _heldWindow != null || _heldSeat != null;
        public bool IsHoldingAnything => _heldProp != null || _heldPanel != null || _heldMirror != null || _heldWindow != null || _heldSeat != null;
        public bool IsHoveringFuelCap => _hoveredFuelCap != null;
        public bool IsHoveringSpecialInteractive => _hoveredControl != null || _hoveredRadio != null || _hoveredWindow != null || _hoveredMirror != null || _hoveredHeadlight != null || _hoveredTaillight != null || _hoveredWorldInteractable != null || _hoveredSeatSpot != null;
        public bool IsHoveringDismountablePart => _hoveredDismountablePart != null && _hoveredDismountablePart.IsMounted;
        public SideMirrorPart HeldMirror => _heldMirror;
        public VehicleWindowController HeldWindow => _heldWindow;
        public VehicleSeatSpot HeldSeat => _heldSeat;
        public float LastControlInteractTime { get; private set; } = -100f;
        public Vector3 LastControlInteractPoint { get; private set; }
        public bool IsPouring => _isPouring;
        public string PourTargetSummary => _pourTargetContainer != null ? _pourTargetContainer.FormatMixtureSummary() : null;
        public VehicleHingedPart HeldPanel => _heldPanel;
        public GrabbableProp HeldProp => _heldProp;
        public Collider HeldPropCollider => _heldPropCollider;
        public bool UsesTwoHandsForHeldProp => _heldProp != null && _heldProp.WeightKg >= 9.5f;
        public bool IsRotatingHeldObject => _heldProp != null && inputReader != null && inputReader.IsRotateHeld();
        public bool HasSlotInteractAction => _candidateSlot != null;
        public string HoveredPropName => _hoveredProp != null ? _hoveredProp.DisplayName : null;
        public string HeldPropName => _heldProp != null ? _heldProp.DisplayName : null;
        public string HoveredPanelName => _hoveredPanel != null ? _hoveredPanel.DisplayName : null;
        public string HeldPanelName => _heldPanel != null ? _heldPanel.DisplayName : null;

        public string HoveredSpecsSummary
        {
            get
            {
                if (_hoveredFuelCap != null && _hoveredFuelCap.TargetContainer != null)
                {
                    return _hoveredFuelCap.TargetContainer.FormatMixtureSummary();
                }

                if (_hoveredRadio != null)
                {
                    return _hoveredRadio.GetSpecsSummary();
                }

                if (_hoveredMirror != null)
                {
                    return _hoveredMirror.GetSpecsSummary();
                }

                if (_hoveredWorldInteractable != null)
                {
                    return _hoveredWorldInteractable.GetSpecsSummary();
                }

                if (_hoveredHeadlight != null)
                {
                    return _hoveredHeadlight.GetSpecsSummary();
                }

                if (_hoveredTaillight != null)
                {
                    return _hoveredTaillight.GetSpecsSummary();
                }

                if (_hoveredDismountablePart != null)
                {
                    return _hoveredDismountablePart.GetSpecsSummary();
                }

                if (_hoveredProp != null && _hoveredProp.AttachedPart != null)
                {
                    return _hoveredProp.AttachedPart.GetSpecsSummary();
                }

                if (_hoveredProp != null && _hoveredProp.TryGetComponent<FluidContainer>(out var fc))
                {
                    return fc.FormatMixtureSummary();
                }

                return null;
            }
        }

        public string HeldSpecsSummary
        {
            get
            {
                if (_heldFluidContainer != null)
                {
                    string heldInfo = _heldFluidContainer.FormatMixtureSummary();
                    if (_pourTargetContainer != null)
                    {
                        return $"{heldInfo}  ->  {_pourTargetContainer.DisplayName}: {_pourTargetContainer.FormatMixtureSummary()}";
                    }
                    return heldInfo;
                }

                if (_heldProp != null && _heldProp.AttachedPart != null)
                {
                    return _heldProp.AttachedPart.GetSpecsSummary();
                }

                return null;
            }
        }

        public string HoveredActionPrompt
        {
            get
            {
                if (_hoveredControl != null)
                {
                    return _hoveredControl.GetHoverPrompt();
                }

                if (_hoveredRadio != null)
                {
                    return _hoveredRadio.GetHoverPrompt(_hoveredRadioCollider);
                }

                if (_hoveredWindow != null)
                {
                    return _hoveredWindow.GetHoverPrompt();
                }

                if (_hoveredMirror != null)
                {
                    return _hoveredMirror.IsMounted
                        ? $"[LMB] + Mouse: Adjust {_hoveredMirror.DisplayName}  |  [F] Dismount"
                        : $"[LMB] Pick up {_hoveredMirror.DisplayName}";
                }

                if (_hoveredFuelCap != null)
                {
                    return _hoveredFuelCap.GetHoverPrompt(_hoveredFuelCollider);
                }

                if (_hoveredPanel != null)
                {
                    bool canDismount = _hoveredPanel.TryGetComponent<DoorPart>(out var dp) && dp.IsMounted;
                    return canDismount
                        ? $"[LMB] + Mouse: Open/Close {_hoveredPanel.DisplayName}  |  [F] Dismount"
                        : $"[LMB] + Mouse: Open/Close {_hoveredPanel.DisplayName}";
                }

                if (_hoveredWorldInteractable != null)
                {
                    return _hoveredWorldInteractable.GetHoverPrompt(null);
                }

                if (_hoveredHeadlight != null)
                {
                    return _hoveredHeadlight.IsMounted
                        ? $"[LMB] Toggle {_hoveredHeadlight.DisplayName}  |  [F] Dismount"
                        : $"[LMB] Pick up {_hoveredHeadlight.DisplayName}";
                }

                if (_hoveredTaillight != null)
                {
                    return _hoveredTaillight.IsMounted
                        ? $"[LMB] Toggle {_hoveredTaillight.DisplayName}  |  [F] Dismount"
                        : $"[LMB] Pick up {_hoveredTaillight.DisplayName}";
                }

                if (_hoveredSeatSpot != null)
                {
                    return _hoveredSeatSpot.GetHoverPrompt();
                }

                if (_hoveredProp != null)
                {
                    if (!string.IsNullOrEmpty(_blockedDetachMessage))
                    {
                        return _blockedDetachMessage;
                    }

                    if (_hoveredProp.AttachedPart != null && _hoveredProp.AttachedPart.IsMounted)
                    {
                        return $"[LMB / F] Detach & Pick up {_hoveredProp.DisplayName}";
                    }

                    return $"[LMB] Pick up {_hoveredProp.DisplayName}";
                }

                return null;
            }
        }

        public string HeldActionPrompt
        {
            get
            {
                if (_heldSeat != null)
                {
                    return $"Sliding: {(_heldSeat.Role == SeatRole.Driver ? "Driver" : "Passenger")} Seat  (Move Mouse: Fore/Aft | Release [LMB])";
                }

                if (_heldMirror != null)
                {
                    return $"Adjusting: {_heldMirror.DisplayName}  (Move Mouse: Rotate Mirror | Release [LMB])";
                }

                if (_heldWindow != null)
                {
                    return $"Adjusting: {_heldWindow.DisplayName}  (Move Mouse | Release [LMB])";
                }

                if (_heldPanel != null)
                {
                    return $"Dragging: {_heldPanel.DisplayName}  (Move Mouse: Open/Close | Release [LMB])";
                }

                if (_heldProp != null)
                {
                    if (_isPouring && _pourTargetContainer != null)
                    {
                        return $"Pouring {_heldProp.DisplayName} into {_pourTargetContainer.DisplayName}...";
                    }

                    if (_pourTargetContainer != null)
                    {
                        return $"[Hold RMB] Pour {_heldProp.DisplayName} into {_pourTargetContainer.DisplayName}";
                    }

                    if (_hoveredWorldInteractable != null)
                    {
                        return _hoveredWorldInteractable.GetHoverPrompt(_heldProp.gameObject);
                    }

                    if (_candidateSlot != null)
                    {
                        return $"[LMB / F] Mount {_heldProp.DisplayName} into {_candidateSlot.SlotName}";
                    }

                    if (!string.IsNullOrEmpty(_blockedSlotMessage))
                    {
                        return $"{_blockedSlotMessage}  ([LMB] Drop)";
                    }

                    if (_heldProp.AttachedPart is HeadlightPart || _heldProp.AttachedPart is TaillightPart)
                    {
                        return $"Holding: {_heldProp.DisplayName}  ([RMB] Toggle Light | [LMB] Drop | [R] Rotate)";
                    }

                    return $"Holding: {_heldProp.DisplayName}  ([LMB] Drop | [MMB/R] Rotate | [Scroll] Distance)";
                }

                return null;
            }
        }

        public void ConfigureReferences(RoadTripInputReader reader, Camera cam, FirstPersonController controller)
        {
            inputReader = reader;
            playerCamera = cam;
            fpsController = controller;
        }

        public void ConfigurePourAudio(AudioClip pourLoop)
        {
            pourLoopClip = pourLoop;
        }

        private void OnDestroy()
        {
            if (_pourStreamRenderer != null)
            {
                Destroy(_pourStreamRenderer.gameObject);
                _pourStreamRenderer = null;
            }

            if (_pourStreamMaterial != null)
            {
                Destroy(_pourStreamMaterial);
                _pourStreamMaterial = null;
            }

            if (_ghostPreviewRoot != null)
            {
                Destroy(_ghostPreviewRoot);
                _ghostPreviewRoot = null;
            }

            if (_ghostMaterial != null)
            {
                Destroy(_ghostMaterial);
                _ghostMaterial = null;
            }
        }

        private void LateUpdate()
        {
            if (inputReader == null || playerCamera == null)
            {
                _hoveredProp = null;
                _hoveredPanel = null;
                _hoveredFuelCap = null;
                _hoveredFuelCollider = null;
                _blockedDetachMessage = null;
                ClearSlotCandidate();
                StopPouringVisuals();
                return;
            }

            bool isSeated = fpsController != null && fpsController.IsSeated;
            bool isThirdPerson = fpsController != null && fpsController.IsThirdPerson;
            bool canInteractWithProps = !isSeated;
            bool canInteractWithPanels = !isSeated || !isThirdPerson;

            if (isSeated && _heldProp != null)
            {
                DropHeldProp();
            }

            if (isSeated && isThirdPerson && IsDraggingAnyControl)
            {
                ReleaseHeldPanel();
                ReleaseHeldMirror();
                ReleaseHeldWindow();
                ReleaseHeldSeat();
            }

            // Keyboard [L] headlight toggle only for Driver seat or on-foot aiming directly at a vehicle.
            // Passenger seat intentionally has ZERO keyboard driving controls!
            if (inputReader.WasToggleHeadlightsPressed())
            {
                if (fpsController != null && fpsController.IsDriverSeat)
                {
                    fpsController.ActiveVehicle?.CycleHeadlights();
                }
                else if (!isSeated)
                {
                    FindHoveredOrNearbyVehicle()?.CycleHeadlights();
                }
            }

            // Release active horn button when LMB is released.
            if (_heldHornControl != null && (!inputReader.IsGrabHeld() || inputReader.WasGrabReleased()))
            {
                _heldHornControl.SetHeld(false);
                _heldHornControl = null;
            }

            if (!canInteractWithProps && !canInteractWithPanels)
            {
                ClearHoverState();
                ClearSlotCandidate();
                return;
            }

            if (_heldSeat != null)
            {
                ClearSlotCandidate();
                if (!inputReader.IsGrabHeld() || inputReader.WasGrabReleased())
                {
                    ReleaseHeldSeat();
                }
                else
                {
                    Vector2 mouseDelta = ReadActiveLookDelta(isSeated);
                    if (mouseDelta.sqrMagnitude > 0.0001f)
                    {
                        _heldSeat.ApplyMouseDrag(mouseDelta, playerCamera, 0.0022f);
                    }
                }
            }
            else if (_heldMirror != null)
            {
                ClearSlotCandidate();
                if (!inputReader.IsGrabHeld() || inputReader.WasGrabReleased())
                {
                    ReleaseHeldMirror();
                }
                else
                {
                    Vector2 mouseDelta = ReadActiveLookDelta(isSeated);
                    if (mouseDelta.sqrMagnitude > 0.0001f)
                    {
                        _heldMirror.ApplyMouseDrag(mouseDelta, 0.28f);
                    }
                }
            }
            else if (_heldWindow != null)
            {
                ClearSlotCandidate();
                if (!inputReader.IsGrabHeld() || inputReader.WasGrabReleased())
                {
                    ReleaseHeldWindow();
                }
                else
                {
                    Vector2 mouseDelta = ReadActiveLookDelta(isSeated);
                    if (mouseDelta.sqrMagnitude > 0.0001f)
                    {
                        _heldWindow.ApplyMouseDrag(mouseDelta, playerCamera, 0.0055f);
                    }
                }
            }
            else if (_heldPanel != null)
            {
                ClearSlotCandidate();
                if (!_isScriptedPanelGrab && (!inputReader.IsGrabHeld() || inputReader.WasGrabReleased()))
                {
                    ReleaseHeldPanel();
                }
                else if (Vector3.Distance(GetHoldAnchorPosition(), _heldPanel.GetWorldGrabPoint()) > reachDistance * 1.45f)
                {
                    ReleaseHeldPanel();
                }
                else
                {
                    Vector2 mouseDelta = ReadActiveLookDelta(isSeated);
                    if (mouseDelta.sqrMagnitude > 0.0001f)
                    {
                        _heldPanel.ApplyMouseDrag(mouseDelta, playerCamera, panelDragSensitivity);
                    }
                }
            }
            else if (_heldProp != null)
            {
                float scrollY = inputReader.ReadScrollY();
                if (Mathf.Abs(scrollY) > 0.01f)
                {
                    _holdDistance = Mathf.Clamp(_holdDistance + Mathf.Sign(scrollY) * scrollStep * 1.5f, minHoldDistance, maxHoldDistance);
                }

                if (inputReader.IsRotateHeld())
                {
                    Vector2 delta = inputReader.ReadOnFootLook() * rotateSpeed;
                    Quaternion yawRot = Quaternion.AngleAxis(-delta.x, playerCamera.transform.up);
                    Quaternion pitchRot = Quaternion.AngleAxis(delta.y, playerCamera.transform.right);
                    _heldRotationOffset = Quaternion.Inverse(playerCamera.transform.rotation) *
                        (yawRot * pitchRot * (playerCamera.transform.rotation * _heldRotationOffset));
                }

                UpdateSlotCandidate();
                UpdatePouring();
                UpdateHeldWorldInteractable();

                if (_heldProp.AttachedPart is HeadlightPart heldHl && inputReader.WasAltActionPressedAny())
                {
                    heldHl.ToggleStandalone();
                }
                else if (_heldProp.AttachedPart is TaillightPart heldTl && inputReader.WasAltActionPressedAny())
                {
                    heldTl.ToggleStandalone();
                }

                if (_hoveredWorldInteractable != null && inputReader.WasGrabPressed())
                {
                    GameObject heldGo = _heldProp.gameObject;
                    IWorldInteractable targetInteractable = _hoveredWorldInteractable;
                    DropHeldProp();
                    targetInteractable.Interact(fpsController != null ? fpsController.gameObject : gameObject, heldGo);
                }
                else if (_candidateSlot != null && (inputReader.WasGrabPressed() || inputReader.WasInteractPressed()))
                {
                    MountHeldPartIntoCandidateSlot();
                }
                else if (inputReader.WasGrabPressed())
                {
                    DropHeldProp();
                }
            }
            else
            {
                StopPouringVisuals();
                ClearSlotCandidate();
                UpdateHoverRaycast(canInteractWithProps, canInteractWithPanels);

                // Scroll adjusts hovered radio knobs.
                if (_hoveredRadio != null)
                {
                    float scrollY = inputReader.ReadAnyScrollY();
                    if (Mathf.Abs(scrollY) > 0.05f)
                    {
                        _hoveredRadio.InteractSubControl(_hoveredRadioCollider, scrollY > 0f ? 1 : -1);
                        LastControlInteractTime = Time.unscaledTime;
                        LastControlInteractPoint = _hoveredHitPoint;
                    }
                }

                // [F] dismounts any mounted VehiclePart under cursor (mirrors, headlights, doors, flatbed sides, radios, wheels, tires, hubcaps, engines).
                if (!isSeated && _hoveredDismountablePart != null && _hoveredDismountablePart.IsMounted && inputReader.WasDismountKeyPressed())
                {
                    if (_hoveredDismountablePart.CurrentSlot != null)
                    {
                        if (_hoveredDismountablePart.CurrentSlot.CanDetachPart(out string reason))
                        {
                            VehiclePart detached = _hoveredDismountablePart.CurrentSlot.DetachPart(applyDetachOffset: true);
                            if (detached != null && detached.TryGetComponent<GrabbableProp>(out var gp))
                            {
                                gp.EnsureBody();
                                PickUp(gp, _hoveredHitPoint, _hoveredHitNormal);
                            }
                        }
                        else
                        {
                            _blockedDetachMessage = reason;
                        }
                    }
                }
                // [E] or [F] sits in a hovered Driver or Passenger seat spot (or switches seats inside the cab!).
                else if (_hoveredSeatSpot != null && (inputReader.WasSitKeyPressed() || inputReader.WasDismountKeyPressed()))
                {
                    ModularVehicle seatVeh = _hoveredSeatSpot.OwnerVehicle;
                    if (seatVeh != null && fpsController != null)
                    {
                        fpsController.EnterVehicle(seatVeh, _hoveredSeatSpot.Role);
                    }
                }
                else if (inputReader.WasGrabPressed())
                {
                    if (_hoveredControl != null)
                    {
                        LastControlInteractTime = Time.unscaledTime;
                        LastControlInteractPoint = _hoveredHitPoint;
                        if (_hoveredControl.ControlKind == VehicleControlKind.Horn)
                        {
                            _heldHornControl = _hoveredControl;
                            _heldHornControl.SetHeld(true);
                        }
                        else
                        {
                            _hoveredControl.TriggerInteract();
                        }
                    }
                    else if (_hoveredRadio != null)
                    {
                        LastControlInteractTime = Time.unscaledTime;
                        LastControlInteractPoint = _hoveredHitPoint;
                        _hoveredRadio.InteractSubControl(_hoveredRadioCollider, 0);
                    }
                    else if (_hoveredWindow != null)
                    {
                        _heldWindow = _hoveredWindow;
                        _heldWindow.BeginDrag(_hoveredHitPoint);
                    }
                    else if (_hoveredSeatSpot != null)
                    {
                        _heldSeat = _hoveredSeatSpot;
                        _heldSeat.BeginDrag(_hoveredHitPoint);
                    }
                    else if (_hoveredMirror != null && _hoveredMirror.IsMounted)
                    {
                        _heldMirror = _hoveredMirror;
                        _heldMirror.BeginAdjust(_hoveredHitPoint);
                    }
                    else if (_hoveredMirror != null && !_hoveredMirror.IsMounted && canInteractWithProps)
                    {
                        TryPickUpSpecificPart(_hoveredMirror);
                    }
                    else if (_hoveredFuelCap != null)
                    {
                        LastControlInteractTime = Time.unscaledTime;
                        LastControlInteractPoint = _hoveredHitPoint;
                        _hoveredFuelCap.ToggleInteraction(_hoveredFuelCollider);
                    }
                    else if (_hoveredPanel != null)
                    {
                        GrabPanel(_hoveredPanel, _hoveredHitPoint, _hoveredHitNormal);
                    }
                    else if (_hoveredWorldInteractable != null)
                    {
                        LastControlInteractTime = Time.unscaledTime;
                        LastControlInteractPoint = _hoveredHitPoint;
                        _hoveredWorldInteractable.Interact(fpsController != null ? fpsController.gameObject : gameObject, null);
                    }
                    else if (_hoveredHeadlight != null && _hoveredHeadlight.IsMounted)
                    {
                        LastControlInteractTime = Time.unscaledTime;
                        LastControlInteractPoint = _hoveredHitPoint;
                        _hoveredHeadlight.ToggleStandalone();
                    }
                    else if (_hoveredHeadlight != null && !_hoveredHeadlight.IsMounted && canInteractWithProps)
                    {
                        TryPickUpSpecificPart(_hoveredHeadlight);
                    }
                    else if (_hoveredTaillight != null && _hoveredTaillight.IsMounted)
                    {
                        LastControlInteractTime = Time.unscaledTime;
                        LastControlInteractPoint = _hoveredHitPoint;
                        _hoveredTaillight.ToggleStandalone();
                    }
                    else if (_hoveredTaillight != null && !_hoveredTaillight.IsMounted && canInteractWithProps)
                    {
                        TryPickUpSpecificPart(_hoveredTaillight);
                    }
                    else if (_hoveredProp != null)
                    {
                        TryPickUpOrDetachHoveredProp();
                    }
                }
            }
        }

        private void FixedUpdate()
        {
            if (playerCamera == null)
            {
                return;
            }

            if (_heldProp == null || _heldProp.Body == null)
            {
                return;
            }

            Rigidbody rb = _heldProp.Body;
            Vector3 propAnchorPos = GetHoldAnchorPosition();
            Vector3 propTargetPos = propAnchorPos + playerCamera.transform.forward * _holdDistance;
            Vector3 displacement = propTargetPos - rb.position;

            // Drop automatically if the object snags far away behind an obstacle.
            if (displacement.magnitude > reachDistance * 1.6f)
            {
                DropHeldProp();
                return;
            }

            // Heavy engines (e.g. 240 kg bus diesel) feel weightier yet stay comfortably carriable.
            float heavyFactor = Mathf.Lerp(1f, 0.55f, Mathf.InverseLerp(25f, 250f, rb.mass));
            Vector3 springForce = displacement * (springStrength * rb.mass * 0.25f * heavyFactor)
                - rb.linearVelocity * (dampingStrength * rb.mass * 0.28f);
            float maxAllowed = Mathf.Max(maxForceNewtons, rb.mass * 32f);
            if (springForce.sqrMagnitude > maxAllowed * maxAllowed)
            {
                springForce = springForce.normalized * maxAllowed;
            }

            rb.AddForce(springForce, ForceMode.Force);

            Quaternion targetRot = playerCamera.transform.rotation * _heldRotationOffset;
            if (_isPouring)
            {
                targetRot = targetRot * Quaternion.Euler(0f, 0f, -58f);
            }
            rb.MoveRotation(Quaternion.Slerp(rb.rotation, targetRot, Time.fixedDeltaTime * 14f));
        }

        private void UpdatePouring()
        {
            _pourTargetContainer = null;
            if (_heldFluidContainer == null || _heldFluidContainer.TotalLiters <= 0.005f)
            {
                StopPouringVisuals();
                return;
            }

            Vector3 spoutPos = _heldFluidContainer.PourSpoutWorldPosition;
            float bestDistSq = 1.35f * 1.35f;
            FluidContainer bestTarget = null;
            Vector3 bestTargetPos = Vector3.zero;

            // 1. Check look ray first for open vehicle fuel caps or loose FluidContainers.
            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            int hitCount = Physics.RaycastNonAlloc(ray, _hoverHitBuffer, reachDistance + 0.8f, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < hitCount; i++)
            {
                Collider col = _hoverHitBuffer[i].collider;
                if (col == null || col.transform.IsChildOf(_heldProp.transform))
                {
                    continue;
                }

                FuelCapController cap = col.GetComponentInParent<FuelCapController>();
                if (cap != null && cap.CanReceiveFuel && cap.TargetContainer != null)
                {
                    bestTarget = cap.TargetContainer;
                    bestTargetPos = cap.FillerNeckAnchor.position;
                    break;
                }

                FluidContainer otherFc = col.GetComponentInParent<FluidContainer>();
                if (otherFc != null && otherFc != _heldFluidContainer && otherFc.GetComponent<ModularVehicle>() == null)
                {
                    bestTarget = otherFc;
                    bestTargetPos = otherFc.PourSpoutWorldPosition;
                    break;
                }
            }

            // 2. Proximity fallback near the held container spout.
            if (bestTarget == null)
            {
                int overlapCount = Physics.OverlapSphereNonAlloc(spoutPos, 1.15f, _slotOverlapBuffer, ~0, QueryTriggerInteraction.Collide);
                for (int i = 0; i < overlapCount; i++)
                {
                    Collider col = _slotOverlapBuffer[i];
                    if (col == null || col.transform.IsChildOf(_heldProp.transform))
                    {
                        continue;
                    }

                    FuelCapController cap = col.GetComponentInParent<FuelCapController>();
                    if (cap != null && cap.CanReceiveFuel && cap.TargetContainer != null)
                    {
                        float dSq = (cap.FillerNeckAnchor.position - spoutPos).sqrMagnitude;
                        if (dSq < bestDistSq)
                        {
                            bestDistSq = dSq;
                            bestTarget = cap.TargetContainer;
                            bestTargetPos = cap.FillerNeckAnchor.position;
                        }
                        continue;
                    }

                    FluidContainer otherFc = col.GetComponentInParent<FluidContainer>();
                    if (otherFc != null && otherFc != _heldFluidContainer && otherFc.GetComponent<ModularVehicle>() == null)
                    {
                        float dSq = (otherFc.PourSpoutWorldPosition - spoutPos).sqrMagnitude;
                        if (dSq < bestDistSq)
                        {
                            bestDistSq = dSq;
                            bestTarget = otherFc;
                            bestTargetPos = otherFc.PourSpoutWorldPosition;
                        }
                    }
                }
            }

            _pourTargetContainer = bestTarget;
            _pourTargetWorldPos = bestTargetPos;

            bool wantsPour = _pourTargetContainer != null && _pourTargetContainer.RemainingCapacityLiters > 0.005f && inputReader.IsAltActionHeld();
            if (!wantsPour)
            {
                StopPouringVisuals();
                return;
            }

            _isPouring = true;
            float transferred = _heldFluidContainer.PourInto(_pourTargetContainer, _heldFluidContainer.PourRateLitersPerSec * Time.deltaTime);
            if (transferred > 0f)
            {
                UpdatePourStreamVisual(spoutPos, _pourTargetWorldPos, _heldFluidContainer.GetPrimaryFluidColor());
                UpdatePourAudio(true, spoutPos);
            }
            else
            {
                StopPouringVisuals();
            }
        }

        private void UpdatePourStreamVisual(Vector3 startPos, Vector3 endPos, Color fluidColor)
        {
            if (_pourStreamRenderer == null)
            {
                GameObject go = new GameObject("PourLiquidStream");
                _pourStreamRenderer = go.AddComponent<LineRenderer>();
                _pourStreamRenderer.positionCount = 8;
                _pourStreamRenderer.startWidth = 0.022f;
                _pourStreamRenderer.endWidth = 0.014f;
                _pourStreamRenderer.useWorldSpace = true;
                _pourStreamRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _pourStreamRenderer.receiveShadows = false;

                Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                _pourStreamMaterial = new Material(shader) { name = "M_PourStream" };
                _pourStreamRenderer.sharedMaterial = _pourStreamMaterial;
            }

            if (_pourStreamMaterial.HasProperty("_BaseColor"))
            {
                _pourStreamMaterial.SetColor("_BaseColor", fluidColor);
            }
            _pourStreamRenderer.startColor = fluidColor;
            _pourStreamRenderer.endColor = fluidColor;

            Vector3 mid = Vector3.Lerp(startPos, endPos, 0.5f) + Vector3.up * 0.08f;
            for (int i = 0; i < 8; i++)
            {
                float t = i / 7f;
                float u = 1f - t;
                Vector3 p = (u * u) * startPos + (2f * u * t) * mid + (t * t) * endPos;
                _pourStreamRenderer.SetPosition(i, p);
            }

            if (!_pourStreamRenderer.gameObject.activeSelf)
            {
                _pourStreamRenderer.gameObject.SetActive(true);
            }
        }

        private void UpdatePourAudio(bool active, Vector3 worldPos)
        {
            if (pourLoopClip == null)
            {
                return;
            }

            if (_pourAudioSource == null)
            {
                GameObject ao = new GameObject("Audio_PourLoop");
                ao.transform.SetParent(transform, false);
                _pourAudioSource = ao.AddComponent<AudioSource>();
                _pourAudioSource.clip = pourLoopClip;
                _pourAudioSource.loop = true;
                _pourAudioSource.playOnAwake = false;
                _pourAudioSource.spatialBlend = 0.85f;
                _pourAudioSource.minDistance = 1.0f;
                _pourAudioSource.maxDistance = 14f;
            }

            _pourAudioSource.transform.position = worldPos;
            if (active)
            {
                float fillPitch = _pourTargetContainer != null ? Mathf.Lerp(0.92f, 1.24f, _pourTargetContainer.FillNormalized) : 1.0f;
                _pourAudioSource.pitch = fillPitch;
                _pourAudioSource.volume = 0.65f;
                if (!_pourAudioSource.isPlaying)
                {
                    _pourAudioSource.Play();
                }
            }
            else if (_pourAudioSource.isPlaying)
            {
                _pourAudioSource.Stop();
            }
        }

        private void StopPouringVisuals()
        {
            _isPouring = false;
            if (_pourStreamRenderer != null && _pourStreamRenderer.gameObject.activeSelf)
            {
                _pourStreamRenderer.gameObject.SetActive(false);
            }
            UpdatePourAudio(false, transform.position);
        }

        private void UpdateSlotCandidate()
        {
            _candidateSlot = null;
            _blockedSlotMessage = null;

            VehiclePart heldPart = _heldProp != null ? _heldProp.AttachedPart : null;
            if (heldPart == null)
            {
                HideGhostPreview();
                return;
            }

            VehiclePartSlot bestSlot = null;
            float bestDistSq = float.MaxValue;

            // 1. Check direct look ray (including trigger colliders for slot volumes).
            bool isThirdPerson = fpsController != null && fpsController.IsThirdPerson;
            float rayLength = isThirdPerson
                ? reachDistance + fpsController.CurrentOrbitDistance + 0.9f
                : reachDistance + 0.6f;

            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            int hitCount = Physics.RaycastNonAlloc(ray, _hoverHitBuffer, rayLength, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < hitCount; i++)
            {
                Collider col = _hoverHitBuffer[i].collider;
                if (col == null)
                {
                    continue;
                }

                VehiclePartSlot slot = col.GetComponentInParent<VehiclePartSlot>();
                if (slot == null || slot.AcceptedPartType != heldPart.PartType || slot.transform.IsChildOf(heldPart.transform))
                {
                    continue;
                }

                float dSq = (_hoverHitBuffer[i].point - GetHoldAnchorPosition()).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestSlot = slot;
                }
            }

            // 2. Also check spatial proximity around the held engine so dragging near the bay snaps naturally.
            if (bestSlot == null)
            {
                int overlapCount = Physics.OverlapSphereNonAlloc(
                    _heldProp.transform.position,
                    slotOverlapRadius,
                    _slotOverlapBuffer,
                    ~0,
                    QueryTriggerInteraction.Collide);

                for (int i = 0; i < overlapCount; i++)
                {
                    Collider col = _slotOverlapBuffer[i];
                    if (col == null)
                    {
                        continue;
                    }

                    VehiclePartSlot slot = col.GetComponentInParent<VehiclePartSlot>();
                    if (slot == null || slot.AcceptedPartType != heldPart.PartType)
                    {
                        continue;
                    }

                    float radius = Mathf.Max(slotOverlapRadius, slot.SnapRadius);
                    float dSq = (_heldProp.transform.position - slot.MountPoint.position).sqrMagnitude;
                    if (dSq <= radius * radius && dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        bestSlot = slot;
                    }
                }
            }

            if (bestSlot == null)
            {
                HideGhostPreview();
                return;
            }

            if (bestSlot.CanAcceptPart(heldPart, out string blockedReason))
            {
                _candidateSlot = bestSlot;
                ShowGhostPreview(heldPart, bestSlot);
            }
            else
            {
                _blockedSlotMessage = blockedReason;
                HideGhostPreview();
            }
        }

        private void ClearSlotCandidate()
        {
            _candidateSlot = null;
            _blockedSlotMessage = null;
            HideGhostPreview();
        }

        private void EnsureGhostPreview(VehiclePart part)
        {
            if (_ghostMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                _ghostMaterial = new Material(shader) { name = "M_SlotGhostPreview" };
                Color c = new Color(0.22f, 0.92f, 0.42f, 0.42f);
                if (_ghostMaterial.HasProperty("_BaseColor"))
                {
                    _ghostMaterial.SetColor("_BaseColor", c);
                }

                if (_ghostMaterial.HasProperty("_Surface"))
                {
                    _ghostMaterial.SetFloat("_Surface", 1f);
                    _ghostMaterial.SetFloat("_Blend", 0f);
                    _ghostMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    _ghostMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    _ghostMaterial.SetInt("_ZWrite", 0);
                    _ghostMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    _ghostMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                }

                if (_ghostMaterial.HasProperty("_EmissionColor"))
                {
                    _ghostMaterial.EnableKeyword("_EMISSION");
                    _ghostMaterial.SetColor("_EmissionColor", new Color(0.12f, 0.55f, 0.24f));
                }
            }

            if (_ghostPreviewRoot == null)
            {
                _ghostPreviewRoot = new GameObject("SlotGhostPreview");
                _ghostMeshFilter = _ghostPreviewRoot.AddComponent<MeshFilter>();
                MeshRenderer mr = _ghostPreviewRoot.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _ghostMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            if (_ghostSourcePart != part)
            {
                _ghostSourcePart = part;
                MeshFilter partMf = part.GetComponentInChildren<MeshFilter>();
                _ghostMeshFilter.sharedMesh = partMf != null ? partMf.sharedMesh : null;
            }
        }

        private void ShowGhostPreview(VehiclePart part, VehiclePartSlot slot)
        {
            EnsureGhostPreview(part);
            if (_ghostPreviewRoot == null || _ghostMeshFilter.sharedMesh == null)
            {
                return;
            }

            Vector3 worldPos = slot.MountPoint.TransformPoint(part.MountLocalPositionOffset);
            Quaternion worldRot = slot.MountPoint.rotation * Quaternion.Euler(part.MountLocalEulerOffset);
            _ghostPreviewRoot.transform.SetPositionAndRotation(worldPos, worldRot);
            _ghostPreviewRoot.transform.localScale = part.transform.lossyScale;
            if (!_ghostPreviewRoot.activeSelf)
            {
                _ghostPreviewRoot.SetActive(true);
            }
        }

        private void HideGhostPreview()
        {
            if (_ghostPreviewRoot != null && _ghostPreviewRoot.activeSelf)
            {
                _ghostPreviewRoot.SetActive(false);
            }
        }

        private void ClearHoverState()
        {
            _hoveredProp = null;
            _hoveredPanel = null;
            _hoveredFuelCap = null;
            _hoveredFuelCollider = null;
            _hoveredMirror = null;
            _hoveredWindow = null;
            _hoveredControl = null;
            _hoveredRadio = null;
            _hoveredRadioCollider = null;
            _hoveredHeadlight = null;
            _hoveredTaillight = null;
            _hoveredWorldInteractable = null;
            _hoveredSeatSpot = null;
            _hoveredDismountablePart = null;
            _blockedDetachMessage = null;
            _hoveredHitPoint = Vector3.zero;
            _hoveredHitNormal = Vector3.zero;
        }

        private Vector2 ReadActiveLookDelta(bool isSeated)
        {
            return (isSeated && fpsController != null && fpsController.IsDriverSeat)
                ? inputReader.ReadDrivingLook()
                : inputReader.ReadOnFootLook();
        }

        private ModularVehicle FindHoveredOrNearbyVehicle()
        {
            if (playerCamera != null)
            {
                Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
                if (Physics.Raycast(ray, out RaycastHit hit, 8f, ~0, QueryTriggerInteraction.Ignore))
                {
                    ModularVehicle v = hit.collider.GetComponentInParent<ModularVehicle>();
                    if (v != null) return v;
                }
            }
            return fpsController != null ? fpsController.NearbyVehicle : null;
        }

        private void UpdateHoverRaycast(bool allowProps, bool allowPanels)
        {
            ClearHoverState();

            bool isSeated = fpsController != null && fpsController.IsSeated;
            bool isThirdPerson = fpsController != null && fpsController.IsThirdPerson;
            float rayLength = (!isSeated && isThirdPerson)
                ? reachDistance + fpsController.CurrentOrbitDistance + 0.75f
                : reachDistance;

            Vector3 camPos = playerCamera.transform.position;
            Vector3 camFwd = playerCamera.transform.forward;
            RaycastHit closestHit = default;
            bool found = false;
            float closestDist = float.MaxValue;
            Vector3 resolvedHitPoint = Vector3.zero;
            Vector3 resolvedHitNormal = Vector3.up;

            ModularVehicle activeVeh = isSeated && fpsController != null ? fpsController.ActiveVehicle : null;
            Rigidbody vehRb = activeVeh != null ? activeVeh.Body : null;

            if (activeVeh != null && vehRb != null)
            {
                // 1. Cast against active vehicle colliders in PhysX Rigidbody space so interpolated
                //    visual meshes & camera always align 1:1 with colliders at high speed.
                Vector3 localOrig = activeVeh.transform.InverseTransformPoint(camPos);
                Vector3 localDir = activeVeh.transform.InverseTransformDirection(camFwd);
                Vector3 physOrig = vehRb.position + vehRb.rotation * localOrig;
                Vector3 physDir = (vehRb.rotation * localDir).normalized;

                int vehHitCount = Physics.RaycastNonAlloc(new Ray(physOrig, physDir), _hoverHitBuffer, rayLength, ~0, QueryTriggerInteraction.Collide);
                if (TryPickBestHoverHit(_hoverHitBuffer, vehHitCount, allowPanels, activeVeh.transform, onlyMatchingRoot: true, out RaycastHit vehHit))
                {
                    closestHit = vehHit;
                    closestDist = vehHit.distance;
                    found = true;

                    Quaternion invRbRot = Quaternion.Inverse(vehRb.rotation);
                    Vector3 hitLocalPos = invRbRot * (vehHit.point - vehRb.position);
                    Vector3 hitLocalNorm = invRbRot * vehHit.normal;
                    resolvedHitPoint = activeVeh.transform.TransformPoint(hitLocalPos);
                    resolvedHitNormal = activeVeh.transform.TransformDirection(hitLocalNorm).normalized;
                }

                // 2. Cast in visual space for non-vehicle world colliders and take whichever is closer.
                int worldHitCount = Physics.RaycastNonAlloc(new Ray(camPos, camFwd), _hoverHitBuffer, rayLength, ~0, QueryTriggerInteraction.Collide);
                if (TryPickBestHoverHit(_hoverHitBuffer, worldHitCount, allowPanels, activeVeh.transform, onlyMatchingRoot: false, out RaycastHit worldHit) &&
                    worldHit.distance < closestDist)
                {
                    closestHit = worldHit;
                    closestDist = worldHit.distance;
                    found = true;
                    resolvedHitPoint = worldHit.point;
                    resolvedHitNormal = worldHit.normal;
                }
            }
            else
            {
                int hitCount = Physics.RaycastNonAlloc(new Ray(camPos, camFwd), _hoverHitBuffer, rayLength, ~0, QueryTriggerInteraction.Collide);
                if (TryPickBestHoverHit(_hoverHitBuffer, hitCount, allowPanels, filterRoot: null, onlyMatchingRoot: false, out RaycastHit stdHit))
                {
                    closestHit = stdHit;
                    closestDist = stdHit.distance;
                    found = true;
                    resolvedHitPoint = stdHit.point;
                    resolvedHitNormal = stdHit.normal;
                }
            }

            if (!found)
            {
                return;
            }

            if (!isSeated && isThirdPerson && Vector3.Distance(GetHoldAnchorPosition(), resolvedHitPoint) > reachDistance + 0.5f)
            {
                return;
            }

            _hoveredHitPoint = resolvedHitPoint;
            _hoveredHitNormal = resolvedHitNormal;
            Collider hitCol = closestHit.collider;

            if (allowPanels)
            {
                // 1. Physical interactive controls (Handbrake, Ignition, HeadlightSwitch, Horn, GearShifter, GarageLightSwitch)
                VehicleInteractiveControl ctrl = hitCol.GetComponentInParent<VehicleInteractiveControl>();
                if (ctrl != null)
                {
                    _hoveredControl = ctrl;
                    return;
                }

                // 2. Car Radio (sub-controls + [F] dismount ONLY when mounted in a car; loose radios fall through to pickup!)
                CarRadioPart radio = hitCol.GetComponentInParent<CarRadioPart>();
                if (radio != null && radio.IsMounted)
                {
                    _hoveredRadio = radio;
                    _hoveredRadioCollider = hitCol;
                    _hoveredDismountablePart = radio;
                    return;
                }

                // 3. Door window glass or rotating crank handle
                VehicleWindowController win = hitCol.GetComponentInParent<VehicleWindowController>();
                if (win != null)
                {
                    _hoveredWindow = win;
                    return;
                }

                // 4. Side mirror (drag to rotate, [F] to dismount)
                SideMirrorPart mirror = hitCol.GetComponentInParent<SideMirrorPart>();
                if (mirror != null)
                {
                    _hoveredMirror = mirror;
                    _hoveredDismountablePart = mirror;
                    return;
                }

                // 5. Fuel flap / cap
                FuelCapController fuelCap = hitCol.GetComponentInParent<FuelCapController>();
                if (fuelCap != null)
                {
                    _hoveredFuelCap = fuelCap;
                    _hoveredFuelCollider = hitCol;
                    return;
                }

                // 6. Headlight (toggle on/off, [F] to dismount)
                HeadlightPart hl = hitCol.GetComponentInParent<HeadlightPart>();
                if (hl != null)
                {
                    _hoveredHeadlight = hl;
                    _hoveredDismountablePart = hl;
                    return;
                }

                // 6b. Taillight (toggle on/off, [F] to dismount)
                TaillightPart tl = hitCol.GetComponentInParent<TaillightPart>();
                if (tl != null)
                {
                    _hoveredTaillight = tl;
                    _hoveredDismountablePart = tl;
                    return;
                }

                // 6c. World interactables (gas station pumps, sell counter bins)
                IWorldInteractable worldInt = hitCol.GetComponentInParent<IWorldInteractable>();
                if (worldInt != null)
                {
                    _hoveredWorldInteractable = worldInt;
                    return;
                }

                // 7. Hinged doors / hood / trunk / flatbed drop-sides
                VehicleHingedPart panel = hitCol.GetComponentInParent<VehicleHingedPart>();
                if (panel != null && panel.enabled)
                {
                    _hoveredPanel = panel;
                    if (panel.TryGetComponent<DoorPart>(out var doorPart))
                    {
                        _hoveredDismountablePart = doorPart;
                    }
                    return;
                }

                // 8. Interactive Driver / Passenger seat spots
                VehicleSeatSpot seatSpot = hitCol.GetComponentInParent<VehicleSeatSpot>();
                if (seatSpot != null)
                {
                    _hoveredSeatSpot = seatSpot;
                    return;
                }
            }

            if (allowProps)
            {
                GrabbableProp prop = hitCol.GetComponentInParent<GrabbableProp>();
                if (prop != null)
                {
                    _hoveredProp = prop;
                    if (prop.AttachedPart != null)
                    {
                        _hoveredDismountablePart = prop.AttachedPart;
                        if (prop.AttachedPart.IsMounted && prop.AttachedPart.CurrentSlot != null)
                        {
                            if (!prop.AttachedPart.CurrentSlot.CanDetachPart(out string blockedReason))
                            {
                                _blockedDetachMessage = blockedReason;
                            }
                        }
                    }
                }
            }
        }

        private bool TryPickBestHoverHit(
            RaycastHit[] hits,
            int hitCount,
            bool allowPanels,
            Transform filterRoot,
            bool onlyMatchingRoot,
            out RaycastHit bestHit)
        {
            float closestDist = float.MaxValue;
            bestHit = default;
            bool found = false;

            float closestSolidDist = float.MaxValue;
            float closestMirrorDist = float.MaxValue;
            RaycastHit closestMirrorHit = default;
            bool hasMirrorHit = false;

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null)
                {
                    continue;
                }

                if (filterRoot != null)
                {
                    bool underRoot = hit.collider.transform == filterRoot || hit.collider.transform.IsChildOf(filterRoot);
                    if (onlyMatchingRoot != underRoot)
                    {
                        continue;
                    }
                }

                // Ignore trigger volumes EXCEPT mounted wheel parts (rim/tire/hubcap) and collision-free
                // interactive windows/cranks so SphereCast suspension carries all weight and glass never collides.
                if (hit.collider.isTrigger)
                {
                    if (hit.collider.GetComponent<VehiclePartSlot>() != null ||
                        (hit.collider.GetComponentInParent<WheelTirePart>() == null &&
                         hit.collider.GetComponentInParent<WheelRimPart>() == null &&
                         hit.collider.GetComponentInParent<HubcapPart>() == null &&
                         hit.collider.GetComponentInParent<VehicleWindowController>() == null))
                    {
                        continue;
                    }
                }

                if (fpsController != null && (hit.collider.transform == fpsController.transform || hit.collider.transform.IsChildOf(fpsController.transform)))
                {
                    continue;
                }

                if (!hit.collider.isTrigger && hit.distance < closestSolidDist)
                {
                    closestSolidDist = hit.distance;
                }

                if (allowPanels && !hit.collider.isTrigger &&
                    hit.collider.GetComponentInParent<SideMirrorPart>() != null &&
                    hit.distance < closestMirrorDist)
                {
                    closestMirrorDist = hit.distance;
                    closestMirrorHit = hit;
                    hasMirrorHit = true;
                }

                if (hit.distance < closestDist)
                {
                    closestDist = hit.distance;
                    bestHit = hit;
                    found = true;
                }
            }

            if (!found)
            {
                return false;
            }

            // Allow aiming directly at a side mirror through a closed trigger window (e.g. Barkas sliding glass),
            // while solid door frames/panels/pillars still block clicking through opaque metal.
            if (bestHit.collider.isTrigger &&
                bestHit.collider.GetComponentInParent<VehicleWindowController>() != null &&
                hasMirrorHit && closestMirrorDist <= closestSolidDist + 0.001f)
            {
                bestHit = closestMirrorHit;
            }

            return true;
        }

        private void TryPickUpSpecificPart(VehiclePart part)
        {
            if (part == null) return;
            if (part.TryGetComponent<GrabbableProp>(out var gp))
            {
                gp.EnsureBody();
                PickUp(gp, _hoveredHitPoint, _hoveredHitNormal);
            }
        }

        private Vector3 GetHoldAnchorPosition()
        {
            if (fpsController != null && !fpsController.IsSeated && fpsController.IsThirdPerson)
            {
                return fpsController.transform.position + Vector3.up * fpsController.CurrentPivotY;
            }

            return playerCamera.transform.position;
        }

        private void TryPickUpOrDetachHoveredProp()
        {
            if (_hoveredProp == null)
            {
                return;
            }

            GrabbableProp prop = _hoveredProp;
            if (prop.AttachedPart != null && prop.AttachedPart.IsMounted && prop.AttachedPart.CurrentSlot != null)
            {
                if (!prop.AttachedPart.CurrentSlot.CanDetachPart(out string blockedReason))
                {
                    _blockedDetachMessage = blockedReason;
                    return;
                }

                prop.AttachedPart.CurrentSlot.DetachPart(applyDetachOffset: true);
                prop.EnsureBody();
            }

            PickUp(prop, _hoveredHitPoint, _hoveredHitNormal);
        }

        private void UpdateHeldWorldInteractable()
        {
            _hoveredWorldInteractable = null;
            if (playerCamera == null || _heldProp == null)
            {
                return;
            }

            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            int count = Physics.RaycastNonAlloc(ray, _hoverHitBuffer, reachDistance + 1.0f, ~0, QueryTriggerInteraction.Collide);
            float bestDist = float.MaxValue;
            IWorldInteractable best = null;
            for (int i = 0; i < count; i++)
            {
                Collider col = _hoverHitBuffer[i].collider;
                if (col == null || col.transform.IsChildOf(_heldProp.transform)) continue;
                if (fpsController != null && (col.transform == fpsController.transform || col.transform.IsChildOf(fpsController.transform))) continue;
                IWorldInteractable wi = col.GetComponentInParent<IWorldInteractable>();
                if (wi != null && _hoverHitBuffer[i].distance < bestDist)
                {
                    bestDist = _hoverHitBuffer[i].distance;
                    best = wi;
                }
            }
            _hoveredWorldInteractable = best;
        }

        private void DetachFromStreamingChunk(Transform tr)
        {
            Transform p = tr.parent;
            while (p != null)
            {
                if (p.name.StartsWith("RoadChunk_") || p.name == "LoadedChunks")
                {
                    tr.SetParent(null, worldPositionStays: true);
                    return;
                }
                p = p.parent;
            }
        }

        private void PickUp(GrabbableProp prop, Vector3 hitPoint, Vector3 hitNormal)
        {
            DetachFromStreamingChunk(prop.transform);
            Rigidbody rb = prop.EnsureBody();
            _heldProp = prop;
            _heldFluidContainer = prop.GetComponent<FluidContainer>();
            _heldPropCollider = prop.GetComponentInChildren<Collider>();
            _heldPropLocalGrabPoint = hitPoint.sqrMagnitude > 0.0001f
                ? prop.transform.InverseTransformPoint(hitPoint)
                : Vector3.zero;
            _heldPropLocalGrabNormal = hitNormal.sqrMagnitude > 0.0001f
                ? prop.transform.InverseTransformDirection(hitNormal).normalized
                : Vector3.up;
            _holdDistance = Mathf.Clamp(
                Vector3.Distance(GetHoldAnchorPosition(), prop.transform.position),
                minHoldDistance,
                maxHoldDistance);

            _originalLinearDamping = rb.linearDamping;
            _originalAngularDamping = rb.angularDamping;
            rb.linearDamping = 6f;
            rb.angularDamping = 8f;
            rb.useGravity = false;
            _heldRotationOffset = Quaternion.Inverse(playerCamera.transform.rotation) * rb.rotation;

            if (prop.TryGetComponent<PropImpactAudio>(out var impactAudio))
            {
                impactAudio.PlayPickup();
            }
        }

        public Vector3 GetHeldPropWorldGrabPoint()
        {
            if (_heldProp == null)
            {
                return Vector3.zero;
            }

            return _heldProp.transform.TransformPoint(_heldPropLocalGrabPoint);
        }

        public Vector3 GetHeldPropWorldGrabNormal()
        {
            if (_heldProp == null)
            {
                return Vector3.up;
            }

            return _heldPropLocalGrabNormal.sqrMagnitude > 0.0001f
                ? _heldProp.transform.TransformDirection(_heldPropLocalGrabNormal).normalized
                : Vector3.up;
        }

        private void MountHeldPartIntoCandidateSlot()
        {
            if (_heldProp == null || _candidateSlot == null || _heldProp.AttachedPart == null)
            {
                return;
            }

            GrabbableProp prop = _heldProp;
            VehiclePart part = prop.AttachedPart;
            VehiclePartSlot slot = _candidateSlot;

            _heldProp = null;
            _heldFluidContainer = null;
            _heldPropCollider = null;
            StopPouringVisuals();
            prop.ClearBodyCache();
            ClearSlotCandidate();

            slot.TryMount(part);
        }

        private void GrabPanel(VehicleHingedPart panel, Vector3 hitPoint, Vector3 hitNormal)
        {
            _heldPanel = panel;
            _isScriptedPanelGrab = false;
            _hoveredPanel = null;

            float minPanelDist = minHoldDistance * 0.55f;
            _holdDistance = Mathf.Clamp(
                Vector3.Distance(GetHoldAnchorPosition(), hitPoint),
                minPanelDist,
                maxHoldDistance);

            panel.BeginGrab(hitPoint, hitNormal);
        }

        public void ReleaseHeldMirror()
        {
            if (_heldMirror == null) return;
            _heldMirror.EndAdjust();
            _heldMirror = null;
        }

        public void ReleaseHeldWindow()
        {
            if (_heldWindow == null) return;
            _heldWindow.EndDrag();
            _heldWindow = null;
        }

        public void ReleaseHeldSeat()
        {
            if (_heldSeat == null) return;
            _heldSeat.EndDrag();
            _heldSeat = null;
        }

        public void ReleaseHeldPanel()
        {
            if (_heldPanel == null)
            {
                return;
            }

            _heldPanel.EndGrab();
            _heldPanel = null;
            _isScriptedPanelGrab = false;
        }

        private void DropHeldProp()
        {
            if (_heldProp == null)
            {
                return;
            }

            Rigidbody rb = _heldProp.Body;
            if (rb != null)
            {
                rb.linearDamping = _originalLinearDamping;
                rb.angularDamping = _originalAngularDamping;
                rb.useGravity = true;
            }

            _heldProp = null;
            _heldFluidContainer = null;
            _heldPropCollider = null;
            StopPouringVisuals();
            ClearSlotCandidate();
        }

        public void DropHeldObject()
        {
            ReleaseHeldPanel();
            ReleaseHeldMirror();
            ReleaseHeldWindow();
            ReleaseHeldSeat();
            DropHeldProp();
        }

        // Scriptable verification helpers for automated PlayMode scenarios.
        public bool TryGrabPanelByName(string panelName)
        {
            if (string.IsNullOrEmpty(panelName))
            {
                return false;
            }

            VehicleHingedPart[] panels = FindObjectsByType<VehicleHingedPart>();
            VehicleHingedPart target = null;
            for (int i = 0; i < panels.Length; i++)
            {
                if (panels[i] != null &&
                    (panels[i].gameObject.name == panelName || panels[i].DisplayName == panelName))
                {
                    target = panels[i];
                    break;
                }
            }

            if (target == null)
            {
                Debug.LogWarning($"[ObjectGrabController] TryGrabPanelByName could not find '{panelName}'.", this);
                return false;
            }

            ReleaseHeldPanel();
            DropHeldProp();

            Collider col = target.GetComponentInChildren<Collider>();
            Vector3 probePos = GetHoldAnchorPosition();
            Vector3 grabPoint = col != null ? col.ClosestPoint(probePos) : target.transform.position;
            Vector3 outward = probePos - grabPoint;
            if (col != null)
            {
                Vector3 fromCenter = grabPoint - col.bounds.center;
                if (fromCenter.sqrMagnitude > 0.0001f)
                {
                    outward = fromCenter;
                }
            }

            outward = outward.sqrMagnitude > 0.0001f ? outward.normalized : Vector3.up;
            GrabPanel(target, grabPoint, outward);
            _isScriptedPanelGrab = true;
            return true;
        }

        public bool TryPickUpPropByName(string propName)
        {
            if (string.IsNullOrEmpty(propName))
            {
                return false;
            }

            GrabbableProp[] props = FindObjectsByType<GrabbableProp>();
            GrabbableProp target = null;
            for (int i = 0; i < props.Length; i++)
            {
                if (props[i] != null &&
                    (props[i].gameObject.name == propName || props[i].DisplayName == propName))
                {
                    target = props[i];
                    break;
                }
            }

            if (target == null)
            {
                Debug.LogWarning($"[ObjectGrabController] TryPickUpPropByName could not find '{propName}'.", this);
                return false;
            }

            ReleaseHeldPanel();
            DropHeldProp();

            if (target.AttachedPart != null && target.AttachedPart.IsMounted && target.AttachedPart.CurrentSlot != null)
            {
                target.AttachedPart.CurrentSlot.DetachPart(applyDetachOffset: true, ignoreAccessCheck: true);
            }

            PickUp(target, target.transform.position, Vector3.up);
            return true;
        }
    }
}
