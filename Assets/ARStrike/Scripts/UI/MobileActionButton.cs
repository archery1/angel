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
        private int activePointerId = int.MinValue;

        public void Configure(ARStrikeMobileHud ownerHud, MobileAction buttonAction)
        {
            hud = ownerHud;
            action = buttonAction;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (activePointerId != int.MinValue)
                return;

            activePointerId = eventData.pointerId;
            isPressed = true;
            if (hud != null)
                hud.HandleAction(action, true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId == activePointerId)
                Release();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (eventData.pointerId == activePointerId)
                Release();
        }

        private void OnDisable()
        {
            Release();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
                Release();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
                Release();
        }

        private void Release()
        {
            if (!isPressed)
                return;

            isPressed = false;
            activePointerId = int.MinValue;
            if (hud != null)
                hud.HandleAction(action, false);
        }
    }
}
