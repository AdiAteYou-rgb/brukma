using UnityEngine;

namespace RoadTrip.Interaction
{
    /// <summary>
    /// Marks a loose physical prop that can be picked up, pushed/pulled, and rotated in 3D space.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class GrabbableProp : MonoBehaviour
    {
        [SerializeField] private string displayName = "Prop";
        [SerializeField, Min(0.1f)] private float weightKg = 5f;

        public string DisplayName => displayName;
        public float WeightKg => weightKg;
        public Rigidbody Body { get; private set; }

        private void Awake()
        {
            Body = GetComponent<Rigidbody>();
            Body.mass = weightKg;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        public void Configure(string propName, float massKg)
        {
            displayName = propName;
            weightKg = Mathf.Max(0.1f, massKg);
            if (TryGetComponent<Rigidbody>(out var rb))
            {
                rb.mass = weightKg;
            }
        }
    }
}
