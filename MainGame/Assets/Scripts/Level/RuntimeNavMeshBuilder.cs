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
        [SerializeField] private Vector3 boundsSize = new Vector3(96f, 20f, 96f);
        [SerializeField] private LayerMask includedLayers = ~0;

        private NavMeshData _navMeshData;
        private NavMeshDataInstance _instance;
        private readonly List<NavMeshBuildSource> _sources = new List<NavMeshBuildSource>(128);
        private readonly List<NavMeshBuildMarkup> _markups = new List<NavMeshBuildMarkup>();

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
            settings.agentSlope = 45f;
            settings.agentClimb = 0.4f;

            var bounds = new Bounds(Vector3.zero, boundsSize);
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
                if (NavMesh.SamplePosition(agent.transform.position, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                {
                    agent.Warp(hit.position);
                }
            }
        }
    }
}
