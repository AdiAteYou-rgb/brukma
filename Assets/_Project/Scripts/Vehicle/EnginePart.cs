using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Mountable engine block backed by an EngineSpecConfig ScriptableObject.
    /// Mounting it into a vehicle's EngineSlot immediately reconfigures torque, RPM, and mass.
    /// </summary>
    public sealed class EnginePart : VehiclePart
    {
        [Header("Engine Specification")]
        [SerializeField] private EngineSpecConfig engineSpec;

        public EngineSpecConfig EngineSpec => engineSpec;
        public override string DisplayName => engineSpec != null ? engineSpec.EngineName : base.DisplayName;
        public override float MassKg => engineSpec != null ? engineSpec.EngineWeightKg : base.MassKg;

        public override string GetSpecsSummary()
        {
            return engineSpec != null ? engineSpec.FormatSpecsLine() : base.GetSpecsSummary();
        }

        public void ConfigureEngine(
            EngineSpecConfig spec,
            Vector3 mountPosOffset = default,
            Vector3 mountEulerOffset = default)
        {
            engineSpec = spec;
            string name = spec != null ? spec.EngineName : "Engine";
            float mass = spec != null ? spec.EngineWeightKg : 50f;
            ConfigurePart(VehiclePartType.Engine, name, mass, mountPosOffset, mountEulerOffset);
        }
    }
}
