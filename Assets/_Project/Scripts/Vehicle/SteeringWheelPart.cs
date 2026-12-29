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

        public float RimRadius => rimRadius;

        public void ConfigureSteeringWheel(string displayName, float massKg, float radius)
        {
            ConfigurePart(VehiclePartType.SteeringWheel, displayName, massKg);
            rimRadius = Mathf.Max(0.10f, radius);
        }

        public override string GetSpecsSummary()
        {
            return $"Steering Wheel | Ø {rimRadius * 200f:0} cm";
        }
    }
}
