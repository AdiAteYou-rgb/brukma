using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Swappable radiator / cooler unit for water-cooled vehicles (e.g. Beatall Diesel).
    /// Removing the radiator causes the engine to overheat under load and eventually stall.
    /// </summary>
    public sealed class RadiatorPart : VehiclePart
    {
        [Header("Cooling Specs")]
        [SerializeField, Min(0.1f)] private float coolingCapacity = 1.0f;
        [SerializeField, Min(0.5f)] private float coolantCapacityLiters = 6.5f;

        public float CoolingCapacity => coolingCapacity;
        public float CoolantCapacityLiters => coolantCapacityLiters;

        public void ConfigureRadiator(string displayName, float massKg, float coolingCap = 1.0f, float coolantLiters = 6.5f)
        {
            coolingCapacity = Mathf.Max(0.1f, coolingCap);
            coolantCapacityLiters = Mathf.Max(0.5f, coolantLiters);
            ConfigurePart(VehiclePartType.Radiator, displayName, massKg);
        }

        public override string GetSpecsSummary()
        {
            return $"{DisplayName} | {coolantCapacityLiters:0.0}L Coolant | {MassKg:0.#} kg";
        }
    }
}
