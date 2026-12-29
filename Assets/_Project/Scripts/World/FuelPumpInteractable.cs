using RoadTrip.Core;
using RoadTrip.Vehicle;
using UnityEngine;

namespace RoadTrip.World
{
    /// <summary>
    /// Interactive Eastern Bloc gas station fuel pump.
    /// Click [LMB] while holding a FluidContainer to refill it, or empty-handed to refuel
    /// the nearest vehicle within 7.5 meters. Deducts DM from PlayerEconomy.
    /// </summary>
    public sealed class FuelPumpInteractable : MonoBehaviour, IWorldInteractable
    {
        [SerializeField] private string pumpLabel = "Benzin 92 (Gasoline)";
        [SerializeField] private FluidType fluidType = FluidType.Gasoline;
        [SerializeField, Min(1)] private int pricePerLiterDm = 2;
        [SerializeField, Min(1f)] private float dispenseLitersPerClick = 5f;
        [SerializeField, Min(2f)] private float vehicleSearchRadius = 7.5f;

        public void Configure(string label, FluidType type, int pricePerLiter, float litersPerClick = 5f)
        {
            pumpLabel = label;
            fluidType = type;
            pricePerLiterDm = Mathf.Max(1, pricePerLiter);
            dispenseLitersPerClick = Mathf.Max(1f, litersPerClick);
        }

        public string GetHoverPrompt(GameObject heldObject)
        {
            int cost = Mathf.RoundToInt(dispenseLitersPerClick * pricePerLiterDm);
            if (heldObject != null && heldObject.GetComponent<FluidContainer>() != null)
            {
                return $"[LMB] Refill {heldObject.name} (+{dispenseLitersPerClick:0}L {fluidType} · {cost} DM)";
            }

            ModularVehicle nearest = FindNearestVehicle();
            if (nearest != null)
            {
                return $"[LMB] Pump +{dispenseLitersPerClick:0}L {fluidType} -> {nearest.DisplayName} ({cost} DM)";
            }

            return $"[LMB] {pumpLabel} ({pricePerLiterDm} DM/L) — Bring car or jerrycan closer";
        }

        public string GetSpecsSummary()
        {
            return $"{pumpLabel} | {pricePerLiterDm} DM / L | Dispenses {dispenseLitersPerClick:0} L";
        }

        public void Interact(GameObject interactor, GameObject heldObject)
        {
            PlayerEconomy eco = PlayerEconomy.EnsureExists();
            FluidContainer targetTank = null;
            string targetName = "Container";

            if (heldObject != null && heldObject.TryGetComponent<FluidContainer>(out var heldCan))
            {
                targetTank = heldCan;
                targetName = heldCan.DisplayName;
            }
            else
            {
                ModularVehicle nearest = FindNearestVehicle();
                if (nearest != null && nearest.FuelSystem != null && nearest.FuelSystem.FuelTank != null)
                {
                    targetTank = nearest.FuelSystem.FuelTank;
                    targetName = nearest.DisplayName;
                }
            }

            if (targetTank == null)
            {
                eco.PushNotification($"Park a car within {vehicleSearchRadius:0}m or hold a jerrycan", positive: false);
                return;
            }

            float space = targetTank.RemainingCapacityLiters;
            if (space <= 0.05f)
            {
                eco.PushNotification($"{targetName} tank is already full", positive: false);
                return;
            }

            float toPump = Mathf.Min(dispenseLitersPerClick, space);
            int cost = Mathf.Max(1, Mathf.CeilToInt(toPump * pricePerLiterDm));
            if (!eco.TrySpend(cost, $"Pumped {toPump:0.0}L {fluidType}"))
            {
                return;
            }

            targetTank.AddFluid(fluidType, toPump);
        }

        private ModularVehicle FindNearestVehicle()
        {
            ModularVehicle best = null;
            float bestDistSq = vehicleSearchRadius * vehicleSearchRadius;
            var all = ModularVehicle.AllVehicles;
            for (int i = 0; i < all.Count; i++)
            {
                ModularVehicle v = all[i];
                if (v == null) continue;
                float dSq = (v.transform.position - transform.position).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = v;
                }
            }
            return best;
        }
    }
}
