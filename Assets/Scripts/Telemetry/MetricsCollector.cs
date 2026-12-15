using System;
using System.Collections.Generic;
using UnityEngine;

namespace AgentSimulator.Telemetry
{
    using AgentSimulator.AgentCore;

    public class MetricsCollector : MonoBehaviour
    {
        [SerializeField] private AutonomousAgent _agent;
        [SerializeField] private int _rollingWindowSize = 20;

        private readonly Queue<EpisodeResult> _recentEpisodes = new Queue<EpisodeResult>();

        public int TotalEpisodes { get; private set; }
        public int WindowCount => _recentEpisodes.Count;
        public float SuccessRatePercent { get; private set; }
        public float AverageReward { get; private set; }
        public float AverageCollisions { get; private set; }
        public float AveragePathEfficiencyPercent { get; private set; }
        public float AverageSteps { get; private set; }
        public EpisodeResult? LastEpisode { get; private set; }

        public event Action OnMetricsUpdated;

        private void OnEnable()
        {
            if (_agent != null)
            {
                _agent.OnEpisodeCompleted += HandleEpisodeCompleted;
            }
        }

        private void OnDisable()
        {
            if (_agent != null)
            {
                _agent.OnEpisodeCompleted -= HandleEpisodeCompleted;
            }
        }

        public void ResetStats()
        {
            _recentEpisodes.Clear();
            TotalEpisodes = 0;
            SuccessRatePercent = 0f;
            AverageReward = 0f;
            AverageCollisions = 0f;
            AveragePathEfficiencyPercent = 0f;
            AverageSteps = 0f;
            LastEpisode = null;
            OnMetricsUpdated?.Invoke();
        }

        private void HandleEpisodeCompleted(EpisodeResult result)
        {
            TotalEpisodes++;
            LastEpisode = result;

            int windowCap = Mathf.Max(1, _rollingWindowSize);
            if (_recentEpisodes.Count >= windowCap)
            {
                _recentEpisodes.Dequeue();
            }
            _recentEpisodes.Enqueue(result);

            RecomputeAggregates();
            OnMetricsUpdated?.Invoke();
        }

        private void RecomputeAggregates()
        {
            int count = _recentEpisodes.Count;
            if (count == 0)
            {
                return;
            }

            int successes = 0;
            float rewardSum = 0f;
            int collisionSum = 0;
            float efficiencySum = 0f;
            int stepSum = 0;

            foreach (EpisodeResult ep in _recentEpisodes)
            {
                if (ep.IsSuccess)
                {
                    successes++;
                }

                rewardSum += ep.TotalReward;
                collisionSum += ep.Collisions;
                efficiencySum += ep.PathEfficiency;
                stepSum += ep.Steps;
            }

            SuccessRatePercent = (successes * 100f) / count;
            AverageReward = rewardSum / count;
            AverageCollisions = (float)collisionSum / count;
            AveragePathEfficiencyPercent = (efficiencySum * 100f) / count;
            AverageSteps = (float)stepSum / count;
        }
    }
}
