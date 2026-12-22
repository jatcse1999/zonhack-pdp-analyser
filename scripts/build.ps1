[CmdletBinding()]
param([string]$Version='4.4.1')
$ErrorActionPreference='Stop'
if($Version -notmatch '^\d+\.\d+\.\d+$'){throw 'Use a version such as 4.4.1'}
$root=Split-Path $PSScriptRoot -Parent
dotnet publish (Join-Path $root 'Source\App\PDP.csproj') -c Release -r win-x64 --self-contained false "-p:Version=$Version" -p:UpdateRepository=jatcse1999/zonhack-pdp-analyser -o (Join-Path $root 'build\app')
if($LASTEXITCODE){throw 'App build failed'}
dotnet build (Join-Path $root 'Source\TeamServer\TeamServer.csproj') -c Release
if($LASTEXITCODE){throw 'Server build failed'}

