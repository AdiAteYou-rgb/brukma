using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Modular wheel rim that mounts onto any vehicle's WheelHubSlot.
    /// Houses nested TireSlot and HubcapSlot so rims, tires, and hubcaps are all
    /// independently removable and cross-compatible across every vehicle.
    /// </summary>
    public sealed class WheelRimPart : VehiclePart
    {
        [Header("Rim Specification")]
        [SerializeField, Min(0.10f)] private float rimRadius = 0.19f;
        [SerializeField] private VehiclePartSlot tireSlot;
        [SerializeField] private VehiclePartSlot hubcapSlot;

        public float RimRadius => rimRadius;
        public VehiclePartSlot TireSlot => tireSlot;
        public VehiclePartSlot HubcapSlot => hubcapSlot;
        public WheelTirePart MountedTire => tireSlot != null ? tireSlot.MountedPart as WheelTirePart : null;
        public HubcapPart MountedHubcap => hubcapSlot != null ? hubcapSlot.MountedPart as HubcapPart : null;

        public void ConfigureRim(
            string displayName,
            float massKg,
            float radius,
            VehiclePartSlot tireSlotRef,
            VehiclePartSlot hubcapSlotRef)
        {
            ConfigurePart(VehiclePartType.WheelRim, displayName, massKg);
            rimRadius = Mathf.Max(0.10f, radius);
            tireSlot = tireSlotRef;
            hubcapSlot = hubcapSlotRef;
        }

        public override string GetSpecsSummary()
        {
            WheelTirePart tire = MountedTire;
            if (tire == null)
            {
                return $"Rim R:{rimRadius:0.00}m | Bare Rim — Mount a Tire!";
            }

            return $"Rim R:{rimRadius:0.00}m | Tire: {tire.TreadPercent:0}% ({tire.GetConditionLabel()})";
        }

        internal override void OnAttachedToSlot(VehiclePartSlot slot)
        {
            bool mountedOnCar = slot != null && slot.OwnerVehicle != null;
            // Flip rim facing outward cleanly when mounted on a left-side hub slot.
            bool isLeft = slot != null && slot.IsLeftSideSlot;
            transform.localRotation = isLeft ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;

            // Keep mounted rim/tire/hubcap colliders as triggers so SphereCast suspension carries all weight.
            SetMountedTriggerMode(mountedOnCar);
        }

        internal override void OnDetachedFromSlot(VehiclePartSlot oldSlot)
        {
            SetMountedTriggerMode(false);
        }
    }
}
