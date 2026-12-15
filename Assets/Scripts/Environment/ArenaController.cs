using UnityEngine;

namespace AgentSimulator.Environment
{
    using AgentSimulator.AgentCore;

    public enum ArenaPreset
    {
        Empty = 0,
        StaticObstacles = 1,
        DynamicObstacles = 2
    }

    public class ArenaController : MonoBehaviour
    {
        [Header("Arena References")]
        [SerializeField] private AutonomousAgent _agent;
        [SerializeField] private Transform _goal;
        [SerializeField] private GameObject _staticObstaclesRoot;
        [SerializeField] private GameObject _dynamicObstaclesRoot;

        [Header("Spawn Configuration")]
        [SerializeField] private ArenaPreset _currentPreset = ArenaPreset.StaticObstacles;
        [SerializeField] private float _spawnHalfSize = 4.3f;
        [SerializeField] private float _minDistanceFromAgent = 1.8f;
        [SerializeField] private float _goalCollisionCheckRadius = 0.45f;
        [SerializeField] private LayerMask _obstacleMask = (1 << 3) | (1 << 7);
        [SerializeField] private int _maxSpawnAttempts = 40;

        private DynamicObstacle[] _dynamicObstacles;

        public ArenaPreset CurrentPreset => _currentPreset;
        public AutonomousAgent Agent => _agent;

        private void Awake()
        {
            CacheDynamicObstacles();
            ApplyPreset(_currentPreset);
        }

        public void SetPreset(ArenaPreset preset, bool restartEpisode = true)
        {
            _currentPreset = preset;
            ApplyPreset(preset);

            if (restartEpisode && Application.isPlaying && _agent != null && _agent.gameObject.activeInHierarchy)
            {
                _agent.RestartClean();
            }
        }

        public void ResetArenaForEpisode(Transform agentTransform, Transform goalTransform)
        {
            if (agentTransform != null)
            {
                agentTransform.localRotation = Quaternion.identity;
                agentTransform.localPosition = new Vector3(0f, 0.15f, 0f);
            }

            if (_currentPreset == ArenaPreset.DynamicObstacles)
            {
                ResetDynamicObstacles();
            }

            if (goalTransform == null)
            {
                return;
            }

            Vector3 agentLocalPos = agentTransform != null ? agentTransform.localPosition : new Vector3(0f, 0.15f, 0f);
            Vector3 goalLocalPos = FindValidGoalLocalPosition(agentLocalPos);
            goalTransform.localPosition = goalLocalPos;
        }

        private void ApplyPreset(ArenaPreset preset)
        {
            if (_staticObstaclesRoot != null)
            {
                _staticObstaclesRoot.SetActive(preset == ArenaPreset.StaticObstacles || preset == ArenaPreset.DynamicObstacles);
            }

            if (_dynamicObstaclesRoot != null)
            {
                bool enableDynamic = preset == ArenaPreset.DynamicObstacles;
                _dynamicObstaclesRoot.SetActive(enableDynamic);
                if (enableDynamic)
                {
                    ResetDynamicObstacles();
                }
            }
        }

        private void CacheDynamicObstacles()
        {
            _dynamicObstacles = _dynamicObstaclesRoot != null
                ? _dynamicObstaclesRoot.GetComponentsInChildren<DynamicObstacle>(includeInactive: true)
                : new DynamicObstacle[0];
        }

        private void ResetDynamicObstacles()
        {
            if (_dynamicObstacles == null || _dynamicObstacles.Length == 0)
            {
                CacheDynamicObstacles();
            }

            for (int i = 0; i < _dynamicObstacles.Length; i++)
            {
                if (_dynamicObstacles[i] != null)
                {
                    _dynamicObstacles[i].ResetObstacle();
                }
            }
        }

        private Vector3 FindValidGoalLocalPosition(Vector3 agentLocalPos)
        {
            float minSqrDist = _minDistanceFromAgent * _minDistanceFromAgent;

            for (int attempt = 0; attempt < _maxSpawnAttempts; attempt++)
            {
                float x = Random.Range(-_spawnHalfSize, _spawnHalfSize);
                float z = Random.Range(-_spawnHalfSize, _spawnHalfSize);
                Vector3 localCandidate = new Vector3(x, 0.3f, z);

                if ((localCandidate - agentLocalPos).sqrMagnitude < minSqrDist)
                {
                    continue;
                }

                Vector3 worldCandidate = transform.TransformPoint(localCandidate);
                if (Physics.CheckSphere(worldCandidate, _goalCollisionCheckRadius, _obstacleMask))
                {
                    continue;
                }

                return localCandidate;
            }

            return new Vector3(0f, 0.3f, _spawnHalfSize);
        }
    }
}
