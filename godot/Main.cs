using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;

public partial class Main : Control
{
    [DllImport("user32")] static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32")] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
    [DllImport("user32")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint t, out IntPtr r);
    [DllImport("user32")] static extern IntPtr SetParent(IntPtr c, IntPtr p);
    [DllImport("user32", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWL(IntPtr h, int i);
    [DllImport("user32", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWL(IntPtr h, int i, IntPtr v);
    [DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int hh, uint f);
    [DllImport("user32")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint k, byte a, uint f);
    [DllImport("user32")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("psapi")] static extern bool EmptyWorkingSet(IntPtr h);

    PacketPeerUdp udp = new();
    Label info; ShaderMaterial mat; IntPtr hwnd;
    readonly float[] bandsIn = new float[32]; bool lyrDone;
    int testWx = -1; DockLayer dock; IntroLayer intro; PrecipLayer precip; ClockLayer clock; LyricsEngine engine = new(); PosterLayer poster; Dictionary<string, StyleBase> styles = new(); string style = "poster"; string curTitle = "", curArtist = ""; int lastLyrVer = -1; string songKey = ""; double posS, posAtMs, endS; bool playing; float tone;
    List<double> onsets = new(); List<double>? scanLines; string scanKey = ""; double onsetAge;
    // Shader inputs: the names are converted once, and a value that has not visibly changed is not sent again.
    sealed class Uni { public readonly StringName N; public float F = float.NaN; public Vector3 V = new(float.NaN, 0, 0); public Uni(string n) { N = n; } }
    readonly Uni uTm = new("tm"), uBass = new("bass"), uBeat = new("beat"), uMix = new("mix_prev"), uTint = new("tint"), uNeon = new("neon"), uTone = new("poster_tone"), uBar = new("taskbar"), uDrop = new("drop"), uHas = new("has_cover"), uWake = new("wake"), uWave = new("wave"), uCalm = new("calm");
    void Put(Uni u, float v) { if (u.F == v || Math.Abs(u.F - v) < 0.0005f && v != 0) return; u.F = v; mat.SetShaderParameter(u.N, v); }
    void Put(Uni u, Color c) { var v = new Vector3(c.R, c.G, c.B); if ((u.V - v).LengthSquared() < 1e-6f) return; u.V = v; mat.SetShaderParameter(u.N, v); }
    void Put(Uni u, bool v) { float f = v ? 1 : 0; if (u.F == f) return; u.F = f; mat.SetShaderParameter(u.N, v); }
    void AudioPacket(JsonElement v)
    {
        SyncScan();
        bass = v.GetProperty("bass").GetSingle(); level = v.GetProperty("level").GetSingle();
        double nowU = Time.GetUnixTimeFromSystem() * 1000;
        if (v.TryGetProperty("btnAt", out var ba)) { dock.Btn = v.GetProperty("btn").GetInt32(); dock.BtnAt = ba.GetInt64(); dock.Drag = v.GetProperty("drag").GetSingle(); }
        if (v.TryGetProperty("fft", out var ff)) { int i = 0; foreach (var x in ff.EnumerateArray()) if (i < 32) bandsIn[i++] = x.GetSingle() / 100f; }
        foreach (var o in v.GetProperty("on").EnumerateArray())
        {
            double on = o.GetDouble(); foreach (var s in styles.Values) s.OnsetMs = (long)on;
            if (!playing || noMusic) continue;
            onsets.Add(posS + (on - posAtMs) / 1000.0); onsetAge += nowU - on;
        }
    }
    // Timing check by ear of the computer. Every offset from -2 to +2 s is tried; the right one is where line starts best coincide with voice starts.
    // It is trusted only if the peak stands out (z), is clearly better than the current offset and than any other peak (drums give several equal ones),
    // and two checks in a row agree. The result is remembered for this version of the lyrics and used from the first second next time.
    string lyrSong = ""; string NudgeKey => engine.Aligned ? songKey + "|w" : songKey;   // corrections of exact times are kept apart
    double learned, learnedCur, nextScan; double? candidate; bool hasLearned; static Dictionary<string, double> memory;
    static string Mp => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Dp)!, "offsets.json");
    static Dictionary<string, double> Memory { get { if (memory == null) { try { memory = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, double>>(System.IO.File.ReadAllText(Mp)); } catch { } memory ??= new(); } return memory; } }
    string MemKey => songKey + "|" + engine.Ver;
    void SyncScan()
    {
        if (scanKey != songKey)
        {
            try { Report(); } catch (Exception e) { GD.Print("sync: " + e.Message); }
            scanKey = songKey; onsets.Clear(); onsetAge = 0; scanLines = null; candidate = null; hasLearned = false; learned = learnedCur = 0; nextScan = 0;
        }
        if (scanLines == null && engine.Lines != null && !engine.Approx)
        {
            scanLines = engine.Lines.Where(l => l.Text != "").Select(l => l.T).ToList();
            if (Memory.TryGetValue(MemKey, out var m)) { learned = learnedCur = m; hasLearned = true; GD.Print($"sync: remembered offset {m:+0.00;-0.00}"); }
        }
        if (scanLines == null || engine.Aligned || Time.GetTicksMsec() < nextScan) return; nextScan = Time.GetTicksMsec() + 5000;
        if (Scan() is not { } r) return;
        double cur = hasLearned ? learned : 0; bool sure = r.z >= 3.5 && r.best >= 0.45 && r.best - r.second >= 0.10 && r.best - r.At(cur) >= 0.12;
        if (!sure) { candidate = null; return; }
        if (candidate != null && Math.Abs(candidate.Value - r.off) <= 0.1)
        {
            learned = r.off; hasLearned = true; candidate = null; Memory[MemKey] = Math.Round(learned, 2); GD.Print($"sync: offset {learned:+0.00;-0.00} (z {r.z:F1})");
            try { System.IO.File.WriteAllText(Mp, System.Text.Json.JsonSerializer.Serialize(Memory)); } catch { }
        }
        else candidate = r.off;
    }
    (double off, double best, double z, double second, double mean, int lines, Func<double, double> At)? Scan()
    {
        if (scanLines == null || onsets.Count < 30) return null;
        var all = onsets.OrderBy(x => x).ToList(); double last = all[^1] - 2.5; var starts = all.Where((o, k) => k == 0 || o - all[k - 1] >= 0.3).ToArray();
        bool Near(double t) { int k = all.BinarySearch(t); if (k < 0) k = ~k; return k < all.Count && all[k] - t < 3 || k > 0 && t - all[k - 1] < 3; }
        var lines = scanLines.Where(t => t < last && Near(t)).ToArray(); if (lines.Length < 12) return null;
        double At(double off)
        {
            double s = 0; foreach (var t in lines) { double x = t + off; int k = Array.BinarySearch(starts, x); if (k < 0) k = ~k; double d = 9; if (k < starts.Length) d = starts[k] - x; if (k > 0) d = Math.Min(d, x - starts[k - 1]); d /= 0.12; s += Math.Exp(-d * d / 2); }
            return s / lines.Length;
        }
        var sc = Enumerable.Range(-40, 81).Select(i => (off: i * 0.05, v: At(i * 0.05))).ToArray(); double mean = sc.Average(x => x.v), sd = Math.Sqrt(sc.Average(x => (x.v - mean) * (x.v - mean))); var b = sc.MaxBy(x => x.v);
        return (b.off, b.v, (b.v - mean) / Math.Max(sd, 1e-6), sc.Where(x => Math.Abs(x.off - b.off) >= 0.25).Max(x => x.v), mean, lines.Length, At);
    }
    void Report()
    {
        if (engine.Aligned || Scan() is not { } r) return;
        if (System.IO.File.Exists(Dp) && new System.IO.FileInfo(Dp).Length > 64 * 1024) System.IO.File.Delete(Dp);
        System.IO.File.AppendAllText(Dp, FormattableString.Invariant($"{DateTime.Now:dd.MM HH:mm}\t{scanKey}\tстрок {r.lines}\tвсплесков {onsets.Count}\tзадержка {onsetAge / onsets.Count:F0} мс\tголос позже текста на {r.off:+0.00;-0.00;0.00} с\tz={r.z:F1}\tсовпадение {r.best:F2}, второй пик {r.second:F2}, при нуле {r.At(0):F2}\tпоправка {(hasLearned ? learned.ToString("+0.00;-0.00;0.00", System.Globalization.CultureInfo.InvariantCulture) : "нет")}\n"));
    }
    static readonly string Dp = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "Pepel", "sync.txt");
    double textLead, settingsAt, beatAt; static readonly string Sp = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "Pepel", "settings.json");
    DateTime settingsSeen;
    void LoadSettings()
    {
        try
        {
            if (!System.IO.File.Exists(Sp)) System.IO.File.WriteAllText(Sp, "{\n  \"style\": \"auto\",\n  \"lyrics_offset_sec\": 0.0,\n  \"line_size\": 0.042,\n  \"line_position\": 0.70\n}\n");
            var stamp = System.IO.File.GetLastWriteTimeUtc(Sp); if (stamp == settingsSeen) return;
            var parsed = Json.ParseString(System.IO.File.ReadAllText(Sp)); if (parsed.VariantType != Variant.Type.Dictionary) return;   // caught in the middle of writing: next time
            var d = parsed.AsGodotDictionary(); settingsSeen = stamp;
            if (d.ContainsKey("lyrics_offset_sec")) textLead = d["lyrics_offset_sec"].AsDouble();
            ExtraSettings(d);
            testWx = d.ContainsKey("weather_test") ? (int)d["weather_test"].AsDouble() : -1;
            if (d.ContainsKey("weather_effects")) precip.Enabled = d["weather_effects"].AsBool();
            if (d.ContainsKey("seek_bar")) dock.ShowBar = d["seek_bar"].AsBool();
            clockDuringSong = d.ContainsKey("clock_during_song") && d["clock_during_song"].AsBool();
            if (d.ContainsKey("clock")) clock.Show = d["clock"].AsBool();
            if (d.ContainsKey("line_size")) PosterLayer.SubSize = (float)d["line_size"].AsDouble();
            if (d.ContainsKey("line_position")) PosterLayer.SubY = (float)d["line_position"].AsDouble();
        } catch { }
    }
    void ApplyStyle() { if (dock != null) { clock.Dark = style == "book"; dock.OverLight = style is "book" or "duo"; } GD.Print("стиль: " + style); }
    // modes replace each other with a short cross-fade
    void FadeStyles(float dt)
    {
        foreach (var kv in styles) { float a = kv.Value.Fade, to = kv.Key == style && !intro.On && !noMusic && !welcome.On ? 1 : 0; if (a == to && kv.Value.Visible == (to > 0)) continue; kv.Value.Fade = a = Mathf.MoveToward(a, to, dt * 2.6f); kv.Value.Modulate = new Color(1, 1, 1, a * a * (3 - 2 * a)); { float z = a >= 1 ? 1 : 1 + (to > 0 ? -0.045f : 0.045f) * (1 - Ui.Ease(a)); kv.Value.PivotOffset = kv.Value.Size * new Vector2(0.5f, 0.45f); kv.Value.Scale = new Vector2(z, z); } bool vis = a > 0.001f; if (kv.Value.Visible != vis) { kv.Value.Visible = vis; kv.Value.SetProcess(vis); } }
    }
    bool noMusic, idleApplied; double paletteAt; float clockShown = -1;
    // без музыки: цвета меняются по времени суток
    void IdlePalette()
    {
        var t = Time.GetDatetimeDictFromSystem(false); double h = (int)t["hour"] + (int)t["minute"] / 60.0;
        Color[] tints = { new(0.10f, 0.14f, 0.35f), new(0.55f, 0.35f, 0.42f), new(0.22f, 0.45f, 0.65f), new(0.60f, 0.32f, 0.22f), new(0.14f, 0.12f, 0.38f) };
        Color[] neons = { new(0.45f, 0.55f, 1f), new(1f, 0.65f, 0.6f), new(0.5f, 0.85f, 1f), new(1f, 0.6f, 0.35f), new(0.6f, 0.5f, 1f) };
        double[] at = { 0, 6.5, 13, 18.5, 22, 24 }; int i = 0; while (i < 4 && h >= at[i + 1]) i++;
        double k = Math.Clamp((h - at[i]) / (at[i + 1] - at[i]), 0, 1); int j = Math.Min(4, i + 1); if (i == 4) j = 0;
        tintTarget = tints[i].Lerp(tints[j], (float)k); neonTarget = neons[i].Lerp(neons[j], (float)k);
    }
    bool gamePaused; int lastCoverVer = -1; double trimAt = 8000;
    ImageTexture curTex, prevTex;
    float prevMix, bass, beat, bassSm, tm;
    Color tint = new(0.35f, 0.3f, 0.5f), neon = new(0.7f, 0.5f, 1f);
    Color tintTarget = new(0.35f, 0.3f, 0.5f), neonTarget = new(0.7f, 0.5f, 1f);

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        bool layered = Array.IndexOf(args, "--layered") >= 0;
        demo = Array.IndexOf(args, "--demo") >= 0;
        if (!demo) {
        EmbedUnderIcons(layered);
        } else { DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1920, 1080)); DisplayServer.WindowSetPosition(new Vector2I(20, 20)); }

        var bg = new ColorRect { Color = Colors.Black }; bg.SetAnchorsPreset(LayoutPreset.FullRect);
        mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/liquid.gdshader") };
        bg.Material = mat; AddChild(bg);
        poster = new PosterLayer();
        styles["poster"] = poster; styles["duo"] = new DuoLayer(); styles["stack"] = new StackLayer(); styles["book"] = new BookLayer(); styles["chat"] = new ChatLayer(); styles["spotify"] = new SpotifyLayer();
        styles["neon"] = new NeonLayer(); styles["karaoke"] = new KaraokeLayer(); styles["vinyl"] = new VinylLayer(); styles["terminal"] = new TerminalLayer(); styles["pulse"] = new PulseLayer(); styles["grains"] = new GrainsLayer(); styles["horizon"] = new HorizonLayer(); styles["clip"] = new ClipLayer();
        foreach (var s in styles.Values) { s.Engine = engine; s.SetAnchorsPreset(LayoutPreset.FullRect); s.Modulate = new Color(1, 1, 1, 0); AddChild(s); s.Visible = false; s.SetProcess(false); }
        ApplyStyle();
        precip = new PrecipLayer(); precip.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(precip);
        clock = new ClockLayer(); clock.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(clock);
        intro = new IntroLayer(); intro.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(intro);
        welcome = new WelcomeLayer(); welcome.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(welcome);
        dock = new DockLayer { OnButton = DockButton }; dock.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(dock); intro.Landed = () => dock.LandAt = Time.GetTicksMsec();
        info = new Label { Position = new Vector2(40, 40), Text = "" }; info.AddThemeFontSizeOverride("font_size", 22);
        info.Visible = Array.IndexOf(args, "--debug") >= 0; AddChild(info);
        if (demo) DemoSetup(args); else Listen();
        Engine.MaxFps = 30;
        if (Array.IndexOf(args, "--test") >= 0) GetTree().CreateTimer(40).Timeout += () => GetTree().Quit();
    }

    void SetCover(Image img)
    {
        // средний цвет и яркий цвет для неона
        if (Math.Max(img.GetWidth(), img.GetHeight()) > 1024) { float k = 1024f / Math.Max(img.GetWidth(), img.GetHeight()); img.Resize(Math.Max(1, (int)(img.GetWidth() * k)), Math.Max(1, (int)(img.GetHeight() * k))); }
        AnalyzeCover(img);
        img.GenerateMipmaps();
        prevTex = curTex; curTex = ImageTexture.CreateFromImage(img); foreach (var s in styles.Values) s.Cover = curTex; dock.Cover = intro.Cover = curTex;
        mat.SetShaderParameter("cover_prev", prevTex ?? curTex);
        mat.SetShaderParameter("cover", curTex);
        Put(uHas, true);
        prevMix = prevTex != null ? 1f : 0f;
    }

    // a cover for a song without one: two soft colours of its own and a note, always the same for the same song
    static Image MadeCover(string name)
    {
        uint h = 2166136261; foreach (var c in name) h = (h ^ c) * 16777619; h ^= h >> 15; float hue = h % 360 / 360f, turn = 0.10f + (h / 360 % 100) / 100f * 0.14f; const int N = 320;
        Color a = Color.FromHsv(hue, 0.62f, 0.80f), b = Color.FromHsv((hue + turn) % 1, 0.75f, 0.34f), ink = new(1, 1, 1); var img = Image.CreateEmpty(N, N, false, Image.Format.Rgb8);
        float Cap(float x, float y, float x0, float y0, float x1, float y1, float r) { float dx = x1 - x0, dy = y1 - y0, t = Mathf.Clamp(((x - x0) * dx + (y - y0) * dy) / (dx * dx + dy * dy), 0, 1); return MathF.Sqrt((x - x0 - dx * t) * (x - x0 - dx * t) + (y - y0 - dy * t) * (y - y0 - dy * t)) - r; }
        float Head(float x, float y, float cx, float cy) { x -= cx; y -= cy; float u = x * 0.94f - y * 0.34f, v = x * 0.34f + y * 0.94f; return (MathF.Sqrt(u * u / 1.7f + v * v) - 0.052f) * 1.1f; }
        for (int py = 0; py < N; py++) for (int px = 0; px < N; px++)
        {
            float x = (px + 0.5f) / N, y = (py + 0.5f) / N, g = Mathf.Clamp((x * 0.35f + y * 0.9f) / 1.25f, 0, 1), glow = MathF.Exp(-((x - 0.25f) * (x - 0.25f) + (y - 0.15f) * (y - 0.15f)) * 5) * 0.22f;
            float d = MathF.Min(MathF.Min(Head(x, y, 0.385f, 0.655f), Head(x, y, 0.625f, 0.605f)), MathF.Min(MathF.Min(Cap(x, y, 0.442f, 0.64f, 0.442f, 0.36f, 0.011f), Cap(x, y, 0.682f, 0.59f, 0.682f, 0.31f, 0.011f)), Cap(x, y, 0.442f, 0.375f, 0.682f, 0.325f, 0.026f)));
            var col = a.Lerp(b, g * g * (3 - 2 * g)).Lerp(ink, glow); img.SetPixel(px, py, col.Lerp(ink, 0.82f * Mathf.Clamp(0.5f - d * N, 0, 1)));
        }
        return img;
    }

    // Only the bridge that started this program is listened to: it passes a random key and the port in the environment.
    // File names from packets are used without their folder, so a packet can never make the program open a file somewhere else (or on a network share).
    string key = ""; int badPackets; static readonly string DataDir = System.IO.Path.GetDirectoryName(Dp)!;
    void Listen()
    {
        key = System.Environment.GetEnvironmentVariable("PAPERWALL_KEY") ?? ""; if (!int.TryParse(System.Environment.GetEnvironmentVariable("PAPERWALL_PORT"), out int port)) port = 47800;
        if (key == "") GD.Print("started without the bridge: no music data");
        var err = udp.Bind(port, "127.0.0.1"); if (err != Error.Ok) { GD.Print($"port {port}: {err}"); GetTree().Quit(3); }   // the bridge starts it again with another port
    }
    static string Own(string path, string dir, string pattern) { var n = System.IO.Path.GetFileName(path ?? ""); return System.Text.RegularExpressions.Regex.IsMatch(n, pattern) ? System.IO.Path.Combine(dir, n) : ""; }
    // width x height from the header, before the picture is unpacked: a small file can unpack to gigabytes
    static bool SaneImage(byte[] b)
    {
        long w = 0, h = 0;
        if (b.Length > 24 && b[0] == 0x89 && b[1] == 0x50) { w = (uint)(b[16] << 24 | b[17] << 16 | b[18] << 8 | b[19]); h = (uint)(b[20] << 24 | b[21] << 16 | b[22] << 8 | b[23]); }
        else if (b.Length > 4 && b[0] == 0xFF && b[1] == 0xD8)
            for (int i = 2; i + 9 < b.Length;)
            {
                if (b[i] != 0xFF) { i++; continue; } int m = b[i + 1]; if (m == 0xFF) { i++; continue; } if (m == 1 || m is >= 0xD0 and <= 0xD8) { i += 2; continue; }
                if (m is >= 0xC0 and <= 0xCF && m != 0xC4 && m != 0xC8 && m != 0xCC) { h = b[i + 5] << 8 | b[i + 6]; w = b[i + 7] << 8 | b[i + 8]; break; }
                i += 2 + (b[i + 2] << 8 | b[i + 3]);
            }
        return w > 0 && h > 0 && w <= 8192 && h <= 8192 && w * h <= 16_800_000;
    }
    void Receive()
    {
        for (int n = 0; n < 64 && udp.GetAvailablePacketCount() > 0; n++)
        {
            var raw = udp.GetPacket(); if (key == "" || raw.Length > 32768) continue;
            try
            {
                using var d = JsonDocument.Parse(raw); var v = d.RootElement;
                if (v.ValueKind != JsonValueKind.Object || !v.TryGetProperty("key", out var k) || k.ValueKind != JsonValueKind.String || !k.ValueEquals(key)) { if (badPackets++ < 3) GD.Print("packet from a stranger ignored"); continue; }
                Packet(v);
            }
            catch (Exception e) { if (badPackets++ < 3) GD.Print("packet: " + e.Message); }
        }
    }
    void Packet(JsonElement v)
    {
        bool Has(string n) => v.TryGetProperty(n, out _); bool B(string n) => v.TryGetProperty(n, out var x) && x.ValueKind == JsonValueKind.True;
        double D(string n) => v.GetProperty(n).GetDouble(); string S(string n) => v.TryGetProperty(n, out var x) && x.ValueKind == JsonValueKind.String ? x.GetString() : "";
        if (Has("au")) { AudioPacket(v); return; }
        if (Has("imm")) tbTarget = B("imm") ? 0f : 0.043f;
        if (Has("cpu")) cpuSys = D("cpu");
        if (B("bye")) { if (byeAt == 0) byeAt = Time.GetTicksMsec(); return; } if (B("welcome")) { welcome.Start(clock.Lang); return; }
        ApplyGame(B("game")); if (Has("ctl")) return;   // instant pause/resume from the bridge's fast watcher
        dock.Playing = B("playing");
        if (Has("wxT")) { clock.Temp = D("wxT"); clock.Code = (int)D("wxC"); if (Has("wxN")) clock.City = S("wxN"); precip.Code = testWx >= 0 ? testWx : clock.Code; }
        if (!B("has")) { info.Text = "нет музыки"; noMusic = true; if (engine.Lines != null) engine.Load(""); lastLyrVer = -1; return; }
        noMusic = false;
        curArtist = S("artist"); curTitle = S("title"); songKey = curArtist + "|" + curTitle;
        foreach (var s in styles.Values) { s.SongKey = songKey; s.Artist = curArtist; s.Title = curTitle; }
        posS = D("pos"); posAtMs = D("posAt"); endS = D("end"); playing = B("playing");
        lyrDone = B("lyrDone"); int lv = (int)D("lyrVer");
        if (lv != lastLyrVer) { lastLyrVer = lv; bool same = lyrSong == songKey; lyrSong = songKey; engine.Load(Own(S("lyr"), System.IO.Path.Combine(DataDir, "lyrics"), @"^[0-9A-F]{16}\.json\z"), B("words"), same); GD.Print("текст: " + (engine.Lines != null ? engine.Lines.Count + " строк" + (engine.Aligned ? $", точное время слов в {engine.Lines.Count(l => l.Timed)}" : "") : "нет")); }
        if (info.Visible) info.Text = $"{curArtist} — {curTitle}  {(int)posS}/{(int)endS}  bass {bass:F2}";
        int cv = (int)D("coverVer");
        if (cv != lastCoverVer)
        {
            lastCoverVer = cv; var path = Own(S("cover"), DataDir, @"^cover[01]\.img\z");
            if (path != "" && System.IO.File.Exists(path) && new System.IO.FileInfo(path).Length <= 12_000_000)
            {
                var bytes = System.IO.File.ReadAllBytes(path); var img = new Image(); var err = Error.Unavailable;
                if (SaneImage(bytes)) err = bytes[0] == 0x89 ? img.LoadPngFromBuffer(bytes) : img.LoadJpgFromBuffer(bytes); else GD.Print("cover: unknown format or too large");
                SetCover(err == Error.Ok ? img : MadeCover(curArtist + curTitle));
            }
            else if (curTex != null || cv > 0) SetCover(MadeCover(curArtist + curTitle));   // the player has no cover for this song: the old one must not stay
        }
    }

    public override void _Process(double delta)
    {
        Pointer.Update();
        if (demo) DemoTick();
        Receive(); ExtraFps();
        if (Time.GetTicksMsec() > trimAt) { trimAt = Time.GetTicksMsec() + (gamePaused ? 60000.0 : 10000.0); GC.Collect(); EmptyWorkingSet(System.Diagnostics.Process.GetCurrentProcess().Handle); }   // also while paused: that is when a game needs the memory
        if (byeAt != 0) { Bye(); return; } if (gamePaused) return;
        float dt = (float)delta; Moments(dt); tm += dt * (1 - 0.6f * calm);
        { float ta = (playing && !noMusic && !clockDuringSong) ? 0f : 1f; clockA += (ta - clockA) * Math.Min(1f, dt * 3f); bool see = clockA > 0.01f; ClipLayer.Aside = clock.Show ? clockA : 0; if (style == "clip" && clock.Dark != ClipLayer.DarkInk) clock.Dark = ClipLayer.DarkInk; if (clock.Visible != see) clock.Visible = see; if (see && Math.Abs(clockA - clockShown) > 0.002f) { clockShown = clockA; clock.Modulate = new Color(1, 1, 1, clockA); } }
        if (noMusic) { if (Time.GetTicksMsec() > paletteAt) { paletteAt = Time.GetTicksMsec() + 2000; IdlePalette(); } Put(uHas, false); idleApplied = true; }
        else if (idleApplied) { Put(uHas, curTex != null); idleApplied = false; paletteAt = 0; }
        double nowU = Time.GetUnixTimeFromSystem() * 1000, cp = playing ? posS + Math.Max(0, nowU - posAtMs) / 1000.0 : posS; if (endS > 0) cp = Math.Min(cp, endS);
        if (!demo && Time.GetTicksMsec() > settingsAt) { settingsAt = Time.GetTicksMsec() + 2000; LoadSettings(); }
        dock.Cur = cp; dock.End = endS;
        learnedCur = Mathf.MoveToward(learnedCur, learned, dt * 0.25f); cp += engine.Aligned ? 0 : hasLearned ? -learnedCur : textLead - engine.Lag;   // общий сдвиг из настроек: больше нуля — текст раньше
        double nudge = songOffsets.TryGetValue(NudgeKey, out var nv) ? nv : 0;
        cp -= nudge; dock.Offset = nudge; engine.Update(cp); FeedLayers(dt);
        tone += ((engine.Lines != null && style == "poster" ? 1f : 0f) - tone) * Math.Min(1f, dt * 2f);
        foreach (var s in styles.Values) { s.Neon = neon; s.Beat = beat; }
        Put(uTone, tone);
        bassSm += (bass - bassSm) * Mathf.Min(1f, dt * 12f);
        if (bass - bassSm > 0.18f && Time.GetTicksMsec() > beatAt) { beat = 1f; beatAt = Time.GetTicksMsec() + 280; }   // не чаще 3–4 раз в секунду, чтобы неон не мерцал
        beat = Mathf.Max(0f, beat - dt * 3f);
        prevMix = Mathf.Max(0f, prevMix - dt / 2.2f); ExtraProcess(dt);
        float k = Mathf.Min(1f, dt * 2f);
        tint = tint.Lerp(tintTarget, k); neon = neon.Lerp(neonTarget, k);
        Put(uTm, tm); Put(uBass, bassSm); Put(uBeat, beat); Put(uMix, prevMix); Put(uTint, tint); Put(uNeon, neon);
    }
}
































