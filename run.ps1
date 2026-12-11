param(
  [string]$Godot = $env:GODOT_MONO   # путь к Godot_v4.x-stable_mono_win64.exe
)
# Собирает мост и запускает обои: .\run.ps1 -Godot "C:\tools\Godot_v4.7.2-stable_mono_win64.exe"
$ErrorActionPreference = 'Stop'
if (-not $Godot -or -not (Test-Path $Godot)) { throw 'Укажите путь к Godot Mono: .\run.ps1 -Godot <путь> (или переменная GODOT_MONO)' }
$root = $PSScriptRoot
dotnet build "$root\godot\Pepel.csproj" | Out-Null
dotnet build "$root\bridge\PepelBridge.csproj" -c Release | Out-Null
$bridge = Get-ChildItem "$root\bridge\bin\Release" -Recurse -Filter PepelBridge.exe | Select-Object -First 1
Start-Process $bridge.FullName -ArgumentList '--run', "`"$Godot`"", "`"$root\godot`""
'Запущено. Значок Paperwall — в трее.'

