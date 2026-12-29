using System;
using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Spatial mounting slot on a ModularVehicle or nested inside another VehiclePart
    /// (e.g., TireSlot &amp; HubcapSlot inside WheelRimPart, SideMirrorSlot inside DoorPart).
    /// Enforces part-type matching, single occupancy, and optional access panel checks.
    /// </summary>
    public sealed class VehiclePartSlot : MonoBehaviour
    {
        [Header("Slot Configuration")]
        [SerializeField] private string slotName = "Engine Bay";
        [SerializeField] private VehiclePartType acceptedPartType = VehiclePartType.Engine;
        [SerializeField] private Transform mountPoint;
        [SerializeField] private VehicleHingedPart requiredOpenPanel;
        [SerializeField, Range(0.05f, 0.95f)] private float minPanelOpenNormalized = 0.25f;
        [SerializeField, Min(0.15f)] private float snapRadius = 0.85f;
        [SerializeField] private Vector3 detachLocalOffset = new Vector3(0f, 0.26f, 0f);
        [SerializeField] private VehiclePart initialMountedPart;
        [SerializeField] private bool isLeftSideSlot;

        private bool _initialized;

        public string SlotName => slotName;
        public VehiclePartType AcceptedPartType => acceptedPartType;
        public Transform MountPoint => mountPoint != null ? mountPoint : transform;
        public VehicleHingedPart RequiredOpenPanel => requiredOpenPanel;
        public float SnapRadius => snapRadius;
        public bool IsLeftSideSlot => isLeftSideSlot;
        public VehiclePart MountedPart { get; private set; }
        public bool IsOccupied => MountedPart != null;
        public bool IsAccessible => requiredOpenPanel == null || requiredOpenPanel.OpenNormalized >= minPanelOpenNormalized;
        public string RequiredPanelName => requiredOpenPanel != null ? requiredOpenPanel.DisplayName : null;
        public ModularVehicle OwnerVehicle => GetComponentInParent<ModularVehicle>();

        public event Action<VehiclePartSlot, VehiclePart> PartMounted;
        public event Action<VehiclePartSlot, VehiclePart> PartDetached;

        private void Awake()
        {
            EnsureInitialized();
        }

        public void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            if (mountPoint == null)
            {
                mountPoint = transform;
            }

            if (initialMountedPart != null && MountedPart == null)
            {
                MountedPart = initialMountedPart;
                initialMountedPart.AttachToSlot(this);
            }
        }

        public void ConfigureSlot(
            string name,
            VehiclePartType type,
            Transform mount,
            VehicleHingedPart panel,
            float radius,
            Vector3 detachOffset,
            VehiclePart initialPart,
            bool leftSide = false)
        {
            slotName = name;
            acceptedPartType = type;
            mountPoint = mount != null ? mount : transform;
            requiredOpenPanel = panel;
            snapRadius = Mathf.Max(0.15f, radius);
            detachLocalOffset = detachOffset;
            initialMountedPart = initialPart;
            isLeftSideSlot = leftSide;
        }

        public bool CanAcceptPart(VehiclePart part, out string blockedReason)
        {
            blockedReason = null;

            if (part == null)
            {
                blockedReason = "No part selected";
                return false;
            }

            // Never allow mounting a part into a slot inside itself.
            if (transform.IsChildOf(part.transform))
            {
                blockedReason = "Cannot mount part onto itself";
                return false;
            }

            if (part.PartType != acceptedPartType)
            {
                blockedReason = $"{slotName} requires a {acceptedPartType}";
                return false;
            }

            if (IsOccupied)
            {
                blockedReason = $"{slotName} already has {MountedPart.DisplayName} — detach it first";
                return false;
            }

            if (!IsAccessible)
            {
                blockedReason = $"Open {RequiredPanelName} to access {slotName}";
                return false;
            }

            return true;
        }

        public bool CanDetachPart(out string blockedReason)
        {
            blockedReason = null;

            if (!IsOccupied)
            {
                blockedReason = $"{slotName} is empty";
                return false;
            }

            if (!IsAccessible)
            {
                blockedReason = $"Open {RequiredPanelName} to detach {MountedPart.DisplayName}";
                return false;
            }

            return true;
        }

        public bool TryMount(VehiclePart part, bool ignoreAccessCheck = false)
        {
            EnsureInitialized();

            if (part == null || part.PartType != acceptedPartType || IsOccupied)
            {
                return false;
            }

            if (transform.IsChildOf(part.transform))
            {
                return false;
            }

            if (!ignoreAccessCheck && !IsAccessible)
            {
                return false;
            }

            if (part.IsMounted && part.CurrentSlot != null && part.CurrentSlot != this)
            {
                part.CurrentSlot.DetachPart(applyDetachOffset: false, ignoreAccessCheck: true);
            }

            MountedPart = part;
            part.AttachToSlot(this);
            NotifyOwnerMassChanged();
            PartMounted?.Invoke(this, part);
            return true;
        }

        public VehiclePart DetachPart(bool applyDetachOffset = true, bool ignoreAccessCheck = false)
        {
            EnsureInitialized();

            if (!IsOccupied)
            {
                return null;
            }

            if (!ignoreAccessCheck && !IsAccessible)
            {
                return null;
            }

            VehiclePart part = MountedPart;
            MountedPart = null;

            Vector3 worldPos = applyDetachOffset
                ? MountPoint.TransformPoint(detachLocalOffset)
                : part.transform.position;
            Quaternion worldRot = part.transform.rotation;

            part.DetachFromSlot(worldPos, worldRot);
            NotifyOwnerMassChanged();
            PartDetached?.Invoke(this, part);
            return part;
        }

        private void NotifyOwnerMassChanged()
        {
            ModularVehicle v = OwnerVehicle;
            if (v != null)
            {
                v.RecalculateMassProperties();
                return;
            }

            // If this slot is nested on a loose VehiclePart (e.g., TireSlot on a loose rim), update its Rigidbody mass.
            VehiclePart parentPart = GetComponentInParent<VehiclePart>();
            if (parentPart != null)
            {
                parentPart.RefreshLooseRigidbodyMass();
            }
        }
    }
}
