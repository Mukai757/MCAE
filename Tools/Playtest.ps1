param([int]$Width=1440,[int]$Height=810)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$exe=Join-Path $root 'Release\1.1.1\FullPower\FullPower.exe'
$logDir=Join-Path $root 'BuildLogs'
New-Item -ItemType Directory -Path $logDir -Force | Out-Null
$log=Join-Path $logDir 'PlayerQA.log'
$receipt=Join-Path $logDir 'PlayerQA.json'
$started=[DateTime]::UtcNow
if(!(Test-Path -LiteralPath $exe)){throw 'Build the player with Tools/Build.ps1 first.'}
$fixture=Join-Path $root 'Tools\Fixtures\legacy-0.9.json'
if(!(Test-Path -LiteralPath $fixture)){throw 'Missing original save fixture'}
$proc=Start-Process -FilePath $exe -WindowStyle Hidden -PassThru -ArgumentList "-fpVerify -fpLegacyFixture `"$fixture`" -screen-fullscreen 0 -screen-width $Width -screen-height $Height -force-d3d11 -logFile `"$log`""
Write-Output "Verifying process $($proc.Id)"
if (!$proc.WaitForExit(165000)) {throw 'Test timed out. Inspect the player log.'}
Get-Content -LiteralPath $log -Encoding UTF8 | Select-String 'CHECK_FAIL|Exception|ERROR:|QA_FINISHED|QA_TIMEOUT'|Select-Object -First 36|ForEach-Object {$_.Line}
if ($proc.ExitCode -ne 0 -or !(Select-String -Path $log -Pattern 'QA_FINISHED failures=0' -Quiet) -or (Select-String -Path $log -Pattern 'Exception|CHECK_FAIL' -Quiet)){throw "Player validation failed: $log"}
if ((Get-Item -LiteralPath "$root\BuildLogs\Shots\game.png").Length -lt 32000) {throw 'The rendered factory frame appears blank'}
foreach($check in 'legacy migration round trip','Unity IMGUI repainted','stellar energy 100 MW','mine cards populated','ME card connections shown','tour satellite liftoff via UI','pasted layout survives Unity serialization','copy and restore preserve both source files','preserve orphaned backup after repair','label checks and input smoke coverage','three isolated plant thumbnails','style switch leaves factory and mission untouched','overlay validation and isolation','reload packs never touches flight'){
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
$assets=(Select-String -LiteralPath $log -Pattern '^QA_ASSETS version=(\S+) independent=(\d+) local=(\d+) sound=(\d+)'|Select-Object -First 1).Matches
$packs=(Select-String -LiteralPath $log -Pattern '^QA_PACKS builtin=(\d+) gemini=(\d+) classicLocal=(\d+) base=(\d+)'|Select-Object -First 1).Matches
$layout=(Select-String -LiteralPath $log -Pattern '^QA_LAYOUT labels=(\d+) overflows=(\d+) clicks=(\d+)'|Select-Object -First 1).Matches
$aligned=(Select-String -LiteralPath $log -Pattern '^QA_ALIGNED (\d+)x(\d+) text=(\d+) icons=(\d+) controls=(\d+)'|Select-Object -First 1).Matches
if(!$aligned -or [int]$aligned[0].Groups[1].Value -ne $Width -or [int]$aligned[0].Groups[2].Value -ne $Height){throw 'Missing alignment report at the requested resolution'}
if([int]$aligned[0].Groups[3].Value -lt 936 -or [int]$aligned[0].Groups[4].Value -lt 699 -or [int]$aligned[0].Groups[5].Value -lt 9){throw 'Insufficient centering samples'}
$metrics=[ordered]@{}
foreach($key in 'text','controls','factory','classic','gemini'){
    $row=(Select-String -LiteralPath $log -Pattern "^QA_CENTER $key samples=(\d+) p95x=([\d.]+) p95y=([\d.]+) maxX=([\d.]+) maxY=([\d.]+)"|Select-Object -First 1).Matches
    if(!$row){throw "Missing alignment measurements for $key"}
    $g=$row[0].Groups
    $metrics[$key]=[ordered]@{samples=[int]$g[1].Value; p95x=[double]$g[2].Value; p95y=[double]$g[3].Value; maxX=[double]$g[4].Value; maxY=[double]$g[5].Value}
}
if(!$assets -or !$layout -or !$packs){throw 'No content, texture pack or layout report'}
if([int]$packs[0].Groups[1].Value -ne 3 -or [int]$packs[0].Groups[2].Value -ne [int]$assets[0].Groups[2].Value){throw 'Incomplete visual styles'}
if(!(Select-String -LiteralPath $resume -Pattern '^CHECK_OK separate process reads selected style' -Quiet)){throw 'Texture preferences missing on restart'}
if([int]$layout[0].Groups[2].Value -gt 0){throw "A tested UI label did not fit. See QA_FIT in $log"}
$shots=Get-ChildItem -LiteralPath (Join-Path $logDir 'Shots') -File -Filter '*.png' | Where-Object { $_.LastWriteTimeUtc -ge $started.AddSeconds(-2) }
if($shots.Count -lt 122){throw 'Too few fresh interface captures'}
foreach($name in 'packs','material-index','material-ore','material-button','material-tungsten','material-invalid'){
    if("$name.png" -notin $shots.Name){throw "Missing material selection preview $name"}
}
foreach($scene in 'yard','hud','terminal','bays','cut','top','machines','craft','drive'){
    $hashes=foreach($style in 'factory','classic','gemini'){
        $filename="pack-$scene-$style.png"
        if($filename -notin $shots.Name){throw "Missing frame $filename"}
        (Get-FileHash -LiteralPath (Join-Path $logDir "Shots/$filename") -Algorithm SHA256).Hash
    }
    if(($hashes | Sort-Object -Unique).Count -ne 3){throw "Unchanged style frame $scene"}
}
$digests=[ordered]@{}
foreach($name in 'FullPower.exe','UnityPlayer.dll','FullPower_Data/Managed/Assembly-CSharp.dll','FullPower_Data/resources.assets'){
    $digests[$name]=(Get-FileHash -LiteralPath (Join-Path (Split-Path $exe) $name) -Algorithm SHA256).Hash.ToLowerInvariant()
}
[ordered]@{
    version=$assets[0].Groups[1].Value
    original=[int]$assets[0].Groups[2].Value
    styles=[int]$packs[0].Groups[1].Value
    gemini=[int]$packs[0].Groups[2].Value
    classicLocal=[int]$packs[0].Groups[3].Value
    local=[int]$assets[0].Groups[3].Value
    sounds=[int]$assets[0].Groups[4].Value
    checks=@(Select-String -LiteralPath $log,$resume -Pattern '^CHECK_OK ').Count
    labels=[int]$layout[0].Groups[1].Value
    clicks=[int]$layout[0].Groups[3].Value
    centering=[ordered]@{width=$Width; height=$Height; words=[int]$aligned[0].Groups[3].Value; icons=[int]$aligned[0].Groups[4].Value; controls=[int]$aligned[0].Groups[5].Value; metrics=$metrics}
    frames=@($shots.Name)
    sha256=$digests
} | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $receipt -Encoding utf8
Write-Output $assets[0].Value
Write-Output $layout[0].Value
Write-Output $aligned[0].Value
Write-Output $packs[0].Value
Write-Output "Validated $($shots.Count) fresh captures"
