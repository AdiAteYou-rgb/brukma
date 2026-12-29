using System.Collections.Generic;
using RoadTrip.Vehicle;
using UnityEngine;
using UnityEngine.Rendering;

namespace RoadTrip.Interaction
{
    /// <summary>
    /// Procedural first-person and third-person character arms and articulated hands
    /// driven by analytic 2-bone IK. Matches The Long Drive's iconic tactile grabbing:
    /// - Extending red-jacketed sleeve with non-stretched cuff when grabbing doors, hoods, trunks, or props.
    /// - Two-handed grip on heavy props (crates, spare wheel, engines) and one-handed grip on light props.
    /// - Both hands gripping and tracking the steering wheel in first-person cockpit view.
    /// - Natural hanging/swinging arms in third-person on-foot view.
    /// Runs after FirstPersonController.LateUpdate() and ObjectGrabController.Update().
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class PlayerHandsController : MonoBehaviour
    {
        private sealed class FingerRig
        {
            public Transform Proximal;
            public Transform Distal;
            public Quaternion ProximalRestRot;
            public Quaternion DistalRestRot;
            public float CurlScale;
        }

        private sealed class ArmRig
        {
            public bool IsLeft;
            public GameObject Root;
            public Transform UpperArm;
            public Transform Forearm;
            public Transform HandRoot;
            public MeshRenderer[] Renderers;
            public FingerRig[] Fingers;
            public Transform ThumbBase;
            public Transform ThumbTip;
            public Quaternion ThumbBaseRestRot;
            public Quaternion ThumbTipRestRot;

            public float Weight;
            public float CurrentCurl;
            public bool PoseInitialized;
            public Transform ReferenceFrame;
            public Vector3 CurrentWristLocalPos;
            public Quaternion CurrentWristLocalRot = Quaternion.identity;
            public Vector3 CurrentWristPos;
            public Quaternion CurrentWristRot = Quaternion.identity;
            public Vector3 LastTargetGrabPos;
            public bool HasActiveTarget;
        }

        [Header("References")]
        [SerializeField] private FirstPersonController fpsController;
        [SerializeField] private ObjectGrabController grabController;
        [SerializeField] private Camera playerCamera;

        [Header("Materials")]
        [SerializeField] private Material sleeveMaterial;
        [SerializeField] private Material skinMaterial;

        [Header("Arm Geometry")]
        [SerializeField, Min(0.15f)] private float upperArmLength = 0.30f;
        [SerializeField, Min(0.15f)] private float forearmLength = 0.28f;
        [SerializeField, Min(1.0f)] private float maxStretchFactor = 4.8f;

        [Header("Shoulder Anchors")]
        [SerializeField] private Vector3 fpShoulderOffset = new Vector3(0.27f, -0.30f, -0.05f);
        [SerializeField] private Vector3 tpShoulderOffset = new Vector3(0.25f, 1.32f, 0.02f);
        [SerializeField] private Vector3 seatedShoulderOffset = new Vector3(0.25f, -0.32f, 0.04f);

        [Header("Motion Tuning")]
        [SerializeField, Min(1f)] private float reachBlendSpeed = 14f;
        [SerializeField, Min(1f)] private float retractBlendSpeed = 10f;
        [SerializeField, Min(1f)] private float wristSmoothSpeed = 26f;
        [SerializeField, Min(1f)] private float fingerCurlSpeed = 16f;

        private GameObject _handsRoot;
        private ArmRig _leftArm;
        private ArmRig _rightArm;
        private float _walkPhase;
        private bool _lastShadowCastOn;

        private readonly List<Mesh> _runtimeMeshes = new List<Mesh>(16);
        private readonly List<Material> _runtimeMaterials = new List<Material>(4);

        // Read-only telemetry for PlayMode verification and diagnostics.
        public bool IsRightHandActive => _rightArm != null && _rightArm.Root != null && _rightArm.Root.activeSelf;
        public bool IsLeftHandActive => _leftArm != null && _leftArm.Root != null && _leftArm.Root.activeSelf;
        public float RightHandReachWeight => _rightArm != null ? _rightArm.Weight : 0f;
        public float LeftHandReachWeight => _leftArm != null ? _leftArm.Weight : 0f;
        public Vector3 RightHandWorldPosition => _rightArm != null && _rightArm.HandRoot != null ? _rightArm.HandRoot.position : Vector3.zero;
        public Vector3 LeftHandWorldPosition => _leftArm != null && _leftArm.HandRoot != null ? _leftArm.HandRoot.position : Vector3.zero;
        public float RightHandFingerCurl => _rightArm != null ? _rightArm.CurrentCurl : 0f;
        public float LeftHandFingerCurl => _leftArm != null ? _leftArm.CurrentCurl : 0f;
        public float RightHandDistanceToTarget =>
            (_rightArm != null && _rightArm.HasActiveTarget && _rightArm.HandRoot != null)
                ? Vector3.Distance(_rightArm.HandRoot.position, _rightArm.LastTargetGrabPos)
                : 0f;
        public float LeftHandDistanceToTarget =>
            (_leftArm != null && _leftArm.HasActiveTarget && _leftArm.HandRoot != null)
                ? Vector3.Distance(_leftArm.HandRoot.position, _leftArm.LastTargetGrabPos)
                : 0f;

        public void ConfigureReferences(FirstPersonController fps, ObjectGrabController grabber, Camera cam)
        {
            fpsController = fps;
            grabController = grabber;
            playerCamera = cam;
        }

        private void Awake()
        {
            if (fpsController == null)
            {
                fpsController = GetComponent<FirstPersonController>();
            }

            if (grabController == null)
            {
                grabController = GetComponent<ObjectGrabController>();
            }

            if (playerCamera == null)
            {
                playerCamera = fpsController != null && fpsController.PlayerCamera != null
                    ? fpsController.PlayerCamera
                    : Camera.main;
            }

            EnsureMaterials();
            BuildHandsHierarchy();
        }

        private void OnDestroy()
        {
            if (_handsRoot != null)
            {
                Destroy(_handsRoot);
                _handsRoot = null;
            }

            for (int i = 0; i < _runtimeMeshes.Count; i++)
            {
                if (_runtimeMeshes[i] != null)
                {
                    Destroy(_runtimeMeshes[i]);
                }
            }

            _runtimeMeshes.Clear();

            for (int i = 0; i < _runtimeMaterials.Count; i++)
            {
                if (_runtimeMaterials[i] != null)
                {
                    Destroy(_runtimeMaterials[i]);
                }
            }

            _runtimeMaterials.Clear();
        }

        private void LateUpdate()
        {
            if (_leftArm == null || _rightArm == null)
            {
                return;
            }

            if (playerCamera == null)
            {
                playerCamera = fpsController != null && fpsController.PlayerCamera != null
                    ? fpsController.PlayerCamera
                    : Camera.main;
                if (playerCamera == null)
                {
                    SetArmActive(_leftArm, false);
                    SetArmActive(_rightArm, false);
                    return;
                }
            }

            bool isSeated = fpsController != null && fpsController.IsSeated;
            bool isThirdPerson = fpsController != null && fpsController.IsThirdPerson;

            if (isSeated && isThirdPerson)
            {
                _leftArm.HasActiveTarget = false;
                _rightArm.HasActiveTarget = false;
                _leftArm.PoseInitialized = false;
                _rightArm.PoseInitialized = false;
                SetArmActive(_leftArm, false);
                SetArmActive(_rightArm, false);
                return;
            }

            // Cast shadows only in 3rd person to avoid disembodied floating shadows in 1st person.
            bool castShadows = isThirdPerson && !isSeated;
            if (castShadows != _lastShadowCastOn)
            {
                _lastShadowCastOn = castShadows;
                ShadowCastingMode mode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                ApplyShadowMode(_leftArm, mode);
                ApplyShadowMode(_rightArm, mode);
            }

            // Keep root unscaled at world identity orientation? No, child transforms are driven in world space directly,
            // so ensure parent scale does not distort segment scaling.
            _handsRoot.transform.localScale = Vector3.one;

            float dt = Mathf.Max(0.0001f, Time.deltaTime);

            // Compute shoulder world positions & basis.
            Vector3 leftShoulder;
            Vector3 rightShoulder;
            Vector3 refRight;
            Vector3 refUp;
            Vector3 refForward;
            ModularVehicle vehicle = fpsController != null ? fpsController.ActiveVehicle : null;
            Transform refFrame;

            if (isSeated)
            {
                Transform seat = (vehicle != null && fpsController.IsPassengerSeat && vehicle.PassengerSeatAnchor != null)
                    ? vehicle.PassengerSeatAnchor
                    : ((vehicle != null && vehicle.DriverSeatAnchor != null) ? vehicle.DriverSeatAnchor : playerCamera.transform);
                refFrame = seat;
                leftShoulder = seat.TransformPoint(-seatedShoulderOffset.x, seatedShoulderOffset.y, seatedShoulderOffset.z);
                rightShoulder = seat.TransformPoint(seatedShoulderOffset.x, seatedShoulderOffset.y, seatedShoulderOffset.z);
                refRight = seat.right;
                refUp = seat.up;
                refForward = seat.forward;
            }
            else if (isThirdPerson)
            {
                refFrame = transform;
                float crouchNorm = fpsController != null ? fpsController.CrouchHeightNormalized : 1f;
                float crouchScale = Mathf.Lerp(0.66f, 1f, crouchNorm);
                leftShoulder = transform.TransformPoint(-tpShoulderOffset.x, tpShoulderOffset.y * crouchScale, tpShoulderOffset.z);
                rightShoulder = transform.TransformPoint(tpShoulderOffset.x, tpShoulderOffset.y * crouchScale, tpShoulderOffset.z);
                refRight = transform.right;
                refUp = transform.up;
                refForward = transform.forward;
            }
            else
            {
                Transform camT = playerCamera.transform;
                refFrame = camT;
                leftShoulder = camT.TransformPoint(-fpShoulderOffset.x, fpShoulderOffset.y, fpShoulderOffset.z);
                rightShoulder = camT.TransformPoint(fpShoulderOffset.x, fpShoulderOffset.y, fpShoulderOffset.z);
                refRight = camT.right;
                refUp = camT.up;
                refForward = camT.forward;
            }

            // Walking arm swing phase for 3rd-person idle.
            float speed = (!isSeated && fpsController != null) ? fpsController.HorizontalSpeed : 0f;
            if (isThirdPerson && speed > 0.1f)
            {
                _walkPhase += dt * Mathf.Lerp(5.5f, 10.5f, Mathf.Clamp01(speed / 7f));
            }
            else
            {
                _walkPhase = Mathf.Lerp(_walkPhase, 0f, 1f - Mathf.Exp(-6f * dt));
            }

            // Determine rest poses.
            Vector3 leftRestWrist;
            Quaternion leftRestRot;
            Vector3 rightRestWrist;
            Quaternion rightRestRot;

            if (isThirdPerson && !isSeated)
            {
                float swingAmp = Mathf.Clamp01(speed / 5f) * 0.14f;
                float leftSwing = Mathf.Sin(_walkPhase) * swingAmp;
                float rightSwing = -leftSwing;

                leftRestWrist = leftShoulder - Vector3.up * 0.50f - transform.right * 0.05f + transform.forward * leftSwing;
                rightRestWrist = rightShoulder - Vector3.up * 0.50f + transform.right * 0.05f + transform.forward * rightSwing;

                Vector3 leftDownDir = (leftRestWrist - leftShoulder).normalized;
                Vector3 rightDownDir = (rightRestWrist - rightShoulder).normalized;
                leftRestRot = Quaternion.LookRotation(leftDownDir, -transform.right);
                rightRestRot = Quaternion.LookRotation(rightDownDir, transform.right);
            }
            else
            {
                leftRestWrist = leftShoulder - refUp * 0.42f + refForward * 0.08f;
                rightRestWrist = rightShoulder - refUp * 0.42f + refForward * 0.08f;
                leftRestRot = Quaternion.LookRotation(refForward, refUp);
                rightRestRot = Quaternion.LookRotation(refForward, refUp);
            }

            // Resolve active targets for left and right arms.
            bool leftActive = false;
            Vector3 leftTargetWrist = leftRestWrist;
            Quaternion leftTargetRot = leftRestRot;
            Vector3 leftTargetGrab = leftRestWrist;
            float leftTargetCurl = isThirdPerson ? 0.20f : 0.18f;

            bool rightActive = false;
            Vector3 rightTargetWrist = rightRestWrist;
            Quaternion rightTargetRot = rightRestRot;
            Vector3 rightTargetGrab = rightRestWrist;
            float rightTargetCurl = isThirdPerson ? 0.20f : 0.18f;

            VehicleHingedPart heldPanel = grabController != null ? grabController.HeldPanel : null;
            SideMirrorPart heldMirror = grabController != null ? grabController.HeldMirror : null;
            VehicleWindowController heldWindow = grabController != null ? grabController.HeldWindow : null;
            VehicleSeatSpot heldSeat = grabController != null ? grabController.HeldSeat : null;
            GrabbableProp heldProp = grabController != null ? grabController.HeldProp : null;

            if (heldSeat != null)
            {
                Vector3 grabPos = heldSeat.GetWorldGrabPoint();
                ComputeSurfaceAlignedHandPose(rightShoulder, grabPos, refUp, refUp, refForward, out rightTargetWrist, out rightTargetRot);
                rightTargetGrab = grabPos;
                rightTargetCurl = 0.72f;
                rightActive = true;
            }
            else if (heldMirror != null)
            {
                Vector3 grabPos = heldMirror.GetWorldAdjustPoint();
                bool useLeft = isSeated && vehicle != null && vehicle.DriverSeatAnchor != null &&
                    vehicle.DriverSeatAnchor.InverseTransformPoint(grabPos).x < 0f;
                if (useLeft)
                {
                    ComputeSurfaceAlignedHandPose(leftShoulder, grabPos, refForward, refUp, refForward, out leftTargetWrist, out leftTargetRot);
                    leftTargetGrab = grabPos;
                    leftTargetCurl = 0.62f;
                    leftActive = true;
                }
                else
                {
                    ComputeSurfaceAlignedHandPose(rightShoulder, grabPos, refForward, refUp, refForward, out rightTargetWrist, out rightTargetRot);
                    rightTargetGrab = grabPos;
                    rightTargetCurl = 0.62f;
                    rightActive = true;
                }
            }
            else if (heldWindow != null)
            {
                Vector3 grabPos = heldWindow.GetWorldGrabPoint();
                bool useLeft = isSeated && vehicle != null && vehicle.DriverSeatAnchor != null &&
                    vehicle.DriverSeatAnchor.InverseTransformPoint(grabPos).x < 0f;
                if (useLeft)
                {
                    ComputeSurfaceAlignedHandPose(leftShoulder, grabPos, -refRight, refUp, refForward, out leftTargetWrist, out leftTargetRot);
                    leftTargetGrab = grabPos;
                    leftTargetCurl = 0.68f;
                    leftActive = true;
                }
                else
                {
                    ComputeSurfaceAlignedHandPose(rightShoulder, grabPos, refRight, refUp, refForward, out rightTargetWrist, out rightTargetRot);
                    rightTargetGrab = grabPos;
                    rightTargetCurl = 0.68f;
                    rightActive = true;
                }
            }
            else if (grabController != null && (Time.unscaledTime - grabController.LastControlInteractTime) < 0.28f)
            {
                Vector3 grabPos = grabController.LastControlInteractPoint;
                ComputeSurfaceAlignedHandPose(rightShoulder, grabPos, -refForward, refUp, refForward, out rightTargetWrist, out rightTargetRot);
                rightTargetGrab = grabPos;
                rightTargetCurl = 0.70f;
                rightActive = true;
            }
            else if (heldPanel != null)
            {
                Vector3 grabPos = heldPanel.GetWorldGrabPoint();
                Vector3 grabNormal = heldPanel.GetWorldGrabNormal();

                bool useLeftForPanel = false;
                if (isSeated && vehicle != null && vehicle.DriverSeatAnchor != null)
                {
                    useLeftForPanel = vehicle.DriverSeatAnchor.InverseTransformPoint(grabPos).x < 0f;
                }

                if (useLeftForPanel)
                {
                    ComputeSurfaceAlignedHandPose(
                        leftShoulder,
                        grabPos,
                        grabNormal,
                        refUp,
                        refForward,
                        out leftTargetWrist,
                        out leftTargetRot);
                    leftTargetGrab = grabPos;
                    leftTargetCurl = 0.58f;
                    leftActive = true;
                }
                else
                {
                    ComputeSurfaceAlignedHandPose(
                        rightShoulder,
                        grabPos,
                        grabNormal,
                        refUp,
                        refForward,
                        out rightTargetWrist,
                        out rightTargetRot);
                    rightTargetGrab = grabPos;
                    rightTargetCurl = 0.58f;
                    rightActive = true;
                }
            }
            else if (heldProp != null)
            {
                Vector3 propCenter = heldProp.transform.position;
                Collider propCol = grabController.HeldPropCollider;
                if (propCol != null)
                {
                    propCenter = propCol.bounds.center;
                }

                if (grabController.UsesTwoHandsForHeldProp)
                {
                    Vector3 leftProbe = propCenter - refRight * 0.55f - Vector3.up * 0.04f;
                    Vector3 rightProbe = propCenter + refRight * 0.55f - Vector3.up * 0.04f;

                    Vector3 leftGrip = propCol != null ? propCol.ClosestPoint(leftProbe) : (propCenter - refRight * 0.22f);
                    Vector3 rightGrip = propCol != null ? propCol.ClosestPoint(rightProbe) : (propCenter + refRight * 0.22f);

                    Vector3 leftUp = -refRight;
                    Vector3 rightUp = refRight;
                    Vector3 gripForward = Vector3.ProjectOnPlane(refForward, refRight);
                    if (gripForward.sqrMagnitude < 0.001f)
                    {
                        gripForward = refForward;
                    }
                    else
                    {
                        gripForward.Normalize();
                    }

                    leftTargetRot = Quaternion.LookRotation(gripForward, leftUp);
                    leftTargetWrist = leftGrip - gripForward * 0.06f + leftUp * 0.02f;
                    leftTargetGrab = leftGrip;
                    leftTargetCurl = 0.74f;
                    leftActive = true;

                    rightTargetRot = Quaternion.LookRotation(gripForward, rightUp);
                    rightTargetWrist = rightGrip - gripForward * 0.06f + rightUp * 0.02f;
                    rightTargetGrab = rightGrip;
                    rightTargetCurl = 0.74f;
                    rightActive = true;
                }
                else
                {
                    Vector3 grabPos = grabController.GetHeldPropWorldGrabPoint();
                    Vector3 radialNormal = (grabPos - propCenter);
                    if (radialNormal.sqrMagnitude < 0.0004f)
                    {
                        radialNormal = grabController.GetHeldPropWorldGrabNormal();
                    }

                    if (radialNormal.sqrMagnitude < 0.0004f)
                    {
                        radialNormal = rightShoulder - grabPos;
                    }

                    radialNormal.Normalize();

                    Vector3 fwd = Vector3.ProjectOnPlane(refForward, radialNormal);
                    if (fwd.sqrMagnitude < 0.001f)
                    {
                        fwd = Vector3.ProjectOnPlane(grabPos - rightShoulder, radialNormal);
                    }

                    if (fwd.sqrMagnitude < 0.001f)
                    {
                        fwd = refForward;
                    }
                    else
                    {
                        fwd.Normalize();
                    }

                    rightTargetRot = Quaternion.LookRotation(fwd, radialNormal);
                    rightTargetWrist = grabPos - fwd * 0.062f + radialNormal * 0.018f;
                    rightTargetGrab = grabPos;
                    rightTargetCurl = 0.78f;
                    rightActive = true;
                }
            }

            // Seated cockpit idle (DRIVER seat only): left hand grips steering wheel; right hand reaches onto the column shift knob while shifting.
            if (isSeated && fpsController != null && fpsController.IsDriverSeat && !isThirdPerson && vehicle != null)
            {
                if (!leftActive && vehicle.TryGetSteeringWheelGripPose(true, out Vector3 lwPos, out Vector3 lwFwd, out Vector3 lwUp))
                {
                    leftTargetRot = Quaternion.LookRotation(lwFwd, lwUp);
                    leftTargetWrist = lwPos - lwFwd * 0.055f + lwUp * 0.016f;
                    leftTargetGrab = lwPos;
                    leftTargetCurl = 0.82f;
                    leftActive = true;
                }

                if (!rightActive && vehicle.CockpitAnimator != null &&
                    vehicle.CockpitAnimator.TryGetShiftKnobGripPose(out Vector3 skPos, out Vector3 skFwd, out Vector3 skUp))
                {
                    Vector3 knobFwd = Vector3.ProjectOnPlane(skPos - rightShoulder, refUp);
                    if (knobFwd.sqrMagnitude < 0.001f) knobFwd = refForward;
                    knobFwd.Normalize();
                    Vector3 knobUp = (refUp * 0.7f - refRight * 0.35f).normalized;
                    rightTargetRot = Quaternion.LookRotation(knobFwd, knobUp);
                    rightTargetWrist = skPos - knobFwd * 0.052f + knobUp * 0.014f;
                    rightTargetGrab = skPos;
                    rightTargetCurl = 0.84f;
                    rightActive = true;
                }
                else if (!rightActive && vehicle.TryGetSteeringWheelGripPose(false, out Vector3 rwPos, out Vector3 rwFwd, out Vector3 rwUp))
                {
                    rightTargetRot = Quaternion.LookRotation(rwFwd, rwUp);
                    rightTargetWrist = rwPos - rwFwd * 0.055f + rwUp * 0.016f;
                    rightTargetGrab = rwPos;
                    rightTargetCurl = 0.82f;
                    rightActive = true;
                }
            }

            UpdateArm(
                _leftArm,
                refFrame,
                isThirdPerson && !isSeated,
                leftActive,
                leftShoulder,
                leftRestWrist,
                leftRestRot,
                leftTargetWrist,
                leftTargetRot,
                leftTargetGrab,
                leftTargetCurl,
                refRight,
                refUp,
                refForward,
                dt);

            UpdateArm(
                _rightArm,
                refFrame,
                isThirdPerson && !isSeated,
                rightActive,
                rightShoulder,
                rightRestWrist,
                rightRestRot,
                rightTargetWrist,
                rightTargetRot,
                rightTargetGrab,
                rightTargetCurl,
                refRight,
                refUp,
                refForward,
                dt);
        }

        private void ComputeSurfaceAlignedHandPose(
            Vector3 shoulderPos,
            Vector3 grabPos,
            Vector3 grabNormal,
            Vector3 refUp,
            Vector3 refForward,
            out Vector3 wristPos,
            out Quaternion wristRot)
        {
            Vector3 toShoulder = shoulderPos - grabPos;
            Vector3 outward = grabNormal;

            if (outward.sqrMagnitude < 0.0004f)
            {
                outward = toShoulder.sqrMagnitude > 0.0004f ? toShoulder.normalized : -refForward;
            }
            else
            {
                outward.Normalize();
                if (Vector3.Dot(outward, toShoulder) < 0f)
                {
                    outward = -outward;
                }
            }

            Vector3 handForward = Vector3.ProjectOnPlane(grabPos - shoulderPos, outward);
            if (handForward.sqrMagnitude < 0.001f)
            {
                handForward = Vector3.ProjectOnPlane(refUp, outward);
            }

            if (handForward.sqrMagnitude < 0.001f)
            {
                handForward = Vector3.ProjectOnPlane(refForward, outward);
            }

            if (handForward.sqrMagnitude < 0.001f)
            {
                handForward = Vector3.up;
            }

            handForward.Normalize();
            wristRot = Quaternion.LookRotation(handForward, outward);
            wristPos = grabPos - handForward * 0.062f + outward * 0.018f;
        }

        private void UpdateArm(
            ArmRig arm,
            Transform refFrame,
            bool alwaysVisibleIdle,
            bool hasTarget,
            Vector3 shoulderPos,
            Vector3 restWristPos,
            Quaternion restWristRot,
            Vector3 targetWristPos,
            Quaternion targetWristRot,
            Vector3 targetGrabPos,
            float targetCurl,
            Vector3 refRight,
            Vector3 refUp,
            Vector3 refForward,
            float dt)
        {
            float targetWeight = hasTarget ? 1f : 0f;
            float blendSpeed = hasTarget ? reachBlendSpeed : retractBlendSpeed;
            arm.Weight = Mathf.MoveTowards(arm.Weight, targetWeight, blendSpeed * dt);
            arm.HasActiveTarget = hasTarget;
            arm.LastTargetGrabPos = targetGrabPos;

            bool shouldShow = alwaysVisibleIdle || arm.Weight > 0.01f;
            if (!shouldShow)
            {
                arm.PoseInitialized = false;
                arm.ReferenceFrame = refFrame;
                arm.CurrentCurl = targetCurl;
                SetArmActive(arm, false);
                return;
            }

            bool wasInactive = !arm.Root.activeSelf;
            if (wasInactive)
            {
                SetArmActive(arm, true);
            }

            if (arm.ReferenceFrame != refFrame)
            {
                if (!wasInactive && arm.PoseInitialized && refFrame != null)
                {
                    arm.CurrentWristLocalPos = refFrame.InverseTransformPoint(arm.CurrentWristPos);
                    arm.CurrentWristLocalRot = Quaternion.Inverse(refFrame.rotation) * arm.CurrentWristRot;
                }
                else
                {
                    arm.PoseInitialized = false;
                }
                arm.ReferenceFrame = refFrame;
            }

            Vector3 restLocalPos = refFrame != null ? refFrame.InverseTransformPoint(restWristPos) : restWristPos;
            Quaternion restLocalRot = refFrame != null ? Quaternion.Inverse(refFrame.rotation) * restWristRot : restWristRot;
            Vector3 targetLocalPos = refFrame != null ? refFrame.InverseTransformPoint(targetWristPos) : targetWristPos;
            Quaternion targetLocalRot = refFrame != null ? Quaternion.Inverse(refFrame.rotation) * targetWristRot : targetWristRot;

            if (wasInactive || !arm.PoseInitialized)
            {
                // Start cleanly at the hidden/rest pose in the active reference frame so hands
                // never trail behind moving vehicles when smoothed.
                arm.CurrentWristLocalPos = restLocalPos;
                arm.CurrentWristLocalRot = restLocalRot;
                arm.CurrentCurl = targetCurl * 0.5f;
                arm.PoseInitialized = true;
            }

            float smoothT = Mathf.SmoothStep(0f, 1f, arm.Weight);
            Vector3 desiredLocalPos = Vector3.Lerp(restLocalPos, targetLocalPos, smoothT);
            Quaternion desiredLocalRot = Quaternion.Slerp(restLocalRot, targetLocalRot, smoothT);

            float wristLerp = 1f - Mathf.Exp(-wristSmoothSpeed * dt);
            arm.CurrentWristLocalPos = Vector3.Lerp(arm.CurrentWristLocalPos, desiredLocalPos, wristLerp);
            arm.CurrentWristLocalRot = Quaternion.Slerp(arm.CurrentWristLocalRot, desiredLocalRot, wristLerp);

            arm.CurrentWristPos = refFrame != null ? refFrame.TransformPoint(arm.CurrentWristLocalPos) : arm.CurrentWristLocalPos;
            arm.CurrentWristRot = refFrame != null ? refFrame.rotation * arm.CurrentWristLocalRot : arm.CurrentWristLocalRot;

            float curlLerp = 1f - Mathf.Exp(-fingerCurlSpeed * dt);
            arm.CurrentCurl = Mathf.Lerp(arm.CurrentCurl, targetCurl, curlLerp);

            float side = arm.IsLeft ? -1f : 1f;
            Vector3 poleHint = (-refUp * 0.72f + refRight * (side * 0.85f) - refForward * 0.25f).normalized;

            TwoBoneArmIK.Solve(
                shoulderPos,
                arm.CurrentWristPos,
                poleHint,
                upperArmLength,
                forearmLength,
                maxStretchFactor,
                out Vector3 elbowPos,
                out float solvedUpperLen,
                out float solvedForearmLen);

            PlaceSleeveSegment(arm.UpperArm, shoulderPos, elbowPos, solvedUpperLen, refUp);
            PlaceSleeveSegment(arm.Forearm, elbowPos, arm.CurrentWristPos, solvedForearmLen, refUp);

            arm.HandRoot.SetPositionAndRotation(arm.CurrentWristPos, arm.CurrentWristRot);
            ApplyFingerCurl(arm, arm.CurrentCurl);
        }

        private static void PlaceSleeveSegment(
            Transform segment,
            Vector3 startPos,
            Vector3 endPos,
            float solvedLength,
            Vector3 upHint)
        {
            Vector3 span = endPos - startPos;
            float dist = span.magnitude;
            if (dist < 0.001f)
            {
                return;
            }

            Vector3 dir = span / dist;
            Vector3 safeUp = Vector3.ProjectOnPlane(upHint, dir).sqrMagnitude > 0.001f ? upHint : Vector3.right;
            segment.SetPositionAndRotation(startPos, Quaternion.LookRotation(dir, safeUp));
            segment.localScale = new Vector3(1f, 1f, Mathf.Max(0.02f, solvedLength));
        }

        private static void ApplyFingerCurl(ArmRig arm, float curl01)
        {
            float c = Mathf.Clamp01(curl01);

            for (int i = 0; i < arm.Fingers.Length; i++)
            {
                FingerRig finger = arm.Fingers[i];
                // Slight cascade from index to pinky for a natural human grip.
                float fc = Mathf.Clamp01(c * finger.CurlScale);
                float proxDeg = Mathf.Lerp(10f, 78f, fc);
                float distDeg = Mathf.Lerp(8f, 68f, fc);
                finger.Proximal.localRotation = finger.ProximalRestRot * Quaternion.AngleAxis(proxDeg, Vector3.right);
                finger.Distal.localRotation = finger.DistalRestRot * Quaternion.AngleAxis(distDeg, Vector3.right);
            }

            float thumbProxDeg = Mathf.Lerp(6f, 48f, c);
            float thumbDistDeg = Mathf.Lerp(6f, 42f, c);
            arm.ThumbBase.localRotation = arm.ThumbBaseRestRot * Quaternion.AngleAxis(thumbProxDeg, Vector3.right);
            arm.ThumbTip.localRotation = arm.ThumbTipRestRot * Quaternion.AngleAxis(thumbDistDeg, Vector3.right);
        }

        private static void SetArmActive(ArmRig arm, bool active)
        {
            if (arm.Root != null && arm.Root.activeSelf != active)
            {
                arm.Root.SetActive(active);
            }
        }

        private static void ApplyShadowMode(ArmRig arm, ShadowCastingMode mode)
        {
            if (arm.Renderers == null)
            {
                return;
            }

            for (int i = 0; i < arm.Renderers.Length; i++)
            {
                if (arm.Renderers[i] != null)
                {
                    arm.Renderers[i].shadowCastingMode = mode;
                }
            }
        }

        private void EnsureMaterials()
        {
            if (sleeveMaterial == null)
            {
                sleeveMaterial = CreateRuntimeMaterial("M_PlayerSleeveRed", new Color(0.68f, 0.16f, 0.14f), 0.04f, 0.22f);
            }

            if (skinMaterial == null)
            {
                skinMaterial = CreateRuntimeMaterial("M_PlayerHandSkin", new Color(0.84f, 0.68f, 0.54f), 0.0f, 0.24f);
            }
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

            _runtimeMaterials.Add(mat);
            return mat;
        }

        private void BuildHandsHierarchy()
        {
            _handsRoot = new GameObject("PlayerHandsRoot");
            _handsRoot.transform.SetParent(transform, false);
            _handsRoot.transform.localPosition = Vector3.zero;
            _handsRoot.transform.localRotation = Quaternion.identity;
            _handsRoot.transform.localScale = Vector3.one;

            // Shared procedural meshes (destroyed cleanly in OnDestroy).
            Mesh upperSleeveMesh = TrackMesh(CharacterHandMeshBuilder.BuildSleeveSegmentMesh(1f, 0.068f, 0.056f, 10, 5));
            Mesh forearmSleeveMesh = TrackMesh(CharacterHandMeshBuilder.BuildSleeveSegmentMesh(1f, 0.056f, 0.046f, 10, 5));
            Mesh cuffMesh = TrackMesh(CharacterHandMeshBuilder.BuildCuffMesh(0.050f, 0.044f, 0.055f, 10));
            Mesh palmLeftMesh = TrackMesh(CharacterHandMeshBuilder.BuildPalmMesh(isLeft: true));
            Mesh palmRightMesh = TrackMesh(CharacterHandMeshBuilder.BuildPalmMesh(isLeft: false));

            _leftArm = BuildArmRig(isLeft: true, upperSleeveMesh, forearmSleeveMesh, cuffMesh, palmLeftMesh);
            _rightArm = BuildArmRig(isLeft: false, upperSleeveMesh, forearmSleeveMesh, cuffMesh, palmRightMesh);

            _lastShadowCastOn = false;
            ApplyShadowMode(_leftArm, ShadowCastingMode.Off);
            ApplyShadowMode(_rightArm, ShadowCastingMode.Off);
            SetArmActive(_leftArm, false);
            SetArmActive(_rightArm, false);
        }

        private ArmRig BuildArmRig(
            bool isLeft,
            Mesh upperSleeveMesh,
            Mesh forearmSleeveMesh,
            Mesh cuffMesh,
            Mesh palmMesh)
        {
            string suffix = isLeft ? "L" : "R";
            float mirror = isLeft ? -1f : 1f;

            var armRoot = new GameObject($"Arm_{suffix}");
            armRoot.transform.SetParent(_handsRoot.transform, false);

            Transform upperArm = CreateMeshChild("UpperArm", armRoot.transform, upperSleeveMesh, sleeveMaterial).transform;
            Transform forearm = CreateMeshChild("Forearm", armRoot.transform, forearmSleeveMesh, sleeveMaterial).transform;

            var handRootGo = new GameObject("HandRoot");
            handRootGo.transform.SetParent(armRoot.transform, false);
            Transform handRoot = handRootGo.transform;

            CreateMeshChild("Cuff", handRoot, cuffMesh, sleeveMaterial);
            CreateMeshChild("Palm", handRoot, palmMesh, skinMaterial);

            // 4 articulated fingers across the knuckle ridge (z = 0.085).
            string[] names = { "Index", "Middle", "Ring", "Pinky" };
            float[] xOffsetsRight = { -0.029f, -0.009f, 0.011f, 0.029f };
            float[] zOffsets = { 0.085f, 0.088f, 0.084f, 0.077f };
            float[] yawSpreadRight = { -7f, -1f, 4f, 9f };
            float[] proxLengths = { 0.044f, 0.048f, 0.044f, 0.036f };
            float[] distLengths = { 0.034f, 0.037f, 0.034f, 0.027f };
            float[] baseRadii = { 0.0098f, 0.0102f, 0.0095f, 0.0082f };
            float[] curlScales = { 0.92f, 1.00f, 1.06f, 1.12f };

            var fingers = new FingerRig[4];
            for (int i = 0; i < 4; i++)
            {
                Mesh proxMesh = TrackMesh(CharacterHandMeshBuilder.BuildFingerSegmentMesh(
                    proxLengths[i], baseRadii[i], baseRadii[i] * 0.86f, roundedTip: false));
                Mesh distMesh = TrackMesh(CharacterHandMeshBuilder.BuildFingerSegmentMesh(
                    distLengths[i], baseRadii[i] * 0.84f, baseRadii[i] * 0.68f, roundedTip: true));

                var proxGo = new GameObject($"{names[i]}_Proximal");
                proxGo.transform.SetParent(handRoot, false);
                proxGo.transform.localPosition = new Vector3(xOffsetsRight[i] * mirror, 0.002f, zOffsets[i]);
                Quaternion restRot = Quaternion.Euler(0f, yawSpreadRight[i] * mirror, 0f);
                proxGo.transform.localRotation = restRot;
                CreateMeshChild("Mesh", proxGo.transform, proxMesh, skinMaterial);

                var distGo = new GameObject($"{names[i]}_Distal");
                distGo.transform.SetParent(proxGo.transform, false);
                distGo.transform.localPosition = new Vector3(0f, 0f, proxLengths[i]);
                distGo.transform.localRotation = Quaternion.identity;
                CreateMeshChild("Mesh", distGo.transform, distMesh, skinMaterial);

                fingers[i] = new FingerRig
                {
                    Proximal = proxGo.transform,
                    Distal = distGo.transform,
                    ProximalRestRot = restRot,
                    DistalRestRot = Quaternion.identity,
                    CurlScale = curlScales[i]
                };
            }

            // Opposing thumb mounted on medial side (-X for right hand, +X for left hand).
            Mesh thumbProxMesh = TrackMesh(CharacterHandMeshBuilder.BuildFingerSegmentMesh(0.036f, 0.0115f, 0.0098f, roundedTip: false));
            Mesh thumbDistMesh = TrackMesh(CharacterHandMeshBuilder.BuildFingerSegmentMesh(0.030f, 0.0096f, 0.0080f, roundedTip: true));

            var thumbBaseGo = new GameObject("ThumbBase");
            thumbBaseGo.transform.SetParent(handRoot, false);
            thumbBaseGo.transform.localPosition = new Vector3(-0.036f * mirror, -0.008f, 0.025f);
            Quaternion thumbRestRot = Quaternion.Euler(18f, -38f * mirror, 26f * mirror);
            thumbBaseGo.transform.localRotation = thumbRestRot;
            CreateMeshChild("Mesh", thumbBaseGo.transform, thumbProxMesh, skinMaterial);

            var thumbTipGo = new GameObject("ThumbTip");
            thumbTipGo.transform.SetParent(thumbBaseGo.transform, false);
            thumbTipGo.transform.localPosition = new Vector3(0f, 0f, 0.036f);
            thumbTipGo.transform.localRotation = Quaternion.identity;
            CreateMeshChild("Mesh", thumbTipGo.transform, thumbDistMesh, skinMaterial);

            return new ArmRig
            {
                IsLeft = isLeft,
                Root = armRoot,
                UpperArm = upperArm,
                Forearm = forearm,
                HandRoot = handRoot,
                Renderers = armRoot.GetComponentsInChildren<MeshRenderer>(true),
                Fingers = fingers,
                ThumbBase = thumbBaseGo.transform,
                ThumbTip = thumbTipGo.transform,
                ThumbBaseRestRot = thumbRestRot,
                ThumbTipRestRot = Quaternion.identity
            };
        }

        private static GameObject CreateMeshChild(string childName, Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.receiveShadows = true;
            return go;
        }

        private Mesh TrackMesh(Mesh mesh)
        {
            _runtimeMeshes.Add(mesh);
            return mesh;
        }
    }
}
