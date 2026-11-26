# Builds TorpedoVisuals.dll with the C# compiler that ships with Windows (.NET Framework 4.x, C# 5).
# Usage:  powershell -ExecutionPolicy Bypass -File build.ps1 [-GameDir "<Nuclear Option folder>"]
param(
    [string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option',
    [string]$OutDir = (Join-Path (Split-Path -Parent $PSScriptRoot) 'dist\TorpedoVisuals')
)
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe not found at $csc" }
$managed = Join-Path $GameDir 'NuclearOption_Data\Managed'
$core = Join-Path $GameDir 'BepInEx\core'
if (-not (Test-Path (Join-Path $managed 'Assembly-CSharp.dll'))) { throw "Game assemblies not found under $managed" }

$refs = @(
    (Join-Path $managed 'mscorlib.dll'),
    (Join-Path $managed 'System.dll'),
    (Join-Path $managed 'System.Core.dll'),
    (Join-Path $managed 'netstandard.dll'),
    (Join-Path $managed 'Assembly-CSharp.dll'),
    (Join-Path $managed 'Mirage.dll'),
    (Join-Path $core 'BepInEx.dll'),
    (Join-Path $core '0Harmony.dll')
)
$refs += Get-ChildItem -LiteralPath $managed -Filter 'UnityEngine*.dll' | ForEach-Object { $_.FullName }

New-Item -ItemType Directory -Force $OutDir | Out-Null
$out = Join-Path $OutDir 'TorpedoVisuals.dll'
$src = Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | ForEach-Object { $_.FullName }

$cscArgs = @('/nologo', '/noconfig', '/nostdlib+', '/target:library', '/optimize+', '/debug-', '/warn:3',
             '/nowarn:1701,1702', "/out:$out")
foreach ($r in $refs) { $cscArgs += "/reference:$r" }
$cscArgs += $src

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }
$item = Get-Item $out
"Built $($item.FullName) ($($item.Length) bytes)"
