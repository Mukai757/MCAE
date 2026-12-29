param([string]$UnityData='C:\Program Files\Unity\Hub\Editor\2022.3.62f3c1\Editor\Data')
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$logdir=Join-Path $root 'BuildLogs'
New-Item -ItemType Directory -Force -Path $logdir | Out-Null
$managed="$UnityData\Managed\UnityEngine"
$package="$UnityData\MonoBleedingEdge\lib\mono\4.5"
$references=Get-ChildItem -LiteralPath $managed -Filter 'UnityEngine*.dll' | ForEach-Object {"/r:$($_.FullName)"}
$references+=@("/r:$package\mscorlib.dll","/r:$package\System.dll","/r:$package\System.Core.dll","/r:$package\Facades\netstandard.dll")
$sources=Get-ChildItem -LiteralPath "$root\FullPower\Assets\Game" -Recurse -Filter '*.cs' | ForEach-Object {$_.FullName}
& dotnet 'C:\Program Files\dotnet\sdk\8.0.201\Roslyn\bincore\csc.dll' /nologo /langversion:9 /nostdlib /target:library "/out:$logdir\QuickTest.dll" @references @sources
exit $LASTEXITCODE
