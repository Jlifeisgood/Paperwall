; The animated window of the installer. It is painted over the ordinary Inno Setup wizard with GDI+ (a part of Windows: no DLL of our own),
; the ordinary buttons stay underneath for the keyboard and screen readers. If anything fails, or a high-contrast theme is on, the ordinary wizard is shown.
[Code]
type
  TGdiStart = record Version: Longword; Callback: Longword; NoThread: Longword; NoCodecs: Longword; end;
  TPtF = record X, Y: Single; end;
  TRcF = record X, Y, W, H: Single; end;
  TPnt = record X, Y: Integer; end;
  TContrast = record Size, Flags, Scheme: Longword; end;

function GdiplusStartup(var Token: Longword; const Inp: TGdiStart; Outp: Longword): Integer; external 'GdiplusStartup@gdiplus.dll stdcall delayload';
procedure GdiplusShutdown(Token: Longword); external 'GdiplusShutdown@gdiplus.dll stdcall delayload';
function GdipCreateFromHDC(DC: Longword; var G: Longword): Integer; external 'GdipCreateFromHDC@gdiplus.dll stdcall delayload';
function GdipDeleteGraphics(G: Longword): Integer; external 'GdipDeleteGraphics@gdiplus.dll stdcall delayload';
function GdipSetSmoothingMode(G: Longword; M: Integer): Integer; external 'GdipSetSmoothingMode@gdiplus.dll stdcall delayload';
function GdipSetTextRenderingHint(G: Longword; M: Integer): Integer; external 'GdipSetTextRenderingHint@gdiplus.dll stdcall delayload';
function GdipSetInterpolationMode(G: Longword; M: Integer): Integer; external 'GdipSetInterpolationMode@gdiplus.dll stdcall delayload';
function GdipSetPixelOffsetMode(G: Longword; M: Integer): Integer; external 'GdipSetPixelOffsetMode@gdiplus.dll stdcall delayload';
function GdipLoadImageFromFile(F: String; var Img: Longword): Integer; external 'GdipLoadImageFromFile@gdiplus.dll stdcall delayload';
function GdipDisposeImage(Img: Longword): Integer; external 'GdipDisposeImage@gdiplus.dll stdcall delayload';
function GdipDrawImageRectI(G, Img: Longword; X, Y, W, H: Integer): Integer; external 'GdipDrawImageRectI@gdiplus.dll stdcall delayload';
function GdipCreateSolidFill(C: Longword; var B: Longword): Integer; external 'GdipCreateSolidFill@gdiplus.dll stdcall delayload';
function GdipCreateLineBrush(const P1, P2: TPtF; C1, C2: Longword; Wrap: Integer; var B: Longword): Integer; external 'GdipCreateLineBrush@gdiplus.dll stdcall delayload';
function GdipDeleteBrush(B: Longword): Integer; external 'GdipDeleteBrush@gdiplus.dll stdcall delayload';
function GdipFillEllipse(G, B: Longword; X, Y, W, H: Single): Integer; external 'GdipFillEllipse@gdiplus.dll stdcall delayload';
function GdipCreatePath(Mode: Integer; var P: Longword): Integer; external 'GdipCreatePath@gdiplus.dll stdcall delayload';
function GdipDeletePath(P: Longword): Integer; external 'GdipDeletePath@gdiplus.dll stdcall delayload';
function GdipAddPathArc(P: Longword; X, Y, W, H, A, S: Single): Integer; external 'GdipAddPathArc@gdiplus.dll stdcall delayload';
function GdipClosePathFigure(P: Longword): Integer; external 'GdipClosePathFigure@gdiplus.dll stdcall delayload';
function GdipFillPath(G, B, P: Longword): Integer; external 'GdipFillPath@gdiplus.dll stdcall delayload';
function GdipDrawPath(G, Pen, P: Longword): Integer; external 'GdipDrawPath@gdiplus.dll stdcall delayload';
function GdipCreatePen1(C: Longword; W: Single; U: Integer; var Pen: Longword): Integer; external 'GdipCreatePen1@gdiplus.dll stdcall delayload';
function GdipSetPenLineCap197819(Pen: Longword; S, E, D: Integer): Integer; external 'GdipSetPenLineCap197819@gdiplus.dll stdcall delayload';
function GdipDeletePen(Pen: Longword): Integer; external 'GdipDeletePen@gdiplus.dll stdcall delayload';
function GdipDrawArc(G, Pen: Longword; X, Y, W, H, A, S: Single): Integer; external 'GdipDrawArc@gdiplus.dll stdcall delayload';
function GdipDrawLine(G, Pen: Longword; X1, Y1, X2, Y2: Single): Integer; external 'GdipDrawLine@gdiplus.dll stdcall delayload';
function GdipCreateFontFamilyFromName(N: String; Coll: Longword; var F: Longword): Integer; external 'GdipCreateFontFamilyFromName@gdiplus.dll stdcall delayload';
function GdipCreateFont(Fam: Longword; Size: Single; Style, U: Integer; var F: Longword): Integer; external 'GdipCreateFont@gdiplus.dll stdcall delayload';
function GdipDeleteFont(F: Longword): Integer; external 'GdipDeleteFont@gdiplus.dll stdcall delayload';
function GdipCreateStringFormat(Attr, Lang: Integer; var F: Longword): Integer; external 'GdipCreateStringFormat@gdiplus.dll stdcall delayload';
function GdipSetStringFormatAlign(F: Longword; A: Integer): Integer; external 'GdipSetStringFormatAlign@gdiplus.dll stdcall delayload';
function GdipSetStringFormatLineAlign(F: Longword; A: Integer): Integer; external 'GdipSetStringFormatLineAlign@gdiplus.dll stdcall delayload';
function GdipSetStringFormatTrimming(F: Longword; A: Integer): Integer; external 'GdipSetStringFormatTrimming@gdiplus.dll stdcall delayload';
function GdipDrawString(G: Longword; S: String; Len: Integer; Font: Longword; const R: TRcF; Fmt, B: Longword): Integer; external 'GdipDrawString@gdiplus.dll stdcall delayload';

function GetDC(W: Longword): Longword; external 'GetDC@user32.dll stdcall';
function ReleaseDC(W, DC: Longword): Integer; external 'ReleaseDC@user32.dll stdcall';
function CreateCompatibleDC(DC: Longword): Longword; external 'CreateCompatibleDC@gdi32.dll stdcall';
function CreateCompatibleBitmap(DC: Longword; W, H: Integer): Longword; external 'CreateCompatibleBitmap@gdi32.dll stdcall';
function SelectObject(DC, O: Longword): Longword; external 'SelectObject@gdi32.dll stdcall';
function DeleteObject(O: Longword): Bool; external 'DeleteObject@gdi32.dll stdcall';
function DeleteDC(DC: Longword): Bool; external 'DeleteDC@gdi32.dll stdcall';
function BitBlt(D: Longword; X, Y, W, H: Integer; S: Longword; SX, SY: Integer; Rop: Longword): Bool; external 'BitBlt@gdi32.dll stdcall';
function UiSetTimer(Wnd, Id, Ms, Proc: Longword): Longword; external 'SetTimer@user32.dll stdcall';
function UiKillTimer(Wnd, Id: Longword): Bool; external 'KillTimer@user32.dll stdcall';
function UiTicks: Longword; external 'GetTickCount@kernel32.dll stdcall';
function UiCursorPos(var P: TPnt): Bool; external 'GetCursorPos@user32.dll stdcall';
function UiScreenToClient(Wnd: Longword; var P: TPnt): Bool; external 'ScreenToClient@user32.dll stdcall';
function UiForeground: Longword; external 'GetForegroundWindow@user32.dll stdcall';
function UiParams(A, P: Longword; var C: TContrast; F: Longword): Bool; external 'SystemParametersInfoW@user32.dll stdcall';
function PlaySound(F: String; M, Flags: Longword): Bool; external 'PlaySoundW@winmm.dll stdcall delayload';
function StopSound(F, M, Flags: Longword): Bool; external 'PlaySoundW@winmm.dll stdcall delayload';

const
  UW = 720; UH = 440; FRAMES = 90; INK = $F7F7FB; ACC = $C99BFF;
  hNone = 0; hGo = 1; hAuto = 2; hDesk = 3; hDir = 4; hMute = 5; hClose = 6;
var
  Ui: Boolean; UiTok, UiTimer, UiDC, UiBmp, UiOld, G, Fam, FamB: Longword; FmtC, FmtL: Longword; Pic: array[0..FRAMES - 1] of Longword;
  FTitle, FBig, FMid, FBtn, FSmall: Longword; Pane: TPanel; CkAuto, CkDesk: TNewCheckBox; K: Extended; T0, PageAt, LastTick: Longword; Page, Hot, PressId: Integer; PressAt: Longword;
  Hov: array[0..6] of Extended; TgA, TgD, Prog, ProgV: Extended; Muted, WasUp, Leaving: Boolean; Loaded, Drawn: Integer; Cost, Began: Longword;

function C(A: Extended; Rgb: Longword): Longword; begin if A < 0 then A := 0; if A > 1 then A := 1; Result := Longword(Round(A * 255)) * Longword($1000000) + Rgb; end;
function Ease(X: Extended): Extended; begin if X <= 0 then Result := 0 else if X >= 1 then Result := 1 else Result := 1 - (1 - X) * (1 - X) * (1 - X); end;
{ e to the power X, for X <= 0 }
function Fade(X: Extended): Extended; var I: Integer; begin Result := 1 + X / 256; if Result < 0 then Result := 0; for I := 1 to 8 do Result := Result * Result; end;
function Secs(From: Longword): Extended; begin Result := (UiTicks - From) / 1000.0; end;
function Rise(At, Len: Extended): Extended; begin Result := Ease((Secs(PageAt) - At) / Len); end;
function Mixc(A, B: Longword; X: Extended): Longword;
var R1, G1, B1: Integer;
begin
  R1 := Round((A div $10000) * (1 - X) + (B div $10000) * X); G1 := Round(((A div $100) mod $100) * (1 - X) + ((B div $100) mod $100) * X); B1 := Round((A mod $100) * (1 - X) + (B mod $100) * X);
  Result := R1 * $10000 + G1 * $100 + B1;
end;

procedure Snd(N: String); begin if Ui and not Muted then try PlaySound(ExpandConstant('{tmp}\') + N + '.wav', 0, $20003); except end; end;

procedure Txt(S: String; F, Fmt: Longword; X, Y, W, H: Extended; Col: Longword);
var R: TRcF; B: Longword;
begin
  R.X := X * K; R.Y := Y * K; R.W := W * K; R.H := H * K; GdipCreateSolidFill(Col, B); GdipDrawString(G, S, Length(S), F, R, Fmt, B); GdipDeleteBrush(B);
end;
procedure Disc(X, Y, R: Extended; Col: Longword);
var B: Longword;
begin GdipCreateSolidFill(Col, B); GdipFillEllipse(G, B, (X - R) * K, (Y - R) * K, 2 * R * K, 2 * R * K); GdipDeleteBrush(B); end;
procedure Arc(X, Y, R, W, A, S: Extended; Col: Longword);
var P: Longword;
begin if Abs(S) < 0.05 then exit; GdipCreatePen1(Col, W * K, 2, P); GdipSetPenLineCap197819(P, 2, 2, 0); GdipDrawArc(G, P, (X - R) * K, (Y - R) * K, 2 * R * K, 2 * R * K, A, S); GdipDeletePen(P); end;
procedure Line(X1, Y1, X2, Y2, W: Extended; Col: Longword);
var P: Longword;
begin GdipCreatePen1(Col, W * K, 2, P); GdipSetPenLineCap197819(P, 2, 2, 0); GdipDrawLine(G, P, X1 * K, Y1 * K, X2 * K, Y2 * K); GdipDeletePen(P); end;
procedure Pill(X, Y, W, H, R: Extended; C1, C2, Border: Longword);
var P, B, Q: Longword; A1, A2: TPtF; D: Extended;
begin
  X := X * K; Y := Y * K; W := W * K; H := H * K; D := 2 * R * K; if D > H then D := H; GdipCreatePath(0, P);
  GdipAddPathArc(P, X, Y, D, D, 180, 90); GdipAddPathArc(P, X + W - D, Y, D, D, 270, 90); GdipAddPathArc(P, X + W - D, Y + H - D, D, D, 0, 90); GdipAddPathArc(P, X, Y + H - D, D, D, 90, 90); GdipClosePathFigure(P);
  if C1 = C2 then GdipCreateSolidFill(C1, B) else begin A1.X := X - 1; A1.Y := Y; A2.X := X + W + 1; A2.Y := Y + H * 0.6; GdipCreateLineBrush(A1, A2, C1, C2, 3, B); end;
  GdipFillPath(G, B, P); GdipDeleteBrush(B); if Border <> 0 then begin GdipCreatePen1(Border, K, 2, Q); GdipDrawPath(G, Q, P); GdipDeletePen(Q); end; GdipDeletePath(P);
end;
{ the mark of the program; Ring 0..1 is how much of the white ring is drawn }
procedure Mark(X, Y, R, Ring, A, Turn: Extended);
var B: Longword; P1, P2: TPtF;
begin
  if A <= 0 then exit; P1.X := (X - R * 0.62) * K; P1.Y := (Y - R) * K; P2.X := (X + R * 0.62) * K; P2.Y := (Y + R) * K; GdipCreateLineBrush(P1, P2, C(A, $FFC878), C(A, $9646C8), 3, B);
  GdipFillEllipse(G, B, (X - R) * K, (Y - R) * K, 2 * R * K, 2 * R * K); GdipDeleteBrush(B); Arc(X, Y, R * 0.5, R * 0.18, 200 + Turn, 280 * Ring, C(0.96 * A, $FFFFFF));
end;
{ bars around the mark move like a spectrum }
procedure Bars(X, Y, R, A, Amp, Part: Extended);
var I: Integer; An, L, S, T: Extended; Col: Longword;
begin
  if A <= 0.01 then exit; T := Secs(T0);
  for I := 0 to 59 do begin
    An := I * 6.283185 / 60 - 1.5708; S := Abs(Sin(I * 0.9 + T * 3.1)) * 0.5 + Abs(Sin(I * 0.37 - T * 2.3)) * 0.5; S := S * (0.72 + 0.28 * Sin(T * 7.4)); L := 3 + 21 * S * Amp;
    if I / 60 < Part then Col := C(A * 0.95, Mixc($FFC088, $B46CFF, Abs(I - 30) / 30)) else Col := C(A * 0.22, $FFFFFF);
    Line(X + Cos(An) * R, Y + Sin(An) * R, X + Cos(An) * (R + L), Y + Sin(An) * (R + L), 3, Col);
  end;
end;

function Hit(X, Y: Extended): Integer;
begin
  Result := hNone; if (X > UW - 50) and (Y < 46) then Result := hMute;
  if Page = 0 then begin
    if (X >= 250) and (X <= 470) and (Y >= 340) and (Y <= 388) then Result := hGo
    else if (X >= 196) and (X <= 524) and (Y >= 246) and (Y < 278) then Result := hAuto else if (X >= 196) and (X <= 524) and (Y >= 280) and (Y < 312) then Result := hDesk
    else if (X >= 120) and (X <= 600) and (Y >= 398) and (Y <= 424) then Result := hDir;
  end else if Page = 2 then begin
    if (X >= 250) and (X <= 470) and (Y >= 332) and (Y <= 380) then Result := hGo else if (X >= 290) and (X <= 430) and (Y >= 390) and (Y <= 418) then Result := hClose;
  end;
end;

procedure Toggle(Id: Integer; S: String; Y, V, A: Extended; Focus: Boolean);
begin
  Pill(196, Y, 328, 32, 16, C((0.05 + 0.06 * Hov[Id]) * A, $FFFFFF), C((0.05 + 0.06 * Hov[Id]) * A, $FFFFFF), 0); if Focus then Pill(196, Y, 328, 32, 16, C(0, 0), C(0, 0), C(0.8 * A, ACC));
  Txt(S, FMid, FmtL, 212, Y, 256, 32, C(0.92 * A, INK));
  Pill(476, Y + 7, 34, 18, 9, C((0.16 + 0.74 * V) * A, Mixc($FFFFFF, $D98CE0, V)), C((0.16 + 0.74 * V) * A, Mixc($FFFFFF, $9C62F0, V)), 0); Disc(485 + 16 * V, Y + 16, 6.5 + 0.8 * Hov[Id], C(A, $FFFFFF));
end;
procedure Button(S: String; Y, A: Extended; Focus: Boolean);
var P, Gl: Extended;
begin
  P := 0; if (PressId = hGo) and (Secs(PressAt) < 0.6) then P := Fade(-9 * Secs(PressAt)); Gl := 0.10 + 0.10 * Sin(Secs(T0) * 2.2) + 0.22 * Hov[hGo];
  Pill(250 - 5, Y - 5, 230, 58, 29, C(Gl * A, $D070E0), C(Gl * A, $8050F0), 0); if Focus then Pill(250 - 5, Y - 5, 230, 58, 29, C(0, 0), C(0, 0), C(0.75 * A, $FFFFFF));
  Pill(250 + 4 * P, Y + 2 * P, 220 - 8 * P, 48 - 4 * P, 24, C(A, Mixc($F0935E, $FFFFFF, 0.14 * Hov[hGo])), C(A, Mixc($9149E6, $FFFFFF, 0.14 * Hov[hGo])), C(0.25 * A, $FFFFFF));
  Txt(S, FBtn, FmtC, 250, Y, 220, 47, C(A, $FFFFFF));
end;

procedure DrawUi;
var T, A, E1, X, V: Extended; I: Integer; Foc: TWinControl; S: String;
begin
  T := Secs(T0); I := Trunc(T * 18) mod FRAMES; if I >= Loaded then I := Loaded - 1; GdipDrawImageRectI(G, Pic[I], 0, 0, Pane.Width, Pane.Height); Foc := WizardForm.ActiveControl; if not WasUp then Foc := nil;
  A := Ease(T / 0.5); if A < 1 then Pill(-60, -60, UW + 120, UH + 120, 1, C(1 - A, $08060E), C(1 - A, $08060E), 0);
  if Page = 0 then begin
    E1 := Rise(0.15, 0.9); for I := 0 to 2 do begin X := (Secs(PageAt) - 0.35 - I * 0.25) / 1.5; if (X > 0) and (X < 1) then Arc(360, 92, 44 + 190 * Ease(X), 2.4 * (1 - X) + 0.4, 0, 360, C(0.35 * (1 - X), $FFC0A8)); end;
    Bars(360, 92, 54, 0.55 * Rise(0.9, 1.0), 0.55, 1); Mark(360, 92, 44 * (0.55 + 0.45 * E1), Rise(0.4, 1.1), E1, -130 * (1 - Rise(0.4, 1.5)));
    X := Rise(0.55, 0.8); Txt('Paperwall', FTitle, FmtC, 60, 160 + 22 * (1 - X), 600, 50, C(X, $FFFFFF)); X := Rise(0.7, 0.8); Txt(CustomMessage('uTag'), FMid, FmtC, 60, 208 + 18 * (1 - X), 600, 26, C(0.72 * X, INK));
    X := Rise(0.85, 0.8); Toggle(hAuto, CustomMessage('uAuto'), 246 + 16 * (1 - X), TgA, X, Foc = CkAuto); X := Rise(0.95, 0.8); Toggle(hDesk, CustomMessage('uDesk'), 280 + 16 * (1 - X), TgD, X, Foc = CkDesk);
    X := Rise(1.05, 0.8); if FileExists(AddBackslash(WizardDirValue) + 'Paperwall.exe') then S := CustomMessage('uUpd') else S := CustomMessage('uGo'); Button(S, 340 + 16 * (1 - X), X, Foc = WizardForm.NextButton);
    X := Rise(1.3, 0.8); Txt(WizardDirValue + '   ·   ' + CustomMessage('uDir'), FSmall, FmtC, 60, 398, 600, 26, C((0.60 + 0.35 * Hov[hDir]) * X, INK));
  end else if Page = 1 then begin
    V := ProgV; Bars(360, 158, 78, Rise(0, 0.7), 1, V); Mark(360, 158, 62 * (1 + 0.02 * Sin(T * 7.4)), 0, 1, 0); Txt(IntToStr(Trunc(V * 100 + 0.01)) + '%', FBig, FmtC, 280, 128, 160, 58, C(Rise(0.1, 0.6), $FFFFFF));
    Txt(CustomMessage('uBusy'), FBtn, FmtC, 60, 284, 600, 30, C(Rise(0.1, 0.6), INK));
    X := Secs(PageAt) / 4.2; I := Trunc(X); X := X - I; A := Ease(X / 0.12) * (1 - Ease((X - 0.9) / 0.1)); Txt(CustomMessage('uTip' + IntToStr(I mod 4 + 1)), FMid, FmtC, 60, 314 + 10 * (1 - Ease(X / 0.12)), 600, 28, C(0.66 * A, INK));
    Pill(210, 368, 300, 6, 3, C(0.14, $FFFFFF), C(0.14, $FFFFFF), 0); if V > 0.01 then Pill(210, 368, 6 + 294 * V, 6, 3, C(1, $FFB070), C(1, $A15CF5), 0); if V > 0.01 then Disc(213 + 294 * V, 371, 5.5 + Sin(T * 5), C(0.95, $FFFFFF));
  end else begin
    E1 := Rise(0, 0.8); for I := 0 to 3 do begin X := (Secs(PageAt) - I * 0.18) / 1.7; if (X > 0) and (X < 1) then Arc(360, 130, 60 + 260 * Ease(X), 3 * (1 - X) + 0.4, 0, 360, C(0.45 * (1 - X), Mixc($FFC088, $B46CFF, I / 3))); end;
    Bars(360, 130, 72, 0.7 * E1, 0.6, 1); Mark(360, 130, 58 * (1 + 0.10 * Fade(-5 * Secs(PageAt)) * Cos(11 * Secs(PageAt))), 0, 1, 0);
    { the tick is drawn in two strokes }
    X := Ease((Secs(PageAt) - 0.2) / 0.22); if X > 0 then Line(337, 132, 337 + 16 * X, 132 + 16 * X, 8, C(1, $FFFFFF)); X := Ease((Secs(PageAt) - 0.38) / 0.35); if X > 0 then Line(353, 148, 353 + 32 * X, 148 - 34 * X, 8, C(1, $FFFFFF));
    X := Rise(0.35, 0.8); Txt(CustomMessage('uDone'), FBig, FmtC, 60, 226 + 20 * (1 - X), 600, 54, C(X, $FFFFFF)); X := Rise(0.5, 0.8); Txt(CustomMessage('uHint'), FMid, FmtC, 60, 280 + 16 * (1 - X), 600, 28, C(0.72 * X, INK));
    X := Rise(0.7, 0.8); Button(CustomMessage('uRun'), 332 + 16 * (1 - X), X, Foc = WizardForm.NextButton); X := Rise(0.9, 0.8); Txt(CustomMessage('uClose'), FSmall, FmtC, 290, 390, 140, 28, C((0.62 + 0.35 * Hov[hClose]) * X, INK));
  end;
  { sound switch }
  A := (0.40 + 0.5 * Hov[hMute]) * Rise(0.6, 0.8); if Page > 0 then A := 0.40 + 0.5 * Hov[hMute]; X := UW - 34; Pill(X - 6, 20, 5, 8, 1, C(A, INK), C(A, INK), 0); Line(X - 1, 20, X + 3, 16.5, 2, C(A, INK)); Line(X + 3, 16.5, X + 3, 31.5, 2, C(A, INK)); Line(X + 3, 31.5, X - 1, 28, 2, C(A, INK));
  if Muted then begin Line(X + 8, 20.5, X + 15, 27.5, 2, C(A, INK)); Line(X + 15, 20.5, X + 8, 27.5, 2, C(A, INK)); end else begin Arc(X + 3, 24, 5, 2, -42, 84, C(A, INK)); Arc(X + 3, 24, 9.5, 2, -42, 84, C(A * 0.8, INK)); end;
end;

procedure UiStop;
var I: Integer;
begin
  if UiTimer <> 0 then UiKillTimer(0, UiTimer); UiTimer := 0; if UiTok = 0 then exit; Log(Format('ui: %d pictures in %d ms', [Drawn, UiTicks - T0]));
  try StopSound(0, 0, 0); except end; for I := 0 to FRAMES - 1 do if Pic[I] <> 0 then GdipDisposeImage(Pic[I]); if G <> 0 then GdipDeleteGraphics(G);
  if UiDC <> 0 then begin SelectObject(UiDC, UiOld); DeleteObject(UiBmp); DeleteDC(UiDC); end; GdiplusShutdown(UiTok); UiTok := 0;
end;
procedure UiFail;   { back to the ordinary wizard }
begin
  Log('ui: ' + GetExceptionMessage); Ui := False; if UiTimer <> 0 then UiKillTimer(0, UiTimer); UiTimer := 0; if Pane <> nil then Pane.Visible := False; if CkAuto <> nil then begin CkAuto.Visible := False; CkDesk.Visible := False; end;
end;

function UiMouse(var X, Y: Extended): Boolean;
var P: TPnt;
begin UiCursorPos(P); UiScreenToClient(Pane.Handle, P); X := P.X / K; Y := P.Y / K; Result := (P.X >= 0) and (P.Y >= 0) and (P.X < Pane.Width) and (P.Y < Pane.Height); end;

function UiFrame: Boolean; forward;
procedure UiTick(A1, A2, A3, A4: Longword);
var X, Y, Dt, V: Extended; I: Integer; DC: Longword;
begin
  if not Ui or (WizardForm = nil) then exit;
  try
    if not WizardForm.Visible then begin T0 := UiTicks; PageAt := T0; exit; end;
    if (WizardForm.CurPageID = wpPreparing) and WizardForm.PreparingErrorBitmapImage.Visible then begin Pane.Visible := False; WizardForm.CancelButton.TabStop := True; exit; end;   { a message of Setup: show its own page }
    { drawing takes at most half of the time, the installation goes first }
    if UiTicks - LastTick < Cost * 2 then exit; Dt := Secs(LastTick); LastTick := UiTicks; if Dt > 0.1 then Dt := 0.1;
    if not WasUp then begin WasUp := True; Snd('start'); end;
    Hot := hNone; if UiForeground = WizardForm.Handle then if UiMouse(X, Y) then Hot := Hit(X, Y); if Hot = hNone then Pane.Cursor := crDefault else Pane.Cursor := crHand;
    for I := 1 to 6 do begin if I = Hot then V := 1 else V := 0; Hov[I] := Hov[I] + (V - Hov[I]) * (1 - Fade(-Dt * 14)); end;
    if CkAuto.Checked then V := 1 else V := 0; TgA := TgA + (V - TgA) * (1 - Fade(-Dt * 16)); if CkDesk.Checked then V := 1 else V := 0; TgD := TgD + (V - TgD) * (1 - Fade(-Dt * 16));
    if Page = 1 then begin if WizardForm.ProgressGauge.Max > 0 then Prog := WizardForm.ProgressGauge.Position / (WizardForm.ProgressGauge.Max * 1.0); if Prog > ProgV then ProgV := ProgV + (Prog - ProgV) * (1 - Fade(-Dt * 7)); end;
    if Loaded < FRAMES then if not UiFrame then Loaded := FRAMES * 2; if Loaded > FRAMES then RaiseException('frame'); Began := UiTicks; DrawUi; Drawn := Drawn + 1; DC := GetDC(Pane.Handle); BitBlt(DC, 0, 0, Pane.Width, Pane.Height, UiDC, 0, 0, $CC0020); ReleaseDC(Pane.Handle, DC); Cost := (Cost * 3 + UiTicks - Began + 1) div 4;
  except
    UiFail;
  end;
end;

{ a pause that keeps the picture moving }
procedure UiWait(Ms: Longword);
var T: Longword;
begin T := UiTicks; repeat UiTick(0, 0, 0, 0); Sleep(15); until UiTicks - T >= Ms; end;

procedure UiClick(Sender: TObject);
var X, Y: Extended; H: Integer; D: String;
begin
  if not UiMouse(X, Y) then exit; H := Hit(X, Y); if H = hNone then exit; PressId := H; PressAt := UiTicks; if H <> hGo then Snd('tap');
  case H of
    hMute: begin Muted := not Muted; if Muted then StopSound(0, 0, 0) else Snd('tap'); end;
    hAuto: CkAuto.Checked := not CkAuto.Checked;
    hDesk: CkDesk.Checked := not CkDesk.Checked;
    hDir: begin D := WizardDirValue; if BrowseForFolder(CustomMessage('uDirAsk'), D, True) then begin if CompareText(ExtractFileName(RemoveBackslashUnlessRoot(D)), 'Paperwall') <> 0 then D := AddBackslash(D) + 'Paperwall'; WizardForm.DirEdit.Text := D; end; end;
    hGo: if WizardForm.NextButton.Enabled then WizardForm.NextButton.OnClick(WizardForm.NextButton);
    hClose: begin if WizardForm.RunList.Items.Count > 0 then WizardForm.RunList.Checked[0] := False; WizardForm.NextButton.OnClick(WizardForm.NextButton); end;
  end;
end;

function UiFrame: Boolean;
begin Result := GdipLoadImageFromFile(ExpandConstant('{tmp}\') + Format('f%.2d.jpg', [Loaded]), Pic[Loaded]) = 0; if Result then Loaded := Loaded + 1; end;

function UiLoad: Boolean;
var S: TGdiStart; HC: TContrast; I: Integer; DC: Longword;
begin
  Result := False; if WizardSilent then exit; HC.Size := 12; if UiParams($42, 12, HC, 0) then if (HC.Flags and 1) <> 0 then exit;
  for I := 1 to ParamCount do if CompareText(ParamStr(I), '/PLAIN') = 0 then exit else if CompareText(ParamStr(I), '/MUTE') = 0 then Muted := True;
  S.Version := 1; if GdiplusStartup(UiTok, S, 0) <> 0 then begin UiTok := 0; exit; end;
  ExtractTemporaryFiles('{tmp}\f*.jpg'); ExtractTemporaryFiles('{tmp}\*.wav');
  for I := 0 to 7 do if not UiFrame then exit;   { the rest one by one while the window is already moving: it opens 2 s sooner }
  K := ScaleY(100) / 100.0;
#ifdef Preview
  if ExpandConstant('{param:K|0}') <> '0' then K := StrToInt(ExpandConstant('{param:K|0}')) / 100.0;
#endif
  WizardForm.ClientWidth := Round(UW * K); WizardForm.ClientHeight := Round(UH * K); WizardForm.Position := poScreenCenter;
  DC := GetDC(0); UiDC := CreateCompatibleDC(DC); UiBmp := CreateCompatibleBitmap(DC, WizardForm.ClientWidth, WizardForm.ClientHeight); ReleaseDC(0, DC); UiOld := SelectObject(UiDC, UiBmp);
  if GdipCreateFromHDC(UiDC, G) <> 0 then exit; GdipSetSmoothingMode(G, 4); GdipSetTextRenderingHint(G, 4); if K = 1 then GdipSetInterpolationMode(G, 5) else GdipSetInterpolationMode(G, 3); GdipSetPixelOffsetMode(G, 4);
  if GdipCreateFontFamilyFromName('Segoe UI', 0, Fam) <> 0 then exit; if GdipCreateFontFamilyFromName('Segoe UI Semibold', 0, FamB) <> 0 then FamB := Fam;
  GdipCreateFont(FamB, 38 * K, 0, 2, FTitle); GdipCreateFont(FamB, 34 * K, 0, 2, FBig); GdipCreateFont(Fam, 15 * K, 0, 2, FMid); GdipCreateFont(FamB, 17 * K, 0, 2, FBtn); GdipCreateFont(Fam, 12.5 * K, 0, 2, FSmall);
  GdipCreateStringFormat($1000, 0, FmtC); GdipSetStringFormatAlign(FmtC, 1); GdipSetStringFormatLineAlign(FmtC, 1); GdipSetStringFormatTrimming(FmtC, 5); GdipCreateStringFormat($1000, 0, FmtL); GdipSetStringFormatLineAlign(FmtL, 1); GdipSetStringFormatTrimming(FmtL, 3); Result := True;
end;

procedure UiStart;
begin
  try
    Ui := UiLoad; if not Ui then exit;
    CkAuto := TNewCheckBox.Create(WizardForm); CkAuto.Parent := WizardForm; CkAuto.Caption := CustomMessage('uAuto'); CkAuto.SetBounds(ScaleX(200), ScaleY(246), ScaleX(300), ScaleY(24)); CkAuto.Checked := True;
    CkDesk := TNewCheckBox.Create(WizardForm); CkDesk.Parent := WizardForm; CkDesk.Caption := CustomMessage('uDesk'); CkDesk.SetBounds(ScaleX(200), ScaleY(280), ScaleX(300), ScaleY(24));
    Pane := TPanel.Create(WizardForm); Pane.Parent := WizardForm; Pane.SetBounds(0, 0, WizardForm.ClientWidth, WizardForm.ClientHeight); Pane.BevelOuter := bvNone; Pane.ParentBackground := False; Pane.Color := $0E0608; Pane.OnClick := @UiClick; Pane.BringToFront;
    { Tab goes only over what is drawn; Esc still cancels }
    WizardForm.CancelButton.TabStop := False; WizardForm.ReadyMemo.TabStop := False; WizardForm.RunList.TabStop := False;
    T0 := UiTicks; PageAt := T0; LastTick := T0; UiTimer := UiSetTimer(0, 0, 20, CreateCallback(@UiTick));
  except
    UiFail;
  end;
end;
function UiSkip(P: Integer): Boolean; begin Result := Ui and (P < wpReady); end;
procedure UiPage(P: Integer);
var N: Integer;
begin
  if not Ui then exit; if (P <> wpPreparing) and not Pane.Visible then begin Pane.Visible := True; Pane.BringToFront; end; N := Page; if P < wpPreparing then N := 0 else if P < wpFinished then N := 1 else N := 2;
  if P = wpReady then begin CkAuto.Checked := WizardIsTaskSelected('autostart'); CkDesk.Checked := WizardIsTaskSelected('desktopicon'); end;
  CkAuto.Visible := N = 0; CkDesk.Visible := N = 0; if N = 0 then WizardForm.ActiveControl := WizardForm.NextButton; if N = Page then exit; Page := N; PageAt := UiTicks; if N = 2 then Snd('done');
end;
procedure UiNext(P: Integer);
var S: String;
begin
  if not Ui then exit; Snd('start'); if P <> wpReady then exit; if CkAuto.Checked then S := 'autostart' else S := '!autostart'; if CkDesk.Checked then S := S + ',desktopicon' else S := S + ',!desktopicon'; WizardSelectTasks(S); Log('ui: tasks ' + WizardSelectedTasks(False));
end;
