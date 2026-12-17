param([string]$UnityPath = 'C:\Program Files\Unity\Hub\Editor\6000.0.58f2\Editor\Unity.exe')
$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$verificationRoot = Join-Path $projectRoot 'Temp/CameraMovementVerification'
New-Item -ItemType Directory -Force "$verificationRoot/Assets/Editor", "$verificationRoot/Packages", "$verificationRoot/ProjectSettings" | Out-Null
foreach ($script in @('CameraFollow', 'PlayerMovement', 'PlayerSystem', 'RockGridSpawner', 'RockTypeDefinition', 'RecentDugCells', 'IRockPoolLifecycle', 'ChazerController')) {
    $source = Get-ChildItem -LiteralPath "$projectRoot/Assets/Scripts" -Filter "$script.cs" -File -Recurse
    Copy-Item -LiteralPath $source.FullName -Destination "$verificationRoot/Assets/$script.cs"
}
Copy-Item -LiteralPath "$PSScriptRoot/CameraMovementVerification.cs" -Destination "$verificationRoot/Assets/CameraMovementVerification.cs"
Copy-Item -LiteralPath "$PSScriptRoot/CameraMovementVerificationEditor.cs" -Destination "$verificationRoot/Assets/Editor/CameraMovementVerificationEditor.cs"
Copy-Item -LiteralPath "$projectRoot/ProjectSettings/ProjectVersion.txt" -Destination "$verificationRoot/ProjectSettings/ProjectVersion.txt"
@{ dependencies = @{ 'com.unity.modules.imgui' = '1.0.0'; 'com.unity.modules.physics2d' = '1.0.0' } } | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath "$verificationRoot/Packages/manifest.json"
$arguments = @('-batchmode', '-projectPath', ('"' + $verificationRoot + '"'), '-executeMethod', 'CameraMovementVerificationEditor.Run',
    '-logFile', ('"' + (Join-Path $projectRoot 'Temp/CameraMovementVerification.log') + '"'))
$process = Start-Process -FilePath $UnityPath -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
if ($process.ExitCode -ne 0) { throw 'Verification failed; see Temp/CameraMovementVerification.log' }
Copy-Item -LiteralPath "$projectRoot/Temp/CameraMovement-results.txt" -Destination "$PSScriptRoot/PlayMode-results.txt"
Get-Content -LiteralPath "$PSScriptRoot/PlayMode-results.txt"
