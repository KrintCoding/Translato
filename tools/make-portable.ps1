param(
    [Parameter(Mandatory)][string]$Version,
    [string]$PublishDir,
    [string]$OutDir
)

$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = (Resolve-Path (Join-Path $here "..")).Path
if (-not $PublishDir) { $PublishDir = Join-Path $root "artifacts\publish" }
if (-not $OutDir) { $OutDir = Join-Path $root "artifacts\installer" }

$stage = Join-Path ([IO.Path]::GetTempPath()) "Translato-portable-$([guid]::NewGuid().ToString('N'))"
$top = Join-Path $stage "Translato"

New-Item -ItemType Directory -Force (Join-Path $top "app") | Out-Null
Copy-Item -Path (Join-Path $PublishDir "*") -Destination (Join-Path $top "app") -Recurse

$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /target:winexe /optimize+ /platform:anycpu `
    "/out:$(Join-Path $top 'Translato.exe')" `
    "/win32icon:$(Join-Path $root 'src\Translato\Assets\AppIcon.ico')" `
    (Join-Path $root "src\Launcher\Launcher.cs")
if ($LASTEXITCODE -ne 0) { throw "Launcher build failed" }

Copy-Item (Join-Path $root "LICENSE") (Join-Path $top "LICENSE.txt")
Copy-Item (Join-Path $root "THIRD-PARTY-NOTICES.md") $top

New-Item -ItemType Directory -Force $OutDir | Out-Null
$zip = Join-Path $OutDir "Translato-$Version-Portable-x64.zip"
Remove-Item $zip -Force -ErrorAction SilentlyContinue
Compress-Archive -Path $top -DestinationPath $zip
Remove-Item $stage -Recurse -Force
Write-Host "Portable: $zip"
