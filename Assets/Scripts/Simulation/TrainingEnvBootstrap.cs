using UnityEngine;

namespace AgentSimulator.Simulation
{
    using AgentSimulator.AgentCore;
    using AgentSimulator.Environment;

    [DefaultExecutionOrder(-1000)]
    public class TrainingEnvBootstrap : MonoBehaviour
    {
        [SerializeField] private ControlMode _defaultControlMode = ControlMode.Continuous;
        [SerializeField] private ArenaPreset _defaultPreset = ArenaPreset.StaticObstacles;

        private void Awake()
        {
            ParseArgs(out ControlMode mode, out ArenaPreset preset);

            ArenaController[] arenas = FindObjectsByType<ArenaController>(FindObjectsSortMode.None);
            for (int i = 0; i < arenas.Length; i++)
            {
                arenas[i].SetPreset(preset, restartEpisode: false);
            }

            AutonomousAgent[] agents = FindObjectsByType<AutonomousAgent>(FindObjectsSortMode.None);
            for (int i = 0; i < agents.Length; i++)
            {
                agents[i].ConfigureControlMode(mode);
            }

            Debug.Log($"[TrainingEnvBootstrap] Configured {arenas.Length} arenas | ControlMode={mode} | Preset={preset}");
        }

        private void ParseArgs(out ControlMode mode, out ArenaPreset preset)
        {
            mode = _defaultControlMode;
            preset = _defaultPreset;

            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                string key = args[i].ToLowerInvariant();
                string val = args[i + 1].ToLowerInvariant();

                if (key == "--control")
                {
                    if (val == "discrete" || val == "disc")
                    {
                        mode = ControlMode.Discrete;
                    }
                    else if (val == "continuous" || val == "cont")
                    {
                        mode = ControlMode.Continuous;
                    }
                }
                else if (key == "--preset")
                {
                    if (val == "empty")
                    {
                        preset = ArenaPreset.Empty;
                    }
                    else if (val == "static" || val == "staticobstacles")
                    {
                        preset = ArenaPreset.StaticObstacles;
                    }
                    else if (val == "dynamic" || val == "dynamicobstacles")
                    {
                        preset = ArenaPreset.DynamicObstacles;
                    }
                }
            }
        }
    }
}
