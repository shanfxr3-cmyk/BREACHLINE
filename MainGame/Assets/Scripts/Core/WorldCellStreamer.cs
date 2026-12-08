using System;
using System.Collections.Generic;
using UnityEngine;

namespace TacticalFPS
{
    /// <summary>
    /// Streams open-world scenery sectors in and out based on camera position and view frustum direction,
    /// keeping only nearby and in-sight Book of the Dead / Flooded Grounds cells active on mobile GPUs.
    /// Runs after RuntimeNavMeshBuilder (-60) and AI placement (0) so physics/navigation stay intact.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class WorldCellStreamer : MonoBehaviour
    {
        [Serializable]
        public struct SectorCell
        {
            public string id;
            public Vector3 center;
            public float radius;
            public GameObject root;
            public bool isBackdrop;
        }

        [Header("Distance & View Cone Streaming")]
        [SerializeField] private float alwaysActiveRadius = 52f;
        [SerializeField] private float maxViewDistance = 155f;
        [SerializeField] private float backdropMaxDistance = 285f;
        [SerializeField] private float viewConeCosMin = -0.22f;
        [SerializeField] private float updateInterval = 0.14f;
        [SerializeField] private int maxTogglesPerUpdate = 10;

        [SerializeField] private List<SectorCell> sectors = new List<SectorCell>(64);

        private Transform _viewer;
        private Camera _viewerCamera;
        private float _nextUpdateTime;
        private int _scanCursor;
        private Vector3 _lastViewerPos;
        private Vector3 _lastViewerFwd;

        public void SetSectors(List<SectorCell> entries)
        {
            sectors = entries ?? new List<SectorCell>();
        }

        private void Start()
        {
            ResolveViewer();
            ApplyTierDistances();
            EvaluateAllImmediate();
            _nextUpdateTime = Time.unscaledTime + updateInterval;
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextUpdateTime) return;
            _nextUpdateTime = Time.unscaledTime + updateInterval;

            ResolveViewer();
            if (_viewer == null || sectors == null || sectors.Count == 0) return;

            Vector3 viewerPos = _viewer.position;
            Vector3 fwd = GetHorizontalForward(_viewer);

            // If viewer snapped far (spawn/teleport), do an immediate pass.
            if ((viewerPos - _lastViewerPos).sqrMagnitude > 400f)
            {
                EvaluateAllImmediate();
                return;
            }

            // Skip work if camera barely moved or turned.
            if ((viewerPos - _lastViewerPos).sqrMagnitude < 0.8f && Vector3.Dot(fwd, _lastViewerFwd) > 0.985f)
                return;

            _lastViewerPos = viewerPos;
            _lastViewerFwd = fwd;

            int count = sectors.Count;
            int toggled = 0;
            for (int step = 0; step < count; step++)
            {
                int idx = (_scanCursor + step) % count;
                SectorCell cell = sectors[idx];
                if (cell.root == null) continue;

                bool shouldBeActive = ShouldCellBeActive(in cell, viewerPos, fwd);
                if (cell.root.activeSelf != shouldBeActive)
                {
                    cell.root.SetActive(shouldBeActive);
                    toggled++;
                    if (toggled >= maxTogglesPerUpdate)
                    {
                        _scanCursor = (idx + 1) % count;
                        return;
                    }
                }
            }
        }

        private void EvaluateAllImmediate()
        {
            ResolveViewer();
            if (_viewer == null || sectors == null) return;

            Vector3 viewerPos = _viewer.position;
            Vector3 fwd = GetHorizontalForward(_viewer);
            _lastViewerPos = viewerPos;
            _lastViewerFwd = fwd;

            for (int i = 0; i < sectors.Count; i++)
            {
                SectorCell cell = sectors[i];
                if (cell.root == null) continue;
                bool active = ShouldCellBeActive(in cell, viewerPos, fwd);
                if (cell.root.activeSelf != active)
                    cell.root.SetActive(active);
            }
        }

        private bool ShouldCellBeActive(in SectorCell cell, Vector3 viewerPos, Vector3 camFwdXZ)
        {
            Vector3 delta = cell.center - viewerPos;
            delta.y = 0f;
            float distSq = delta.sqrMagnitude;
            float nearLimit = alwaysActiveRadius + cell.radius;
            if (distSq <= nearLimit * nearLimit)
                return true;

            float maxDist = (cell.isBackdrop ? backdropMaxDistance : maxViewDistance) + cell.radius;
            if (distSq > maxDist * maxDist)
                return false;

            float dist = Mathf.Sqrt(distSq);
            if (dist < 0.001f) return true;

            Vector3 dirXZ = delta / dist;
            float dot = Vector3.Dot(camFwdXZ, dirXZ);

            // Allow wide sectors near the edge of the frustum to stay active via angular radius margin.
            float angularMargin = Mathf.Clamp01(cell.radius / Mathf.Max(dist, 1f));
            return dot >= (viewConeCosMin - angularMargin);
        }

        private void ResolveViewer()
        {
            if (_viewerCamera != null && _viewerCamera.isActiveAndEnabled)
            {
                _viewer = _viewerCamera.transform;
                return;
            }

            _viewerCamera = Camera.main;
            if (_viewerCamera == null)
            {
                var cams = FindObjectsByType<Camera>(FindObjectsSortMode.None);
                for (int i = 0; i < cams.Length; i++)
                {
                    if (cams[i] != null && cams[i].isActiveAndEnabled)
                    {
                        _viewerCamera = cams[i];
                        break;
                    }
                }
            }

            if (_viewerCamera != null)
                _viewer = _viewerCamera.transform;
        }

        private void ApplyTierDistances()
        {
            int q = QualitySettings.GetQualityLevel();
            // Align with DeviceTier / Unity quality levels: 0=Low, 1=Med, 2+=High
            if (q <= 0)
            {
                alwaysActiveRadius = 22f;
                maxViewDistance = 76f;
                backdropMaxDistance = 135f;
                maxTogglesPerUpdate = 2;
                updateInterval = 0.16f;
            }
            else if (q == 1)
            {
                alwaysActiveRadius = 52f;
                maxViewDistance = 155f;
                backdropMaxDistance = 285f;
                maxTogglesPerUpdate = 5;
            }
            else
            {
                alwaysActiveRadius = 64f;
                maxViewDistance = 210f;
                backdropMaxDistance = 320f;
                maxTogglesPerUpdate = 8;
            }
        }

        private static Vector3 GetHorizontalForward(Transform t)
        {
            Vector3 f = t.forward;
            f.y = 0f;
            if (f.sqrMagnitude < 0.0001f)
                return Vector3.forward;
            return f.normalized;
        }
    }
}
