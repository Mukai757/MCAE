param([string]$UnityData = 'C:\Program Files\Unity\Hub\Editor\2022.3.62f3c1\Editor\Data')
$ErrorActionPreference = 'Stop'
$env:UnityData = $UnityData
& dotnet run --project (Join-Path $PSScriptRoot 'WorldTests.csproj') --configuration Release
exit $LASTEXITCODE
