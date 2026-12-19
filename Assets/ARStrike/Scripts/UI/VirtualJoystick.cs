using UnityEngine;
using UnityEngine.EventSystems;

namespace ARStrike.UI
{
    public sealed class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [SerializeField, Range(0.1f, 1f)] private float deadZone = 0.12f;

        private RectTransform rectTransform;
        private RectTransform knob;
        private int activePointerId = int.MinValue;

        public Vector2 Value { get; private set; }

        private void Awake()
        {
            rectTransform = transform as RectTransform;
        }

        public void SetKnob(RectTransform knobTransform)
        {
            knob = knobTransform;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (activePointerId != int.MinValue)
                return;

            activePointerId = eventData.pointerId;
            UpdateValue(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId == activePointerId)
                UpdateValue(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointerId)
                return;

            activePointerId = int.MinValue;
            Value = Vector2.zero;
            if (knob != null)
                knob.anchoredPosition = Vector2.zero;
        }

        private void OnDisable()
        {
            ResetInputState();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
                ResetInputState();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
                ResetInputState();
        }

        private void ResetInputState()
        {
            activePointerId = int.MinValue;
            Value = Vector2.zero;
            if (knob != null)
                knob.anchoredPosition = Vector2.zero;
        }

        private void UpdateValue(PointerEventData eventData)
        {
            if (rectTransform == null)
                rectTransform = transform as RectTransform;

            Vector2 localPoint;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    rectTransform, eventData.position, eventData.pressEventCamera, out localPoint))
                return;

            float radius = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * 0.5f;
            Vector2 raw = radius > 0f ? localPoint / radius : Vector2.zero;
            Value = Vector2.ClampMagnitude(raw, 1f);

            if (Value.magnitude < deadZone)
                Value = Vector2.zero;

            if (knob != null)
                knob.anchoredPosition = Value * radius * 0.58f;
        }
    }
}
