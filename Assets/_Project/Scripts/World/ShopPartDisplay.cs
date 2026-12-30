using RoadTrip.Core;
using UnityEngine;

namespace RoadTrip.World
{
    /// <summary>
    /// Interactive store display shelf item inside a Gas Station parts shop.
    /// Click [LMB] to buy a brand-new part using PlayerEconomy DM; spawns an unparented
    /// persistent physics instance onto the pickup counter (never deleted on chunk unload).
    /// </summary>
    public sealed class ShopPartDisplay : MonoBehaviour, IWorldInteractable
    {
        [SerializeField] private string itemName = "Car Part";
        [SerializeField] private string specsSummary = "New replacement part";
        [SerializeField, Min(1)] private int priceDm = 50;
        [SerializeField, Min(0)] private int stockRemaining = 3;
        [SerializeField] private GameObject itemPrefab;
        [SerializeField] private Vector3 spawnLocalOffset = new Vector3(0f, 0.25f, 0.55f);
        [SerializeField] private GameObject previewVisual;

        public string ItemName => itemName;
        public int PriceDm => priceDm;
        public int StockRemaining => stockRemaining;

        public void Configure(
            string name,
            string specs,
            int price,
            GameObject prefab,
            Vector3 spawnOffset,
            int stock = 3,
            GameObject preview = null)
        {
            itemName = name;
            specsSummary = specs;
            priceDm = Mathf.Max(1, price);
            stockRemaining = Mathf.Max(0, stock);
            itemPrefab = prefab;
            spawnLocalOffset = spawnOffset;
            previewVisual = preview;
        }

        public string GetHoverPrompt(GameObject heldObject)
        {
            if (stockRemaining <= 0)
            {
                return $"{itemName} — SOLD OUT";
            }
            return $"[LMB] Buy {itemName} ({priceDm} DM) [Stock: {stockRemaining}]";
        }

        public string GetSpecsSummary()
        {
            return string.IsNullOrEmpty(specsSummary)
                ? $"New car part · {priceDm} DM"
                : $"{specsSummary} · {priceDm} DM";
        }

        public void Interact(GameObject interactor, GameObject heldObject)
        {
            PlayerEconomy eco = PlayerEconomy.EnsureExists();
            if (itemPrefab == null || stockRemaining <= 0)
            {
                eco.PushNotification($"{itemName} is out of stock", positive: false);
                return;
            }

            if (!eco.TrySpend(priceDm, $"Bought {itemName}"))
            {
                return;
            }

            Vector3 spawnPos;
            if (spawnLocalOffset.sqrMagnitude > 0.0001f)
            {
                spawnPos = transform.TransformPoint(spawnLocalOffset);
            }
            else if (interactor != null)
            {
                spawnPos = interactor.transform.position + interactor.transform.forward * 1.15f + Vector3.up * 0.95f;
            }
            else
            {
                spawnPos = transform.position + Vector3.up * 0.4f;
            }

            GameObject spawned = Instantiate(itemPrefab, spawnPos, Quaternion.identity, null);
            spawned.name = itemPrefab.name;
            if (spawned.TryGetComponent<Rigidbody>(out var rb))
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.WakeUp();
            }

            stockRemaining--;
            if (stockRemaining <= 0 && previewVisual != null)
            {
                previewVisual.SetActive(false);
            }
        }
    }
}
