using UnityEngine;

namespace RoadTrip.Vehicle
{
    /// <summary>
    /// Allows hinged doors and wooden flatbed drop-sides/tailgates to be both swung open/closed
    /// via VehicleHingedPart AND completely dismounted/cross-swapped via VehiclePartSlot!
    /// </summary>
    public sealed class DoorPart : VehiclePart
    {
        private VehicleHingedPart _hingedPart;

        private void Awake()
        {
            _hingedPart = GetComponent<VehicleHingedPart>();
        }

        public void ConfigureDoor(VehiclePartType sideType, string displayName, float massKg)
        {
            ConfigurePart(sideType, displayName, massKg);
            _hingedPart = GetComponent<VehicleHingedPart>();
        }

        public override string GetSpecsSummary()
        {
            return $"{DisplayName} | {MassKg:0} kg | [F] Dismount";
        }

        internal override void OnAttachedToSlot(VehiclePartSlot slot)
        {
            if (_hingedPart == null) _hingedPart = GetComponent<VehicleHingedPart>();
            if (_hingedPart != null)
            {
                _hingedPart.enabled = true;
                _hingedPart.RecacheClosedRotationAndCollisions();
                _hingedPart.SetOpenNormalized(0f);
            }

            if (slot != null && slot.OwnerVehicle != null &&
                slot.OwnerVehicle.TryGetComponent<VehicleAudioController>(out var audioCtrl))
            {
                audioCtrl.RefreshHingedPanels();
            }
        }

        internal override void OnDetachedFromSlot(VehiclePartSlot oldSlot)
        {
            if (_hingedPart == null) _hingedPart = GetComponent<VehicleHingedPart>();
            if (_hingedPart != null)
            {
                _hingedPart.SetOpenNormalized(0f);
                _hingedPart.enabled = false;
            }

            if (oldSlot != null && oldSlot.OwnerVehicle != null)
            {
                RestoreCollisionsWithVehicle(oldSlot.OwnerVehicle.transform);
                if (oldSlot.OwnerVehicle.TryGetComponent<VehicleAudioController>(out var audioCtrl))
                {
                    audioCtrl.RefreshHingedPanels();
                }
            }
        }

        private void RestoreCollisionsWithVehicle(Transform vehicleRoot)
        {
            Collider[] doorCols = GetComponentsInChildren<Collider>(true);
            Collider[] carCols = vehicleRoot.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < doorCols.Length; i++)
            {
                Collider dc = doorCols[i];
                if (dc == null) continue;
                for (int j = 0; j < carCols.Length; j++)
                {
                    Collider cc = carCols[j];
                    if (cc == null || cc == dc) continue;
                    Physics.IgnoreCollision(dc, cc, false);
                }
            }
        }
    }
}
