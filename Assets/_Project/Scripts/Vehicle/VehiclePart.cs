using System;
using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Base class for any physical vehicle component that can be picked up loosely in the world
    /// and snapped into a compatible VehiclePartSlot on a ModularVehicle (or nested slot on another VehiclePart).
    /// </summary>
    public class VehiclePart : MonoBehaviour
    {
        [Header("Part Identity")]
        [SerializeField] private VehiclePartType partType = VehiclePartType.Engine;
        [SerializeField] private string partDisplayName = "Vehicle Part";
        [SerializeField, Min(0.1f)] private float partMassKg = 45f;

        [Header("Mount Offset")]
        [SerializeField] private Vector3 mountLocalPositionOffset = Vector3.zero;
        [SerializeField] private Vector3 mountLocalEulerOffset = Vector3.zero;

        public VehiclePartType PartType => partType;
        public virtual string DisplayName => partDisplayName;
        public virtual float MassKg => partMassKg;
        public Vector3 MountLocalPositionOffset => mountLocalPositionOffset;
        public Vector3 MountLocalEulerOffset => mountLocalEulerOffset;
        public VehiclePartSlot CurrentSlot { get; private set; }
        public bool IsMounted => CurrentSlot != null;

        public event Action<VehiclePartSlot> Mounted;
        public event Action<VehiclePartSlot> Detached;

        public virtual string GetSpecsSummary()
        {
            return $"{MassKg:0.#} kg";
        }

        public float GetTotalMassWithChildren()
        {
            float total = Mathf.Max(0.1f, MassKg);
            VehiclePartSlot[] childSlots = GetComponentsInChildren<VehiclePartSlot>(true);
            for (int i = 0; i < childSlots.Length; i++)
            {
                VehiclePartSlot s = childSlots[i];
                if (s != null && s.IsOccupied && s.MountedPart != null && s.MountedPart != this)
                {
                    total += Mathf.Max(0.1f, s.MountedPart.MassKg);
                }
            }
            return total;
        }

        public void ConfigurePart(
            VehiclePartType type,
            string displayName,
            float massKg,
            Vector3 mountPosOffset = default,
            Vector3 mountEulerOffset = default)
        {
            partType = type;
            partDisplayName = displayName;
            partMassKg = Mathf.Max(0.1f, massKg);
            mountLocalPositionOffset = mountPosOffset;
            mountLocalEulerOffset = mountEulerOffset;
        }

        public void RefreshLooseRigidbodyMass()
        {
            if (IsMounted)
            {
                return;
            }

            if (TryGetComponent<Rigidbody>(out var rb))
            {
                rb.mass = GetTotalMassWithChildren();
            }
        }

        internal void AttachToSlot(VehiclePartSlot slot)
        {
            CurrentSlot = slot;

            // Remove only THIS part's Rigidbody so its colliders join the parent/vehicle's compound body.
            if (TryGetComponent<Rigidbody>(out var existingRb))
            {
                if (Application.isPlaying)
                {
                    Destroy(existingRb);
                }
                else
                {
                    DestroyImmediate(existingRb);
                }
            }

            Transform mount = slot != null && slot.MountPoint != null ? slot.MountPoint : transform.parent;
            if (mount != null)
            {
                transform.SetParent(mount, worldPositionStays: false);
                transform.localPosition = mountLocalPositionOffset;
                transform.localRotation = Quaternion.Euler(mountLocalEulerOffset);
            }

            OnAttachedToSlot(slot);
            Mounted?.Invoke(slot);
        }

        internal Rigidbody DetachFromSlot(Vector3 worldPos, Quaternion worldRot)
        {
            VehiclePartSlot oldSlot = CurrentSlot;
            CurrentSlot = null;

            transform.SetParent(null, worldPositionStays: true);
            transform.SetPositionAndRotation(worldPos, worldRot);

            OnDetachedFromSlot(oldSlot);

            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb == null)
            {
                rb = gameObject.AddComponent<Rigidbody>();
            }

            rb.mass = GetTotalMassWithChildren();
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.useGravity = true;
            rb.isKinematic = false;

            Detached?.Invoke(oldSlot);
            return rb;
        }

        protected void SetMountedTriggerMode(bool asTrigger)
        {
            Collider[] cols = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                Collider c = cols[i];
                if (c == null) continue;
                // Never modify child VehiclePartSlot trigger volumes.
                if (c.GetComponent<VehiclePartSlot>() != null) continue;
                c.isTrigger = asTrigger;
            }
        }

        internal virtual void OnAttachedToSlot(VehiclePartSlot slot) { }
        internal virtual void OnDetachedFromSlot(VehiclePartSlot oldSlot) { }
    }
}
