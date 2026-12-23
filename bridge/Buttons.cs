using System.Runtime.InteropServices;
using System.Text;
using Windows.Media.Control;

// Клики по кнопкам ⏮ ⏯ ⏭, нарисованным на обоях: окно под иконками кликов не получает, поэтому слушаем мышь глобально (только чтение, клик не перехватываем).
static class Buttons
{
    delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
    [DllImport("user32")] static extern IntPtr SetWindowsHookEx(int id, HookProc cb, IntPtr mod, uint tid);
    [DllImport("user32")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
    [DllImport("user32")] static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b);
    [DllImport("user32")] static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr h, uint f);
    [DllImport("user32")] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("kernel32")] static extern IntPtr GetModuleHandle(string? n);
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr h; public uint m; public IntPtr w, l; public uint t; public POINT p; }
    [StructLayout(LayoutKind.Sequential)] struct MSLL { public POINT pt; public uint data, flags, time; public IntPtr extra; }

    // Dock geometry: the same numbers as in godot/DockLayer.cs. x from the screen centre, y from the top, in pixels of a 1080-high screen.
    const double BtnY = 938, BtnGap = 74, PlayR = 28, SkipR = 22, BarX0 = -165, BarX1 = 165, BarY = 986, NudgeY = 956, Nudge1 = 282, Nudge2 = 386, NudgeR = 19, ModeX0 = 424, ModeX1 = 540, ModeY0 = 936, ModeY1 = 976, IdleY = 956;
    static (double x, double y) Local(POINT p) { double u = sh / 1080.0; return ((p.X - ox - sw / 2.0) / u, (p.Y - oy) / u); }
    static int HitButton(POINT p)
    {
        var (x, y) = Local(p); bool In(double cx, double cy, double r) => (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r;
        if (Session() == null) return In(0, IdleY, PlayR) ? 2 : 0;   // no player: one play button in the middle of the small dock
        if (In(-BtnGap, BtnY, SkipR)) return 1; if (In(0, BtnY, PlayR)) return 2; if (In(BtnGap, BtnY, SkipR)) return 3;
        if (x >= ModeX0 && x <= ModeX1 && y >= ModeY0 && y <= ModeY1) return 4;
        if (In(Nudge1, NudgeY, NudgeR)) return 5; if (In(Nudge2, NudgeY, NudgeR)) return 6;
        return 0;
    }
    public static volatile float Drag = -1; static long seekShowUntil; static float seekFrac;
    public static float ShowFrac => Drag >= 0 ? Drag : (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() < seekShowUntil ? seekFrac : -1);
    static bool OnBar(POINT p) { var (x, y) = Local(p); return x >= BarX0 - 12 && x <= BarX1 + 12 && Math.Abs(y - BarY) <= 14; }
    static float FracOf(POINT p) => (float)Math.Clamp((Local(p).x - BarX0) / (BarX1 - BarX0), 0, 1);
    static async Task Seek(float f)
    {
        try
        {
            var s = Session(); if (s == null) return; var end = s.GetTimelineProperties().EndTime; if (end.TotalSeconds <= 0) return;
            var ok = await s.TryChangePlaybackPositionAsync((long)(end.TotalSeconds * f * 10_000_000));
            Log($"перемотка на {f * end.TotalSeconds:0} с: {(ok ? "выполнена" : "плеер отказал")}");
        }
        catch (Exception e) { Log("перемотка: ошибка " + e.Message); }
    }
    public static volatile int LastBtn; public static long LastBtnAt;
    public static Func<GlobalSystemMediaTransportControlsSession?> Session = () => null; public static Action<string> LogHook = _ => { };
    public static Action<string> Log = _ => { };
    static HookProc? proc; static int sw = 1920, sh = 1080, ox, oy;

    public static void Start(int originX, int originY, int screenW, int screenH)
    {
        ox = originX; oy = originY; sw = screenW; sh = screenH;
        var t = new Thread(() =>
        {
            proc = Hook;
            var h = SetWindowsHookEx(14, proc, GetModuleHandle(null), 0);
            Log(h == IntPtr.Zero ? "мышь: хук не установился" : "мышь: хук установлен");
            while (GetMessage(out _, IntPtr.Zero, 0, 0) > 0) { }
        }) { IsBackground = true, Name = "mouse-hook" };
        t.Start();
    }

    static bool OnDesktop(POINT p)
    {
        var h = WindowFromPoint(p); if (h == IntPtr.Zero) return false;
        var root = GetAncestor(h, 2); var sb = new StringBuilder(64); GetClassName(root == IntPtr.Zero ? h : root, sb, 64);
        return sb.ToString() is "Progman" or "WorkerW";
    }

    static IntPtr Hook(int code, IntPtr w, IntPtr l)
    {
        try
        {
            int msg = (int)w;
            if (code >= 0 && msg == 0x0201) { var m0 = Marshal.PtrToStructure<MSLL>(l); if (OnBar(m0.pt) && OnDesktop(m0.pt)) Drag = FracOf(m0.pt); }
            else if (code >= 0 && msg == 0x0200 && Drag >= 0) { var m0 = Marshal.PtrToStructure<MSLL>(l); Drag = FracOf(m0.pt); }
            else if (code >= 0 && msg == 0x0202 && Drag >= 0)
            {
                var m0 = Marshal.PtrToStructure<MSLL>(l); float f = FracOf(m0.pt); Drag = -1; seekFrac = f; seekShowUntil = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 1800; Sfx.Play("tap"); _ = Seek(f);
            }
            else if (code >= 0 && msg == 0x0202) // WM_LBUTTONUP
            {
                var m = Marshal.PtrToStructure<MSLL>(l);
                int btn = HitButton(m.pt);
                if (btn != 0 && OnDesktop(m.pt)) { var b = btn; Task.Run(() => Press(b)); }
            }
        }
        catch { }
        return CallNextHookEx(IntPtr.Zero, code, w, l);
    }

    // --- Yandex Music: start it, press its yellow play button (found by colour, clicked with window messages: no cursor movement), minimize it ---
    [DllImport("user32")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32")] static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32")] static extern bool ClientToScreen(IntPtr h, ref POINT p);
    [DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32")] static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
    [DllImport("user32")] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string? cls, string? title);
    [DllImport("user32")] static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct WINDOWPLACEMENT { public int length, flags, showCmd; public POINT ptMin, ptMax; public RECT rcNormal; }
    [DllImport("user32")] static extern bool GetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT wp);
    [DllImport("user32")] static extern bool SetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT wp);
    static readonly Dictionary<IntPtr, WINDOWPLACEMENT> savedPlacement = new();
    // The player must be on screen and unobstructed for a moment (Chromium does not paint hidden windows), so while we work it is
    // shrunk and parked in the bottom-right corner of the primary monitor, on top but without taking focus.
    static void MoveOffscreen(IntPtr win)
    {
        var wp = new WINDOWPLACEMENT { length = Marshal.SizeOf<WINDOWPLACEMENT>() }; if (!GetWindowPlacement(win, ref wp)) return;
        if (!savedPlacement.ContainsKey(win)) { var s = wp; if (s.rcNormal.R - s.rcNormal.L < 400) s.rcNormal = new RECT { L = 320, T = 116, R = 1600, B = 916 }; savedPlacement[win] = s; }
        var wa = System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea; int w = Math.Min(860, wa.Width - 40), h = Math.Min(540, wa.Height - 40);
        if (IsIconic(win)) ShowWindow(win, 4);   // SW_SHOWNOACTIVATE
        SetWindowPos(win, (IntPtr)(-1), wa.Right - w - 16, wa.Bottom - h - 16, w, h, 0x0010 | 0x0040);   // TOPMOST, NOACTIVATE|SHOWWINDOW
    }    static void PutBackMinimized(IntPtr win)
    {
        SetWindowPos(win, (IntPtr)(-2), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);   // drop TOPMOST
        if (savedPlacement.TryGetValue(win, out var wp)) { wp.showCmd = 7; wp.length = Marshal.SizeOf<WINDOWPLACEMENT>(); SetWindowPlacement(win, ref wp); savedPlacement.Remove(win); }   // original place, minimized
        else ShowWindow(win, 7);
    }
    static void PutBackVisible(IntPtr win)
    {
        SetWindowPos(win, (IntPtr)(-2), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        if (savedPlacement.TryGetValue(win, out var wp)) { wp.showCmd = 1; wp.length = Marshal.SizeOf<WINDOWPLACEMENT>(); SetWindowPlacement(win, ref wp); savedPlacement.Remove(win); }
        else ShowWindow(win, 9);
    }
    delegate bool EnumProc(IntPtr h, IntPtr l);
    static bool yandexBusy;
    static HashSet<uint> YandexPids() => new(System.Diagnostics.Process.GetProcessesByName("Яндекс Музыка").Select(p => (uint)p.Id));
    static List<IntPtr> YandexWindows()
    {
        var ids = YandexPids(); var l = new List<IntPtr>();
        EnumWindows((h, _) => { if (IsWindowVisible(h)) { GetWindowThreadProcessId(h, out uint pid); if (ids.Contains(pid)) { GetWindowRect(h, out var r); if ((r.R - r.L > 300 && r.B - r.T > 300) || IsIconic(h)) l.Add(h); } } return true; }, IntPtr.Zero);
        return l;
    }
    static void MinimizeYandexWindows() { foreach (var h in YandexWindows()) if (!IsIconic(h)) ShowWindow(h, 7); }   // SW_SHOWMINNOACTIVE
    static IntPtr FindChild(IntPtr parent, string cls)
    {
        var c = FindWindowEx(parent, IntPtr.Zero, cls, null); if (c != IntPtr.Zero) return c;
        for (var ch = FindWindowEx(parent, IntPtr.Zero, null, null); ch != IntPtr.Zero; ch = FindWindowEx(parent, ch, null, null)) { var r = FindChild(ch, cls); if (r != IntPtr.Zero) return r; }
        return IntPtr.Zero;
    }
    // The player bar's play/pause button is a yellow disc at the bottom of the window.
    static bool TryClickPlay(IntPtr win)
    {
        try
        {
            if (!savedPlacement.ContainsKey(win) && IsIconic(win)) MoveOffscreen(win);
            Thread.Sleep(500);
            GetWindowRect(win, out var wr); int w = wr.R - wr.L, h = wr.B - wr.T; if (w < 300 || h < 300) return false;
            using var bmp = new System.Drawing.Bitmap(w, h);
            using (var g = System.Drawing.Graphics.FromImage(bmp)) { var hdc = g.GetHdc(); PrintWindow(win, hdc, 2); g.ReleaseHdc(hdc); }   // PW_RENDERFULLCONTENT
            long sx = 0, sy = 0, n = 0;
            for (int y = (int)(h * 0.74); y < h; y += 2) for (int x = 0; x < w; x += 2)
            { var c = bmp.GetPixel(x, y); if (c.R > 235 && c.G > 195 && c.G < 240 && c.B < 80) { sx += x; sy += y; n++; } }
            if (n < 60) { Log($"play button not found (yellow pixels: {n})"); return false; }
            int cx = (int)(sx / n), cy = (int)(sy / n);
            var rw = FindChild(win, "Chrome_RenderWidgetHostHWND"); var target = rw != IntPtr.Zero ? rw : win;
            var org = new POINT { X = 0, Y = 0 }; ClientToScreen(target, ref org);
            int px = wr.L + cx - org.X, py = wr.T + cy - org.Y; IntPtr lp = (IntPtr)((py << 16) | (px & 0xFFFF));
            PostMessage(target, 0x0200, IntPtr.Zero, lp); Thread.Sleep(80);        // WM_MOUSEMOVE
            PostMessage(target, 0x0201, (IntPtr)1, lp); Thread.Sleep(60);           // WM_LBUTTONDOWN
            PostMessage(target, 0x0202, IntPtr.Zero, lp);                           // WM_LBUTTONUP
            Log($"play button clicked at window ({cx},{cy})");
            return true;
        }
        catch (Exception e) { Log("play button: error " + e.Message); return false; }
    }
    public static async Task StartYandexAndPlay()
    {
        if (yandexBusy) return; yandexBusy = true;
        try
        {
            bool launched = false;
            if (YandexPids().Count == 0)
            {
                var exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "YandexMusic", "Яндекс Музыка.exe");
                if (!File.Exists(exe)) { Log("Yandex Music is not installed"); return; }
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = true }); launched = true; Log("button play: launching Yandex Music");
            }
            bool played = false, clicked = false; int clicks = 0; var t0 = DateTime.UtcNow; double lastTry = -10; var moved = new HashSet<IntPtr>();
            while ((DateTime.UtcNow - t0).TotalSeconds < 50)
            {
                var s = Session();
                if (s != null)
                {
                    var st = s.GetPlaybackInfo().PlaybackStatus;
                    if (st == Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing) { played = true; break; }
                    await s.TryPlayAsync(); await Task.Delay(1500); continue;
                }
                // a window we launched (or one that was minimized) is taken off-screen the moment it appears; a window the user is looking at stays where it is
                foreach (var wh in YandexWindows()) if (!moved.Contains(wh) && !savedPlacement.ContainsKey(wh) && (launched || IsIconic(wh))) { MoveOffscreen(wh); moved.Add(wh); }
                double el = (DateTime.UtcNow - t0).TotalSeconds;
                if (clicks < 3 && el > (launched ? 7 : 0) && el - lastTry > 6)
                {   // no media session yet: press the play button in the player bar
                    lastTry = el; var wins = YandexWindows();
                    if (wins.Count > 0 && TryClickPlay(wins[0])) { clicked = true; clicks++; }
                }
                await Task.Delay(100);
            }
            if (played) { await Task.Delay(1200); foreach (var h in moved) PutBackMinimized(h); Log("button play: music is playing, Yandex window stayed out of sight (minimized)"); }
            else { foreach (var h in moved) PutBackVisible(h); Log(clicked ? "button play: clicked but no playback detected" : "button play: nothing to resume (no player bar); Yandex window is shown so you can start music"); }
        }
        catch (Exception e) { Log("button play: error " + e.Message); }
        finally { yandexBusy = false; }
    }
    static async Task Press(int b)
    {
        LastBtn = b; LastBtnAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        try { Sfx.Play(b switch { 1 => "prev", 3 => "next", 4 => "mode", 5 => "down", 6 => "up", _ => Session()?.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing ? "pause" : "play" }); } catch { }
        if (b == 4) return;                                             // next mode: handled by the wallpaper itself
        if (b >= 5) { Tray.Nudge(b == 5 ? -0.25 : 0.25); return; }      // lyrics earlier / later for this song
        try
        {
            var s = Session();
            if (s == null)
            {
                if (b == 2) _ = StartYandexAndPlay();   // no player: launch Yandex Music, start playback, minimize it
                return;
            }
            bool ok = b == 1 ? await s.TrySkipPreviousAsync() : b == 2 ? await s.TryTogglePlayPauseAsync() : await s.TrySkipNextAsync();
            Log($"кнопка {(b == 1 ? "⏮" : b == 2 ? "⏯" : "⏭")}: {(ok ? "выполнена" : "плеер отказал")}");
        }
        catch (Exception e) { Log("кнопка: ошибка " + e.Message); }
    }
}











