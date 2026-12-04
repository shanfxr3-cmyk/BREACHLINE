using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GTA.Mobile
{
    /// <summary>
    /// Responsive GTA touch button supporting press, hold, release, and active-state visual feedback.
    /// </summary>
    public class GTATouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public enum ButtonAction { Jump, Sprint, Aim, Fire }

        [SerializeField] private ButtonAction action;
        [SerializeField] private bool toggleMode = false;
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Color normalColor = new Color(0.10f, 0.12f, 0.16f, 0.60f);
        [SerializeField] private Color activeColor = new Color(0.95f, 0.68f, 0.18f, 0.88f);
        [SerializeField] private float pressedScale = 0.90f;

        private bool _isPressed;
        private bool _isToggled;
        private Vector3 _baseScale = Vector3.one;

        private void Awake()
        {
            _baseScale = transform.localScale;
            if (backgroundImage == null) backgroundImage = GetComponent<Image>();
            RefreshVisual();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _isPressed = true;
            if (toggleMode)
                _isToggled = !_isToggled;

            ApplyInput(true);
            RefreshVisual();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _isPressed = false;
            if (!toggleMode)
                ApplyInput(false);
            RefreshVisual();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_isPressed && !toggleMode)
            {
                _isPressed = false;
                ApplyInput(false);
                RefreshVisual();
            }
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
