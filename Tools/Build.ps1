param([string]$Unity='C:\Program Files\Unity\Hub\Editor\2022.3.62f3c1\Editor\Unity.exe')
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$project=Join-Path $root 'FullPower'
$logdir=Join-Path $root 'BuildLogs'
New-Item -ItemType Directory -Force -Path $logdir | Out-Null
$log=Join-Path $logdir 'Ship.log'
$proc=Start-Process -FilePath $Unity -WindowStyle Hidden -PassThru -Wait -ArgumentList "-batchmode -nographics -quit -projectPath `"$project`" -executeMethod Ship.Build -logFile `"$log`""
Get-Content -LiteralPath $log -Encoding UTF8 | Select-String 'error CS|error [0-9]|BuildFailed|warning CS|failed|FULLPOWER_BUILD_OK|Scripts have compiler errors|Shader error' | ForEach-Object {$_.Line}
if ($proc.ExitCode -ne 0 -or !(Select-String -Path $log -Pattern 'FULLPOWER_BUILD_OK' -Quiet)) { throw "Unity build failed: $log" }
