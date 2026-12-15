using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace AgentSimulator.Telemetry
{
    using AgentSimulator.AgentCore;
    using AgentSimulator.Environment;
    using AgentSimulator.Simulation;

    public class BenchmarkRunner : MonoBehaviour
    {
        [SerializeField] private AutonomousAgent _agent;
        [SerializeField] private ArenaController _arenaController;
        [SerializeField] private ModelSwitcher _modelSwitcher;
        [SerializeField] private MetricsCollector _metricsCollector;

        [Header("Benchmark Settings")]
        [SerializeField] private int _targetEpisodes = 100;
        [SerializeField] private float _benchmarkTimeScale = 10f;

        private readonly List<EpisodeResult> _recordedResults = new List<EpisodeResult>();
        private readonly List<EpisodeResult> _lastCompletedResults = new List<EpisodeResult>();
        private bool _isRunning;
        private string _activeModelLabel = "Unknown";
        private ArenaPreset _activePreset = ArenaPreset.StaticObstacles;

        public bool IsRunning => _isRunning;
        public int CompletedCount => _recordedResults.Count;
        public int TargetEpisodes => _targetEpisodes;
        public string LastSavedCsvPath { get; private set; }
        public IReadOnlyList<EpisodeResult> LastResults => _lastCompletedResults;
        public string LastModelLabel { get; private set; } = "Unknown";
        public ArenaPreset LastPreset { get; private set; } = ArenaPreset.StaticObstacles;

        public event Action<int, int> OnBenchmarkProgress;
        public event Action<string> OnBenchmarkCompleted;

        private void OnDisable()
        {
            if (_isRunning)
            {
                StopBenchmark();
            }
        }

        public void StartBenchmark()
        {
            if (_isRunning || _agent == null)
            {
                return;
            }

            _recordedResults.Clear();
            _activeModelLabel = _modelSwitcher != null && _modelSwitcher.ActiveProfile != null
                ? _modelSwitcher.ActiveProfile.DisplayName
                : "Agent";
            _activePreset = _arenaController != null
                ? _arenaController.CurrentPreset
                : ArenaPreset.StaticObstacles;

            _isRunning = true;
            _metricsCollector?.ResetStats();
            _agent.OnEpisodeCompleted += HandleEpisodeCompleted;

            Time.timeScale = _benchmarkTimeScale;
            OnBenchmarkProgress?.Invoke(0, _targetEpisodes);

            _agent.RestartClean();
        }

        public void CancelBenchmark()
        {
            if (!_isRunning)
            {
                return;
            }

            StopBenchmark();
        }

        private void HandleEpisodeCompleted(EpisodeResult result)
        {
            if (!_isRunning)
            {
                return;
            }

            _recordedResults.Add(result);
            OnBenchmarkProgress?.Invoke(_recordedResults.Count, _targetEpisodes);

            if (_recordedResults.Count >= _targetEpisodes)
            {
                _lastCompletedResults.Clear();
                _lastCompletedResults.AddRange(_recordedResults);
                LastModelLabel = _activeModelLabel;
                LastPreset = _activePreset;

                string csvPath = ExportResultsCsv();
                LastSavedCsvPath = csvPath;
                StopBenchmark();
                OnBenchmarkCompleted?.Invoke(csvPath);
            }
        }

        private void StopBenchmark()
        {
            if (_agent != null)
            {
                _agent.OnEpisodeCompleted -= HandleEpisodeCompleted;
            }

            _isRunning = false;
            Time.timeScale = 0f;
        }

        private string ExportResultsCsv()
        {
            string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            string safeModel = SanitizeFileName(_activeModelLabel);
            string fileName = $"{safeModel}_{_activePreset}_{timestamp}.csv";

            string persistentDir = Path.Combine(Application.persistentDataPath, "Benchmarks");
            Directory.CreateDirectory(persistentDir);
            string persistentPath = Path.Combine(persistentDir, fileName);

            var sb = new StringBuilder(8192);
            sb.AppendLine("Episode,Model,Preset,IsSuccess,Reward,Collisions,Steps,PathLength,OptimalDistance,PathEfficiency");

            var inv = CultureInfo.InvariantCulture;
            for (int i = 0; i < _recordedResults.Count; i++)
            {
                EpisodeResult ep = _recordedResults[i];
                sb.AppendLine(string.Format(
                    inv,
                    "{0},{1},{2},{3},{4:F4},{5},{6},{7:F4},{8:F4},{9:F4}",
                    i + 1,
                    EscapeCsv(_activeModelLabel),
                    _activePreset,
                    ep.IsSuccess ? 1 : 0,
                    ep.TotalReward,
                    ep.Collisions,
                    ep.Steps,
                    ep.PathLength,
                    ep.OptimalDistance,
                    ep.PathEfficiency));
            }

            string csvContent = sb.ToString();
            File.WriteAllText(persistentPath, csvContent, Encoding.UTF8);

            try
            {
                string localDir = Path.Combine(Directory.GetCurrentDirectory(), "Benchmarks");
                Directory.CreateDirectory(localDir);
                File.WriteAllText(Path.Combine(localDir, fileName), csvContent, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BenchmarkRunner] Could not mirror CSV to working directory: {ex.Message}");
            }

            Debug.Log($"[BenchmarkRunner] Exported {_recordedResults.Count} episodes to: {persistentPath}");
            return persistentPath;
        }

        private static string SanitizeFileName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return "Model";
            }

            var sb = new StringBuilder(raw.Length);
            foreach (char c in raw)
            {
                sb.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_');
            }
            return sb.ToString().Trim('_');
        }

        private static string EscapeCsv(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            return value.Contains(",") ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
        }
    }
}
