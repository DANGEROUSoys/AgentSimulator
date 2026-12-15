$ErrorActionPreference = "Continue"

$projectRoot = "C:\Projects\UnityProjects\AgentSimulator"
$mlAgentsDir = Join-Path $projectRoot "ml-agents"
$resultsDir = Join-Path $mlAgentsDir "results"
$aiModelsDir = Join-Path $projectRoot "Assets\AI Models"
$trainEnvExe = Join-Path $projectRoot "Builds\TrainEnv\TrainEnv.exe"
$mlagentsLearn = "C:\Users\user\miniconda3\Scripts\mlagents-learn.exe"
$mlagentsLearnEnv = "C:\Users\user\miniconda3\envs\mlagents\Scripts\mlagents-learn.exe"

if (Test-Path $mlagentsLearnEnv) {
    $mlagentsLearn = $mlagentsLearnEnv
}

Set-Location $mlAgentsDir

$runs = @(
    @{ Id = "PPO_Disc_Static";  Config = "config\PPO_Config.yaml"; Control = "discrete";   Preset = "static" },
    @{ Id = "PPO_Cont_Static";  Config = "config\PPO_Config.yaml"; Control = "continuous"; Preset = "static" },
    @{ Id = "PPO_Disc_Dynamic"; Config = "config\PPO_Config.yaml"; Control = "discrete";   Preset = "dynamic" },
    @{ Id = "PPO_Cont_Dynamic"; Config = "config\PPO_Config.yaml"; Control = "continuous"; Preset = "dynamic" },
    @{ Id = "SAC_Cont_Static";  Config = "config\SAC_Config.yaml"; Control = "continuous"; Preset = "static" },
    @{ Id = "SAC_Cont_Dynamic"; Config = "config\SAC_Config.yaml"; Control = "continuous"; Preset = "dynamic" }
)

New-Item -ItemType Directory -Force -Path $aiModelsDir | Out-Null

foreach ($run in $runs) {
    $runId = $run.Id
    $runResultDir = Join-Path $resultsDir $runId
    if (Test-Path $runResultDir) {
        Remove-Item $runResultDir -Recurse -Force
    }

    $start = Get-Date
    Write-Output "=== [$($start.ToString('HH:mm:ss'))] STARTING $runId ($($run.Config), control=$($run.Control), preset=$($run.Preset)) ==="

    & $mlagentsLearn $run.Config `
        --env=$trainEnvExe `
        --run-id=$runId `
        --no-graphics `
        --time-scale=20 `
        --env-args --control $($run.Control) --preset $($run.Preset)

    $onnxSrc = Join-Path $runResultDir "Turtle.onnx"
    if (Test-Path $onnxSrc) {
        $onnxDst = Join-Path $aiModelsDir "$runId.onnx"
        Copy-Item $onnxSrc $onnxDst -Force
        Write-Output "=== [$(Get-Date -Format 'HH:mm:ss')] FINISHED $runId -> copied to $onnxDst ==="
    }
    else {
        Write-Output "=== [$(Get-Date -Format 'HH:mm:ss')] WARNING: $onnxSrc not found after $runId ==="
    }
}

Write-Output "=== ALL 6 V2 RUNS COMPLETED AT $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') ==="
