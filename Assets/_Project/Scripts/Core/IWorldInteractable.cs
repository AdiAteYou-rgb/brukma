using UnityEngine;

namespace RoadTrip.Core
{
    /// <summary>
    /// Interface for world objects (gas station fuel pumps, sell counter bins, etc.)
    /// that the player can look at and interact with via [LMB] in ObjectGrabController.
    /// </summary>
    public interface IWorldInteractable
    {
        string GetHoverPrompt(GameObject heldObject);
        string GetSpecsSummary();
        void Interact(GameObject interactor, GameObject heldObject);
    }
}
