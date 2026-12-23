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
    [DllImport("user32")] public static extern bool IsZoomed(IntPtr h);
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
    public static volatile float Bass, Level; static long onsetMs, dataMs; static readonly System.Collections.Concurrent.ConcurrentQueue<long> onsets = new(); static float vocPrev, vocFluxAvg = 0.02f, vocMax = 0.01f;
    static float max = 0.02f, dbTop = -30; public static volatile int[] Bands = new int[32];
    // 32 logarithmic bands 45 Hz - 13 kHz, 0..99 relative to the loudest recent level
    static void Spectrum(NAudio.Dsp.Complex[] f, int hz)
    {
        var r = new int[32]; float top = -90; var db = new float[32];
        for (int i = 0; i < 32; i++)
        {
            double a = 45 * Math.Pow(13000 / 45.0, i / 32.0) * 1024 / hz, b = 45 * Math.Pow(13000 / 45.0, (i + 1) / 32.0) * 1024 / hz; float m = 0;
            for (int k = Math.Max(1, (int)a); k <= Math.Max(1, (int)b); k++) m = MathF.Max(m, f[k].X * f[k].X + f[k].Y * f[k].Y);
            db[i] = 10 * MathF.Log10(m + 1e-12f) + i * 0.75f; top = MathF.Max(top, db[i]);   // highs are naturally quieter
        }
        dbTop = MathF.Max(MathF.Max(dbTop - 0.02f, top), -65); for (int i = 0; i < 32; i++) r[i] = (int)(99 * Math.Clamp((db[i] - dbTop + 38) / 38, 0, 1)); Bands = r;
    }
    static readonly float[] buf = new float[1024]; static int n;
    static NAudio.Wave.WasapiLoopbackCapture? cap;
    static long Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    // every voice onset detected since the previous call (UTC, ms)
    public static List<long> TakeOnsets() { var l = new List<long>(); while (onsets.TryDequeue(out var o)) l.Add(o); return l; }
    // loopback capture delivers nothing while the PC is silent: without this check the last values would stay forever
    public static bool Silent => Now() - Interlocked.Read(ref dataMs) > 250;
    public static void Start()
    {
        cap = new NAudio.Wave.WasapiLoopbackCapture();
        int ch = cap.WaveFormat.Channels;
        cap.DataAvailable += (s, e) =>
        {
            int step = 4 * ch, hz = cap.WaveFormat.SampleRate; long end = Now(); Interlocked.Exchange(ref dataMs, end);
            for (int i = 0; i + step <= e.BytesRecorded; i += step)
            {
                float m = 0; for (int c = 0; c < ch; c++) m += BitConverter.ToSingle(e.Buffer, i + c * 4);
                buf[n++] = m / ch;
                // one delivery holds several blocks: date each by its middle, not by the moment of delivery
                if (n == buf.Length) { Analyze(end - ((e.BytesRecorded - i) / step - 1 + buf.Length / 2) * 1000L / hz); n = 0; }
            }
        };
        cap.StartRecording();
    }
    static readonly float[] Ham = Enumerable.Range(0, 1024).Select(i => (float)NAudio.Dsp.FastFourierTransform.HammingWindow(i, 1024)).ToArray();
    static void Analyze(long atMs)
    {
        var f = new NAudio.Dsp.Complex[1024];
        double lv = 0;
        for (int i = 0; i < 1024; i++) { f[i].X = buf[i] * Ham[i]; lv += buf[i] * buf[i]; }
        NAudio.Dsp.FastFourierTransform.FFT(true, 10, f);
        float b = 0; int hz = cap!.WaveFormat.SampleRate; Spectrum(f, hz);
        int hi = Math.Max(2, (int)(250.0 * 1024 / hz));
        for (int i = 1; i <= hi; i++) b += MathF.Sqrt(f[i].X * f[i].X + f[i].Y * f[i].Y);
        b /= hi; max = Math.Max(max * 0.9995f, b);
        float voc = 0; int v0 = Math.Max(2, (int)(300.0 * 1024 / hz)), v1 = (int)(4000.0 * 1024 / hz); for (int i = v0; i < v1; i++) voc += MathF.Sqrt(f[i].X * f[i].X + f[i].Y * f[i].Y); voc /= (v1 - v0);
        vocMax = Math.Max(vocMax * 0.9995f, voc); float vn = Math.Min(1.2f, voc / vocMax);
        float flux = Math.Max(0, vn - vocPrev); vocPrev = vn; vocFluxAvg = vocFluxAvg * 0.94f + flux * 0.06f;
        bool own = Sfx.Heard(atMs);
        if (!own && flux > vocFluxAvg * 2.2f + 0.012f && vn > 0.04f && atMs - onsetMs > 110) { onsetMs = atMs; onsets.Enqueue(atMs); }
        float bs = Math.Clamp(b / max, 0f, 1f); Bass = own ? Math.Min(Bass, bs) : bs; Level = (float)Math.Sqrt(lv / 1024);
    }
}

// Position of the track. Players report it from time to time, between reports it is extrapolated. Some do not report on pause/resume:
// then the pause would be counted as played time and the lyrics would run ahead by its length.
class PlayClock
{
    string key = ""; long seen, pausedAt, pausedMs; bool was;
    public (double pos, long at) Update(string k, double pos, long at, bool playing)
    {
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if (k != key) { key = k; was = playing; seen = at; pausedAt = pausedMs = 0; }
        if (at != seen) { seen = at; pausedMs = 0; if (pausedAt != 0) pausedAt = playing ? 0 : at; }   // a fresh report makes the correction unnecessary
        if (was && !playing) pausedAt = Math.Max(now - 250, at);
        if (!was && playing && pausedAt != 0) { long d = now - 250 - pausedAt; if (d > 0) { pausedMs += d; if (d > 700) Program.Log($"position: the player did not report the resume, pause of {d / 1000.0:0.0} s taken out"); } pausedAt = 0; }
        was = playing;
        if (!playing && pausedAt != 0 && at < pausedAt) pos += (pausedAt - at - pausedMs) / 1000.0;
        return (pos, at + pausedMs);
    }
}

class Program
{
    static readonly int[] NoBands = new int[32];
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
    public static volatile bool ReloadLyrics; static volatile bool GameNow; static string gameWhy = ""; static bool debugLog;   // debug_log in the settings: also write which windows are open (off: the log says nothing about other programs)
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
            Native.GetWindowThreadProcessId(h, out uint pid); string pn = Safe.Name(pid);
            if (Skip.Contains(pn) || IsOwn(pid)) return true;
            var mi = new Native.MONITORINFO { cb = Marshal.SizeOf<Native.MONITORINFO>() };
            Native.GetMonitorInfo(Native.MonitorFromWindow(h, 2), ref mi);
            res = r.L <= mi.work.L && r.T <= mi.work.T && r.R >= mi.work.R && r.B >= mi.work.B; // закрывает рабочую область: обои не видны
            if (debugLog) gameWhy = $"{pn} / {c} [{r.L},{r.T},{r.R},{r.B}]"; done = true; return false;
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
            if (cover) { Native.GetWindowThreadProcessId(h, out uint pid); string pn = Safe.Name(pid); if (debugLog) gameWhy = $"{pn} / {c} [{r.L},{r.T},{r.R},{r.B}]"; if (pn.StartsWith("Godot") || pn.StartsWith("Paperwall") || IsOwn(pid) || pn.StartsWith("Lively") || pn == "PepelBridge" || pn == "explorer" || pn == "ShellExperienceHost" || pn == "SearchHost" || pn == "StartMenuExperienceHost") return false; return true; }
            if (Native.SHQueryUserNotificationState(out int s) == 0 && (s == 3 || s == 4)) return true; // D3D fullscreen / presentation
        }
        catch { }
        return false;
    }

    // a real fullscreen program (game, video), not just a maximised window: heavy work waits for its end
    public static bool RealGame()
    {
        try
        {
            if (Native.SHQueryUserNotificationState(out int s) == 0 && s == 3) return true;
            var h = Native.GetForegroundWindow(); if (h == IntPtr.Zero || Native.IsZoomed(h)) return false; Native.GetWindowThreadProcessId(h, out uint pid); if (IsOwn(pid)) return false;
            string pn = Safe.Name(pid); if (Skip.Contains(pn)) return false;
            Native.GetWindowRect(h, out var r); var mi = new Native.MONITORINFO { cb = Marshal.SizeOf<Native.MONITORINFO>() }; Native.GetMonitorInfo(Native.MonitorFromWindow(h, 2), ref mi);
            return r.L <= mi.mon.L && r.T <= mi.mon.T && r.R >= mi.mon.R && r.B >= mi.mon.B;
        }
        catch { return false; }
    }
    // windows of our own processes (bridge and the wallpaper itself) must never count as "something covering the desktop"
    public static bool IsOwn(uint pid) { try { return pid == (uint)Environment.ProcessId || (GodotProc != null && !GodotProc.HasExited && pid == (uint)GodotProc.Id); } catch { return false; } }
    static Mutex? singleInstance;
    public static volatile bool WallEnabled = true; public static System.Diagnostics.Process? GodotProc;
    public static void SetWall(bool on)
    {
        WallEnabled = on; Log(on ? "обои включены из трея" : "обои выключены из трея");
        if (on) return; var g = GodotProc; if (g == null) return;
        try { using var u = new UdpClient(); var c = JsonSerializer.SerializeToUtf8Bytes(new { key = Key, bye = true }); u.Send(c, c.Length, Wall); if (!g.WaitForExit(1600)) g.Kill(); } catch { try { g.Kill(); } catch { } }   // it fades out by itself; a hung one is stopped
    }
    // the greeting is shown once, when the desktop is in sight for the first time
    static void Greet(UdpClient udp)
    {
        try
        {
            if (Cfg.Load()["welcomed"] != null) { greeted = true; return; }
            if (!System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners().Any(e => e.Port == Wall.Port)) { seenFor = 0; return; }   // not ready to listen yet
            if (++seenFor < 5) return;
            greeted = true; var c = JsonSerializer.SerializeToUtf8Bytes(new { key = Key, welcome = true }); udp.Send(c, c.Length, Wall); Cfg.Set("welcomed", true); Log("greeting shown");
        }
        catch (Exception e) { greeted = true; Log("greeting: " + e.Message); }
    }
    static bool greeted; static int seenFor;
    // The wallpaper accepts packets only with this key (new on every start, passed in its environment): other programs cannot feed it.
    // The port is any free one: a second user of the PC has a wallpaper of their own.
    static readonly string Key = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16)); static volatile System.Net.IPEndPoint Wall = new(System.Net.IPAddress.Loopback, 47800);
    static int FreePort() { using var u = new UdpClient(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 0)); return ((System.Net.IPEndPoint)u.Client.LocalEndPoint!).Port; }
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
                int port = FreePort(); psi.Environment["PAPERWALL_KEY"] = Key; psi.Environment["PAPERWALL_PORT"] = port.ToString(); Wall = new(System.Net.IPAddress.Loopback, port);
                using var pr = System.Diagnostics.Process.Start(psi)!; Safe.Tie(pr);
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
        SetProcessDPIAware(); AppDomain.CurrentDomain.SetData("REGEX_DEFAULT_MATCH_TIMEOUT", TimeSpan.FromSeconds(2));   // titles and lyrics come from outside
        if (args.Contains("--restore-ui")) { Immersive.Restore(); return; }
        if (args.Contains("--autostart-on")) { Directory.CreateDirectory(Dir); Environment.ExitCode = Autostart.Enable("") ? 0 : 1; return; }   // used by the installer
        if (args.Contains("--autostart-off")) { Environment.ExitCode = Autostart.Disable() ? 0 : 1; return; }
        if (args.Length >= 2 && args[0] == "--check")
        {   // проверка текстов: файл со строками "исполнитель|название|секунд"
            var res = new List<string>();
            foreach (var ln in File.ReadAllLines(args[1]))
            {
                var p = ln.Split('|'); if (p.Length < 3 || ln.StartsWith("#")) continue;
                double d = double.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture); string why = "";
                Lyrics.Log = s => why = s;
                var (r, _) = await Lyrics.Find(p[1], p[0], () => d);
                res.Add($"{p[0]} — {p[1]} ({d}s)\t{(r == null ? "БАЗА НЕ ОТВЕТИЛА" : r == "" ? "текста нет" : "ЕСТЬ")}\t{why}");
            }
            File.WriteAllLines(args[1] + ".результат.txt", res); return;
        }
        // one instance only: autostart can fire from several places (Run key, scheduled task) — a second copy just exits
        singleInstance = new Mutex(true, @"Local\PaperwallBridge", out bool firstInstance); if (!firstInstance) return;
        Directory.CreateDirectory(Dir); Cfg.Migrate(); try { debugLog = Cfg.Load()["debug_log"]?.GetValue<bool>() ?? false; } catch { }
        Log("мост запущен");
        // Task Scheduler starts programs below normal priority and the wallpaper inherits it: on a fully loaded PC it then waits for minutes even to start
        try { using var me = System.Diagnostics.Process.GetCurrentProcess(); if (me.PriorityClass is System.Diagnostics.ProcessPriorityClass.BelowNormal or System.Diagnostics.ProcessPriorityClass.Idle) { me.PriorityClass = System.Diagnostics.ProcessPriorityClass.Normal; Log("priority raised to normal"); } } catch (Exception e) { Log("priority: " + e.Message); }
        // сторож: --run "<godot.exe>" "<папка проекта>" — запускает Godot и перезапускает при падении (не чаще 4 раз за 2 минуты)
        // без аргументов: рядом лежит Paperwall-Wallpaper.exe (релизная сборка) — запускаем его под сторожем
        var sibling = Path.Combine(AppContext.BaseDirectory, "Paperwall-Wallpaper.exe");
        if (args.Length == 0 && File.Exists(sibling)) args = new[] { "--run", sibling, "-" };
        int ri = Array.IndexOf(args, "--run");
        if (ri >= 0 && args.Length > ri + 2) { RunArgs = args.Skip(ri).Take(3).ToArray(); _ = Task.Run(() => Watch(args[ri + 1], args[ri + 2])); }
        WordTiming.Start(); Tray.Start(); Weather.Start(); Immersive.Start(); Sfx.Start(); try { Audio.Start(); Log("звук: захват включён"); } catch (Exception e) { Log("звук: ошибка " + e.Message); }
        var udp = new UdpClient();
        // fast watcher: the wallpaper must react to a window covering/uncovering the desktop within ~100 ms, not 500 ms
        _ = Task.Run(async () =>
        {
            bool last = false;
            while (true)
            {
                try
                {
                    bool g = GameFullscreen(); GameNow = g;
                    if (g != last) { last = g; var c = JsonSerializer.SerializeToUtf8Bytes(new { key = Key, ctl = true, game = g }); await udp.SendAsync(c, c.Length, Wall); }
                }
                catch { }
                await Task.Delay(100);
            }
        });
        // sound goes in its own small packet ~30 times a second: word reveal needs onsets within ~0.1 s, the 500 ms status packet lost most of them
        _ = Task.Run(async () =>
        {
            bool wasQuiet = false; (long, float) sent = default; long sentAt = 0; using var ua = new UdpClient(); using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(25));
            while (await timer.WaitForNextTickAsync())
            {
                try
                {
                    var on = Audio.TakeOnsets(); if (GameNow) continue; bool quiet = Audio.Silent || !Immersive.Playing && Sfx.Heard(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                    // in silence nothing changes: twice a second is enough, buttons and the seek bar go at once
                    var st = (Buttons.LastBtnAt, Buttons.ShowFrac); long now = Environment.TickCount64; if (quiet && wasQuiet && st == sent && now - sentAt < 500) continue; wasQuiet = quiet; sent = st; sentAt = now;
                    var a = JsonSerializer.SerializeToUtf8Bytes(new { key = Key, au = true, bass = quiet ? 0f : Audio.Bass, level = quiet ? 0f : Audio.Level, on, fft = quiet ? NoBands : Audio.Bands, btn = Buttons.LastBtn, btnAt = Buttons.LastBtnAt, drag = Buttons.ShowFrac });
                    await ua.SendAsync(a, a.Length, Wall);
                }
                catch { }
            }
        });
        var mgr = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        Buttons.Log = Log; Buttons.Session = () => Songs.Now;
        { var pb = System.Windows.Forms.Screen.PrimaryScreen!.Bounds; Buttons.Start(pb.X, pb.Y, pb.Width, pb.Height); Immersive.Primary = pb; }
        long songSeen = 0; double end1 = 0, end2 = 0, end3 = 0; string lyrPath = ""; int lyrVer = 0; bool lyrDone = false; var clockFix = new PlayClock(); string lyrKey = ""; Lyrics.Log = Log; string lastWhy = ""; string lastKey = ""; var cover = new CoverWatch(Dir) { Log = Log }; bool lastGame = false; bool lastPlaying = false;
        while (true)
        {
            try
            {
                Cpu.Tick(); bool game = GameNow; if (gameWhy != lastWhy) { lastWhy = gameWhy; Log("верхнее окно: " + gameWhy); }
                if (game != lastGame) { Log(game ? "рабочий стол закрыт: пауза" + (debugLog ? " (" + gameWhy + ")" : "") : "рабочий стол виден: обои работают"); lastGame = game; }
                if (!greeted && WallEnabled) { if (game) seenFor = 0; else Greet(udp); }
                object msg;
                var (s, p, blank) = await Songs.Pick(mgr);
                // between two songs a player may give no name for a moment: the old song stays on the screen
                if (s == null && blank && lastKey != "" && Environment.TickCount64 - songSeen < 2500) { await Task.Delay(250); continue; }
                Songs.Now = s;
                if (s == null) { Immersive.Playing = false; WordTiming.Gone(); lastKey = CurrentArtist = CurrentTitle = ""; }
                if (s == null || p == null) msg = new { key = Key, game, has = false, cpu = Cpu.Percent, imm = Immersive.IsHidden, wxT = double.IsNaN(Weather.Temp) ? -999 : Weather.Temp, wxC = Weather.Code, wxN = Weather.City };
                else
                {
                    var t = s.GetTimelineProperties();
                    var st = s.GetPlaybackInfo().PlaybackStatus;
                    bool playing = st == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                    var key = $"{p.Artist}|{p.Title}"; if (key.Length > 600) key = key[..600]; songSeen = Environment.TickCount64;
                    if (key != lastKey)
                    {
                        lastKey = key; CurrentArtist = p.Artist ?? ""; CurrentTitle = p.Title ?? ""; lyrDone = false; lyrPath = ""; lyrVer++; { var k = key; var ti = p.Title; var ar = p.Artist; var s2 = s; var len = new SongEnd(end3, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                        double End() { try { var x = s2.GetTimelineProperties(); return len.Read(x.EndTime.TotalSeconds, x.LastUpdatedTime.ToUnixTimeMilliseconds(), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()); } catch { return 0; } }
                        Task.Run(async () =>
                        {
                            for (int tr = 0; tr < 4; tr++)
                            {
                                string? r = null; double used = -1; try { (r, used) = await Lyrics.Find(ti, ar, End); } catch (Exception e) { Log("текст: ошибка " + e.Message); } if (lastKey != k) return;
                                if (r != null)
                                {
                                    lyrPath = r; lyrDone = true; lyrVer++; if (used != 0) return;
                                    // chosen without the length: once it is known, choose again
                                    for (int i = 0; i < 40 && End() <= 0; i++) { await Task.Delay(500); if (lastKey != k) return; }
                                    if (End() <= 0) return; try { (r, _) = await Lyrics.Find(ti, ar, End, true); } catch { return; } if (lastKey == k && r != null) { lyrPath = r; lyrVer++; } return;
                                }
                                await Task.Delay(20000); if (lastKey != k) return;
                            }
                        }); } Log($"трек: {p.Artist} — {p.Title}, {t.EndTime:mm\\:ss}");
                        cover.Song(Environment.TickCount64 / 1000.0);
                    }
                    { double tc = Environment.TickCount64 / 1000.0; if (cover.Due(tc)) { byte[]? img = null; try { img = await CoverWatch.Read(p.Thumbnail); } catch (Exception e) { Log("обложка: ошибка " + e.Message); } cover.Take(img, tc); } }
                    end3 = end2; end2 = end1; end1 = t.EndTime.TotalSeconds;   // the length as it was a second before the song changed
                    Immersive.Playing = playing; if (playing != lastPlaying) { Log(playing ? "музыка играет" : "музыка на паузе"); lastPlaying = playing; }
                    var (posNow, posAtNow) = clockFix.Update(key, t.Position.TotalSeconds, t.LastUpdatedTime.ToUnixTimeMilliseconds(), playing);
                    if (WordTiming.TakeChanged(key) | ReloadLyrics) { ReloadLyrics = false; lyrVer++; }
                    WordTiming.Tick(key, s.SourceAppUserModelId, posNow, posAtNow, playing, t.EndTime.TotalSeconds, lyrPath, lyrDone);
                    msg = new
                    {
                        key = Key, game, has = true, wxT = double.IsNaN(Weather.Temp) ? -999 : Weather.Temp, wxC = Weather.Code, wxN = Weather.City, app = s.SourceAppUserModelId, title = p.Title, artist = p.Artist, album = p.AlbumTitle,
                        pos = posNow, posAt = posAtNow, lyr = lyrPath, words = WordTiming.Enabled, lyrVer, lyrDone, end = t.EndTime.TotalSeconds, playing,
                        cover = cover.Path, coverVer = cover.Ver, cpu = Cpu.Percent, imm = Immersive.IsHidden, at = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                    };
                }
                var b = JsonSerializer.SerializeToUtf8Bytes(msg);
                await udp.SendAsync(b, b.Length, Wall);
            }
            catch (Exception e) { Log("ошибка: " + e.Message); }
            await Task.Delay(500);
        }
    }
}





























