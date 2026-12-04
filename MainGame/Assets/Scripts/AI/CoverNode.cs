using System.Collections.Generic;
using UnityEngine;

namespace TacticalFPS
{
    /// <summary>
    /// Tactical cover marker placed beside modular obstacles/corners by the level generator.
    /// Stores protective normal and tracks occupancy so agents spread across distinct cover points.
    /// </summary>
    public class CoverNode : MonoBehaviour
    {
        public static readonly List<CoverNode> All = new List<CoverNode>(64);

        [SerializeField] private Vector3 coverNormal = Vector3.forward;
        [SerializeField] private bool isLowCover = true;

        public GameObject Occupant { get; private set; }
        public Vector3 CoverNormal => transform.TransformDirection(coverNormal).normalized;
        public bool IsLowCover => isLowCover;

        public void Configure(Vector3 localNormal, bool lowCover)
        {
            coverNormal = localNormal.sqrMagnitude > 0.001f ? localNormal.normalized : Vector3.forward;
            isLowCover = lowCover;
        }

        private void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
        }

        private void OnDisable()
        {
            All.Remove(this);
            Occupant = null;
        }

        public bool IsAvailableFor(GameObject requester) => Occupant == null || Occupant == requester;
        public void Reserve(GameObject requester) => Occupant = requester;
        public void Release(GameObject requester)
        {
            if (Occupant == requester) Occupant = null;
        }
    }
}
