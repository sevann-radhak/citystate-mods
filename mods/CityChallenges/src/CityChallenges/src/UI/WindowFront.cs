using UnityEngine;
using UnityEngine.EventSystems;

namespace CityChallenges.UI
{
    /// <summary>
    /// Brings a mod window to the front: when it opens, and on each press inside it. All mod windows share one parent,
    /// so a covered window comes to the front with one click on its free part.
    /// </summary>
    internal static class WindowFront
    {
        internal static void Attach(RectTransform root)
        {
            if (root == null) return;
            root.SetAsLastSibling();
            if (root.GetComponent<FrontOnPress>() == null) root.gameObject.AddComponent<FrontOnPress>();
        }
    }

    /// <summary>Moves its object to the front of its siblings when the player presses it.</summary>
    internal sealed class FrontOnPress : MonoBehaviour, IPointerDownHandler
    {
        public void OnPointerDown(PointerEventData eventData)
        {
            transform.SetAsLastSibling();
        }
    }
}
