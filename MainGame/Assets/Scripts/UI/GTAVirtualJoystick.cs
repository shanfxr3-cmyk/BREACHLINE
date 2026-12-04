using UnityEngine;
using UnityEngine.EventSystems;

namespace GTA.Mobile
{
    /// <summary>
    /// Semi-transparent GTA-style left thumbstick supporting smooth multi-touch drag and deadzone.
    /// </summary>
    public class GTAVirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [SerializeField] private RectTransform background;
        [SerializeField] private RectTransform handle;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private float handleRange = 72f;
        [SerializeField] private float deadzone = 0.12f;
        [SerializeField] private float idleAlpha = 0.58f;
        [SerializeField] private float activeAlpha = 0.95f;

        private int _activePointerId = -1;
        private Vector2 _input;

        private void Awake()
        {
            if (background == null) background = GetComponent<RectTransform>();
            if (canvasGroup != null) canvasGroup.alpha = idleAlpha;
        }

        private void OnDisable()
        {
            _activePointerId = -1;
            _input = Vector2.zero;
            if (handle != null) handle.anchoredPosition = Vector2.zero;
            if (canvasGroup != null) canvasGroup.alpha = idleAlpha;
            GTAInputManager.Instance?.SetJoystickMove(Vector2.zero);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_activePointerId != -1) return;
            _activePointerId = eventData.pointerId;
            if (canvasGroup != null) canvasGroup.alpha = activeAlpha;
            UpdateStick(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId) return;
            UpdateStick(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId) return;
            _activePointerId = -1;
            _input = Vector2.zero;
            if (handle != null) handle.anchoredPosition = Vector2.zero;
            if (canvasGroup != null) canvasGroup.alpha = idleAlpha;
            GTAInputManager.Instance?.SetJoystickMove(Vector2.zero);
        }

        private void UpdateStick(PointerEventData eventData)
        {
            if (background == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(background, eventData.position, eventData.pressEventCamera, out Vector2 localPoint))
            {
                Vector2 normalized = localPoint / handleRange;
                if (normalized.magnitude > 1f)
                    normalized.Normalize();

                _input = normalized.magnitude < deadzone ? Vector2.zero : normalized;
                if (handle != null)
                    handle.anchoredPosition = normalized * handleRange;

                GTAInputManager.Instance?.SetJoystickMove(_input);
            }
        }
    }
}
