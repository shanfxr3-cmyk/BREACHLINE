using UnityEngine;

namespace GTA.Mobile
{
    /// <summary>
    /// Fades and destroys transient hitscan bullet tracers without GC pressure.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class GTATracerFade : MonoBehaviour
    {
        [SerializeField] private float lifetime = 0.065f;
        private float _elapsed;
        private LineRenderer _lr;

        private void Awake()
        {
            _lr = GetComponent<LineRenderer>();
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(1f - (_elapsed / lifetime));
            if (_lr != null)
            {
                _lr.startWidth = 0.018f * t;
                _lr.endWidth = 0.006f * t;
            }
            if (_elapsed >= lifetime)
                Destroy(gameObject);
        }
    }
}
