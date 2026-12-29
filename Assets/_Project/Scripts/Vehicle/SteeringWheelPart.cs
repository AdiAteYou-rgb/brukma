using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Modular steering wheel that mounts into any vehicle's SteeringWheelSlot.
    /// Exposes rim radius so PlayerHandsController IK adapts to whichever wheel is fitted.
    /// </summary>
    public sealed class SteeringWheelPart : VehiclePart
    {
        [SerializeField, Min(0.10f)] private float rimRadius = 0.17f;
        [SerializeField] private float rimLocalZ = 0f;

        public float RimRadius => rimRadius;
        public float RimLocalZ => rimLocalZ;

        public void ConfigureSteeringWheel(string displayName, float massKg, float radius, float rimZ = 0f)
        {
            ConfigurePart(VehiclePartType.SteeringWheel, displayName, massKg);
            rimRadius = Mathf.Max(0.10f, radius);
            rimLocalZ = rimZ;
        }

        public override string GetSpecsSummary()
        {
            return $"Steering Wheel | Ø {rimRadius * 200f:0} cm";
        }
    }
}
