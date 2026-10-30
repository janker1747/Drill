param(
    [string]$UnityPath = 'C:\Program Files\Unity\Hub\Editor\6000.0.58f2\Editor\Unity.exe',
    [switch]$BuildWebGL
)
$ErrorActionPreference = 'Stop'
$Suite = 'ExperienceCollection'
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$verificationRoot = Join-Path $projectRoot 'Temp/ExperienceCollectionVerification'
$cacheRoot = Join-Path $projectRoot 'Library/PackageCache'
New-Item -ItemType Directory -Force "$verificationRoot/Assets/Editor", "$verificationRoot/Packages", "$verificationRoot/ProjectSettings" | Out-Null
foreach ($part in @('Scripts', 'Plugins/Demigiant')) {
    & robocopy (Join-Path $projectRoot "Assets/$part") (Join-Path $verificationRoot "Assets/$part") /E /COPY:DAT /DCOPY:DAT /R:0 /W:0 /NFL /NDL /NJH /NJS /NP
    if ($LASTEXITCODE -ge 8) { throw "Copy failed: $part" }
}
$suiteRoot = Join-Path $projectRoot "Tests/$Suite"
Copy-Item -LiteralPath "$suiteRoot/${Suite}Verification.cs" -Destination "$verificationRoot/Assets/${Suite}Verification.cs"
Copy-Item -LiteralPath "$suiteRoot/${Suite}VerificationEditor.cs" -Destination "$verificationRoot/Assets/Editor/${Suite}VerificationEditor.cs"
Copy-Item -LiteralPath "$projectRoot/ProjectSettings/ProjectVersion.txt" -Destination "$verificationRoot/ProjectSettings/ProjectVersion.txt"
Copy-Item -LiteralPath "$projectRoot/Assets/Scenes/DrillGame.unity" -Destination "$verificationRoot/SceneBindings.txt"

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
foreach ($name in @('com.unity.ugui', 'com.unity.modules.animation', 'com.unity.modules.physics', 'com.unity.modules.physics2d',
    'com.unity.modules.imageconversion', 'com.unity.modules.audio', 'com.unity.modules.particlesystem',
    'com.unity.modules.tilemap', 'com.unity.modules.imgui', 'com.unity.modules.ui')) { Add-VerificationPackage $name }
Add-VerificationPackage 'com.unity.modules.jsonserialize'
@{ dependencies = $dependencies } | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath "$verificationRoot/Packages/manifest.json"
$arguments = @('-batchmode', '-projectPath', ('"' + $verificationRoot + '"'), '-executeMethod', "${Suite}VerificationEditor.Run",
    '-logFile', ('"' + (Join-Path $projectRoot "Temp/${Suite}Verification.log") + '"'))
if ($BuildWebGL) {
    $arguments[4] = "${Suite}VerificationEditor.BuildWebGL"
}
$startedAt = Get-Date
$process = Start-Process -FilePath $UnityPath -ArgumentList $arguments -WorkingDirectory $verificationRoot -WindowStyle Hidden -PassThru `
    -RedirectStandardOutput "$verificationRoot/Unity-stdout.txt" -RedirectStandardError "$verificationRoot/Unity-stderr.txt"
Set-Content -LiteralPath "$verificationRoot/Unity.pid" -Value $process.Id
$process.WaitForExit()
$process.Refresh()
if ($process.ExitCode -ne 0) { throw "Verification failed; see Temp/${Suite}Verification.log" }
if ($BuildWebGL) { Write-Output "WebGL test build completed: Temp/ExperienceCollectionWebGL"; exit 0 }
$resultFile = Get-Item -LiteralPath "$suiteRoot/PlayMode-results.txt" -ErrorAction SilentlyContinue
if (!$resultFile -or $resultFile.LastWriteTime -lt $startedAt) { throw 'Unity did not produce a fresh verification report; inspect Unity-stdout.txt and Unity-stderr.txt in the verification project.' }
Get-Content -LiteralPath "$suiteRoot/PlayMode-results.txt"
