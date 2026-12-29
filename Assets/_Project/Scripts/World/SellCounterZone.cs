using System.Collections.Generic;
using RoadTrip.Core;
using RoadTrip.Interaction;
using RoadTrip.Vehicle;
using UnityEngine;

namespace RoadTrip.World
{
    /// <summary>
    /// Scrap &amp; spare parts sell counter at every gas station.
    /// Click [LMB] while holding a salvageable item or vehicle part to sell it instantly,
    /// OR drop items into the bin and click [LMB] empty-handed to sell everything inside.
    /// </summary>
    public sealed class SellCounterZone : MonoBehaviour, IWorldInteractable
    {
        [SerializeField] private Vector3 sellBoxCenter = new Vector3(0f, 0.7f, 0f);
        [SerializeField] private Vector3 sellBoxSize = new Vector3(2.4f, 1.5f, 1.5f);

        private readonly Collider[] _overlapBuffer = new Collider[48];

        public void Configure(Vector3 center, Vector3 size)
        {
            sellBoxCenter = center;
            sellBoxSize = size;
        }

        public string GetHoverPrompt(GameObject heldObject)
        {
            if (heldObject != null)
            {
                int val = EvaluateItemValue(heldObject, out string label);
                if (val > 0)
                {
                    return $"[LMB] Sell {label} for +{val} DM";
                }
                return "Item cannot be sold here";
            }

            List<GameObject> items = CollectLooseItemsInZone(out int totalValue);
            if (items.Count > 0)
            {
                return $"[LMB] Sell {items.Count} item(s) in bin for +{totalValue} DM";
            }

            return "Scrap & Parts Counter — Hold an item and [LMB] to sell (or drop inside)";
        }

        public string GetSpecsSummary()
        {
            return "Buys salvaged suitcases, tools, batteries, engines, tires & car lights";
        }

        public void Interact(GameObject interactor, GameObject heldObject)
        {
            PlayerEconomy eco = PlayerEconomy.EnsureExists();

            if (heldObject != null)
            {
                int val = EvaluateItemValue(heldObject, out string label);
                if (val > 0)
                {
                    Destroy(heldObject);
                    eco.AddMoney(val, $"Sold {label}");
                }
                else
                {
                    eco.PushNotification("Not a sellable salvage item or car part", positive: false);
                }
                return;
            }

            List<GameObject> items = CollectLooseItemsInZone(out int totalValue);
            if (items.Count == 0)
            {
                eco.PushNotification("Drop salvage or hold a car part to sell", positive: false);
                return;
            }

            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null)
                {
                    Destroy(items[i]);
                }
            }

            eco.AddMoney(totalValue, $"Sold {items.Count} salvage item(s)");
        }

        private List<GameObject> CollectLooseItemsInZone(out int totalValue)
        {
            totalValue = 0;
            var result = new List<GameObject>(8);
            var seen = new HashSet<GameObject>();

            Vector3 worldCenter = transform.TransformPoint(sellBoxCenter);
            int count = Physics.OverlapBoxNonAlloc(worldCenter, sellBoxSize * 0.5f, _overlapBuffer, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider col = _overlapBuffer[i];
                if (col == null) continue;

                // Never accidentally sell a mounted car part or whole vehicle.
                VehiclePart part = col.GetComponentInParent<VehiclePart>();
                if (part != null && part.IsMounted) continue;

                GameObject rootCandidate = null;
                if (col.GetComponentInParent<SalvageableItem>() is SalvageableItem salv && salv.GetComponentInParent<ModularVehicle>() == null)
                {
                    rootCandidate = salv.gameObject;
                }
                else if (part != null)
                {
                    rootCandidate = part.gameObject;
                }
                else if (col.GetComponentInParent<GrabbableProp>() is GrabbableProp gp && gp.GetComponentInParent<ModularVehicle>() == null)
                {
                    rootCandidate = gp.gameObject;
                }

                if (rootCandidate == null || !seen.Add(rootCandidate)) continue;
                int v = EvaluateItemValue(rootCandidate, out _);
                if (v > 0)
                {
                    result.Add(rootCandidate);
                    totalValue += v;
                }
            }

            return result;
        }

        public static int EvaluateItemValue(GameObject go, out string label)
        {
            label = go != null ? go.name : "Item";
            if (go == null) return 0;

            // Never sell a part that's currently bolted onto a vehicle.
            if (go.TryGetComponent<VehiclePart>(out var part) && part.IsMounted)
            {
                return 0;
            }

            if (go.TryGetComponent<SalvageableItem>(out var salv))
            {
                label = salv.ItemName;
                return salv.SellValueDm;
            }

            if (part != null)
            {
                label = part.DisplayName;
                if (part is HeadlightPart hl)
                {
                    return Mathf.Clamp(Mathf.RoundToInt(18f + hl.LongIntensity * 0.34f), 22, 95);
                }
                if (part is TaillightPart tl)
                {
                    return Mathf.Clamp(Mathf.RoundToInt(12f + tl.BrakeIntensity * 4.2f), 15, 48);
                }

                return part.PartType switch
                {
                    VehiclePartType.Engine => 200,
                    VehiclePartType.Tire => 35,
                    VehiclePartType.WheelRim => 30,
                    VehiclePartType.Radio => 42,
                    VehiclePartType.SteeringWheel => 25,
                    VehiclePartType.SideMirror => 20,
                    VehiclePartType.Hubcap => 12,
                    VehiclePartType.DoorLeft => 45,
                    VehiclePartType.DoorRight => 45,
                    _ => 22
                };
            }

            if (go.TryGetComponent<GrabbableProp>(out var gp))
            {
                label = gp.DisplayName;
                return 18;
            }

            return 0;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.25f, 0.92f, 0.45f, 0.45f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(sellBoxCenter, sellBoxSize);
        }
    }
}
