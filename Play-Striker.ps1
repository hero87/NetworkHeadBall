param([ValidateSet('Local','Server','Client')][string]$Mode='Local',
      [string]$Address='127.0.0.1',[ValidateRange(1,65535)][int]$Port=7777)
$ErrorActionPreference='Stop'
$folder=Join-Path $PSScriptRoot 'Builds\Striker'
$stamp=Get-Date -Format yyyyMMdd-HHmmss
if($Mode -ne 'Client'){
    $server=Start-Process -FilePath "$folder\Server\StrikerServer.exe" -WindowStyle Hidden -PassThru -ArgumentList "-batchmode -nographics -port $Port -logFile `"$folder\Server-$stamp.log`""
    Write-Host "Headless server PID $($server.Id) on UDP $Port. To stop it use Stop-Process -Id $($server.Id)"
    Start-Sleep -Seconds 2
    if ($server.HasExited) {throw 'Server exited during startup.'}
}
if($Mode -ne 'Server'){
    $count=if($Mode -eq 'Local'){2}else{1}
    for ($n=1;$n -le $count;$n++){
        Start-Process -FilePath "$folder\Client\Striker.exe" -ArgumentList "-screen-fullscreen 0 -screen-width 960 -screen-height 540 -connect `"$Address`" -port $Port -logFile `"$folder\Player-$stamp-$n.log`""
        Start-Sleep -Milliseconds 700
    }
}
