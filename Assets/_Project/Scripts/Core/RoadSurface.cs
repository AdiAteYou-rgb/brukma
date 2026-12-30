using UnityEngine;

namespace RoadTrip.Core
{
    public enum SurfaceType
    {
        Asphalt,
        Dirt,
        Gravel,
        Mud,
        Grass
    }

    /// <summary>
    /// Authoring metadata placed on drivable surface colliders (asphalt, dirt, mud, grass).
    /// Read by WheelSuspensionModule to scale tire grip and rolling resistance.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RoadSurface : MonoBehaviour
    {
        public static float GlobalWeatherGripMultiplier { get; set; } = 1.0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticWeatherGrip()
        {
            GlobalWeatherGripMultiplier = 1.0f;
        }

        [Header("Surface Properties")]
        [SerializeField] private SurfaceType surfaceType = SurfaceType.Asphalt;
        [SerializeField, Range(0.1f, 1.5f)] private float gripMultiplier = 1f;
        [SerializeField, Range(0.005f, 0.25f)] private float rollingResistance = 0.015f;
        [SerializeField, Range(0f, 1f)] private float bumpiness;

        public SurfaceType SurfaceType => surfaceType;
        public float GripMultiplier => gripMultiplier;
        public float RollingResistance => rollingResistance;
        public float Bumpiness => bumpiness;

        public void Configure(SurfaceType type, float grip, float rolling, float surfaceBumpiness)
        {
            surfaceType = type;
            gripMultiplier = grip;
            rollingResistance = rolling;
            bumpiness = surfaceBumpiness;
        }
    }
}
