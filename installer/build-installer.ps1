param(
    [string]$Iscc = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    # Also build Tarichon-Portable.zip
    [switch]$All
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$src = Join-Path $root 'src\HebrewTaskbarWidget.SettingsRecovery'
$output = Join-Path $PSScriptRoot 'Output'
$staging = Join-Path $output 'staging'
$iss = Join-Path $PSScriptRoot 'Tarichon-Setup.iss'

[xml]$csproj = Get-Content (Join-Path $src 'HebrewTaskbarWidget.csproj')
$version = ($csproj.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1).Version

# Native AOT (the settings launcher) finds the C++ linker through vswhere
$vsInstaller = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer"
if ((Test-Path $vsInstaller) -and ($env:PATH -notlike "*$vsInstaller*")) { $env:PATH += ";$vsInstaller" }

if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }

# Self-contained (.NET + Windows App SDK) as set in the csproj. Never --no-build: the .pri would be missing.
dotnet publish (Join-Path $src 'HebrewTaskbarWidget.csproj') -c Release -r win-x64 -p:Platform=x64 -o (Join-Path $staging 'app')
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed (main app)' }
if (-not (Test-Path (Join-Path $staging 'app\HebrewTaskbarWidget.pri'))) { throw 'HebrewTaskbarWidget.pri missing from publish output' }

dotnet publish (Join-Path $src 'HebrewTaskbarWidget.SettingsRecovery.csproj') -c Release -r win-x64 -o (Join-Path $staging 'settings')
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed (settings launcher)' }

$defines = @("/DMyAppVersion=$version", "/DMainFilesDir=$staging\app", "/DSettingsFilesDir=$staging\settings")

& $Iscc @defines $iss
if ($LASTEXITCODE -ne 0) { throw 'ISCC failed' }

if ($All) {
    $portable = Join-Path $staging 'portable'
    New-Item -ItemType Directory $portable | Out-Null
    Copy-Item (Join-Path $staging 'app\*') $portable -Recurse
    Copy-Item (Join-Path $staging 'settings\HebrewTaskbarWidgetSettings.exe') $portable
    Get-ChildItem $portable -Filter *.pdb -Recurse | Remove-Item
    $zip = Join-Path $output 'Tarichon-Portable.zip'
    if (Test-Path $zip) { Remove-Item $zip }
    # .NET ZipFile keeps Hebrew file names intact (Compress-Archive in PS 5.1 can garble them)
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory($portable, $zip, 'Optimal', $false, [System.Text.Encoding]::UTF8)
}

Remove-Item $staging -Recurse -Force
Get-ChildItem $output -File
