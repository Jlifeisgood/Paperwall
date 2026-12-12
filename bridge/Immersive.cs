using System.Runtime.InteropServices;
using System.Text;

// Во время песни, если на рабочем столе нет окон, прячем значки и панель задач (как в полноэкранном плеере).
// Курсор у нижнего или левого края экрана возвращает их на 4 секунды. Всё возвращается на место при паузе, открытии окна, выходе.
static class Immersive
{
    [DllImport("user32")] static extern IntPtr FindWindow(string c, string? t);
    [DllImport("user32")] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string? c, string? t);
    [DllImport("user32")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32")] static extern bool GetCursorPos(out POINT p);
    [DllImport("user32")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32")] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32", EntryPoint = "GetWindowLongW")] static extern int GetWL(IntPtr h, int i);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int sz);
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }

    public static volatile bool Enabled = true, Playing; public static System.Drawing.Rectangle Primary = new(0, 0, 1920, 1080);
    static bool hidden; public static bool IsHidden => hidden; static long revealUntil;
    static readonly HashSet<string> SkipProc = new() { "Paperwall-Wallpaper", "Paperwall", "Godot_v4.7.2-stable_mono_win64", "Godot_v4.7.2-stable_mono_win64_console", "PepelBridge", "explorer", "ShellExperienceHost", "SearchHost", "StartMenuExperienceHost", "TextInputHost", "ApplicationFrameHost" };

    static bool AnyWindow()
    {
        bool found = false;
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h) || IsIconic(h)) return true;
            DwmGetWindowAttribute(h, 14, out int cloaked, 4); if (cloaked != 0) return true;
            int ex = GetWL(h, -20); if ((ex & 0x80) != 0 && (ex & 0x40000) == 0) return true;   // всплывающие окна-инструменты (уведомления)
            var sb = new StringBuilder(64); GetClassName(h, sb, 64); var c = sb.ToString();
            if (c is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "SHELLDLL_DefView" or "Windows.UI.Core.CoreWindow" or "XamlExplorerHostIslandWindow" or "NotifyIconOverflowWindow" or "TopLevelWindowForOverflowXamlIsland") return true;
            GetWindowRect(h, out var r); if (r.R - r.L < 80 || r.B - r.T < 60) return true;
            GetWindowThreadProcessId(h, out uint pid); string pn = ""; try { pn = System.Diagnostics.Process.GetProcessById((int)pid).ProcessName; } catch { }
            if (SkipProc.Contains(pn) || Program.IsOwn(pid)) return true;
            found = true; return false;
        }, IntPtr.Zero);
        return found;
    }

    static IntPtr[] Targets()
    {
        var list = new List<IntPtr>();
        var prog = FindWindow("Progman", null); var dv = FindWindowEx(prog, IntPtr.Zero, "SHELLDLL_DefView", null);
        var lv = FindWindowEx(dv, IntPtr.Zero, "SysListView32", null); if (lv != IntPtr.Zero) list.Add(lv);
        var t = FindWindow("Shell_TrayWnd", null); if (t != IntPtr.Zero) list.Add(t);
        IntPtr s = IntPtr.Zero; while ((s = FindWindowEx(IntPtr.Zero, s, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) list.Add(s);
        return list.ToArray();
    }
    static void Set(bool hide)
    {
        foreach (var h in Targets()) ShowWindow(h, hide ? 0 : 8);   // SW_HIDE / SW_SHOWNA
        if (hidden != hide) Program.Log(hide ? "иммерсив: значки и панель скрыты" : "иммерсив: значки и панель возвращены");
        hidden = hide;
    }
    public static void Restore() { try { Set(false); } catch { } }

    public static void Start()
    {
        Restore();                                            // после аварийного завершения всё возвращаем
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Restore();
        _ = Task.Run(async () =>
        {
            while (true)
            {
                try
                {
                    bool want = Enabled && Playing && !AnyWindow();
                    if (want && GetCursorPos(out var p))
                    {
                        var sr = Primary;
                        if ((p.Y >= sr.Bottom - 3 && p.Y < sr.Bottom + 3 && p.X >= sr.Left && p.X < sr.Right) || (p.X <= sr.Left + 2 && p.X >= sr.Left - 2 && p.Y >= sr.Top && p.Y < sr.Bottom)) revealUntil = Environment.TickCount64 + 4000;
                        if (Environment.TickCount64 < revealUntil) want = false;
                    }
                    if (want) Set(true);                       // повторяем: проводник иногда сам возвращает панель
                    else if (hidden) Set(false);
                }
                catch { }
                await Task.Delay(300);
            }
        });
    }
}



