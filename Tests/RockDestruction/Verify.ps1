param([string]$UnityPath = 'C:\Program Files\Unity\Hub\Editor\6000.0.58f2\Editor\Unity.exe')
& "$PSScriptRoot/../AnimationCamera/Verify.ps1" -UnityPath $UnityPath -Suite RockDestruction
