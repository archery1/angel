using UnityEngine;
using UnityEngine.EventSystems;

namespace ARStrike.UI
{
    public sealed class MobileActionButton : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private ARStrikeMobileHud hud;
        private MobileAction action;
        private bool isPressed;

        public void Configure(ARStrikeMobileHud ownerHud, MobileAction buttonAction)
        {
            hud = ownerHud;
            action = buttonAction;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (isPressed)
                return;

            isPressed = true;
            if (hud != null)
                hud.HandleAction(action, true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            Release();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            Release();
        }

        private void OnDisable()
        {
            Release();
        }

        private void Release()
        {
            if (!isPressed)
                return;

            isPressed = false;
            if (hud != null)
                hud.HandleAction(action, false);
        }
    }
}
