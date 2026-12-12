param(
  [Parameter(Mandatory)] [string]$Godot,       # Godot_v4.7.2-stable_mono_win64_console.exe
  [Parameter(Mandatory)] [string]$Templates,   # папка с распакованными шаблонами экспорта (windows_release_x86_64.exe внутри)
  [string]$Version = '0.1.0',
  [string]$Iscc = ''
)
# Собирает релиз: Paperwall-<версия>-win64.zip (мост + обои, ничего устанавливать не нужно)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot; $dist = Join-Path $root "dist\Paperwall"
if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
New-Item -ItemType Directory -Force $dist | Out-Null
$tpl = (Join-Path $Templates 'windows_release_x86_64.exe').Replace('\','/')
@"
[preset.0]

name="Windows"
platform="Windows Desktop"
runnable=true
advanced_options=false
dedicated_server=false
custom_features=""
export_filter="all_resources"
include_filter=""
exclude_filter=""
export_path=""
script_export_mode=2

[preset.0.options]

custom_template/debug=""
custom_template/release="$tpl"
binary_format/embed_pck=true
binary_format/architecture="x86_64"
debug/export_console_wrapper=0
application/modify_resources=false
dotnet/include_scripts_content=false
dotnet/include_debug_symbols=false
dotnet/embed_build_outputs=false
"@ | ForEach-Object { [IO.File]::WriteAllText((Join-Path $root 'godot\export_presets.cfg'), $_, (New-Object Text.UTF8Encoding $false)) }
dotnet build "$root\godot\Pepel.csproj" | Out-Null
& $Godot --headless --path "$root\godot" --export-release "Windows" "$dist\Paperwall-Wallpaper.exe"
if (-not (Test-Path "$dist\Paperwall-Wallpaper.exe")) { throw 'Экспорт Godot не создал exe' }
dotnet publish "$root\bridge\PepelBridge.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o "$root\dist\bridge-tmp" | Out-Null
Move-Item "$root\dist\bridge-tmp\PepelBridge.exe" "$dist\Paperwall.exe" -Force
Remove-Item "$root\dist\bridge-tmp" -Recurse -Force
Copy-Item "$root\LICENSE","$root\README.md" $dist
Copy-Item "$root\settings.example.json" $dist -ErrorAction SilentlyContinue
$zip = Join-Path $root "dist\Paperwall-$Version-win64.zip"
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path $dist -DestinationPath $zip
"Готово: $zip ({0:N0} МБ)" -f ((Get-Item $zip).Length / 1MB)
if (-not $Iscc) { $c = Get-Command ISCC.exe -ErrorAction SilentlyContinue; if ($c) { $Iscc = $c.Source } }
if ($Iscc -and (Test-Path $Iscc)) {
  & $Iscc "/DAppVersion=$($Version.TrimStart('v'))" "$root\installer.iss" | Out-Null
  Get-ChildItem "$root\dist\Paperwall-Setup-*.exe" | ForEach-Object { "Installer: $($_.FullName) ({0:N0} MB)" -f ($_.Length / 1MB) }
}