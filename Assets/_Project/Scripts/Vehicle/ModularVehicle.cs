using System.Collections.Generic;
using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Root vehicle simulation controller using a single compound Rigidbody + custom
    /// SphereCast wheel modules, anti-roll bars, aero drag, drivetrain, and modular part slots.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class ModularVehicle : MonoBehaviour
    {
        private static readonly List<ModularVehicle> s_allVehicles = new List<ModularVehicle>(8);
        public static IReadOnlyList<ModularVehicle> AllVehicles => s_allVehicles;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticRegistry()
        {
            s_allVehicles.Clear();
        }

        [Header("Identity")]
        [SerializeField] private string vehicleDisplayName = "Trabant 601";

        [Header("Configuration")]
        [SerializeField] private VehiclePhysicsConfig physicsConfig;
        [SerializeField] private DrivetrainController drivetrain = new DrivetrainController();
        [SerializeField] private WheelSuspensionModule[] wheels = new WheelSuspensionModule[0];

        [Header("Modular Slots")]
        [SerializeField] private VehiclePartSlot engineSlot;
        [SerializeField] private VehiclePartSlot radiatorSlot;
        [SerializeField] private VehiclePartSlot[] partSlots = new VehiclePartSlot[0];
        [SerializeField] private VehicleHingedPart hoodPanel;

        [Header("Anchors")]
        [SerializeField] private Transform driverSeatAnchor;
        [SerializeField] private Transform passengerSeatAnchor;
        [SerializeField] private Transform exitDoorAnchor;
        [SerializeField] private Transform chaseCameraPivot;

        [Header("Steering Wheel Visual & Slot")]
        [SerializeField] private Transform steeringWheelTransform;
        [SerializeField] private VehiclePartSlot steeringWheelSlot;
        [SerializeField] private float steeringWheelTurnRatio = 4.5f;
        [SerializeField] private float steeringColumnTiltDeg = 19f;

        private Rigidbody _rb;
        private float _throttleInput;
        private float _brakeInput;
        private float _steerInput;
        private bool _handbrakeInput;
        private bool _parkingBrakeEngaged;
        private float _smoothedSteerAngleDeg;
        private bool _slotsSubscribed;

        private Vector3 _steeringWheelRestLocalPos;
        private Quaternion _steeringWheelRestLocalRot = Quaternion.identity;
        private Vector3 _steeringWheelLocalCenter;
        private float _steeringWheelRimRadius = 0.165f;
        private bool _hasSteeringWheelCache;

        private DriverSeatController _driverSeat;
        private VehicleFuelSystem _fuelSystem;
        private DashboardGaugeCluster _gaugeCluster;
        private VehicleCockpitAnimator _cockpitAnimator;
        private VehicleLightingController _lightingController;

        public string DisplayName => vehicleDisplayName;
        public VehiclePhysicsConfig PhysicsConfig => physicsConfig;
        public DrivetrainController Drivetrain => drivetrain;
        public WheelSuspensionModule[] Wheels => wheels;
        public VehiclePartSlot EngineSlot => engineSlot;
        public VehiclePartSlot RadiatorSlot => radiatorSlot;
        public VehiclePartSlot[] PartSlots => partSlots;
        public bool HasRadiatorSlot => radiatorSlot != null;
        public bool HasRadiator => radiatorSlot != null && radiatorSlot.IsOccupied && radiatorSlot.MountedPart is RadiatorPart;
        public float EngineTemperatureC { get; private set; } = 28f;
        public bool IsOverheating => EngineTemperatureC >= 108f;
        public VehiclePartSlot SteeringWheelSlot => steeringWheelSlot;
        public VehicleHingedPart HoodPanel => hoodPanel;
        public Transform DriverSeatAnchor => driverSeatAnchor;
        public Transform PassengerSeatAnchor => passengerSeatAnchor;
        public Transform ExitDoorAnchor => exitDoorAnchor;
        public Transform ChaseCameraPivot => chaseCameraPivot;
        public Rigidbody Body => _rb;
        public DriverSeatController DriverSeat => _driverSeat;
        public VehicleFuelSystem FuelSystem => _fuelSystem;
        public DashboardGaugeCluster GaugeCluster => _gaugeCluster;
        public VehicleCockpitAnimator CockpitAnimator => _cockpitAnimator;
        public VehicleLightingController LightingController => _lightingController;

        // Read-only telemetry for HUD and automated PlayMode verification.
        public float SpeedMs { get; private set; }
        public float SpeedKmh => SpeedMs * 3.6f;
        public int GroundedWheelCount { get; private set; }
        public float CurrentRpm => drivetrain != null ? drivetrain.CurrentRpm : 0f;
        public int CurrentGear => drivetrain != null ? drivetrain.CurrentGear : 0;
        public string GearDisplay => drivetrain != null ? drivetrain.GearDisplay : "N";
        public bool HasEngine => drivetrain != null && drivetrain.HasEngine;
        public bool IsEngineRunning => drivetrain != null && drivetrain.IsEngineRunning;
        public bool IsAutomatic => drivetrain != null && drivetrain.IsAutomatic;
        public float EngineTorqueNm => drivetrain != null ? drivetrain.EngineTorqueNm : 0f;
        public string InstalledEngineName => (drivetrain != null && drivetrain.Spec != null) ? drivetrain.Spec.EngineName : "None";
        public string InstalledEngineSpecs => (drivetrain != null && drivetrain.Spec != null) ? drivetrain.Spec.FormatSpecsLine() : "Install an engine in the bay to run";
        public float InstalledEnginePeakTorqueNm => (drivetrain != null && drivetrain.Spec != null) ? drivetrain.Spec.PeakTorqueNm : 0f;
        public float InstalledEngineRedlineRpm => (drivetrain != null && drivetrain.Spec != null) ? drivetrain.Spec.RedlineRpm : 0f;
        public float TotalMassKg => _rb != null ? _rb.mass : (physicsConfig != null ? physicsConfig.ChassisMassKg : 0f);
        public string LastIgnitionNotice => drivetrain != null ? drivetrain.LastStatusMessage : string.Empty;
        public float LastIgnitionNoticeTime => drivetrain != null ? drivetrain.LastStatusMessageTime : -100f;
        public float ChassisHeightY => transform.position.y;
        public float CurrentSteerAngleDeg => _smoothedSteerAngleDeg;
        public float CurrentThrottle => _throttleInput;
        public float CurrentBrake => _brakeInput;
        public bool IsParkingBrakeEngaged => _parkingBrakeEngaged;
        public bool IsHandbrakeHeld => _handbrakeInput || _parkingBrakeEngaged;
        public HeadlightBeamMode HeadlightMode => _lightingController != null ? _lightingController.CurrentMode : HeadlightBeamMode.Off;
        public float ThrottlePedalAngleDeg => _cockpitAnimator != null ? _cockpitAnimator.ThrottlePedalAngleDeg : 0f;
        public float BrakePedalAngleDeg => _cockpitAnimator != null ? _cockpitAnimator.BrakePedalAngleDeg : 0f;
        public float ClutchPedalAngleDeg => _cockpitAnimator != null ? _cockpitAnimator.ClutchPedalAngleDeg : 0f;
        public float GearShifterGateDeg => _cockpitAnimator != null ? _cockpitAnimator.GearShifterGateDeg : 0f;
        public float GearShifterEngageDeg => _cockpitAnimator != null ? _cockpitAnimator.GearShifterEngageDeg : 0f;
        public float HandbrakeAngleDeg => _cockpitAnimator != null ? _cockpitAnimator.HandbrakeAngleDeg : 0f;
        public bool IsShiftingGears => _cockpitAnimator != null && _cockpitAnimator.IsShiftingGears;
        public bool IsDriverSeated { get; set; }

        private void OnEnable()
        {
            if (!s_allVehicles.Contains(this))
            {
                s_allVehicles.Add(this);
            }
        }

        private void OnDisable()
        {
            s_allVehicles.Remove(this);
        }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rb.linearDamping = 0.03f;
            _rb.angularDamping = 0.12f;

            _driverSeat = GetComponent<DriverSeatController>();
            _fuelSystem = GetComponent<VehicleFuelSystem>();
            _gaugeCluster = GetComponentInChildren<DashboardGaugeCluster>(true);
            _cockpitAnimator = GetComponent<VehicleCockpitAnimator>();
            _lightingController = GetComponent<VehicleLightingController>();

            ResolveSlotReferences();
            InitializeSlotsAndDrivetrain();
            SubscribeSlots();
            RecalculateMassProperties();
            CacheSteeringWheel();
        }

        private void CacheSteeringWheel()
        {
            if (steeringWheelSlot != null && steeringWheelSlot.MountPoint != null)
            {
                steeringWheelTransform = steeringWheelSlot.MountPoint;
                _steeringWheelRestLocalPos = steeringWheelTransform.localPosition;
                _steeringWheelRestLocalRot = steeringWheelTransform.localRotation;
                _steeringWheelLocalCenter = Vector3.zero;
                _steeringWheelRimRadius = (steeringWheelSlot.MountedPart is SteeringWheelPart swp) ? swp.RimRadius : 0.17f;
                _hasSteeringWheelCache = true;
                return;
            }

            if (steeringWheelTransform == null)
            {
                steeringWheelTransform = transform.Find("BodyVisuals/SteeringWheel");
            }

            if (steeringWheelTransform == null)
            {
                _hasSteeringWheelCache = false;
                return;
            }

            _steeringWheelRestLocalPos = steeringWheelTransform.localPosition;
            _steeringWheelRestLocalRot = steeringWheelTransform.localRotation;

            MeshFilter mf = steeringWheelTransform.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                Bounds b = mf.sharedMesh.bounds;
                _steeringWheelLocalCenter = b.center;
                _steeringWheelRimRadius = Mathf.Max(0.10f, b.extents.x - 0.013f);
            }
            else
            {
                _steeringWheelLocalCenter = new Vector3(-0.34f, 0.83f, 0.30f);
                _steeringWheelRimRadius = 0.165f;
            }

            _hasSteeringWheelCache = true;
        }

        private void Update()
        {
            if (!_hasSteeringWheelCache || steeringWheelTransform == null)
            {
                return;
            }

            if (steeringWheelSlot != null && steeringWheelSlot.MountPoint != null)
            {
                float angleDeg = _smoothedSteerAngleDeg * steeringWheelTurnRatio;
                steeringWheelSlot.MountPoint.localRotation = _steeringWheelRestLocalRot * Quaternion.AngleAxis(angleDeg, Vector3.back);
                return;
            }

            float tiltRad = steeringColumnTiltDeg * Mathf.Deg2Rad;
            Vector3 columnBackAxis = new Vector3(0f, Mathf.Sin(tiltRad), -Mathf.Cos(tiltRad));
            float wheelAngleDeg = _smoothedSteerAngleDeg * steeringWheelTurnRatio;
            Quaternion deltaRot = Quaternion.AngleAxis(wheelAngleDeg, columnBackAxis);

            // Pivot-compensated rotation around the mesh bounds center in parent local space.
            Vector3 centerOffset = _steeringWheelRestLocalRot * _steeringWheelLocalCenter;
            Vector3 pivotInParent = _steeringWheelRestLocalPos + centerOffset;
            steeringWheelTransform.localRotation = deltaRot * _steeringWheelRestLocalRot;
            steeringWheelTransform.localPosition = pivotInParent - deltaRot * centerOffset;
        }

        public bool TryGetSteeringWheelGripPose(
            bool isLeftHand,
            out Vector3 worldPos,
            out Vector3 worldForward,
            out Vector3 worldUp)
        {
            if (steeringWheelSlot != null)
            {
                if (!steeringWheelSlot.IsOccupied || !(steeringWheelSlot.MountedPart is SteeringWheelPart swPart))
                {
                    worldPos = Vector3.zero;
                    worldForward = Vector3.forward;
                    worldUp = Vector3.up;
                    return false;
                }

                Transform swT = steeringWheelSlot.MountPoint;
                Transform swParent = swT.parent;
                float r = swPart.RimRadius;
                float rimZ = swPart.RimLocalZ;
                float baseDeg = isLeftHand ? 165f : 15f;
                float clampedTurn = Mathf.Clamp(_smoothedSteerAngleDeg * steeringWheelTurnRatio, -75f, 75f);
                float rad = (baseDeg - clampedTurn) * Mathf.Deg2Rad;
                Vector3 radialLocal = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
                Vector3 restLocalPos = radialLocal * r + new Vector3(0f, 0f, rimZ);
                Vector3 restLocalUp = (radialLocal * 0.72f - Vector3.forward * 0.68f).normalized;
                if (swParent != null)
                {
                    Vector3 inParentPos = _steeringWheelRestLocalPos + _steeringWheelRestLocalRot * restLocalPos;
                    Vector3 inParentUp = _steeringWheelRestLocalRot * restLocalUp;
                    Vector3 inParentFwd = _steeringWheelRestLocalRot * Vector3.forward;
                    worldPos = swParent.TransformPoint(inParentPos);
                    worldUp = swParent.TransformDirection(inParentUp).normalized;
                    worldForward = swParent.TransformDirection(inParentFwd).normalized;
                }
                else
                {
                    worldPos = swT.TransformPoint(restLocalPos);
                    worldUp = swT.TransformDirection(restLocalUp).normalized;
                    worldForward = swT.TransformDirection(Vector3.forward).normalized;
                }
                return true;
            }

            if (!_hasSteeringWheelCache || steeringWheelTransform == null || steeringWheelTransform.parent == null)
            {
                worldPos = Vector3.zero;
                worldForward = Vector3.forward;
                worldUp = Vector3.up;
                return false;
            }

            float tiltRad = steeringColumnTiltDeg * Mathf.Deg2Rad;
            Vector3 columnBackLocal = new Vector3(0f, Mathf.Sin(tiltRad), -Mathf.Cos(tiltRad)).normalized;
            Vector3 wheelRightLocal = Vector3.right;
            Vector3 wheelUpLocal = Vector3.Cross(wheelRightLocal, columnBackLocal).normalized;

            Vector3 pivotLocal = _steeringWheelRestLocalPos + _steeringWheelRestLocalRot * _steeringWheelLocalCenter;
            float baseAngleDeg = isLeftHand ? 165f : 15f;
            float clampedTurnDeg = Mathf.Clamp(_smoothedSteerAngleDeg * steeringWheelTurnRatio, -75f, 75f);
            float angleRad = (baseAngleDeg - clampedTurnDeg) * Mathf.Deg2Rad;

            Vector3 radialLocalFallback = wheelRightLocal * Mathf.Cos(angleRad) + wheelUpLocal * Mathf.Sin(angleRad);
            Vector3 gripLocalPos = pivotLocal + radialLocalFallback * _steeringWheelRimRadius;

            Vector3 upLocal = (radialLocalFallback * 0.72f + columnBackLocal * 0.68f).normalized;
            Vector3 forwardLocal = Vector3.ProjectOnPlane(-columnBackLocal, upLocal);
            if (forwardLocal.sqrMagnitude < 0.001f)
            {
                forwardLocal = Vector3.ProjectOnPlane(wheelUpLocal, upLocal);
            }

            forwardLocal.Normalize();

            Transform wheelParent = steeringWheelTransform.parent;
            worldPos = wheelParent.TransformPoint(gripLocalPos);
            worldForward = wheelParent.TransformDirection(forwardLocal).normalized;
            worldUp = wheelParent.TransformDirection(upLocal).normalized;
            return true;
        }

        private void OnDestroy()
        {
            UnsubscribeSlots();
        }

        public void ConfigureReferences(
            VehiclePhysicsConfig config,
            EngineSpecConfig engineSpec,
            WheelSuspensionModule[] wheelModules,
            Transform seatAnchor,
            Transform exitAnchor,
            Transform chasePivot,
            VehiclePartSlot engineSlotRef = null,
            VehiclePartSlot[] slots = null,
            VehicleHingedPart hood = null,
            string displayName = null,
            float columnTiltDeg = 19f)
        {
            if (!string.IsNullOrEmpty(displayName))
            {
                vehicleDisplayName = displayName;
            }

            steeringColumnTiltDeg = columnTiltDeg;
            physicsConfig = config;
            drivetrain.Initialize(engineSpec);
            wheels = wheelModules;
            driverSeatAnchor = seatAnchor;
            exitDoorAnchor = exitAnchor;
            chaseCameraPivot = chasePivot;
            engineSlot = engineSlotRef;
            partSlots = slots ?? new VehiclePartSlot[0];
            hoodPanel = hood;
        }

        private void ResolveSlotReferences()
        {
            if (partSlots == null || partSlots.Length == 0)
            {
                partSlots = GetComponentsInChildren<VehiclePartSlot>(true);
            }

            if (engineSlot == null && partSlots != null)
            {
                for (int i = 0; i < partSlots.Length; i++)
                {
                    if (partSlots[i] != null && partSlots[i].AcceptedPartType == VehiclePartType.Engine)
                    {
                        engineSlot = partSlots[i];
                        break;
                    }
                }
            }

            if (radiatorSlot == null && partSlots != null)
            {
                for (int i = 0; i < partSlots.Length; i++)
                {
                    if (partSlots[i] != null && partSlots[i].AcceptedPartType == VehiclePartType.Radiator)
                    {
                        radiatorSlot = partSlots[i];
                        break;
                    }
                }
            }

            if (hoodPanel == null)
            {
                VehicleHingedPart[] panels = GetComponentsInChildren<VehicleHingedPart>(true);
                for (int i = 0; i < panels.Length; i++)
                {
                    if (panels[i] != null && panels[i].PanelKind == HingedPanelKind.Hood)
                    {
                        hoodPanel = panels[i];
                        break;
                    }
                }
            }
        }

        private void InitializeSlotsAndDrivetrain()
        {
            if (partSlots != null)
            {
                for (int i = 0; i < partSlots.Length; i++)
                {
                    partSlots[i]?.EnsureInitialized();
                }
            }

            if (engineSlot != null)
            {
                engineSlot.EnsureInitialized();
                if (engineSlot.MountedPart is EnginePart mountedEngine && mountedEngine.EngineSpec != null)
                {
                    drivetrain.Initialize(mountedEngine.EngineSpec, runOverride: true, clearSpecIfNull: true);
                }
                else
                {
                    drivetrain.Initialize(null, runOverride: false, clearSpecIfNull: true);
                }
            }
            else
            {
                drivetrain.Initialize();
            }
        }

        private void SubscribeSlots()
        {
            if (_slotsSubscribed)
            {
                return;
            }

            _slotsSubscribed = true;
            bool engineInList = false;

            if (partSlots != null)
            {
                for (int i = 0; i < partSlots.Length; i++)
                {
                    VehiclePartSlot slot = partSlots[i];
                    if (slot == null)
                    {
                        continue;
                    }

                    if (slot == engineSlot)
                    {
                        engineInList = true;
                    }

                    slot.PartMounted += HandlePartMounted;
                    slot.PartDetached += HandlePartDetached;
                }
            }

            if (engineSlot != null && !engineInList)
            {
                engineSlot.PartMounted += HandlePartMounted;
                engineSlot.PartDetached += HandlePartDetached;
            }
        }

        private void UnsubscribeSlots()
        {
            if (!_slotsSubscribed)
            {
                return;
            }

            _slotsSubscribed = false;
            bool engineInList = false;

            if (partSlots != null)
            {
                for (int i = 0; i < partSlots.Length; i++)
                {
                    VehiclePartSlot slot = partSlots[i];
                    if (slot == null)
                    {
                        continue;
                    }

                    if (slot == engineSlot)
                    {
                        engineInList = true;
                    }

                    slot.PartMounted -= HandlePartMounted;
                    slot.PartDetached -= HandlePartDetached;
                }
            }

            if (engineSlot != null && !engineInList)
            {
                engineSlot.PartMounted -= HandlePartMounted;
                engineSlot.PartDetached -= HandlePartDetached;
            }
        }

        private void HandlePartMounted(VehiclePartSlot slot, VehiclePart part)
        {
            if (slot == engineSlot && part is EnginePart enginePart)
            {
                drivetrain.SetEngineSpec(enginePart.EngineSpec, startRunning: false);
            }

            RecalculateMassProperties();
        }

        private void HandlePartDetached(VehiclePartSlot slot, VehiclePart part)
        {
            if (slot == engineSlot)
            {
                drivetrain.ClearEngineSpec();
            }

            RecalculateMassProperties();
        }

        public void ConfigureModularRefs(Transform passengerAnchor, VehiclePartSlot swSlot, VehicleLightingController lighting)
        {
            passengerSeatAnchor = passengerAnchor;
            steeringWheelSlot = swSlot;
            _lightingController = lighting;
        }

        public void ConfigureRadiatorSlot(VehiclePartSlot slot)
        {
            radiatorSlot = slot;
        }

        public void ToggleParkingBrake()
        {
            SetParkingBrake(!_parkingBrakeEngaged);
        }

        public void SetParkingBrake(bool engaged)
        {
            _parkingBrakeEngaged = engaged;
        }

        public void CycleHeadlights()
        {
            _lightingController?.CycleHeadlights();
        }

        public void SetHeadlightMode(int mode)
        {
            _lightingController?.SetHeadlightMode((HeadlightBeamMode)Mathf.Clamp(mode, 0, 2));
        }

        public int GetHeadlightMode()
        {
            return _lightingController != null ? (int)_lightingController.CurrentMode : 0;
        }

        public float GetMountedTireWear(int wheelIndex)
        {
            if (wheels == null || wheelIndex < 0 || wheelIndex >= wheels.Length || wheels[wheelIndex] == null)
            {
                return -1f;
            }
            WheelTirePart tire = wheels[wheelIndex].MountedTire;
            return tire != null ? tire.Wear01 : -1f;
        }

        public void SetMountedTireWear(int wheelIndex, float wear01)
        {
            if (wheels == null || wheelIndex < 0 || wheelIndex >= wheels.Length || wheels[wheelIndex] == null)
            {
                return;
            }
            wheels[wheelIndex].MountedTire?.SetWear(wear01);
        }

        public float GetWheelEffectiveRadius(int wheelIndex)
        {
            if (wheels == null || wheelIndex < 0 || wheelIndex >= wheels.Length || wheels[wheelIndex] == null)
            {
                return -1f;
            }
            return wheels[wheelIndex].GetEffectiveWheelRadius(physicsConfig);
        }

        public bool TryDetachTireAtWheel(int wheelIndex)
        {
            if (wheels == null || wheelIndex < 0 || wheelIndex >= wheels.Length || wheels[wheelIndex] == null)
            {
                return false;
            }
            WheelRimPart rim = wheels[wheelIndex].MountedRim;
            if (rim == null || rim.TireSlot == null || !rim.TireSlot.IsOccupied)
            {
                return false;
            }
            return rim.TireSlot.DetachPart(applyDetachOffset: true, ignoreAccessCheck: true) != null;
        }

        public bool TryDetachPartFromSlot(string slotGoName)
        {
            VehiclePartSlot slot = FindSlotByName(slotGoName);
            if (slot == null || !slot.IsOccupied)
            {
                return false;
            }
            return slot.DetachPart(applyDetachOffset: true, ignoreAccessCheck: true) != null;
        }

        public bool TryMountLoosePartIntoSlot(string partGoName, string slotGoName)
        {
            VehiclePartSlot slot = FindSlotByName(slotGoName);
            if (slot == null)
            {
                return false;
            }
            VehiclePart[] allParts = FindObjectsByType<VehiclePart>();
            for (int i = 0; i < allParts.Length; i++)
            {
                if (allParts[i] != null && allParts[i].gameObject.name == partGoName)
                {
                    return slot.TryMount(allParts[i], ignoreAccessCheck: true);
                }
            }
            return false;
        }

        public bool TryMountLooseTireAtWheel(int wheelIndex, string tireGoName)
        {
            if (wheels == null || wheelIndex < 0 || wheelIndex >= wheels.Length || wheels[wheelIndex] == null)
            {
                return false;
            }
            WheelRimPart rim = wheels[wheelIndex].MountedRim;
            if (rim == null || rim.TireSlot == null)
            {
                return false;
            }
            VehiclePart[] allParts = FindObjectsByType<VehiclePart>();
            for (int i = 0; i < allParts.Length; i++)
            {
                if (allParts[i] != null && allParts[i].gameObject.name == tireGoName)
                {
                    return rim.TireSlot.TryMount(allParts[i], ignoreAccessCheck: true);
                }
            }
            return false;
        }

        public bool AdjustFirstMirror(float yawDeg, float pitchDeg)
        {
            SideMirrorPart mirror = GetComponentInChildren<SideMirrorPart>(true);
            if (mirror == null)
            {
                return false;
            }
            mirror.SetMirrorAngles(yawDeg, pitchDeg);
            return mirror.ReflectionTexture != null;
        }

        public float SetFirstWindowOpen(float norm01)
        {
            VehicleWindowController win = GetComponentInChildren<VehicleWindowController>(true);
            if (win == null)
            {
                return -1f;
            }
            win.SetOpenNormalized(norm01);
            return win.OpenNormalized;
        }

        private VehiclePartSlot FindSlotByName(string slotGoName)
        {
            VehiclePartSlot[] slots = GetComponentsInChildren<VehiclePartSlot>(true);
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] != null && (slots[i].gameObject.name == slotGoName || slots[i].SlotName == slotGoName))
                {
                    return slots[i];
                }
            }
            return null;
        }

        public void RecalculateMassProperties()
        {
            if (_rb == null)
            {
                _rb = GetComponent<Rigidbody>();
            }

            if (physicsConfig == null)
            {
                return;
            }

            float totalMass = physicsConfig.ChassisMassKg;
            Vector3 weightedCom = physicsConfig.CenterOfMassOffset * physicsConfig.ChassisMassKg;

            if (partSlots != null)
            {
                for (int i = 0; i < partSlots.Length; i++)
                {
                    VehiclePartSlot slot = partSlots[i];
                    if (slot == null || !slot.IsOccupied)
                    {
                        continue;
                    }

                    // Skip slots nested inside another VehiclePart so we don't double-count child masses.
                    if (slot.transform.parent != null && slot.transform.parent.GetComponentInParent<VehiclePart>() != null)
                    {
                        continue;
                    }

                    float partMass = Mathf.Max(0.1f, slot.MountedPart.GetTotalMassWithChildren());
                    Vector3 localPos = transform.InverseTransformPoint(slot.MountPoint.position);
                    totalMass += partMass;
                    weightedCom += localPos * partMass;
                }
            }

            Vector3 finalCom = weightedCom / Mathf.Max(1f, totalMass);
            // Clamp CoM shifts authentically per class (low sports cars stay planted, trucks/buses stay weighted).
            float minComY = physicsConfig != null ? physicsConfig.MinCenterOfMassY : 0.14f;
            finalCom.y = Mathf.Clamp(finalCom.y, minComY, 0.65f);
            finalCom.z = Mathf.Clamp(finalCom.z, -0.35f, 0.45f);

            _rb.mass = totalMass;
            _rb.centerOfMass = finalCom;
            _rb.angularDamping = physicsConfig.ChassisAngularDamping;
            _rb.ResetInertiaTensor();
        }

        public void SetDriverInputs(float throttle, float brake, float steer, bool handbrake)
        {
            _throttleInput = Mathf.Clamp01(throttle);
            _brakeInput = Mathf.Clamp01(brake);
            _steerInput = Mathf.Clamp(steer, -1f, 1f);
            _handbrakeInput = handbrake;
            _lightingController?.SetBraking(_brakeInput > 0.12f);
        }

        // Scriptable test helpers used by Unity Skills play_scenario assertions.
        public void ApplyTestThrottle(float value)
        {
            SetDriverInputs(value, 0f, 0f, false);
        }

        public void ApplyTestBrake(float value)
        {
            SetDriverInputs(0f, value, 0f, false);
        }

        public void ApplyTestHandbrake(bool held)
        {
            SetDriverInputs(0f, 0f, 0f, held);
        }

        public void ReleaseTestInputs()
        {
            SetDriverInputs(0f, 0f, 0f, false);
        }

        public bool TryStartEngine()
        {
            if (_fuelSystem != null && !_fuelSystem.CanStartEngine(drivetrain.Spec, out string failReason))
            {
                drivetrain.DenyIgnition(failReason);
                return false;
            }

            return drivetrain.TryStartEngine();
        }

        public void SetSeatTarget(float foreAftMeters, float heightMeters)
        {
            _driverSeat?.SetSeatTarget(foreAftMeters, heightMeters, immediate: true);
        }

        public void SetFuelCapOpen(bool open)
        {
            _fuelSystem?.SetFuelCapOpen(open);
        }

        public void SetTankFluids(float gasL, float dieselL, float oil2TL)
        {
            _fuelSystem?.SetTankFluids(gasL, dieselL, oil2TL);
        }

        public void DrainTank()
        {
            _fuelSystem?.DrainTank();
        }

        public void SetHoodOpen(bool open)
        {
            hoodPanel?.SetOpenNormalized(open ? 1f : 0f);
        }

        public bool TryDetachInstalledEngine()
        {
            if (engineSlot == null || !engineSlot.IsOccupied)
            {
                return false;
            }

            VehiclePart detached = engineSlot.DetachPart(applyDetachOffset: false, ignoreAccessCheck: true);
            if (detached != null)
            {
                Vector3 sidePos = transform.TransformPoint(new Vector3(-1.8f, 0.55f, 1.4f));
                detached.transform.SetPositionAndRotation(sidePos, transform.rotation);
                if (detached.TryGetComponent<Rigidbody>(out var detachedRb))
                {
                    detachedRb.linearVelocity = Vector3.zero;
                    detachedRb.angularVelocity = Vector3.zero;
                }

                return true;
            }

            return false;
        }

        public bool TryMountEngineByName(string engineObjectName)
        {
            if (engineSlot == null || string.IsNullOrEmpty(engineObjectName))
            {
                return false;
            }

            EnginePart[] engines = FindObjectsByType<EnginePart>();
            EnginePart target = null;
            for (int i = 0; i < engines.Length; i++)
            {
                if (engines[i] != null && engines[i].gameObject.name == engineObjectName)
                {
                    target = engines[i];
                    break;
                }
            }

            if (target == null)
            {
                Debug.LogWarning($"[ModularVehicle] TryMountEngineByName could not find '{engineObjectName}'.", this);
                return false;
            }

            if (engineSlot.MountedPart == target)
            {
                return true;
            }

            if (engineSlot.IsOccupied)
            {
                TryDetachInstalledEngine();
            }

            return engineSlot.TryMount(target, ignoreAccessCheck: true);
        }

        public void ToggleIgnition()
        {
            if (!drivetrain.IsEngineRunning && _fuelSystem != null &&
                !_fuelSystem.CanStartEngine(drivetrain.Spec, out string failReason))
            {
                drivetrain.DenyIgnition(failReason);
                return;
            }

            drivetrain.ToggleIgnition();
        }
        public void ToggleTransmissionMode() => drivetrain.ToggleTransmissionMode();
        public void ShiftUp() => drivetrain.ShiftUp();
        public void ShiftDown() => drivetrain.ShiftDown();

        private void FixedUpdate()
        {
            if (physicsConfig == null || wheels == null || wheels.Length == 0)
            {
                return;
            }

            float dt = Time.fixedDeltaTime;
            Vector3 velocity = _rb.linearVelocity;
            float forwardSpeed = Vector3.Dot(velocity, transform.forward);
            SpeedMs = forwardSpeed;

            // Count driven wheels and compute average angular speed for RPM coupling.
            int drivenCount = 0;
            float drivenAngVelSum = 0f;
            for (int i = 0; i < wheels.Length; i++)
            {
                WheelSuspensionModule w = wheels[i];
                if (w != null && w.IsDriven)
                {
                    drivenCount++;
                    drivenAngVelSum += w.WheelAngularVelocity;
                }
            }

            float avgDrivenAngVel = drivenCount > 0 ? drivenAngVelSum / drivenCount : 0f;

            float fuelPowerMult = 1f;
            if (_fuelSystem != null)
            {
                _fuelSystem.StepFuelConsumption(
                    drivetrain.Spec,
                    drivetrain.IsEngineRunning,
                    drivetrain.CurrentRpm,
                    _throttleInput,
                    dt,
                    out bool shouldStall,
                    out string stallReason);

                if (shouldStall && drivetrain.IsEngineRunning)
                {
                    drivetrain.ForceStall(stallReason);
                }

                fuelPowerMult = _fuelSystem.CurrentPowerMultiplier;
                if (_fuelSystem.CurrentSputterIntensity > 0.01f && drivetrain.IsEngineRunning)
                {
                    float sputterWave = Mathf.Sin(Time.fixedTime * 19f) * 0.5f + 0.5f;
                    fuelPowerMult *= Mathf.Lerp(1f, 0.55f, _fuelSystem.CurrentSputterIntensity * sputterWave);
                }
            }

            // Cooling / radiator temperature simulation
            if (!drivetrain.IsEngineRunning || drivetrain.Spec == null)
            {
                EngineTemperatureC = Mathf.MoveTowards(EngineTemperatureC, 28f, dt * 2.5f);
            }
            else if (drivetrain.Spec.CoolingType == EngineCoolingType.WaterCooled)
            {
                if (!HasRadiatorSlot || HasRadiator)
                {
                    float targetTemp = 85f + _throttleInput * 9f;
                    EngineTemperatureC = Mathf.MoveTowards(EngineTemperatureC, targetTemp, dt * 2.2f);
                }
                else
                {
                    float heatRate = 3.5f + _throttleInput * 4.5f;
                    EngineTemperatureC = Mathf.MoveTowards(EngineTemperatureC, 125f, dt * heatRate);
                    if (EngineTemperatureC >= 122f)
                    {
                        drivetrain.ForceStall("Engine overheated! Install radiator cooler");
                    }
                    else if (EngineTemperatureC >= 108f)
                    {
                        fuelPowerMult *= 0.65f;
                    }
                }
            }
            else
            {
                float targetTemp = 82f + _throttleInput * 12f;
                EngineTemperatureC = Mathf.MoveTowards(EngineTemperatureC, targetTemp, dt * 2.0f);
            }

            drivetrain.Step(
                _throttleInput,
                _brakeInput,
                avgDrivenAngVel,
                forwardSpeed,
                dt,
                physicsConfig,
                out float totalDriveTorqueNm,
                out float serviceBrakeInput,
                fuelPowerMult);

            float perDrivenWheelTorque = drivenCount > 0 ? totalDriveTorqueNm / drivenCount : 0f;

            // Speed-sensitive steering limit so 120+ km/h highway driving stays composed.
            float speedFactor = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / 35f);
            float effectiveMaxSteer = physicsConfig.MaxSteerAngle * Mathf.Lerp(1f, physicsConfig.HighSpeedSteerFactor, speedFactor);
            float targetSteerAngle = _steerInput * effectiveMaxSteer;

            // Subtle caster counter-steer assist straightens slides smoothly during high-speed cornering.
            if (GroundedWheelCount >= 2 && forwardSpeed > 4.0f && !IsHandbrakeHeld && physicsConfig.CounterSteerAssist > 0.001f)
            {
                float latVel = Vector3.Dot(velocity, transform.right);
                float slipAngleDeg = Mathf.Atan2(latVel, Mathf.Max(2f, forwardSpeed)) * Mathf.Rad2Deg;
                float assistDeg = Mathf.Clamp(slipAngleDeg * physicsConfig.CounterSteerAssist, -10f, 10f);
                targetSteerAngle = Mathf.Clamp(targetSteerAngle + assistDeg, -physicsConfig.MaxSteerAngle, physicsConfig.MaxSteerAngle);
            }

            _smoothedSteerAngleDeg = Mathf.MoveTowards(
                _smoothedSteerAngleDeg,
                targetSteerAngle,
                physicsConfig.SteerResponseSpeed * physicsConfig.MaxSteerAngle * dt);

            // Chassis-owned brakes remain effective even when no engine is installed.
            float serviceBrakeTorque = serviceBrakeInput * physicsConfig.MaxBrakeTorquePerWheel;
            float handbrakeTorque = IsHandbrakeHeld ? physicsConfig.HandbrakeTorquePerWheel : 0f;

            int grounded = 0;
            for (int i = 0; i < wheels.Length; i++)
            {
                WheelSuspensionModule wheel = wheels[i];
                if (wheel == null)
                {
                    continue;
                }

                float wheelDrive = wheel.IsDriven ? perDrivenWheelTorque : 0f;
                float wheelBrake = serviceBrakeTorque + (!wheel.IsFrontAxle ? handbrakeTorque : 0f);

                wheel.StepSuspension(_rb, physicsConfig, _smoothedSteerAngleDeg, wheelDrive, wheelBrake, dt);
                if (wheel.IsGrounded)
                {
                    grounded++;
                }
            }

            GroundedWheelCount = grounded;

            ApplyAntiRollBar(isFrontAxle: true);
            ApplyAntiRollBar(isFrontAxle: false);
            ApplyYawStability(velocity, forwardSpeed);
            ApplyAerodynamics(velocity);
        }

        private void ApplyYawStability(Vector3 velocity, float forwardSpeed)
        {
            if (GroundedWheelCount < 2 || physicsConfig.YawStabilityDamping <= 0.001f)
            {
                return;
            }

            float absFwd = Mathf.Abs(forwardSpeed);
            if (absFwd < 3.5f)
            {
                return;
            }

            Vector3 localAngVel = transform.InverseTransformDirection(_rb.angularVelocity);
            float expectedYawRate = (forwardSpeed * Mathf.Tan(_smoothedSteerAngleDeg * Mathf.Deg2Rad)) / 2.65f;
            float excessYaw = localAngVel.y - expectedYawRate;
            float hbScale = IsHandbrakeHeld ? 0.25f : 1.0f;
            float torqueY = -excessYaw * physicsConfig.YawStabilityDamping * _rb.mass * 0.48f * hbScale;
            _rb.AddRelativeTorque(0f, Mathf.Clamp(torqueY, -_rb.mass * 6f, _rb.mass * 6f), 0f, ForceMode.Force);
        }

        private void ApplyAntiRollBar(bool isFrontAxle)
        {
            WheelSuspensionModule left = null;
            WheelSuspensionModule right = null;

            for (int i = 0; i < wheels.Length; i++)
            {
                WheelSuspensionModule w = wheels[i];
                if (w == null || w.IsFrontAxle != isFrontAxle)
                {
                    continue;
                }

                if (w.IsLeftSide)
                {
                    left = w;
                }
                else
                {
                    right = w;
                }
            }

            if (left == null || right == null)
            {
                return;
            }

            float travelL = left.IsGrounded ? left.Compression : 0f;
            float travelR = right.IsGrounded ? right.Compression : 0f;
            float antiRollForce = (travelL - travelR) * physicsConfig.AntiRollStiffness;

            if (left.IsGrounded)
            {
                _rb.AddForceAtPosition(left.transform.up * antiRollForce, left.transform.position, ForceMode.Force);
            }

            if (right.IsGrounded)
            {
                _rb.AddForceAtPosition(right.transform.up * -antiRollForce, right.transform.position, ForceMode.Force);
            }
        }

        private void ApplyAerodynamics(Vector3 velocity)
        {
            float speedSq = velocity.sqrMagnitude;
            if (speedSq < 0.01f)
            {
                return;
            }

            float speed = Mathf.Sqrt(speedSq);
            float dragMag = 0.5f * physicsConfig.AirDensity * physicsConfig.AeroDragArea * speedSq;
            _rb.AddForce((-velocity / speed) * dragMag, ForceMode.Force);

            if (physicsConfig.DownforceCoefficient > 0f && GroundedWheelCount > 0)
            {
                float downforce = physicsConfig.DownforceCoefficient * speedSq;
                _rb.AddForce(-transform.up * downforce, ForceMode.Force);
            }
        }
    }
}
