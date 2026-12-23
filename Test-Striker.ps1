param([ValidateRange(1,65535)][int]$Port=18780,[int]$TimeoutSeconds=360)
# A real process test. The agents only submit normal input and rematch votes.
$ErrorActionPreference='Stop'
$folder=Join-Path $PSScriptRoot 'Builds\Striker'
$dir=Join-Path $folder ('QA\Match-'+(Get-Date -Format yyyyMMdd-HHmmss))
New-Item -ItemType Directory -Path $dir -Force | Out-Null
$jobs=@()
function Read-MatchLog([string]$name){
    $path=Join-Path $dir "$name.log"
    if(Test-Path $path){
        $stream=[System.IO.File]::Open($path,'Open','Read','ReadWrite')
        $reader=[System.IO.StreamReader]::new($stream)
        try {return $reader.ReadToEnd()} finally {$reader.Dispose()}
    }
    return ''
}
function Wait-MatchLog([string]$name,[string]$pattern,[int]$seconds){
    $limit=(Get-Date).AddSeconds($seconds)
    while((Get-Date) -lt $limit){
        $log=Read-MatchLog $name
        if($log -match 'Exception:|NullReferenceException|Error sending'){throw "Runtime failure in $name"}
        if($log -match $pattern){return}
        Start-Sleep -Milliseconds 500
    }
    throw "Timed out waiting for $pattern in $name"
}
try{
    Write-Host "Logs and frame captures in $dir"
    $jobs+=Start-Process "$folder\Server\StrikerServer.exe" -WindowStyle Hidden -PassThru -ArgumentList "-batchmode -nographics -traceMatch -port $Port -logFile `"$dir\Server.log`""
    Wait-MatchLog Server 'Server transport Started' 25
    foreach($i in 1,2){
        $capture=if($i -eq 1){"-captureDir `"$dir`""}else{''}
        $width=if($i -eq 1){1152}else{1280}
        $height=if($i -eq 1){648}else{576}
        $jobs+=Start-Process "$folder\Client\Striker.exe" -WindowStyle Hidden -PassThru -ArgumentList "-batchmode -force-d3d11 -screen-fullscreen 0 -screen-width $width -screen-height $height $capture -connect 127.0.0.1 -port $Port -exercise -traceMatch -logFile `"$dir\P$i.log`""
        Wait-MatchLog "P$i" "Side $($i-1) tick=" 30
        if($i -eq 1){Start-Sleep -Seconds 2}
    }
    Wait-MatchLog Server 'Final score=\d+-\d+ left=0' $TimeoutSeconds
    Wait-MatchLog Server '(?s)Final score=.*Live score=0-0 left=5400' 20
    $serverLog=Read-MatchLog Server
    $final=[regex]::Match($serverLog,'Final score=\d+-\d+ left=0').Value
    if ($serverLog -notmatch 'strikes=[1-9]' -or $serverLog -notmatch 'Goal score='){throw 'No shots or goals observed'}
    foreach($name in 'P1','P2'){
        Wait-MatchLog $name "(?s)$final.*Live score=0-0 left=5400" 10
        $log=Read-MatchLog $name
        foreach($entry in [regex]::Matches($serverLog,'(?m)tick=\d+ round=\d+ Goal score=.*$')){
            if ($entry.Value -match 'left=(\d+)'){
                $clock=$Matches[1]
                $score=[regex]::Match($entry.Value,'round=\d+ Goal score=\d+-\d+').Value
                if(!$log.Contains("$score left=$clock ")){throw "$name missed $score"}
            }
        }
    }
    Write-Host "Both clients agree on goals and $final. Rematch started."
    $jobs[2].Kill()
    Wait-MatchLog Server 'Vacated side 1' 18
    Wait-MatchLog P1 '(?s)Final score=.*Waiting score=0-0' 10
    Write-Host 'Abrupt disconnect recovered. First player returned to waiting.'
} finally {
    foreach($job in $jobs){if(!$job.HasExited){$job.Kill()}}
}
