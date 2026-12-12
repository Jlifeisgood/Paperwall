; Inno Setup script. Build: ISCC /DAppVersion=0.2.0 installer.iss  (after release.ps1 has produced dist\Paperwall)
#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif

[Setup]
AppId={{6C1B5C57-5B0E-4E8E-9F0A-PAPERWALL0001}
AppName=Paperwall
AppVersion={#AppVersion}
AppPublisher=shush
AppPublisherURL=https://github.com/Jlifeisgood/Paperwall
DefaultDirName={localappdata}\Programs\Paperwall
DefaultGroupName=Paperwall
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=dist
OutputBaseFilename=Paperwall-Setup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesInstallIn64BitMode=x64compatible
ArchitecturesAllowed=x64compatible
UninstallDisplayIcon={app}\Paperwall.exe
LicenseFile=LICENSE

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "autostart"; Description: "Start Paperwall with Windows"; GroupDescription: "Options:"
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Options:"; Flags: unchecked

[Files]
Source: "dist\Paperwall\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{group}\Paperwall"; Filename: "{app}\Paperwall.exe"
Name: "{userdesktop}\Paperwall"; Filename: "{app}\Paperwall.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Pepel-wallpaper"; ValueData: """{app}\Paperwall.exe"""; Tasks: autostart; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"; ValueType: binary; ValueName: "Pepel-wallpaper"; ValueData: "02 00 00 00 00 00 00 00 00 00 00 00"; Tasks: autostart; Flags: uninsdeletevalue

[Run]
Filename: "schtasks.exe"; Parameters: "/Create /TN ""Paperwall"" /TR ""\""{app}\Paperwall.exe\"""" /SC ONLOGON /DELAY 0000:10 /F"; Flags: runhidden; Tasks: autostart
Filename: "{app}\Paperwall.exe"; Description: "Launch Paperwall"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "schtasks.exe"; Parameters: "/Delete /TN ""Paperwall"" /F"; Flags: runhidden; RunOnceId: "DelTask"
Filename: "{app}\Paperwall.exe"; Parameters: "--restore-ui"; Flags: runhidden; RunOnceId: "RestoreUi"
Filename: "taskkill.exe"; Parameters: "/f /im Paperwall-Wallpaper.exe"; Flags: runhidden; RunOnceId: "KillWallpaper"
Filename: "taskkill.exe"; Parameters: "/f /im Paperwall.exe"; Flags: runhidden; RunOnceId: "KillBridge"

[Code]
function PrepareToInstall(var NeedsRestart: Boolean): String;
var R: Integer;
begin
  // stop a running copy so files can be replaced
  Exec('taskkill.exe', '/f /im Paperwall-Wallpaper.exe', '', SW_HIDE, ewWaitUntilTerminated, R);
  Exec('taskkill.exe', '/f /im Paperwall.exe', '', SW_HIDE, ewWaitUntilTerminated, R);
  Result := '';
end;

