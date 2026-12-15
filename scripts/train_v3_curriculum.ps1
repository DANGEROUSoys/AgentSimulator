$ErrorActionPreference = "Continue"

$projectRoot = "C:\Projects\UnityProjects\AgentSimulator"
$mlAgentsDir = Join-Path $projectRoot "ml-agents"
$resultsDir = Join-Path $mlAgentsDir "results"
$aiModelsDir = Join-Path $projectRoot "Assets\AI Models"
$trainEnvExe = Join-Path $projectRoot "Builds\TrainEnv\TrainEnv.exe"
$mlagentsLearn = "C:\Users\user\miniconda3\envs\mlagents\Scripts\mlagents-learn.exe"

Set-Location $mlAgentsDir

$runs = @(
    @{ Id = "PPO_Cont_Dynamic_Curr"; Config = "config\PPO_Curr_Config.yaml"; Control = "continuous"; Preset = "dynamic"; InitFrom = "PPO_Cont_Static";       OutOnnx = "PPO_Cont_Dynamic.onnx" },
    @{ Id = "SAC_Cont_Empty";        Config = "config\SAC_Curr_Empty.yaml";  Control = "continuous"; Preset = "empty";   InitFrom = "";                      OutOnnx = "" },
    @{ Id = "SAC_Cont_Static_Curr";  Config = "config\SAC_Curr_Stage.yaml";  Control = "continuous"; Preset = "static";  InitFrom = "SAC_Cont_Empty";        OutOnnx = "SAC_Cont_Static.onnx" },
    @{ Id = "SAC_Cont_Dynamic_Curr"; Config = "config\SAC_Curr_Stage.yaml";  Control = "continuous"; Preset = "dynamic"; InitFrom = "SAC_Cont_Static_Curr";  OutOnnx = "SAC_Cont_Dynamic.onnx" }
)

foreach ($run in $runs) {
    $runId = $run.Id
    $runResultDir = Join-Path $resultsDir $runId
    if (Test-Path $runResultDir) {
        Remove-Item $runResultDir -Recurse -Force
    }

    Write-Output "=== [$(Get-Date -Format 'HH:mm:ss')] STARTING $runId (preset=$($run.Preset), init=$($run.InitFrom)) ==="

    if ($run.InitFrom -ne "") {
        & $mlagentsLearn $run.Config `
            --env=$trainEnvExe `
            --run-id=$runId `
            --initialize-from=$($run.InitFrom) `
            --no-graphics `
            --time-scale=20 `
            --env-args --control $($run.Control) --preset $($run.Preset)
    }
    else {
        & $mlagentsLearn $run.Config `
            --env=$trainEnvExe `
            --run-id=$runId `
            --no-graphics `
            --time-scale=20 `
            --env-args --control $($run.Control) --preset $($run.Preset)
    }

    $onnxSrc = Join-Path $runResultDir "Turtle.onnx"
    if (($run.OutOnnx -ne "") -and (Test-Path $onnxSrc)) {
        $onnxDst = Join-Path $aiModelsDir $run.OutOnnx
        Copy-Item $onnxSrc $onnxDst -Force
        Write-Output "=== [$(Get-Date -Format 'HH:mm:ss')] FINISHED $runId -> copied to $onnxDst ==="
    }
    elseif (Test-Path $onnxSrc) {
        Write-Output "=== [$(Get-Date -Format 'HH:mm:ss')] FINISHED intermediate stage $runId ==="
    }
    else {
        Write-Output "=== [$(Get-Date -Format 'HH:mm:ss')] WARNING: $onnxSrc not found after $runId ==="
    }
}

Write-Output "=== ALL CURRICULUM RUNS COMPLETED AT $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') ==="
