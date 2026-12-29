using UnityEngine;

namespace RoadTrip.Core
{
    /// <summary>
    /// Marks a loose item or vehicle part as sellable at a gas station's scrap/parts counter.
    /// </summary>
    public sealed class SalvageableItem : MonoBehaviour
    {
        [SerializeField] private string itemName = "Scrap Item";
        [SerializeField, Min(1)] private int baseSellValueDm = 20;
        [SerializeField] private string category = "Salvage";

        public string ItemName => itemName;
        public int SellValueDm => Mathf.Max(1, baseSellValueDm);
        public string Category => category;

        public void Configure(string displayName, int valueDm, string itemCategory = "Salvage")
        {
            itemName = displayName;
            baseSellValueDm = Mathf.Max(1, valueDm);
            category = string.IsNullOrEmpty(itemCategory) ? "Salvage" : itemCategory;
        }
    }
}
