using ARStrike.Player;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ARStrike.UI
{
    public sealed class VirtualLookPad : MonoBehaviour, IDragHandler
    {
        private FirstPersonPlayerController player;

        public void Configure(FirstPersonPlayerController controller)
        {
            player = controller;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (player != null)
                player.AddTouchLookInput(eventData.delta);
        }
    }
}
