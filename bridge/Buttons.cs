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

    // положение кнопок — доли экрана (те же числа в Godot, Main.cs)
    public const double CX = 0.5, CY = 0.885, GAP = 0.0531, R = 0.0182;
    // ползунок времени: доли экрана (те же числа в ProgressLayer.cs)
    public const double BX0 = 0.32, BX1 = 0.68, BY = 0.838;
    public static volatile float Drag = -1; static long seekShowUntil; static float seekFrac;
    public static float ShowFrac => Drag >= 0 ? Drag : (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() < seekShowUntil ? seekFrac : -1);
    static bool OnBar(POINT p) => p.X >= ox + BX0 * sw - 14 && p.X <= ox + BX1 * sw + 14 && Math.Abs(p.Y - (oy + BY * sh)) <= sh * 0.016;
    static float FracOf(POINT p) => (float)Math.Clamp((p.X - (ox + BX0 * sw)) / ((BX1 - BX0) * sw), 0, 1);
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
    public static Func<GlobalSystemMediaTransportControlsSession?> Session = () => null;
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
                var m0 = Marshal.PtrToStructure<MSLL>(l); float f = FracOf(m0.pt); Drag = -1; seekFrac = f; seekShowUntil = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 1800; _ = Seek(f);
            }
            else if (code >= 0 && msg == 0x0202) // WM_LBUTTONUP
            {
                var m = Marshal.PtrToStructure<MSLL>(l);
                int btn = 0;
                for (int i = 0; i < 3; i++)
                {
                    double cx = ox + (CX + (i - 1) * GAP) * sw, cy = oy + CY * sh, r = R * sw;
                    if (Math.Pow(m.pt.X - cx, 2) + Math.Pow(m.pt.Y - cy, 2) <= r * r) { btn = i + 1; break; }
                }
                if (btn != 0 && OnDesktop(m.pt)) { var b = btn; Task.Run(() => Press(b)); }
            }
        }
        catch { }
        return CallNextHookEx(IntPtr.Zero, code, w, l);
    }

    static async Task Press(int b)
    {
        LastBtn = b; LastBtnAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        try
        {
            var s = Session();
            if (s == null)
            {
                if (b == 2)
                {   // плеер закрыт: ⏯ только запускает Яндекс Музыку (без эмуляции мыши)
                    var exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "YandexMusic", "Яндекс Музыка.exe");
                    if (File.Exists(exe)) { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = true }); Log("кнопка ⏯: запускаю Яндекс Музыку"); }
                }
                return;
            }
            bool ok = b == 1 ? await s.TrySkipPreviousAsync() : b == 2 ? await s.TryTogglePlayPauseAsync() : await s.TrySkipNextAsync();
            Log($"кнопка {(b == 1 ? "⏮" : b == 2 ? "⏯" : "⏭")}: {(ok ? "выполнена" : "плеер отказал")}");
        }
        catch (Exception e) { Log("кнопка: ошибка " + e.Message); }
    }
}


