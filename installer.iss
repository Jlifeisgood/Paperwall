; Inno Setup script. Build: ISCC /DAppVersion=0.2.0 installer.iss  (after release.ps1 has produced dist\Paperwall)
#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif

; ISCC /DPreview installer.iss builds a small copy with another name to look at the window: it stops and starts nothing
[Setup]
#ifdef Preview
AppId={{6C1B5C57-5B0E-4E8E-9F0A-PAPERWALLTEST}
#else
AppId={{6C1B5C57-5B0E-4E8E-9F0A-PAPERWALL0001}
#endif
AppName=Paperwall
AppVersion={#AppVersion}
AppPublisher=shush
AppPublisherURL=https://github.com/Jlifeisgood/Paperwall
#ifdef Preview
DefaultDirName={src}\Paperwall
Uninstallable=no
#else
DefaultDirName={localappdata}\Programs\Paperwall
#endif
DefaultGroupName=Paperwall
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=dist
#ifdef Preview
OutputBaseFilename=preview
Compression=zip/1
#else
OutputBaseFilename=Paperwall-Setup-{#AppVersion}
Compression=lzma2
#endif
SolidCompression=yes
WizardStyle=modern dark
SetupIconFile=installer\paperwall.ico
SetupMutex=PaperwallSetup
; the running copy is closed below, in PrepareToInstall; the search of Windows for other programs only froze the window for 2 s
CloseApplications=no
ArchitecturesInstallIn64BitMode=x64compatible
ArchitecturesAllowed=x64compatible
UninstallDisplayIcon={app}\Paperwall.exe

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"
Name: "uz"; MessagesFile: "compiler:Default.isl,installer\Uzbek.isl"

[CustomMessages]
uTag=Live wallpaper that listens to music with you
uAuto=Start with Windows
uDesk=Desktop shortcut
uGo=Install
uUpd=Update
uDir=change
uDirAsk=Where to install Paperwall?
uBusy=Installing
uTip1=The background is painted with the cover of your song
uTip2=Eleven ways to show the lyrics, a new one for every song
uTip3=In games the wallpaper stops and does not take resources
uTip4=The player panel is right on the desktop, at the bottom
uDone=Done
uHint=Minimize the windows and play a song
uRun=Launch
uClose=Close
ru.uTag=Живые обои, которые слушают музыку вместе с вами
ru.uAuto=Запускать вместе с Windows
ru.uDesk=Ярлык на рабочем столе
ru.uGo=Установить
ru.uUpd=Обновить
ru.uDir=изменить
ru.uDirAsk=Куда установить Paperwall?
ru.uBusy=Устанавливаю
ru.uTip1=Фон рисуется цветами обложки вашей песни
ru.uTip2=Одиннадцать видов текста песни, для каждой песни новый
ru.uTip3=Во время игры обои останавливаются и не мешают
ru.uTip4=Панель плеера прямо на рабочем столе, внизу
ru.uDone=Готово
ru.uHint=Сверните окна и включите песню
ru.uRun=Запустить
ru.uClose=Закрыть
uz.uTag=Siz bilan birga musiqa tinglaydigan jonli fon rasmi
uz.uAuto=Windows bilan birga ishga tushirish
uz.uDesk=Ish stolida yorliq
uz.uGo=O‘rnatish
uz.uUpd=Yangilash
uz.uDir=o‘zgartirish
uz.uDirAsk=Paperwall qayerga o‘rnatilsin?
uz.uBusy=O‘rnatilmoqda
uz.uTip1=Fon qo‘shig‘ingiz muqovasi ranglarida chiziladi
uz.uTip2=Qo‘shiq matnining o‘n bir ko‘rinishi, har qo‘shiqqa yangisi
uz.uTip3=O‘yin paytida fon rasmi to‘xtaydi va xalaqit bermaydi
uz.uTip4=Pleyer paneli ish stolining o‘zida, pastda
uz.uDone=Tayyor
uz.uHint=Oynalarni yig‘ing va qo‘shiq yoqing
uz.uRun=Ishga tushirish
uz.uClose=Yopish
tr.uTag=Müziği sizinle birlikte dinleyen canlı duvar kağıdı
tr.uAuto=Windows ile başlat
tr.uDesk=Masaüstü kısayolu
tr.uGo=Yükle
tr.uUpd=Güncelle
tr.uDir=değiştir
tr.uDirAsk=Paperwall nereye yüklensin?
tr.uBusy=Yükleniyor
tr.uTip1=Arka plan şarkınızın kapak renkleriyle çizilir
tr.uTip2=Şarkı sözleri için on bir görünüm, her şarkıya yenisi
tr.uTip3=Oyun sırasında duvar kağıdı durur ve kaynak kullanmaz
tr.uTip4=Oynatıcı paneli masaüstünde, altta
tr.uDone=Hazır
tr.uHint=Pencereleri küçültün ve bir şarkı açın
tr.uRun=Başlat
tr.uClose=Kapat
es.uTag=Fondo animado que escucha la música contigo
es.uAuto=Iniciar con Windows
es.uDesk=Acceso directo en el escritorio
es.uGo=Instalar
es.uUpd=Actualizar
es.uDir=cambiar
es.uDirAsk=¿Dónde instalar Paperwall?
es.uBusy=Instalando
es.uTip1=El fondo se pinta con los colores de la portada
es.uTip2=Once formas de mostrar la letra, una nueva en cada canción
es.uTip3=Durante los juegos el fondo se detiene y no gasta recursos
es.uTip4=El panel del reproductor está en el escritorio, abajo
es.uDone=Listo
es.uHint=Minimiza las ventanas y pon una canción
es.uRun=Abrir
es.uClose=Cerrar
de.uTag=Live-Hintergrund, der mit dir Musik hört
de.uAuto=Mit Windows starten
de.uDesk=Desktopverknüpfung
de.uGo=Installieren
de.uUpd=Aktualisieren
de.uDir=ändern
de.uDirAsk=Wohin soll Paperwall installiert werden?
de.uBusy=Wird installiert
de.uTip1=Der Hintergrund nimmt die Farben des Covers an
de.uTip2=Elf Arten, den Songtext zu zeigen, bei jedem Song eine neue
de.uTip3=Beim Spielen pausiert der Hintergrund und braucht keine Leistung
de.uTip4=Die Steuerung liegt direkt auf dem Desktop, unten
de.uDone=Fertig
de.uHint=Fenster minimieren und einen Song abspielen
de.uRun=Starten
de.uClose=Schließen
fr.uTag=Un fond d’écran animé qui écoute la musique avec vous
fr.uAuto=Démarrer avec Windows
fr.uDesk=Raccourci sur le bureau
fr.uGo=Installer
fr.uUpd=Mettre à jour
fr.uDir=modifier
fr.uDirAsk=Où installer Paperwall ?
fr.uBusy=Installation
fr.uTip1=Le fond prend les couleurs de la pochette
fr.uTip2=Onze façons d’afficher les paroles, une nouvelle à chaque chanson
fr.uTip3=Pendant les jeux, le fond s’arrête et ne consomme rien
fr.uTip4=Le lecteur est directement sur le bureau, en bas
fr.uDone=Terminé
fr.uHint=Réduisez les fenêtres et lancez une chanson
fr.uRun=Lancer
fr.uClose=Fermer

[Tasks]
Name: "autostart"; Description: "{cm:uAuto}"
Name: "desktopicon"; Description: "{cm:uDesk}"; Flags: unchecked

[Files]
; first in the archive, so that the window opens without unpacking the program
Source: "installer\frames\f*.jpg"; Flags: dontcopy noencryption
Source: "installer\sounds\*.wav"; Flags: dontcopy noencryption
#ifdef Preview
Source: "installer\frames\f*.jpg"; DestDir: "{app}"; Flags: ignoreversion
#else
Source: "dist\Paperwall\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion
#endif

#ifndef Preview
[Icons]
Name: "{group}\Paperwall"; Filename: "{app}\Paperwall.exe"
Name: "{userdesktop}\Paperwall"; Filename: "{app}\Paperwall.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Pepel-wallpaper"; ValueData: """{app}\Paperwall.exe"""; Tasks: autostart; Flags: uninsdeletevalue

[Run]
; through cmd: the first start of a new exe waits for the antivirus, and that wait must not freeze the window
Filename: "{cmd}"; Parameters: "/s /c """"{app}\Paperwall.exe"" --autostart-on"""; Flags: runhidden; Tasks: autostart
Filename: "{app}\Paperwall.exe"; Description: "{cm:uRun}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\schtasks.exe"; Parameters: "/Delete /TN ""Paperwall"" /F"; Flags: runhidden; RunOnceId: "DelTask"
Filename: "{app}\Paperwall.exe"; Parameters: "--restore-ui"; Flags: runhidden; RunOnceId: "RestoreUi"
Filename: "{sys}\taskkill.exe"; Parameters: "/f /im Paperwall-Wallpaper.exe"; Flags: runhidden; RunOnceId: "KillWallpaper"
Filename: "{sys}\taskkill.exe"; Parameters: "/f /im Paperwall.exe"; Flags: runhidden; RunOnceId: "KillBridge"

[UninstallDelete]
Type: filesandordirs; Name: "{localappdata}\Pepel\align-tmp"
#endif

#include "installer\ui.iss"

[Code]
procedure Kill(Name: String);
var R: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/f /im ' + Name, '', SW_HIDE, ewWaitUntilTerminated, R);
end;

// true when the program file is free: a process holds its file for a moment after it was stopped
function Free(Name: String): Boolean;
var F: TFileStream;
begin
  Result := True;
  if not FileExists(ExpandConstant('{app}\') + Name) then exit;
  try
    F := TFileStream.Create(ExpandConstant('{app}\') + Name, fmOpenReadWrite or fmShareExclusive);
    F.Free;
  except
    Result := False;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var I: Integer;
begin
  Result := '';
#ifdef Preview
  if ExpandConstant('{param:FAIL|0}') = '1' then Result := 'Test message: files are busy'; if ExpandConstant('{param:WAIT|0}') = '1' then for I := 1 to 10 do UiWait(250); exit;
#endif
  // stop a running copy so files can be replaced; the bridge goes first, or it would start the wallpaper again
  for I := 1 to 40 do
  begin
    Kill('Paperwall.exe');
    Kill('Paperwall-Wallpaper.exe');
    if Free('Paperwall.exe') and Free('Paperwall-Wallpaper.exe') then break;
    Sleep(250);
  end;
end;

procedure InitializeWizard; begin UiStart; end;
procedure DeinitializeSetup; begin UiStop; end;
function ShouldSkipPage(PageID: Integer): Boolean; begin Result := UiSkip(PageID); end;
procedure CurPageChanged(CurPageID: Integer); begin UiPage(CurPageID); end;
function NextButtonClick(CurPageID: Integer): Boolean; begin Result := True; UiNext(CurPageID); end;
#ifdef Preview
type TMsgRec = record W, M, WP, LP, T: Longword; X, Y: Integer; end;
function PeekMsg(var M: TMsgRec; W, A, B, R: Longword): Bool; external 'PeekMessageW@user32.dll stdcall';
function DispMsg(var M: TMsgRec): Longword; external 'DispatchMessageW@user32.dll stdcall';
procedure Pump(Ms: Longword); var M: TMsgRec; T: Longword; begin T := UiTicks; while UiTicks - T < Ms do begin while PeekMsg(M, 0, 0, 0, 1) do DispMsg(M); Sleep(5); end; end;
procedure CurStepChanged(S: TSetupStep); var I: Integer; begin if S = ssInstall then begin UiPage(wpInstalling); WizardForm.ProgressGauge.Max := 1000; for I := 1 to 120 do begin WizardForm.ProgressGauge.Position := I * 8; Pump(45); end; end; end;
#endif
