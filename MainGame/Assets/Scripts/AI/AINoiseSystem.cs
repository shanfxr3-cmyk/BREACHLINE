using System.Collections.Generic;
using UnityEngine;

namespace TacticalFPS
{
    public interface IHearingListener
    {
        void OnNoiseHeard(Vector3 position, float radius, GameObject source);
    }

    /// <summary>
    /// Lightweight zero-allocation hearing broadcast for gunshots, suppressed shots, and footsteps.
    /// </summary>
    public static class AINoiseSystem
    {
        private static readonly List<IHearingListener> Listeners = new List<IHearingListener>(32);

        public static void Register(IHearingListener listener)
        {
            if (listener != null && !Listeners.Contains(listener))
                Listeners.Add(listener);
        }

        public static void Unregister(IHearingListener listener)
        {
            Listeners.Remove(listener);
        }

        public static void EmitNoise(Vector3 position, float radius, GameObject source)
        {
            float rSq = radius * radius;
            for (int i = Listeners.Count - 1; i >= 0; i--)
            {
                var l = Listeners[i];
                if (l == null)
                {
                    Listeners.RemoveAt(i);
                    continue;
                }
                if (l is MonoBehaviour mb && mb != null)
                {
                    if ((mb.transform.position - position).sqrMagnitude <= rSq)
                        l.OnNoiseHeard(position, radius, source);
                }
            }
        }
    }
}
