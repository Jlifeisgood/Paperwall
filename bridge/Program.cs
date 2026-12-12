using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Windows.Media.Control;
using Windows.Storage.Streams;

// PepelBridge: SMTC + определение полноэкранной игры -> UDP 127.0.0.1:47800 (JSON) для Godot
static class Native
{
    [DllImport("user32")] public static extern int GetSystemMetrics(int i);
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32")] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint f);
    [DllImport("user32")] public static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO mi);
    [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("shell32")] public static extern int SHQueryUserNotificationState(out int s);
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] public static extern bool IsIconic(IntPtr h);
    [DllImport("dwmapi")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int sz);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int cb; public RECT mon, work; public uint flags; }
}

static class Cpu
{
    [DllImport("kernel32")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    static long pi, pt; public static double Percent;
    public static void Tick() { if (!GetSystemTimes(out long i, out long k, out long u)) return; long t = k + u; if (pt != 0 && t > pt) Percent = Math.Clamp(100.0 * (1 - (double)(i - pi) / (t - pt)), 0, 100); pi = i; pt = t; }
}

class Audio
{
    public static volatile float Bass, Level; public static long OnsetMs; static float vocPrev, vocFluxAvg = 0.02f, vocMax = 0.01f;
    static float max = 0.02f;
    static readonly float[] buf = new float[1024]; static int n;
    static NAudio.Wave.WasapiLoopbackCapture? cap;
    public static void Start()
    {
        cap = new NAudio.Wave.WasapiLoopbackCapture();
        int ch = cap.WaveFormat.Channels;
        cap.DataAvailable += (s, e) =>
        {
            int step = 4 * ch;
            for (int i = 0; i + step <= e.BytesRecorded; i += step)
            {
                float m = 0; for (int c = 0; c < ch; c++) m += BitConverter.ToSingle(e.Buffer, i + c * 4);
                buf[n++] = m / ch;
                if (n == buf.Length) { Analyze(); n = 0; }
            }
        };
        cap.StartRecording();
    }
    static void Analyze()
    {
        var f = new NAudio.Dsp.Complex[1024];
        double lv = 0;
        for (int i = 0; i < 1024; i++) { f[i].X = buf[i] * (float)NAudio.Dsp.FastFourierTransform.HammingWindow(i, 1024); lv += buf[i] * buf[i]; }
        NAudio.Dsp.FastFourierTransform.FFT(true, 10, f);
        float b = 0; int hz = cap!.WaveFormat.SampleRate;
        int hi = Math.Max(2, (int)(250.0 * 1024 / hz));
        for (int i = 1; i <= hi; i++) b += MathF.Sqrt(f[i].X * f[i].X + f[i].Y * f[i].Y);
        b /= hi; max = Math.Max(max * 0.9995f, b);
        float voc = 0; int v0 = Math.Max(2, (int)(300.0 * 1024 / hz)), v1 = (int)(4000.0 * 1024 / hz); for (int i = v0; i < v1; i++) voc += MathF.Sqrt(f[i].X * f[i].X + f[i].Y * f[i].Y); voc /= (v1 - v0);
        vocMax = Math.Max(vocMax * 0.9995f, voc); float vn = Math.Min(1.2f, voc / vocMax);
        float flux = Math.Max(0, vn - vocPrev); vocPrev = vn; vocFluxAvg = vocFluxAvg * 0.94f + flux * 0.06f;
        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if (flux > vocFluxAvg * 2.2f + 0.012f && vn > 0.04f && nowMs - OnsetMs > 110) OnsetMs = nowMs;
        Bass = Math.Clamp(b / max, 0f, 1f); Level = (float)Math.Sqrt(lv / 1024);
    }
}

class Program
{
    static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pepel");
    static StreamWriter? log;
    public static volatile string CurrentArtist = "", CurrentTitle = "";
    public static string[] RunArgs = Array.Empty<string>();
    public static void Log(string s)
    {
        try
        {
            var f = Path.Combine(Dir, "журнал.txt");
            if (File.Exists(f) && new FileInfo(f).Length > 512 * 1024) File.Move(f, f + ".old", true);
            File.AppendAllText(f, $"{DateTime.Now:HH:mm:ss} {s}\n");
        }
        catch { }
    }

    static int GetSystemMetrics(int i) => Native.GetSystemMetrics(i);
    static volatile bool GameNow; static string gameWhy = "";
    static readonly HashSet<string> Skip = new() { "Paperwall-Wallpaper", "Paperwall", "Godot_v4.7.2-stable_mono_win64", "Godot_v4.7.2-stable_mono_win64_console", "Lively", "Lively.Player.WebView2", "PepelBridge", "explorer", "ShellExperienceHost", "SearchHost", "StartMenuExperienceHost", "TextInputHost" };
    // самое верхнее настоящее окно: если оно закрывает весь монитор — обои не видны, ставим паузу
    static bool TopWindowCovers()
    {
        bool res = false, done = false;
        Native.EnumWindows((h, _) =>
        {
            if (done) return false;
            if (!Native.IsWindowVisible(h) || Native.IsIconic(h)) return true;
            Native.DwmGetWindowAttribute(h, 14, out int cloaked, 4); if (cloaked != 0) return true;
            var sb = new StringBuilder(64); Native.GetClassName(h, sb, 64); var c = sb.ToString();
            if (c is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "SHELLDLL_DefView" or "Windows.UI.Core.CoreWindow" or "XamlExplorerHostIslandWindow" or "NotifyIconOverflowWindow" or "TopLevelWindowForOverflowXamlIsland") return true;
            Native.GetWindowRect(h, out var r); if (r.R - r.L < 50 || r.B - r.T < 50) return true;
            Native.GetWindowThreadProcessId(h, out uint pid); string pn = ""; try { pn = System.Diagnostics.Process.GetProcessById((int)pid).ProcessName; } catch { }
            if (Skip.Contains(pn) || IsOwn(pid)) return true;
            var mi = new Native.MONITORINFO { cb = Marshal.SizeOf<Native.MONITORINFO>() };
            Native.GetMonitorInfo(Native.MonitorFromWindow(h, 2), ref mi);
            res = r.L <= mi.work.L && r.T <= mi.work.T && r.R >= mi.work.R && r.B >= mi.work.B; // закрывает рабочую область: обои не видны
            gameWhy = $"{pn} / {c} [{r.L},{r.T},{r.R},{r.B}]"; done = true; return false;
        }, IntPtr.Zero);
        return res;
    }
    static bool GameFullscreen()
    {
        if (TopWindowCovers()) return true;
        try
        {
            var h = Native.GetForegroundWindow(); if (h == IntPtr.Zero) return false;
            var sb = new StringBuilder(64); Native.GetClassName(h, sb, 64);
            var c = sb.ToString();
            if (c is "Progman" or "WorkerW" or "Shell_TrayWnd" or "SHELLDLL_DefView") return false;
            Native.GetWindowRect(h, out var r);
            var mi = new Native.MONITORINFO { cb = Marshal.SizeOf<Native.MONITORINFO>() };
            Native.GetMonitorInfo(Native.MonitorFromWindow(h, 2), ref mi);
            bool cover = r.L <= mi.mon.L && r.T <= mi.mon.T && r.R >= mi.mon.R && r.B >= mi.mon.B;
            if (cover) { Native.GetWindowThreadProcessId(h, out uint pid); string pn = ""; try { pn = System.Diagnostics.Process.GetProcessById((int)pid).ProcessName; } catch { } gameWhy = $"{pn} / {c} [{r.L},{r.T},{r.R},{r.B}]"; if (pn.StartsWith("Godot") || pn.StartsWith("Paperwall") || IsOwn(pid) || pn.StartsWith("Lively") || pn == "PepelBridge" || pn == "explorer" || pn == "ShellExperienceHost" || pn == "SearchHost" || pn == "StartMenuExperienceHost") return false; return true; }
            if (Native.SHQueryUserNotificationState(out int s) == 0 && (s == 3 || s == 4)) return true; // D3D fullscreen / presentation
        }
        catch { }
        return false;
    }

    // windows of our own processes (bridge and the wallpaper itself) must never count as "something covering the desktop"
    public static bool IsOwn(uint pid) { try { return pid == (uint)Environment.ProcessId || (GodotProc != null && !GodotProc.HasExited && pid == (uint)GodotProc.Id); } catch { return false; } }
    static Mutex? singleInstance;
    public static volatile bool WallEnabled = true; public static System.Diagnostics.Process? GodotProc;
    public static void SetWall(bool on)
    {
        WallEnabled = on; Log(on ? "обои включены из трея" : "обои выключены из трея");
        if (!on) { try { GodotProc?.Kill(); } catch { } }
    }
    static void Watch(string godot, string proj)
    {
        var starts = new Queue<DateTime>();
        while (true)
        {
            if (!WallEnabled) { Thread.Sleep(500); continue; }
            while (starts.Count > 0 && (DateTime.Now - starts.Peek()).TotalMinutes > 2) starts.Dequeue();
            if (starts.Count >= 4) { Log("сторож: Godot падает слишком часто — остановлен, обои не перезапускаю"); return; }
            starts.Enqueue(DateTime.Now);
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo(godot) { UseShellExecute = false };
                // start off-screen so no Godot window flashes before it is embedded under the icons
                var gargs = string.IsNullOrEmpty(proj) || proj == "-" ? new[] { "--minimized", "--", "--layered" } : new[] { "--path", proj, "--minimized", "--", "--layered" };
                foreach (var a in gargs) psi.ArgumentList.Add(a);
                using var pr = System.Diagnostics.Process.Start(psi)!;
                GodotProc = pr;
                Log($"сторож: Godot запущен (pid {pr.Id})");
                pr.WaitForExit();
                Log($"сторож: Godot завершился, код {pr.ExitCode}");
                if (!WallEnabled) starts.Clear();   // выключили из трея — это не падение
            }
            catch (Exception e) { Log("сторож: ошибка запуска " + e.Message); }
            Thread.Sleep(2000);
        }
    }

    [DllImport("user32")] static extern bool SetProcessDPIAware();
    static async Task Main(string[] args)
    {
        SetProcessDPIAware();
        if (args.Contains("--restore-ui")) { Immersive.Restore(); return; }
        if (args.Contains("--session-info")) { var mg2 = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync(); var s2 = mg2.GetCurrentSession(); if (s2 == null) File.WriteAllText(Path.Combine(Dir, "session.txt"), "none"); else { var pr = await s2.TryGetMediaPropertiesAsync(); File.WriteAllText(Path.Combine(Dir, "session.txt"), $"{s2.GetPlaybackInfo().PlaybackStatus} | {pr.Artist} — {pr.Title}"); } return; }   // diagnostic
        if (args.Contains("--yandex-test")) { Directory.CreateDirectory(Dir); var mg = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync(); Buttons.Log = Log; Buttons.Session = () => mg.GetCurrentSession(); await Buttons.StartYandexAndPlay(); return; }   // diagnostic   // safety: bring back icons and taskbar if they stayed hidden
        if (args.Length >= 2 && args[0] == "--check")
        {   // проверка текстов: файл со строками "исполнитель|название|секунд"
            var res = new List<string>();
            foreach (var ln in File.ReadAllLines(args[1]))
            {
                var p = ln.Split('|'); if (p.Length < 3 || ln.StartsWith("#")) continue;
                double d = double.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture); string why = "";
                Lyrics.Log = s => why = s;
                var r = await Lyrics.Find(p[1], p[0], () => d);
                res.Add($"{p[0]} — {p[1]} ({d}s)\t{(r == null ? "БАЗА НЕ ОТВЕТИЛА" : r == "" ? "текста нет" : "ЕСТЬ")}\t{why}");
            }
            File.WriteAllLines(args[1] + ".результат.txt", res); return;
        }
        // one instance only: autostart can fire from several places (Run key, scheduled task) — a second copy just exits
        singleInstance = new Mutex(true, @"Local\PaperwallBridge", out bool firstInstance); if (!firstInstance) return;
        Directory.CreateDirectory(Dir); Cfg.Migrate();
        Log("мост запущен");
        // сторож: --run "<godot.exe>" "<папка проекта>" — запускает Godot и перезапускает при падении (не чаще 4 раз за 2 минуты)
        // без аргументов: рядом лежит Paperwall-Wallpaper.exe (релизная сборка) — запускаем его под сторожем
        var sibling = Path.Combine(AppContext.BaseDirectory, "Paperwall-Wallpaper.exe");
        if (args.Length == 0 && File.Exists(sibling)) args = new[] { "--run", sibling, "-" };
        int ri = Array.IndexOf(args, "--run");
        if (ri >= 0 && args.Length > ri + 2) { RunArgs = args.Skip(ri).Take(3).ToArray(); _ = Task.Run(() => Watch(args[ri + 1], args[ri + 2])); }
        Tray.Start(); Weather.Start(); Immersive.Start(); try { Audio.Start(); Log("звук: захват включён"); } catch (Exception e) { Log("звук: ошибка " + e.Message); }
        var udp = new UdpClient(); var ep = new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 47800);
        // fast watcher: the wallpaper must react to a window covering/uncovering the desktop within ~100 ms, not 500 ms
        _ = Task.Run(async () =>
        {
            bool last = false;
            while (true)
            {
                try
                {
                    bool g = GameFullscreen(); GameNow = g;
                    if (g != last) { last = g; var c = JsonSerializer.SerializeToUtf8Bytes(new { ctl = true, game = g }); await udp.SendAsync(c, c.Length, ep); }
                }
                catch { }
                await Task.Delay(100);
            }
        });
        var mgr = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        Buttons.Log = Log; Buttons.Session = () => mgr.GetCurrentSession();
        { var pb = System.Windows.Forms.Screen.PrimaryScreen!.Bounds; Buttons.Start(pb.X, pb.Y, pb.Width, pb.Height); Immersive.Primary = pb; }
        string lyrPath = ""; int lyrVer = 0; string lyrKey = ""; Lyrics.Log = Log; string lastWhy = ""; string lastKey = ""; string coverPath = ""; int coverVer = 0; bool lastGame = false; bool lastPlaying = false;
        while (true)
        {
            try
            {
                Cpu.Tick(); bool game = GameNow; if (gameWhy != lastWhy) { lastWhy = gameWhy; Log("верхнее окно: " + gameWhy); }
                if (game != lastGame) { Log(game ? "полноэкранная игра: пауза (" + gameWhy + ")" : "игра закрыта: обои работают"); lastGame = game; }
                object msg;
                var s = mgr.GetCurrentSession();
                if (s == null) Immersive.Playing = false; if (s == null) msg = new { game, has = false, cpu = Cpu.Percent, imm = Immersive.IsHidden, level = Audio.Level, drag = -1f, wxT = double.IsNaN(Weather.Temp) ? -999 : Weather.Temp, wxC = Weather.Code, wxN = Weather.City, bass = Audio.Bass, btn = Buttons.LastBtn, btnAt = Buttons.LastBtnAt };
                else
                {
                    var p = await s.TryGetMediaPropertiesAsync();
                    var t = s.GetTimelineProperties();
                    var st = s.GetPlaybackInfo().PlaybackStatus;
                    bool playing = st == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                    var key = $"{p.Artist}|{p.Title}";
                    if (key != lastKey)
                    {
                        lastKey = key; CurrentArtist = p.Artist ?? ""; CurrentTitle = p.Title ?? ""; lyrPath = ""; lyrVer++; { var k = key; var ti = p.Title; var ar = p.Artist; var s2 = s; Task.Run(async () => { for (int tr = 0; tr < 4; tr++) { string? r = null; try { r = await Lyrics.Find(ti, ar, () => { try { return s2.GetTimelineProperties().EndTime.TotalSeconds; } catch { return 0; } }); } catch (Exception e) { Log("текст: ошибка " + e.Message); } if (lastKey != k) return; if (r != null) { lyrPath = r; lyrVer++; return; } await Task.Delay(20000); if (lastKey != k) return; } }); } Log($"трек: {p.Artist} — {p.Title}, {t.EndTime:mm\\:ss}");
                        if (p.Thumbnail != null)
                        {
                            try
                            {
                                using var rs = await p.Thumbnail.OpenReadAsync();
                                var buf = new byte[rs.Size]; using var rd = new DataReader(rs);
                                await rd.LoadAsync((uint)rs.Size); rd.ReadBytes(buf);
                                coverVer++; coverPath = Path.Combine(Dir, $"cover{coverVer % 2}.img");
                                File.WriteAllBytes(coverPath, buf); Log($"обложка: {buf.Length} байт");
                            }
                            catch (Exception e) { Log("обложка: ошибка " + e.Message); coverPath = ""; }
                        }
                        else coverPath = "";
                    }
                    Immersive.Playing = playing; if (playing != lastPlaying) { Log(playing ? "музыка играет" : "музыка на паузе"); lastPlaying = playing; }
                    msg = new
                    {
                        game, has = true, wxT = double.IsNaN(Weather.Temp) ? -999 : Weather.Temp, wxC = Weather.Code, wxN = Weather.City, bass = Audio.Bass, level = Audio.Level, app = s.SourceAppUserModelId, title = p.Title, artist = p.Artist, album = p.AlbumTitle,
                        pos = t.Position.TotalSeconds, posAt = t.LastUpdatedTime.ToUnixTimeMilliseconds(), onset = Audio.OnsetMs, lyr = lyrPath, lyrVer, end = t.EndTime.TotalSeconds, playing,
                        cover = coverPath, coverVer, cpu = Cpu.Percent, imm = Immersive.IsHidden, btn = Buttons.LastBtn, btnAt = Buttons.LastBtnAt, drag = Buttons.ShowFrac, at = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                    };
                }
                var b = JsonSerializer.SerializeToUtf8Bytes(msg);
                await udp.SendAsync(b, b.Length, ep);
            }
            catch (Exception e) { Log("ошибка: " + e.Message); }
            await Task.Delay(500);
        }
    }
}





























