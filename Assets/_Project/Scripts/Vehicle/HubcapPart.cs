namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Cosmetic domed hubcap that snaps onto any WheelRimPart's HubcapSlot.
    /// </summary>
    public sealed class HubcapPart : VehiclePart
    {
        public void ConfigureHubcap(string displayName, float massKg = 0.9f)
        {
            ConfigurePart(VehiclePartType.Hubcap, displayName, massKg);
        }

        internal override void OnAttachedToSlot(VehiclePartSlot slot)
        {
            SetMountedTriggerMode(slot != null && slot.OwnerVehicle != null);
        }

        internal override void OnDetachedFromSlot(VehiclePartSlot oldSlot)
        {
            SetMountedTriggerMode(false);
        }

        public override string GetSpecsSummary()
        {
            return $"Hubcap | {MassKg:0.0} kg";
        }
    }
}
