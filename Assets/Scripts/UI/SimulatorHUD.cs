using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AgentSimulator.UI
{
    using AgentSimulator.AgentCore;
    using AgentSimulator.Environment;
    using AgentSimulator.Simulation;
    using AgentSimulator.Telemetry;

    public class SimulatorHUD : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private AutonomousAgent _agent;
        [SerializeField] private ArenaController _arenaController;
        [SerializeField] private ModelSwitcher _modelSwitcher;
        [SerializeField] private MetricsCollector _metricsCollector;
        [SerializeField] private BenchmarkRunner _benchmarkRunner;

        [Header("Control Panel Widgets")]
        [SerializeField] private TMP_Dropdown _presetDropdown;
        [SerializeField] private TMP_Dropdown _modelDropdown;
        [SerializeField] private Slider _timeScaleSlider;
        [SerializeField] private TMP_Text _timeScaleValueText;
        [SerializeField] private Toggle _trajectoryToggle;
        [SerializeField] private Toggle _raysToggle;
        [SerializeField] private Button _pauseButton;
        [SerializeField] private TMP_Text _pauseButtonText;
        [SerializeField] private Button _resetButton;
        [SerializeField] private Button _resetAllButton;
        [SerializeField] private Button _benchmarkButton;
        [SerializeField] private TMP_Text _benchmarkButtonText;
        [SerializeField] private Button _viewChartsButton;
        [SerializeField] private BenchmarkChartWindow _chartWindow;

        [Header("Telemetry Panel Widgets")]
        [SerializeField] private TMP_Text _activeModeText;
        [SerializeField] private TMP_Text _episodeText;
        [SerializeField] private TMP_Text _successRateText;
        [SerializeField] private TMP_Text _avgRewardText;
        [SerializeField] private TMP_Text _avgCollisionsText;
        [SerializeField] private TMP_Text _pathEfficiencyText;
        [SerializeField] private TMP_Text _benchmarkStatusText;

        private bool _isPaused = true;
        private bool _hasStarted;
        private float _userTimeScale = 1f;
        private bool _suppressCallbacks;

        private void OnEnable()
        {
            if (_metricsCollector != null) _metricsCollector.OnMetricsUpdated += RefreshTelemetry;
            if (_modelSwitcher != null) _modelSwitcher.OnModelChanged += HandleModelChanged;
            if (_benchmarkRunner != null)
            {
                _benchmarkRunner.OnBenchmarkProgress += HandleBenchmarkProgress;
                _benchmarkRunner.OnBenchmarkCompleted += HandleBenchmarkCompleted;
            }
        }

        private void OnDisable()
        {
            if (_metricsCollector != null) _metricsCollector.OnMetricsUpdated -= RefreshTelemetry;
            if (_modelSwitcher != null) _modelSwitcher.OnModelChanged -= HandleModelChanged;
            if (_benchmarkRunner != null)
            {
                _benchmarkRunner.OnBenchmarkProgress -= HandleBenchmarkProgress;
                _benchmarkRunner.OnBenchmarkCompleted -= HandleBenchmarkCompleted;
            }
        }

        private void Start()
        {
            PopulateDropdowns();
            BindListeners();
            SyncInitialState();
            RefreshTelemetry();
        }

        private void Update()
        {
            if (_agent != null && _episodeText != null)
            {
                _episodeText.text = $"Episode: {_agent.CurrentEpisode}  (Step: {_agent.StepCount})";
            }
        }

        private void PopulateDropdowns()
        {
            _suppressCallbacks = true;

            if (_presetDropdown != null)
            {
                _presetDropdown.ClearOptions();
                _presetDropdown.AddOptions(new List<string>
                {
                    "Empty Arena",
                    "Static Obstacles",
                    "Dynamic Obstacles"
                });

                int presetIdx = _arenaController != null ? (int)_arenaController.CurrentPreset : 1;
                _presetDropdown.SetValueWithoutNotify(presetIdx);
                _presetDropdown.RefreshShownValue();
            }

            if (_modelDropdown != null && _modelSwitcher != null)
            {
                _modelDropdown.ClearOptions();
                var options = new List<string>();
                foreach (ModelProfile profile in _modelSwitcher.Profiles)
                {
                    string suffix = profile.UseHeuristic
                        ? ""
                        : (profile.ModelAsset != null ? "" : " [no .onnx]");
                    options.Add(profile.DisplayName + suffix);
                }
                _modelDropdown.AddOptions(options);

                if (_modelSwitcher.ActiveProfileIndex >= 0)
                {
                    _modelDropdown.SetValueWithoutNotify(_modelSwitcher.ActiveProfileIndex);
                    _modelDropdown.RefreshShownValue();
                }
            }

            _suppressCallbacks = false;
        }

        private void BindListeners()
        {
            if (_presetDropdown != null) _presetDropdown.onValueChanged.AddListener(OnPresetChanged);
            if (_modelDropdown != null) _modelDropdown.onValueChanged.AddListener(OnModelSelected);
            if (_timeScaleSlider != null) _timeScaleSlider.onValueChanged.AddListener(OnTimeScaleChanged);
            if (_trajectoryToggle != null) _trajectoryToggle.onValueChanged.AddListener(OnVisualToggleChanged);
            if (_raysToggle != null) _raysToggle.onValueChanged.AddListener(OnVisualToggleChanged);
            if (_pauseButton != null) _pauseButton.onClick.AddListener(OnPauseClicked);
            if (_resetButton != null) _resetButton.onClick.AddListener(OnResetClicked);
            if (_resetAllButton != null) _resetAllButton.onClick.AddListener(OnResetAllClicked);
            if (_benchmarkButton != null) _benchmarkButton.onClick.AddListener(OnBenchmarkClicked);
            if (_viewChartsButton != null) _viewChartsButton.onClick.AddListener(OnViewChartsClicked);
        }

        private void SyncInitialState()
        {
            _userTimeScale = 1f;
            _isPaused = true;
            _hasStarted = false;
            Time.timeScale = 0f;

            if (_pauseButtonText != null)
            {
                _pauseButtonText.text = "Start";
            }

            if (_timeScaleSlider != null)
            {
                _timeScaleSlider.minValue = 0.5f;
                _timeScaleSlider.maxValue = 5.0f;
                _timeScaleSlider.SetValueWithoutNotify(_userTimeScale);
            }
            UpdateTimeScaleLabel(_userTimeScale);

            bool showTrail = _trajectoryToggle != null && _trajectoryToggle.isOn;
            bool showRays = _raysToggle != null && _raysToggle.isOn;
            _agent?.SetVisualDiagnostics(showTrail, showRays);

            if (_benchmarkStatusText != null)
            {
                _benchmarkStatusText.text = "Ready: Press Start or Run Benchmark";
            }

            if (_viewChartsButton != null)
            {
                _viewChartsButton.interactable = false;
            }

            if (_chartWindow != null)
            {
                _chartWindow.Hide();
            }
        }

        private void OnPresetChanged(int index)
        {
            if (_suppressCallbacks || _arenaController == null)
            {
                return;
            }

            _arenaController.SetPreset((ArenaPreset)index, restartEpisode: true);
            _metricsCollector?.ResetStats();
        }

        private void OnModelSelected(int index)
        {
            if (_suppressCallbacks || _modelSwitcher == null)
            {
                return;
            }

            _modelSwitcher.SelectProfile(index);
            _metricsCollector?.ResetStats();
        }

        private void OnTimeScaleChanged(float value)
        {
            _userTimeScale = value;
            if (!_isPaused && (_benchmarkRunner == null || !_benchmarkRunner.IsRunning))
            {
                Time.timeScale = _userTimeScale;
            }

            UpdateTimeScaleLabel(value);
        }

        private void UpdateTimeScaleLabel(float value)
        {
            if (_timeScaleValueText != null)
            {
                _timeScaleValueText.text = $"Sim Speed: {value:F1}x";
            }
        }

        private void OnVisualToggleChanged(bool _)
        {
            if (_agent == null)
            {
                return;
            }

            bool showTrail = _trajectoryToggle != null && _trajectoryToggle.isOn;
            bool showRays = _raysToggle != null && _raysToggle.isOn;
            _agent.SetVisualDiagnostics(showTrail, showRays);
        }

        private void OnPauseClicked()
        {
            if (_benchmarkRunner != null && _benchmarkRunner.IsRunning)
            {
                return;
            }

            _hasStarted = true;
            _isPaused = !_isPaused;
            Time.timeScale = _isPaused ? 0f : _userTimeScale;
            if (_pauseButtonText != null)
            {
                _pauseButtonText.text = _isPaused ? "Resume" : "Pause";
            }

            if (_benchmarkStatusText != null && !_isPaused)
            {
                _benchmarkStatusText.text = "Simulation running";
            }
        }

        private void OnResetClicked()
        {
            if (_benchmarkRunner != null && _benchmarkRunner.IsRunning)
            {
                _benchmarkRunner.CancelBenchmark();
                _isPaused = true;
                _hasStarted = false;
                Time.timeScale = 0f;
                if (_pauseButtonText != null) _pauseButtonText.text = "Start";
                UpdateBenchmarkUiIdle("Benchmark: Cancelled");
            }

            if (_agent != null)
            {
                _agent.RestartClean();
            }
        }

        private void OnResetAllClicked()
        {
            if (_benchmarkRunner != null && _benchmarkRunner.IsRunning)
            {
                _benchmarkRunner.CancelBenchmark();
            }

            if (_chartWindow != null)
            {
                _chartWindow.Hide();
            }

            if (_viewChartsButton != null)
            {
                _viewChartsButton.interactable = false;
            }

            if (_metricsCollector != null)
            {
                _metricsCollector.ResetStats();
            }

            if (_agent != null)
            {
                _agent.ResetSession();
            }

            _userTimeScale = 1f;
            if (_timeScaleSlider != null)
            {
                _timeScaleSlider.SetValueWithoutNotify(_userTimeScale);
            }
            UpdateTimeScaleLabel(_userTimeScale);

            _isPaused = true;
            _hasStarted = false;
            Time.timeScale = 0f;
            if (_pauseButtonText != null) _pauseButtonText.text = "Start";
            UpdateBenchmarkUiIdle("Session reset: Episode 0");
            RefreshTelemetry();
        }

        private void OnBenchmarkClicked()
        {
            if (_benchmarkRunner == null)
            {
                return;
            }

            if (_benchmarkRunner.IsRunning)
            {
                _benchmarkRunner.CancelBenchmark();
                _isPaused = true;
                _hasStarted = false;
                Time.timeScale = 0f;
                if (_pauseButtonText != null) _pauseButtonText.text = "Start";
                UpdateBenchmarkUiIdle("Benchmark: Cancelled");
                return;
            }

            if (_chartWindow != null)
            {
                _chartWindow.Hide();
            }

            if (_viewChartsButton != null)
            {
                _viewChartsButton.interactable = false;
            }

            _isPaused = false;
            _hasStarted = true;
            if (_pauseButtonText != null) _pauseButtonText.text = "Pause";
            if (_benchmarkButtonText != null) _benchmarkButtonText.text = "Stop Benchmark";
            _benchmarkRunner.StartBenchmark();
        }

        private void OnViewChartsClicked()
        {
            if (_chartWindow == null || _benchmarkRunner == null || _benchmarkRunner.LastResults == null || _benchmarkRunner.LastResults.Count == 0)
            {
                return;
            }

            _chartWindow.Show(_benchmarkRunner.LastResults, _benchmarkRunner.LastModelLabel, _benchmarkRunner.LastPreset);
        }

        private void HandleModelChanged(ModelProfile profile)
        {
            if (_activeModeText == null || profile == null)
            {
                return;
            }

            string sourceLabel = profile.IsInferenceReady ? "ONNX Inference" : "Manual (WASD / Arrows)";
            _activeModeText.text = $"Mode: {profile.ControlMode} | {sourceLabel}";

            if (_modelDropdown != null && _modelSwitcher != null && _modelDropdown.value != _modelSwitcher.ActiveProfileIndex)
            {
                _modelDropdown.SetValueWithoutNotify(_modelSwitcher.ActiveProfileIndex);
                _modelDropdown.RefreshShownValue();
            }
        }

        private void HandleBenchmarkProgress(int completed, int total)
        {
            if (_benchmarkStatusText != null)
            {
                _benchmarkStatusText.text = $"Benchmark: {completed} / {total} episodes";
            }
        }

        private void HandleBenchmarkCompleted(string csvPath)
        {
            _isPaused = true;
            _hasStarted = false;
            Time.timeScale = 0f;
            if (_pauseButtonText != null) _pauseButtonText.text = "Start";
            if (_viewChartsButton != null)
            {
                _viewChartsButton.interactable = _benchmarkRunner != null && _benchmarkRunner.LastResults != null && _benchmarkRunner.LastResults.Count > 0;
            }
            UpdateBenchmarkUiIdle($"Benchmark done! Saved CSV ({_benchmarkRunner.TargetEpisodes} ep)");
            RefreshTelemetry();
        }

        private void UpdateBenchmarkUiIdle(string statusMessage)
        {
            if (_benchmarkButtonText != null)
            {
                _benchmarkButtonText.text = "Run Benchmark (100 ep)";
            }

            if (_benchmarkStatusText != null)
            {
                _benchmarkStatusText.text = statusMessage;
            }
        }

        private void RefreshTelemetry()
        {
            if (_metricsCollector == null)
            {
                return;
            }

            if (_successRateText != null)
            {
                _successRateText.text = $"Success Rate (last {_metricsCollector.WindowCount}): {_metricsCollector.SuccessRatePercent:F1}%";
            }

            if (_avgRewardText != null)
            {
                _avgRewardText.text = $"Avg Reward: {_metricsCollector.AverageReward:F3}";
            }

            if (_avgCollisionsText != null)
            {
                _avgCollisionsText.text = $"Avg Collisions: {_metricsCollector.AverageCollisions:F2}";
            }

            if (_pathEfficiencyText != null)
            {
                _pathEfficiencyText.text = $"Path Efficiency: {_metricsCollector.AveragePathEfficiencyPercent:F1}%";
            }
        }
    }
}
