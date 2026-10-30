param([string]$UnityPath='C:\Program Files\Unity\Hub\Editor\6000.0.58f2\Editor\Unity.exe', [string]$Method='RockEconomySetup.Run', [string]$AdditionalVerificationDirectory='')
$ErrorActionPreference='Stop'
$projectRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$verificationRoot=Join-Path $projectRoot 'Temp/EconomyVerification'
$cacheRoot=Join-Path $projectRoot 'Library/PackageCache'
foreach($part in @('Assets','ProjectSettings')) {
    & robocopy (Join-Path $projectRoot $part) (Join-Path $verificationRoot $part) /E /COPY:DAT /DCOPY:DAT /R:0 /W:0 /NFL /NDL /NJH /NJS /NP
    if($LASTEXITCODE -ge 8){throw "Copy failed: $part"}
}
New-Item -ItemType Directory -Force "$verificationRoot/Packages","$verificationRoot/Assets/Editor" | Out-Null
foreach($file in @('RockEconomyVerification.cs','RockEconomyVerificationEditor.cs')) {
    $source=Join-Path $PSScriptRoot $file
    if(Test-Path -LiteralPath $source) {
        $dest=if($file.EndsWith('Editor.cs')){"$verificationRoot/Assets/Editor/$file"}else{"$verificationRoot/Assets/$file"}
        Copy-Item -LiteralPath $source -Destination $dest
    }
}
$verificationFiles=if($AdditionalVerificationDirectory){Get-ChildItem -LiteralPath $AdditionalVerificationDirectory -Filter '*Verification*.cs'}else{@()}
foreach($file in $verificationFiles){$dest=if($file.Name.EndsWith('Editor.cs')){"$verificationRoot/Assets/Editor/$($file.Name)"}else{"$verificationRoot/Assets/$($file.Name)"};Copy-Item -LiteralPath $file.FullName -Destination $dest}
$dependencies=@{}
function Add-VerificationPackage([string]$name) {
 if($dependencies.ContainsKey($name)){return}
 if($name.StartsWith('com.unity.modules.')){$dependencies[$name]='1.0.0';return}
 $directory=Get-ChildItem -LiteralPath $cacheRoot -Directory | Where-Object {$_.Name.StartsWith($name+'@')} | Select-Object -First 1
 if(!$directory){throw "Missing cached package: $name"}
 $dependencies[$name]='file:'+$directory.FullName.Replace('\','/')
 $package=Get-Content -LiteralPath (Join-Path $directory.FullName 'package.json') -Raw | ConvertFrom-Json
 foreach($dependency in $package.dependencies.PSObject.Properties.Name){Add-VerificationPackage $dependency}
}
foreach($name in @('com.unity.inputsystem','com.unity.render-pipelines.universal','com.unity.ugui','com.unity.modules.physics','com.unity.modules.physics2d','com.unity.modules.animation','com.unity.modules.audio','com.unity.modules.imageconversion','com.unity.modules.tilemap','com.unity.modules.particlesystem','com.unity.modules.imgui','com.unity.modules.ui','com.unity.modules.screencapture')){Add-VerificationPackage $name}
Add-VerificationPackage 'com.unity.modules.jsonserialize'
@{dependencies=$dependencies}|ConvertTo-Json -Depth 5|Set-Content -LiteralPath "$verificationRoot/Packages/manifest.json"
$arguments=@('-batchmode','-projectPath',('"'+$verificationRoot+'"'),'-executeMethod',$Method,'-logFile',('"'+(Join-Path $projectRoot 'Temp/RockEconomyVerification.log')+'"'))
if($Method -in @('RockEconomySetup.Run','CrusherWindowSetup.Run')){$arguments+='-quit'}
$process=Start-Process -FilePath $UnityPath -ArgumentList $arguments -WorkingDirectory $verificationRoot -WindowStyle Hidden -PassThru -RedirectStandardOutput "$verificationRoot/Unity-stdout.txt" -RedirectStandardError "$verificationRoot/Unity-stderr.txt"
Set-Content -LiteralPath "$verificationRoot/Unity.pid" -Value $process.Id
$process.WaitForExit();$process.Refresh()
if($process.ExitCode -ne 0){throw 'Unity failed; inspect Temp/RockEconomyVerification.log'}
if($Method -eq 'RockEconomySetup.Run'){Get-Content "$verificationRoot/EconomySetup-complete.txt"}
