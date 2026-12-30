# Validate a pair of archives that you just built from your own checkout.
[CmdletBinding()]
param(
    [string]$Unity='C:\Program Files\Unity\Hub\Editor\2022.3.62f3c1\Editor\Unity.exe',
    [switch]$Local,
    [int]$Width=1280,
    [int]$Height=720,
    [switch]$FullSuite
)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$release=Join-Path $root 'Release\1.1.1'
$prefix=if($Local){'能量全满-1.1.1'}else{'MCAE-1.1.1-独立素材'}
$files=@("$prefix-Windows-x64.zip","$prefix-Unity工程.zip")
$sha=Get-Content -LiteralPath (Join-Path $release 'SHA256.txt') -Encoding utf8
foreach($filename in $files){
    $digest=(Get-FileHash -LiteralPath (Join-Path $release $filename) -Algorithm SHA256).Hash.ToLowerInvariant()
    if("$digest  $filename" -cnotin $sha){throw "Checksum mismatch for $filename"}
}
# Use a new workspace, with no pre-existing screenshots, player or editor library.
$work=Join-Path $root ('BuildLogs\Archive-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
[IO.Compression.ZipFile]::ExtractToDirectory((Join-Path $release $files[1]), $work)
$playerDir=Join-Path $work 'Release\1.1.1'
[IO.Compression.ZipFile]::ExtractToDirectory((Join-Path $release $files[0]), $playerDir)
Write-Output "Fresh archive test in $work"
foreach($name in 'FullPower\Assets\Startup.unity','FullPower\ProjectSettings\ProjectVersion.txt','Tools\Fixtures\legacy-0.9.json','Docs\coast.png','Docs\packs.png','Docs\material-index.png','Tools\CheckGallery.cjs','Tools\pack_gallery.html','开发说明.md','游玩指南.md','验收报告.md','Release\1.1.1\FullPower\FullPower.exe','Release\1.1.1\FullPower\游玩指南.html'){
    if(!(Test-Path -LiteralPath (Join-Path $work $name))){throw "Missing $name in archive"}
}
foreach($name in 'FullPower\Assets\Resources\ClassicLocal','经典材质来源.tsv','Release\1.1.1\FullPower\经典材质来源.tsv','FullPower\Assets\Resources\Pixels','FullPower\Assets\Resources\SFX','材质来源.tsv','Release\1.1.1\FullPower\材质来源.tsv'){
    if([bool](Test-Path -LiteralPath (Join-Path $work $name)) -ne [bool]$Local){throw "Wrong assets in archive - $name"}
}
foreach($name in 'BuildLogs','FullPower\Library','ArtDrop','.git','Worlds'){
    if(Test-Path -LiteralPath (Join-Path $work $name)){throw "Unexpected personal or generated file - $name"}
}
$guide=Get-Content -LiteralPath (Join-Path $work 'Release\1.1.1\FullPower\游玩指南.html') -Raw -Encoding utf8
if([regex]::Matches($guide,'<section id="part\d+">').Count -ne 14 -or
   [regex]::Matches($guide,'src="data:image/png;base64,').Count -ne 14 -or
   $guide -match 'src="https?://|href="file:|<script'){throw 'The offline guide failed verification'}
foreach($matchesImage in [regex]::Matches($guide,'src="data:image/png;base64,([^"]+)"')){
    $data=[Convert]::FromBase64String($matchesImage.Groups[1].Value)
    if ($data.Length -lt 32000 -or [BitConverter]::ToString($data,0,8) -ne '89-50-4E-47-0D-0A-1A-0A') {throw "Corrupt embedded screenshot"}
}
$gallery=Get-Content -LiteralPath (Join-Path $work 'Release\1.1.1\FullPower\材质对比.html') -Raw -Encoding utf8
if([regex]::Matches($gallery,'data:image/png;base64,').Count -ne 27 -or $gallery -match '@@FRAMES@@|@@RATIO@@|src="https?://'){throw 'Missing pack imagery'}
# Check the packaged code and run the exact player extracted from the ZIP.
$test=Join-Path $work 'Tools\Test.ps1'
$testArgs=@('-Unity',$Unity,'-Player','-Width',$Width,'-Height',$Height)
if($FullSuite){$testArgs+='-Large'}else{$testArgs+='-Quick'}
& pwsh -NoProfile -File $test @testArgs
if($LASTEXITCODE -ne 0){throw 'Archive test failed'}
$qa=Get-Content -LiteralPath (Join-Path $work 'BuildLogs\PlayerQA.json') -Raw -Encoding utf8 | ConvertFrom-Json
if($qa.original -lt 239 -or $qa.clicks -lt 70 -or $qa.checks -lt 861 -or $qa.centering.controls -lt 9 -or $qa.centering.words -lt 936 -or $qa.centering.icons -lt 699 -or $qa.styles -ne 3 -or $qa.gemini -ne 239){throw 'Player test coverage regressed'}
if(($Local -and ($qa.local -ne 106 -or $qa.classicLocal -ne 127 -or $qa.sounds -ne 11)) -or
   (!$Local -and ($qa.local -ne 0 -or $qa.classicLocal -ne 0 -or $qa.sounds -ne 0))){throw 'Incorrect player edition'}
Write-Output "Archive verification passed. $prefix at $Width x $Height. $($qa.checks) checks, $($qa.clicks) clicks."
