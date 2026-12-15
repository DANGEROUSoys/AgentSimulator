using System;
using System.Collections.Generic;
using Unity.Barracuda;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using UnityEngine;

namespace AgentSimulator.Simulation
{
    using AgentSimulator.AgentCore;

    [Serializable]
    public class ModelProfile
    {
        public string DisplayName;
        public string BehaviorName = "Turtle";
        public NNModel ModelAsset;
        public ControlMode ControlMode = ControlMode.Continuous;
        public bool UseHeuristic;
        [TextArea] public string Description;

        public bool IsInferenceReady => !UseHeuristic && ModelAsset != null;
    }

    public class ModelSwitcher : MonoBehaviour
    {
        [SerializeField] private AutonomousAgent _agent;
        [SerializeField] private List<ModelProfile> _profiles = new List<ModelProfile>();
        [SerializeField] private int _defaultProfileIndex = 0;

        private BehaviorParameters _behaviorParameters;
        private int _activeProfileIndex = -1;

        public IReadOnlyList<ModelProfile> Profiles => _profiles;
        public int ActiveProfileIndex => _activeProfileIndex;
        public ModelProfile ActiveProfile =>
            _activeProfileIndex >= 0 && _activeProfileIndex < _profiles.Count
                ? _profiles[_activeProfileIndex]
                : null;

        public event Action<ModelProfile> OnModelChanged;

        private void Awake()
        {
            if (_agent != null)
            {
                _behaviorParameters = _agent.GetComponent<BehaviorParameters>();
            }
        }

        private void Start()
        {
            if (_profiles.Count > 0)
            {
                int index = Mathf.Clamp(_defaultProfileIndex, 0, _profiles.Count - 1);
                SelectProfile(index);
            }
        }

        public void SetProfiles(List<ModelProfile> profiles, int defaultIndex = 0)
        {
            _profiles = profiles ?? new List<ModelProfile>();
            _defaultProfileIndex = defaultIndex;
        }

        public void SelectProfile(int index)
        {
            if (_agent == null || _profiles == null || index < 0 || index >= _profiles.Count)
            {
                return;
            }

            if (_behaviorParameters == null)
            {
                _behaviorParameters = _agent.GetComponent<BehaviorParameters>();
            }

            if (_behaviorParameters == null)
            {
                return;
            }

            ModelProfile profile = _profiles[index];
            _activeProfileIndex = index;

            bool wasActive = _agent.gameObject.activeSelf;
            if (wasActive)
            {
                _agent.gameObject.SetActive(false);
            }

            _behaviorParameters.BehaviorName = string.IsNullOrWhiteSpace(profile.BehaviorName)
                ? "Turtle"
                : profile.BehaviorName;
            _behaviorParameters.BrainParameters.VectorObservationSize = 7;
            _behaviorParameters.BrainParameters.NumStackedVectorObservations = _agent.ObservationStacks;
            _behaviorParameters.BrainParameters.ActionSpec = profile.ControlMode == ControlMode.Discrete
                ? ActionSpec.MakeDiscrete(4)
                : ActionSpec.MakeContinuous(2);

            bool fallbackHeuristic = profile.UseHeuristic || profile.ModelAsset == null;
            _behaviorParameters.Model = fallbackHeuristic ? null : profile.ModelAsset;
            _behaviorParameters.BehaviorType = fallbackHeuristic
                ? BehaviorType.HeuristicOnly
                : BehaviorType.InferenceOnly;

            _agent.ConfigureControlMode(profile.ControlMode);
            _agent.gameObject.SetActive(true);

            OnModelChanged?.Invoke(profile);
        }
    }
}
