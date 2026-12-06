using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace TacticalFPS
{
    /// <summary>
    /// Builds NavMeshData for the modular CQB map at startup without requiring external AI Navigation packages.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public class RuntimeNavMeshBuilder : MonoBehaviour
    {
        [SerializeField] private Vector3 boundsCenter = Vector3.zero;
        [SerializeField] private Vector3 boundsSize = new Vector3(180f, 60f, 180f);
        [SerializeField] private LayerMask includedLayers = ~0;
        [SerializeField] private float voxelSize = 0.35f;

        private NavMeshData _navMeshData;
        private NavMeshDataInstance _instance;
        private readonly List<NavMeshBuildSource> _sources = new List<NavMeshBuildSource>(256);
        private readonly List<NavMeshBuildMarkup> _markups = new List<NavMeshBuildMarkup>();

        public void ConfigureBounds(Vector3 center, Vector3 size, float customVoxelSize = 0.35f)
        {
            boundsCenter = center;
            boundsSize = size;
            voxelSize = Mathf.Clamp(customVoxelSize, 0.15f, 0.8f);
        }

        private void Awake()
        {
            includedLayers &= ~LayerMask.GetMask("Player", "Weapon", "Ignore Raycast", "UI");
            BuildNow();
        }

        private void OnDestroy()
        {
            if (_instance.valid)
                _instance.Remove();
        }

        public void BuildNow()
        {
            if (_instance.valid)
                _instance.Remove();

            _sources.Clear();
            NavMeshBuilder.CollectSources(
                transform,
                includedLayers,
                NavMeshCollectGeometry.PhysicsColliders,
                0,
                _markups,
                _sources);

            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.38f;
            settings.agentHeight = 1.8f;
            settings.agentSlope = 46f;
            settings.agentClimb = 0.45f;
            if (voxelSize > 0.05f)
            {
                settings.overrideVoxelSize = true;
                settings.voxelSize = voxelSize;
                settings.overrideTileSize = true;
                settings.tileSize = 128;
            }

            var bounds = new Bounds(boundsCenter, boundsSize);
            _navMeshData = NavMeshBuilder.BuildNavMeshData(settings, _sources, bounds, transform.position, transform.rotation);
            if (_navMeshData != null)
            {
                _instance = NavMesh.AddNavMeshData(_navMeshData);
                SnapUnboundAgents();
            }
        }

        private static void SnapUnboundAgents()
        {
            var agents = FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None);
            for (int i = 0; i < agents.Length; i++)
            {
                NavMeshAgent agent = agents[i];
                if (agent == null || !agent.enabled || agent.isOnNavMesh) continue;
                if (NavMesh.SamplePosition(agent.transform.position, out NavMeshHit hit, 8f, NavMesh.AllAreas))
                {
                    agent.Warp(hit.position);
                }
            }
        }
    }
}
