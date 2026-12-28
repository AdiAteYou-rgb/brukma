using RoadTrip.Vehicle;
using UnityEngine;

namespace RoadTrip.Interaction
{
    /// <summary>
    /// Marks a loose or slot-mounted physical prop that can be picked up, pushed/pulled, and rotated in 3D space.
    /// Does NOT require Rigidbody so mounted VehicleParts can live cleanly inside a vehicle's compound Rigidbody.
    /// </summary>
    public sealed class GrabbableProp : MonoBehaviour
    {
        [SerializeField] private string displayName = "Prop";
        [SerializeField, Min(0.1f)] private float weightKg = 5f;

        public VehiclePart AttachedPart { get; private set; }
        public string DisplayName => EffectiveDisplayName;
        public float WeightKg => EffectiveWeightKg;
        public string EffectiveDisplayName => AttachedPart != null ? AttachedPart.DisplayName : displayName;
        public float EffectiveWeightKg => AttachedPart != null ? AttachedPart.MassKg : weightKg;
        public Rigidbody Body { get; private set; }

        private void Awake()
        {
            AttachedPart = GetComponent<VehiclePart>();
            if (AttachedPart != null)
            {
                displayName = AttachedPart.DisplayName;
                weightKg = AttachedPart.MassKg;
            }

            if (AttachedPart == null || !AttachedPart.IsMounted)
            {
                EnsureBody();
            }
            else
            {
                Body = GetComponent<Rigidbody>();
            }
        }

        public Rigidbody EnsureBody()
        {
            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb == null)
            {
                rb = gameObject.AddComponent<Rigidbody>();
            }

            rb.mass = Mathf.Max(0.1f, EffectiveWeightKg);
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.useGravity = true;
            rb.isKinematic = false;
            Body = rb;
            return rb;
        }

        public void ClearBodyCache()
        {
            Body = null;
        }

        public void Configure(string propName, float massKg)
        {
            displayName = propName;
            weightKg = Mathf.Max(0.1f, massKg);
            if (TryGetComponent<Rigidbody>(out var rb))
            {
                rb.mass = weightKg;
                Body = rb;
            }
        }
    }
}
