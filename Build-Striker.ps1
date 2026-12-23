param([ValidateSet('All','Server','Client','Check')][string]$Target='All',
      [string]$Unity='C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe')
$ErrorActionPreference='Stop'
$methods=@{Server='SimulationChecks.CheckAndBuildServer'; Client='WindowsBuild.Client'; Check='SimulationChecks.Run'; All='WindowsBuild.All'}
$folder=Join-Path $PSScriptRoot 'Builds\Striker'
New-Item -ItemType Directory -Path $folder -Force | Out-Null
$log=Join-Path $folder "Build-$Target.log"
$proc=Start-Process -WindowStyle Hidden -FilePath $Unity -ArgumentList "-batchmode -nographics -quit -projectPath `"$PSScriptRoot`" -executeMethod Striker.Editor.$($methods[$Target]) -logFile `"$log`"" -PassThru -Wait
if($proc.ExitCode -ne 0){Get-Content $log -Tail 50; throw "Unity failed ($($proc.ExitCode)). See $log"}
Select-String -Path $log -Pattern 'Simulation checks passed|Built .*exe'
