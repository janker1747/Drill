param(
    [string]$UnityPath = 'C:\Program Files\Unity\Hub\Editor\6000.0.58f2\Editor\Unity.exe',
    [switch]$BuildWebGL
)
$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$verificationRoot = Join-Path $projectRoot 'Temp/RockStreamingVerification'
$cacheRoot = Join-Path $projectRoot 'Library/PackageCache'

# Only copy source/settings, never the multi-GB Library or the user's active checkout.
foreach ($part in @('Assets', 'ProjectSettings')) {
    & robocopy (Join-Path $projectRoot $part) (Join-Path $verificationRoot $part) /E /COPY:DAT /DCOPY:DAT /R:0 /W:0 /NFL /NDL /NJH /NJS /NP
    if ($LASTEXITCODE -ge 8) { throw "Copy failed: $part" }
}
New-Item -ItemType Directory -Force "$verificationRoot/Packages", "$verificationRoot/Assets/Editor" | Out-Null
Copy-Item -LiteralPath "$PSScriptRoot/RockStreamingVerification.cs" -Destination "$verificationRoot/Assets/RockStreamingVerification.cs"
Copy-Item -LiteralPath "$PSScriptRoot/ChazerVerification.cs" -Destination "$verificationRoot/Assets/ChazerVerification.cs"
Copy-Item -LiteralPath "$PSScriptRoot/RockStreamingVerificationEditor.cs" -Destination "$verificationRoot/Assets/Editor/RockStreamingVerificationEditor.cs"

# Resolve required packages to the project's existing cache for offline verification.
$dependencies = @{}
function Add-VerificationPackage([string]$name) {
    if ($dependencies.ContainsKey($name)) { return }
    if ($name.StartsWith('com.unity.modules.')) { $dependencies[$name] = '1.0.0'; return }
    $directory = Get-ChildItem -LiteralPath $cacheRoot -Directory | Where-Object { $_.Name.StartsWith($name + '@') } | Select-Object -First 1
    if (!$directory) { throw "Required cached package is missing: $name" }
    $dependencies[$name] = 'file:' + $directory.FullName.Replace('\', '/')
    $package = Get-Content -LiteralPath (Join-Path $directory.FullName 'package.json') -Raw | ConvertFrom-Json
    foreach ($dependency in $package.dependencies.PSObject.Properties.Name) { Add-VerificationPackage $dependency }
}
foreach ($name in @(
    'com.unity.inputsystem', 'com.unity.render-pipelines.universal', 'com.unity.ugui',
    'com.unity.modules.physics2d', 'com.unity.modules.particlesystem', 'com.unity.modules.audio',
    'com.unity.modules.imageconversion', 'com.unity.modules.tilemap', 'com.unity.modules.animation',
    'com.unity.modules.imgui', 'com.unity.modules.screencapture'
)) { Add-VerificationPackage $name }
Add-VerificationPackage 'com.unity.modules.jsonserialize'
@{ dependencies = $dependencies } | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath "$verificationRoot/Packages/manifest.json"

function Invoke-VerificationEditor([string]$method, [string]$logName) {
    $arguments = @('-batchmode', '-projectPath', ('"' + $verificationRoot + '"'), '-executeMethod', $method,
        '-logFile', ('"' + (Join-Path $projectRoot "Temp/$logName") + '"'))
    $process = Start-Process -FilePath $UnityPath -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "Unity verification failed; see Temp/$logName" }
}
Invoke-VerificationEditor 'RockStreamingVerificationEditor.Run' 'RockStreamingVerification.log'
$result = Get-Content -LiteralPath (Join-Path $projectRoot 'Temp/RockStreaming-results.txt') -Raw
Copy-Item -LiteralPath (Join-Path $projectRoot 'Temp/RockStreaming-results.txt') -Destination "$PSScriptRoot/PlayMode-results.txt"
Write-Output $result
if ($result.Contains('FAIL ')) { throw 'Rock streaming checks failed' }
if ($BuildWebGL) {
    Invoke-VerificationEditor 'RockStreamingVerificationEditor.BuildWebGL' 'RockStreamingWebGL-build.log'
    Write-Output 'Browser test build: Temp/RockStreamingWebGL. Serve this directory over local HTTP.'
}
