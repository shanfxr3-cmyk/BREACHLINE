using UnityEngine;
using UnityEngine.EventSystems;

namespace GTA.Mobile
{
    /// <summary>
    /// Right-screen multi-touch swipe-to-look surface allowing simultaneous movement, camera orbit, and action presses.
    /// </summary>
    public class GTATouchLookZone : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [SerializeField] private float lookMultiplier = 1f;

        private int _activePointerId = -1;
        private Vector2 _lastPos;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_activePointerId != -1) return;
            _activePointerId = eventData.pointerId;
            _lastPos = eventData.position;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId) return;
            Vector2 delta = eventData.position - _lastPos;
            _lastPos = eventData.position;
            GTAInputManager.Instance?.AddTouchLookDelta(delta * lookMultiplier);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId) return;
            _activePointerId = -1;
        }

        private void OnDisable()
        {
            _activePointerId = -1;
        }
    }
}
