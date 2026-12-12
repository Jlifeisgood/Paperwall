# Generates winget manifests for a published release and prints how to submit them.
# Usage: .\winget\make-manifest.ps1 -Version 0.2.0
param([Parameter(Mandatory)][string]$Version)
$ErrorActionPreference = 'Stop'
$id = 'shush.Paperwall'; $repo = 'Jlifeisgood/Paperwall'
$url = "https://github.com/$repo/releases/download/v$Version/Paperwall-Setup-$Version.exe"
$tmp = Join-Path $env:TEMP "pw-setup-$Version.exe"
Invoke-WebRequest $url -OutFile $tmp
$hash = (Get-FileHash $tmp -Algorithm SHA256).Hash
$out = Join-Path $PSScriptRoot "manifests\s\shush\Paperwall\$Version"; New-Item -ItemType Directory -Force $out | Out-Null
@"
PackageIdentifier: $id
PackageVersion: $Version
DefaultLocale: en-US
ManifestType: version
ManifestVersion: 1.6.0
"@ | Set-Content "$out\$id.yaml" -Encoding utf8
@"
PackageIdentifier: $id
PackageVersion: $Version
PackageLocale: en-US
Publisher: shush
PublisherUrl: https://github.com/Jlifeisgood
PackageName: Paperwall
PackageUrl: https://github.com/$repo
License: MIT
LicenseUrl: https://github.com/$repo/blob/main/LICENSE
ShortDescription: Lightweight live wallpaper for Windows 11 with a liquid album-cover background and synced lyrics.
Tags:
- wallpaper
- live-wallpaper
- lyrics
- godot
ManifestType: defaultLocale
ManifestVersion: 1.6.0
"@ | Set-Content "$out\$id.locale.en-US.yaml" -Encoding utf8
@"
PackageIdentifier: $id
PackageVersion: $Version
InstallerType: inno
Scope: user
InstallerSwitches:
  Silent: /VERYSILENT /NORESTART
  SilentWithProgress: /SILENT /NORESTART
Installers:
- Architecture: x64
  InstallerUrl: $url
  InstallerSha256: $hash
ManifestType: installer
ManifestVersion: 1.6.0
"@ | Set-Content "$out\$id.installer.yaml" -Encoding utf8
"Manifests written to $out"
"Next: validate with 'winget validate $out', then submit with 'wingetcreate submit' or open a PR to microsoft/winget-pkgs (path manifests/s/shush/Paperwall/$Version)."