# Runs only test worlds. No existing player saves are opened.
[CmdletBinding()]
param(
    [string]$Unity='C:\Program Files\Unity\Hub\Editor\2022.3.62f3c1\Editor\Unity.exe',
    [switch]$Quick,
    [switch]$Large,
    [switch]$Build,
    [switch]$Player,
    [int]$Width=1440,
    [int]$Height=810
)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$data=Join-Path (Split-Path -Parent $Unity) 'Data'
$logDir=Join-Path $root 'BuildLogs\Tests'
$traces=Join-Path $logDir 'traces'
New-Item -ItemType Directory -Path $logDir -Force | Out-Null
$clock=[Diagnostics.Stopwatch]::StartNew()
function Invoke-GameCheck {
    param([string]$Project,[string]$Label,[string[]]$ProgramArguments=@(),[string[]]$BuildArguments=@())
    $path=Join-Path $PSScriptRoot $Project
    $log=Join-Path $logDir "$Label.log"
    Write-Host "Running $Label"
    & dotnet run --project $path -c Release "-p:UnityData=$data" @BuildArguments -- @ProgramArguments 2>&1 |
        Tee-Object -FilePath $log | Out-Null
    if($LASTEXITCODE -ne 0){
        Get-Content -LiteralPath $log -Tail 24
        throw "Check failed in $Label. See $log"
    }
    Get-Content -LiteralPath $log -Tail 2
}
function Invoke-CampaignCheck {
    param([string]$Label,[string[]]$Route)
    Invoke-GameCheck -Project CampaignTests -Label $Label -ProgramArguments ($Route+@('--out',$traces))
}
& pwsh -NoProfile -File (Join-Path $PSScriptRoot 'Check.ps1') -UnityData $data
if($LASTEXITCODE -ne 0){throw 'The Unity source failed to compile'}
foreach($project in 'SimTests','SurvivalTests','IndustryTests','WorldTests'){
    Invoke-GameCheck -Project $project -Label $project
}
$seeds=if($Quick){@('411')}else{@('411','1450','3377','0','20261229')}
Invoke-CampaignCheck -Label 'industrial' -Route @($seeds)
Invoke-CampaignCheck -Label 'classic' -Route (@('--classic')+@($seeds))
if(!$Quick){
    foreach($mode in 'trade','ramp'){
        Invoke-CampaignCheck -Label "industrial-$mode" -Route @("--$mode",'411','1450','3377')
        Invoke-CampaignCheck -Label "classic-$mode" -Route @('--classic',"--$mode",'411','1450')
    }
    Invoke-CampaignCheck -Label 'industrial-lean' -Route @('--lean','411')
    Invoke-CampaignCheck -Label 'classic-lean' -Route @('--classic','--lean','411')
}
if(!$Quick -or $Large){
    $geology=@()
    if($Large){$geology=@('--large')}
    Invoke-GameCheck -Project WorldTests -Label 'geology' -BuildArguments @('-p:GeologyAudit=true','-p:CheckUI=true') -ProgramArguments $geology
}
if($Build){
    & pwsh -NoProfile -File (Join-Path $PSScriptRoot 'Build.ps1') -Unity $Unity
    if($LASTEXITCODE -ne 0){throw 'The Windows build failed'}
}
if($Player){
    & pwsh -NoProfile -File (Join-Path $PSScriptRoot 'Playtest.ps1') -Width $Width -Height $Height
    if($LASTEXITCODE -ne 0){throw 'The player check failed'}
}
$clock.Stop()
Write-Output ("All requested checks passed in {0:n1} s. Logs in {1}" -f $clock.Elapsed.TotalSeconds,$logDir)
