param(
    [switch]$Package,
    [string]$ValheimDir = 'C:\Program Files (x86)\Steam\steamapps\common\Valheim',
    [string]$BepInExDir = "$env:APPDATA\com.kesomannen.gale\valheim\profiles\Default\BepInEx",
    [string]$Csc = 'C:\Program Files (x86)\Microsoft Visual Studio\18\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe'
)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$managed = Join-Path $ValheimDir 'valheim_Data\Managed'
$refs = @(
    "$managed\mscorlib.dll", "$managed\netstandard.dll", "$managed\System.dll", "$managed\System.Core.dll",
    "$managed\UnityEngine.dll", "$managed\UnityEngine.CoreModule.dll",
    "$managed\assembly_valheim.dll", "$managed\assembly_utils.dll",
    (Join-Path $BepInExDir 'core\BepInEx.dll'), (Join-Path $BepInExDir 'core\0Harmony.dll'),
    (Get-ChildItem (Join-Path $BepInExDir 'plugins') -Recurse -Filter Jotunn.dll | Select-Object -First 1).FullName
)
foreach ($r in $refs) { if (-not (Test-Path $r)) { throw "Missing reference: $r" } }
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
$rsp = Join-Path $dist 'build.rsp'
@('-nologo', '-target:library', "-out:$dist\TollboundExtraCargo.dll", '-nostdlib+', '-langversion:7.3', '-debug-') +
    ($refs | ForEach-Object { "-r:`"$_`"" }) + "`"$root\src\TollboundExtraCargo.cs`"" | Set-Content $rsp -Encoding ascii
& $Csc "@$rsp"
if ($LASTEXITCODE -ne 0) { throw "Compile failed ($LASTEXITCODE)" }
Write-Host "Built $dist\TollboundExtraCargo.dll"

if ($Package) {
    $pkg = Join-Path $root 'package'
    foreach ($f in 'manifest.json', 'README.md', 'CHANGELOG.md', 'icon.png') {
        if (-not (Test-Path (Join-Path $pkg $f))) { throw "package\$f is missing" }
    }
    $version = (Get-Content (Join-Path $pkg 'manifest.json') -Raw | ConvertFrom-Json).version_number
    $stage = Join-Path $dist 'stage'
    Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue
    New-Item -ItemType Directory $stage | Out-Null
    Copy-Item "$dist\TollboundExtraCargo.dll" $stage
    foreach ($f in 'manifest.json', 'README.md', 'CHANGELOG.md', 'icon.png') { Copy-Item (Join-Path $pkg $f) $stage }
    $zip = Join-Path $dist "Scooby_Drew902-TollboundExtraCargo-$version.zip"
    Remove-Item $zip -ErrorAction SilentlyContinue
    Compress-Archive -Path "$stage\*" -DestinationPath $zip
    Remove-Item $stage -Recurse -Force
    Write-Host "Packaged $zip"
}
