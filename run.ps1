param(
  [string]$Godot = $env:GODOT_MONO   # path to Godot_v4.x-stable_mono_win64.exe
)
# Builds the bridge and starts the wallpaper: .\run.ps1 -Godot "C:\tools\Godot_v4.7.2-stable_mono_win64.exe"
$ErrorActionPreference = 'Stop'
if (-not $Godot -or -not (Test-Path $Godot)) { throw 'Specify the path to Godot Mono: .\run.ps1 -Godot <путь> (or set GODOT_MONO)' }
$root = $PSScriptRoot
dotnet build "$root\godot\Pepel.csproj" | Out-Null
dotnet build "$root\bridge\PepelBridge.csproj" -c Release | Out-Null
$bridge = Get-ChildItem "$root\bridge\bin\Release" -Recurse -Filter PepelBridge.exe | Select-Object -First 1
Start-Process $bridge.FullName -ArgumentList '--run', "`"$Godot`"", "`"$root\godot`""
'Started. The Paperwall tray icon is in the notification area.'

