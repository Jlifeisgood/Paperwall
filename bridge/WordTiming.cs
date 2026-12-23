using System.Runtime.InteropServices;
using System.Text.Json;

// Exact word times: while a song plays, the sound of the player (nothing else) is kept in memory by song position; then a separate program,
// Paperwall-Align.exe, finds in it when every word is sung and closes. The sound is deleted right after that. Works only if the "word pack"
// (the program + the model) is present: settings "word_pack", or <app>\align.
static class WordTiming
{
    const int Hz = PlayerAudio.Hz, Fr = Hz / 50;
    public static volatile bool Enabled = true; static string exe = "", model = ""; static readonly string Tmp = Path.Combine(Cfg.Dir, "align-tmp");
    // Only music players are recorded. Anything else that plays sound (browsers, messengers, calls, video) is never recorded, known or not.
    // Another player can be added by its process name in the settings: "record_apps": ["name"].
    static readonly HashSet<string> Players = new() { "яндексмузыка", "yandexmusic", "spotify", "applemusic", "itunes", "tidal", "tidalplayer", "deezer", "vkmusic", "vkмузыка", "вкмузыка", "звук", "zvuk", "amazonmusic", "qobuz", "soundcloud",
        "youtubemusic", "youtubemusicdesktopapp", "ytmdesktop", "aimp", "foobar2000", "winamp", "musicbee", "mediamonkey", "wmplayer", "microsoftmediaplayer", "musicui", "vlc", "strawberry", "clementine", "dopamine", "cider", "feishin", "plexamp", "nuclear" };
    static string N(string s) => new(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
    static bool Allowed(string process)
    {
        if (Players.Contains(N(process))) return true;
        try { return Cfg.Load()["record_apps"] is System.Text.Json.Nodes.JsonArray l && l.Any(x => x?.GetValue<string>() is { } s && N(s) == N(process)); } catch { return false; }
    }
    public static bool Ready => exe != "";
    static readonly object gate = new();
    // current song
    static string key = "", app = "", lyr = ""; static double pos, end, head; static long at, changedAt, pausedSince; static bool playing, lyrDone, first = true, needed, sure, wantMid; static double midAt = 35, sentSec;
    static short[] buf = Array.Empty<short>(); static bool[] cov = Array.Empty<bool>(); static int len; static long wr = -1; static List<double> lineT = new();
    static PlayerAudio? cap; static string capApp = ""; static long nextFind; static int misses;
    record Job(string Key, string Pcm, string File, string Words) { public int Tries; }
    static readonly LinkedList<Job> queue = new(); static readonly System.Collections.Concurrent.ConcurrentQueue<string> changed = new();
    static long Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    public static string WordsFile(string lyrPath) => Path.ChangeExtension(lyrPath, null) + ".words.json";

    public static void Start()
    {
        try
        {
            Enabled = Cfg.Load()["word_timing"]?.GetValue<bool>() ?? true;
            foreach (var d in new[] { Cfg.Load()["word_pack"]?.GetValue<string>() ?? "", Path.Combine(AppContext.BaseDirectory, "align") })
                if (d != "" && !d.StartsWith(@"\\") && File.Exists(Path.Combine(d, "Paperwall-Align.exe")) && File.Exists(Path.Combine(d, "words.onnx")))
                {
                    if (Safe.WhyNot(d) is { } why) { Program.Log($"words: {d} is not used: {why}"); continue; }
                    exe = Path.Combine(d, "Paperwall-Align.exe"); model = Path.Combine(d, "words.onnx"); break;
                }
            if (Directory.Exists(Tmp)) Directory.Delete(Tmp, true);   // sound left after a crash
        }
        catch (Exception e) { Program.Log("words: " + e.Message); }
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Forget();
        Program.Log(Ready ? $"words: ready ({exe})" + (Enabled ? "" : ", switched off") : "words: the word pack is not installed"); if (!Ready) return;
        new Thread(Worker) { IsBackground = true, Name = "words" }.Start();
    }
    // switched off or closing: nothing recorded stays, neither in memory nor on the disk
    public static void Switch(bool on) { Enabled = on; if (!on) Forget(); else lock (gate) { key = ""; first = true; } }
    static System.Diagnostics.Process? running;
    static void Forget()
    {
        Drop(); lock (gate) { needed = false; wr = -1; Array.Clear(cov); buf = Array.Empty<short>(); cov = Array.Empty<bool>(); len = 0; }
        lock (queue) { foreach (var j in queue) Clean(j); queue.Clear(); try { running?.Kill(); running?.WaitForExit(2000); } catch { } }
        try { if (Directory.Exists(Tmp)) Directory.Delete(Tmp, true); } catch { }
    }
    public static bool TakeChanged(string k) { bool r = false; while (changed.TryDequeue(out var c)) if (c == k) r = true; return r; }

    // true if the shown lyrics already have checked times: then the manual correction made earlier for the old times does not apply
    public static bool Aligned { get { lock (gate) return sure && Enabled; } }

    // every 500 ms from the main loop
    public static void Tick(string k, string player, double p, long pAt, bool play, double songEnd, string lyrPath, bool done)
    {
        if (!Ready || !Enabled) return;
        lock (gate)
        {
            long now = Now();
            if (k != key)
            {
                Send(true); first = first && key == ""; key = k; app = player; changedAt = now; at = 0; len = 0; wr = -1; head = 0; lyr = ""; needed = true; sure = false; wantMid = true; midAt = 25; run++; sentSec = 0; lineT.Clear();
            }
            if (len == 0 || songEnd > 30 && Math.Abs(songEnd - end) > 2) { end = songEnd; Resize(); }   // players report the length not at once and not always the same
            // a player may first report the time of the previous song: what was written by it is thrown away
            if (at != 0 && Math.Abs((pAt - p * 1000) - (at - pos * 1000)) > 150 && now - changedAt < 6000) { Array.Clear(cov); wr = -1; }
            // a seek is sometimes reported seconds later: what was written in between is in the wrong place
            else if (at != 0 && Math.Abs((pAt - p * 1000) - (at - pos * 1000)) > 150 && head > 0 && Math.Abs(p + (play ? now - pAt : 0) / 1000.0 - head) > 1) { for (int f = (int)(Math.Max(0, head - 5.5) * 50); f <= head * 50 && f < cov.Length; f++) cov[f] = false; wr = -1; head = 0; run++; }
            bool fresh = first || pAt >= changedAt - 3000; pos = p; at = pAt; if (play && !playing) pausedSince = 0; if (!play && playing) { pausedSince = now; wr = -1; }
            playing = play && fresh; lyrDone = done; if (lyrPath != lyr) { lyr = lyrPath; ReadState(); }
            if (done && lyr == "") needed = false;
            if (!Enabled) needed = false;
            double cur = play ? p + (now - pAt) / 1000.0 : p;
            if (needed && lyr != "")
            {
                double sec = Covered(); if (wantMid && !sure && sec >= midAt && lineT.Count(t => IsCov(t) && IsCov(t + 2.5)) >= 4) { if (Send(false)) midAt = sec + 18; if (midAt > 240) wantMid = false; }
                if (end > 0 && cur > end - 1.2 && play) Send(true); else if (pausedSince != 0 && now - pausedSince > 20000) { Send(true); pausedSince = 0; }
            }
        }
        Capture();
    }
    public static void Gone() { if (Ready) { lock (gate) { if (key != "") { Send(true); key = ""; first = false; needed = false; playing = false; } } Capture(); } }

    static void Resize()
    {
        int n = end is > 30 and < 900 ? (int)((end + 1) * Hz) : 0; if (n == len) return; len = n; wr = -1; if (n == 0) return;
        if (buf.Length < n) { buf = new short[n]; cov = new bool[n / Fr + 1]; } else Array.Clear(cov);
    }
    static int run;   // number of this listening: what the network has already found in it is kept in a file
    static bool IsCov(double t) { int i = (int)(t * 50); return i >= 0 && i < cov.Length && i * Fr < len && cov[i]; }
    public static string State { get { lock (gate) return $"heard {Covered():0} s of {end:0}, lines {lineT.Count(t => IsCov(t) && IsCov(t + 2.5))}/{lineT.Count}, needed {needed}, playing {playing}, checked {sure}, recording {cap != null}"; } }
    static double Covered() { int n = 0, m = Math.Min(cov.Length, len / Fr); for (int i = 0; i < m; i++) if (cov[i]) n++; return n / 50.0; }
    static void ReadState()
    {
        lineT.Clear(); sure = false; if (lyr == "" || !File.Exists(lyr)) return;
        try
        {
            using var d = JsonDocument.Parse(File.ReadAllText(lyr)); if (d.RootElement.GetProperty("approx").GetBoolean()) { needed = false; return; }
            foreach (var l in d.RootElement.GetProperty("lines").EnumerateArray()) if (l.GetProperty("text").GetString() is { } x && x.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length > 1) lineT.Add(l.GetProperty("t").GetDouble());
            var w = WordsFile(lyr); if (!File.Exists(w)) return; using var j = JsonDocument.Parse(File.ReadAllText(w)); var r = j.RootElement;
            if (r.GetProperty("ver").GetInt64() != d.RootElement.GetProperty("ver").GetInt64()) return;
            sure = r.GetProperty("sure").GetBoolean(); int have = r.GetProperty("lines").EnumerateArray().Count(l => l.ValueKind == JsonValueKind.Object);
            if (r.GetProperty("v").GetInt32() < 2) return;   // older files are measured again
            if (r.GetProperty("full").GetInt32() >= 2 || have >= lineT.Count * 0.95) needed = false;   // nothing more to learn
        }
        catch (Exception e) { Program.Log("words: " + e.Message); }
    }

    static void OnBlock(float[] b, long t)
    {
        lock (gate)
        {
            if (!needed || !playing || len == 0) { wr = -1; return; }
            double p = pos + (t - at) / 1000.0; if (p < 0 || p > end) { wr = -1; return; }
            long i = (long)(p * Hz); if (wr < 0 || Math.Abs(i - wr) > Hz * 0.15) wr = i;   // follow the samples, jump only on a real seek
            for (int k = 0; k < b.Length && wr + k < len; k++) buf[wr + k] = (short)Math.Clamp(b[k] * 32767f, -32768f, 32767f);
            for (long f = wr / Fr; f <= (wr + b.Length - 1) / Fr && f < cov.Length; f++) cov[f] = true;
            wr += b.Length; head = wr / (double)Hz;
        }
    }

    static void Capture()
    {
        bool want; string a; lock (gate) { want = Enabled && needed && playing && len > 0; a = app; }
        if (!want) { if (cap != null && (!Enabled || !needed || pausedSince != 0 && Now() - pausedSince > 10000)) Drop(); return; }
        if (cap != null && (capApp != a || !cap.Alive)) { if (cap.Error != "") { Program.Log("words: recording stopped: " + cap.Error); nextFind = Now() + 30000; } Drop(); }
        if (cap != null || Now() < nextFind) return; nextFind = Now() + 2000;
        int pid = 0; string name = ""; try { pid = PlayerAudio.FindPlayer(a); if (pid != 0) name = System.Diagnostics.Process.GetProcessById(pid).ProcessName; } catch (Exception e) { Program.Log("words: " + e.Message); nextFind = Now() + 30000; }
        if (pid == 0) { if (++misses == 5) Program.Log($"words: the sound of \"{a}\" is not found, not recording"); if (misses >= 5) nextFind = Now() + 30000; return; }
        misses = 0; if (!Allowed(name)) { Program.Log($"words: \"{name}\" is not in the list of music players, not recording"); lock (gate) needed = false; return; }
        capApp = a; cap = new PlayerAudio(pid, OnBlock); Program.Log($"words: recording {name} (pid {pid})");
    }
    static void Drop() { cap?.Dispose(); cap = null; }

    // the recorded part goes to the queue; under gate
    static bool Send(bool final)
    {
        if (!Enabled || !needed || lyr == "" || len == 0 || lineT.Count < 4) return false;
        double sec = Covered(); if (sec < 25 || sec < sentSec + 12) return false;
        var r = new List<double[]>(); int m = Math.Min(cov.Length, len / Fr); for (int i = 0; i < m; i++) if (cov[i]) { double t = i / 50.0; if (r.Count > 0 && t - r[^1][1] < 0.7) r[^1][1] = t + 0.02; else r.Add(new[] { t, t + 0.02 }); }
        r.RemoveAll(x => x[1] - x[0] < 3); if (r.Count == 0) return false;
        try
        {
            Directory.CreateDirectory(Tmp); string id = Guid.NewGuid().ToString("N"), pcm = Path.Combine(Tmp, id + ".pcm"), jf = Path.Combine(Tmp, id + ".json"), wf = WordsFile(lyr); var by = new byte[len * 2];
            foreach (var x in r) { int a = (int)(x[0] * Hz), n = Math.Min((int)(x[1] * Hz), len) - a; Buffer.BlockCopy(buf, a * 2, by, a * 2, n * 2); }
            File.WriteAllBytes(pcm, by); File.WriteAllText(jf, JsonSerializer.Serialize(new { pcm, ranges = r, lyrics = lyr, words = wf, em = Path.Combine(Tmp, $"heard{run}.em") }));
            sentSec = sec; var j = new Job(key, pcm, jf, wf);
            lock (queue) { if (!final) queue.AddFirst(j); else queue.AddLast(j); while (queue.Count > 4) { var old = queue.First!.Value; queue.RemoveFirst(); Clean(old); } }
            return true;
        }
        catch (Exception e) { Program.Log("words: " + e.Message); return false; }
    }
    static int swept;
    static void Sweep()
    {
        int now = run; if (now == swept) return; swept = now; try { foreach (var f in Directory.GetFiles(Tmp, "heard*.em")) if (Path.GetFileName(f) != $"heard{now}.em") File.Delete(f); } catch { }
    }
    static void Clean(Job j) { foreach (var f in new[] { j.Pcm, j.File, j.File + ".log" }) try { File.Delete(f); } catch { } }

    [StructLayout(LayoutKind.Sequential)] struct Mem { public uint len, load; public ulong total, avail, a, b, c, d, e; }
    [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx(ref Mem m);
    static double FreeGb() { var m = new Mem { len = (uint)Marshal.SizeOf<Mem>() }; return GlobalMemoryStatusEx(ref m) ? m.avail / 1073741824.0 : 99; }
    static void Worker()
    {
        int fails = 0; bool waited = false;
        while (true)
        {
            Thread.Sleep(1000); Job? j = null; lock (queue) { if (queue.Count > 0) j = queue.First!.Value; } if (j == null) { Sweep(); continue; }
            if (Program.RealGame() || FreeGb() < 2.5) { if (!waited) { waited = true; Program.Log("words: waiting (a game or little free memory)"); } continue; }
            waited = false; lock (queue) if (!queue.Remove(j)) continue;   // cancelled meanwhile
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true }; psi.ArgumentList.Add(model); psi.ArgumentList.Add(j.File);
                using var p = System.Diagnostics.Process.Start(psi)!; Safe.Tie(p); lock (queue) running = p; long t0 = Now(); bool stopped = false, late = false;
                while (!p.WaitForExit(250)) { if (!Enabled) { late = true; break; } if (Program.RealGame()) { stopped = true; break; } if (Now() - t0 > 600000) { late = true; break; } }
                if (stopped || late) { try { p.Kill(); p.WaitForExit(3000); } catch { } if (stopped && Enabled && ++j.Tries < 5) { Program.Log("words: a game started, put off"); lock (queue) queue.AddFirst(j); continue; } Program.Log("words: stopped, too long"); fails++; }
                else
                {
                    string log = ""; try { log = File.ReadAllText(j.File + ".log"); } catch { }
                    Program.Log($"words: {j.Key}: {(log == "" ? "код " + p.ExitCode : log)}"); if (p.ExitCode == 0) { fails = 0; lock (gate) if (key == j.Key && lyr != "") ReadState(); changed.Enqueue(j.Key); } else fails++;
                }
            }
            catch (Exception e) { Program.Log("words: " + e.Message); fails++; }
            finally { lock (queue) running = null; }
            Clean(j); if (!Enabled) { fails = 0; continue; } if (fails >= 3) { Program.Log("words: three failures in a row, switched off until restart"); Switch(false); return; }
        }
    }
}
