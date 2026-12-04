using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GTA.Mobile
{
    /// <summary>
    /// Responsive multi-touch GTA action button supporting press, hold (without thumb-drift cancel),
    /// toggle state, and visual highlight feedback.
    /// </summary>
    public class GTATouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public enum ButtonAction { Jump, Sprint, Aim, Fire }

        [SerializeField] private ButtonAction action;
        [SerializeField] private bool toggleMode = false;
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Color normalColor = new Color(0.10f, 0.12f, 0.16f, 0.60f);
        [SerializeField] private Color activeColor = new Color(0.95f, 0.68f, 0.18f, 0.88f);
        [SerializeField] private float pressedScale = 0.90f;

        private int _activePointerId = -1;
        private bool _isPressed;
        private bool _isToggled;
        private Vector3 _baseScale = Vector3.one;

        private void Awake()
        {
            _baseScale = transform.localScale;
            if (backgroundImage == null) backgroundImage = GetComponent<Image>();
            RefreshVisual();
        }

        private void OnDisable()
        {
            _activePointerId = -1;
            _isPressed = false;
            _isToggled = false;
            ApplyInput(false);
            RefreshVisual();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_activePointerId != -1 && _activePointerId != eventData.pointerId) return;
            _activePointerId = eventData.pointerId;
            _isPressed = true;
            if (toggleMode)
                _isToggled = !_isToggled;

            ApplyInput(true);
            RefreshVisual();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId) return;
            _activePointerId = -1;
            _isPressed = false;
            if (!toggleMode)
                ApplyInput(false);
            RefreshVisual();
        }

        private void ApplyInput(bool down)
        {
            var input = GTAInputManager.Instance;
            if (input == null) return;

            switch (action)
            {
                case ButtonAction.Jump:
                    if (down) input.TriggerJump();
                    break;
                case ButtonAction.Sprint:
                    input.SetSprint(toggleMode ? _isToggled : down);
                    break;
                case ButtonAction.Aim:
                    input.SetAim(toggleMode ? _isToggled : down);
                    break;
                case ButtonAction.Fire:
                    input.SetFire(down);
                    break;
            }
        }

        private void RefreshVisual()
        {
            bool highlighted = toggleMode ? _isToggled : _isPressed;
            transform.localScale = _isPressed ? _baseScale * pressedScale : _baseScale;
            if (backgroundImage != null)
                backgroundImage.color = highlighted ? activeColor : normalColor;
        }
    }
}
