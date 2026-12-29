param([int]$Width=1440,[int]$Height=810)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$exe=Join-Path $root 'Release\FullPower\FullPower.exe'
$log=Join-Path $root 'BuildLogs\PlayerQA.log'
$fixture=Join-Path $root 'Tools\Fixtures\legacy-0.9.json'
if(!(Test-Path -LiteralPath $fixture)){throw 'Missing original save fixture'}
$proc=Start-Process -FilePath $exe -WindowStyle Hidden -PassThru -ArgumentList "-fpVerify -fpCaptureUI -fpLegacyFixture `"$fixture`" -screen-fullscreen 0 -screen-width $Width -screen-height $Height -force-d3d11 -logFile `"$log`""
Write-Output "Verifying process $($proc.Id)"
if (!$proc.WaitForExit(165000)) {throw 'Test timed out. Inspect the player log.'}
Get-Content -LiteralPath $log -Encoding UTF8 | Select-String 'CHECK_FAIL|Exception|ERROR:|QA_FINISHED|QA_TIMEOUT'|Select-Object -First 36|ForEach-Object {$_.Line}
if ($proc.ExitCode -ne 0 -or !(Select-String -Path $log -Pattern 'QA_FINISHED failures=0' -Quiet) -or (Select-String -Path $log -Pattern 'Exception|CHECK_FAIL' -Quiet)){throw "Player validation failed: $log"}
if ((Get-Item -LiteralPath "$root\BuildLogs\Shots\game.png").Length -lt 32000) {throw 'The rendered factory frame appears blank'}
foreach($check in 'legacy migration round trip','Unity IMGUI repainted','stellar energy 100 MW','mine cards populated'){
    if(!(Select-String -LiteralPath $log -Pattern "CHECK_OK $check" -Quiet)){throw "Missing acceptance check $check"}
}
$token=Select-String -LiteralPath $log -Pattern '^QA_TRANSIT ([0-9a-f]{32})' | Select-Object -First 1
if (!$token) { throw 'Missing QA save token' }
$test=$token.Matches[0].Groups[1].Value
$resume=Join-Path $root 'BuildLogs\ResumeQA.log'
$second=Start-Process -FilePath $exe -WindowStyle Hidden -PassThru -ArgumentList "-fpVerify -fpResumeTest $test -screen-fullscreen 0 -screen-width $Width -screen-height $Height -force-d3d11 -logFile `"$resume`""
if (!$second.WaitForExit(45000)) {throw 'Loading the verification save timed out'}
Get-Content -LiteralPath $resume -Encoding UTF8 | Select-String 'CHECK_|Exception|QA_RESUMED'|ForEach-Object {$_.Line}
if ($second.ExitCode -ne 0 -or !(Select-String -Path $resume -Pattern 'QA_RESUMED failures=0' -Quiet) -or (Select-String -Path $resume -Pattern 'Exception|CHECK_FAIL' -Quiet)) {throw 'Round trip failed in a fresh process'}
