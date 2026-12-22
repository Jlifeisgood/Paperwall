using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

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
    void AudioPacket(Godot.Collections.Dictionary v)
    {
        SyncScan();
        bass = (float)v["bass"].AsDouble(); level = (float)v["level"].AsDouble();
        double nowU = Time.GetUnixTimeFromSystem() * 1000;
        if (v.ContainsKey("btnAt")) { dock.Btn = (int)v["btn"].AsDouble(); dock.BtnAt = (long)v["btnAt"].AsDouble(); dock.Drag = (float)v["drag"].AsDouble(); }
        if (v.ContainsKey("fft")) { int i = 0; foreach (var x in v["fft"].AsGodotArray()) if (i < 32) bandsIn[i++] = (float)x.AsDouble() / 100f; }
        foreach (var o in v["on"].AsGodotArray())
        {
            double on = o.AsDouble(); foreach (var s in styles.Values) s.OnsetMs = (long)on;
            if (!playing || noMusic) continue;
            onsets.Add(posS + (on - posAtMs) / 1000.0); onsetAge += nowU - on;
        }
    }
    // Timing check by ear of the computer. Every offset from -2 to +2 s is tried; the right one is where line starts best coincide with voice starts.
    // It is trusted only if the peak stands out (z), is clearly better than the current offset and than any other peak (drums give several equal ones),
    // and two checks in a row agree. The result is remembered for this version of the lyrics and used from the first second next time.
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
        if (scanLines == null || Time.GetTicksMsec() < nextScan) return; nextScan = Time.GetTicksMsec() + 5000;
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
        if (Scan() is not { } r) return;
        if (System.IO.File.Exists(Dp) && new System.IO.FileInfo(Dp).Length > 64 * 1024) System.IO.File.Delete(Dp);
        System.IO.File.AppendAllText(Dp, FormattableString.Invariant($"{DateTime.Now:dd.MM HH:mm}\t{scanKey}\tстрок {r.lines}\tвсплесков {onsets.Count}\tзадержка {onsetAge / onsets.Count:F0} мс\tголос позже текста на {r.off:+0.00;-0.00;0.00} с\tz={r.z:F1}\tсовпадение {r.best:F2}, второй пик {r.second:F2}, при нуле {r.At(0):F2}\tпоправка {(hasLearned ? learned.ToString("+0.00;-0.00;0.00", System.Globalization.CultureInfo.InvariantCulture) : "нет")}\n"));
    }
    static readonly string Dp = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "Pepel", "sync.txt");
    double textLead, settingsAt, beatAt; static readonly string Sp = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "Pepel", "settings.json");
    void LoadSettings()
    {
        try
        {
            if (!System.IO.File.Exists(Sp)) System.IO.File.WriteAllText(Sp, "{\n  \"style\": \"auto\",\n  \"lyrics_offset_sec\": 0.0,\n  \"line_size\": 0.042,\n  \"line_position\": 0.70\n}\n");
            var d = Json.ParseString(System.IO.File.ReadAllText(Sp)).AsGodotDictionary();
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
        foreach (var kv in styles) { float a = kv.Value.Modulate.A, to = kv.Key == style && !intro.On && !noMusic ? 1 : 0; if (a == to && kv.Value.Visible == (to > 0)) continue; a = Mathf.MoveToward(a, to, dt * 2.6f); kv.Value.Modulate = new Color(1, 1, 1, a); bool vis = a > 0.001f; if (kv.Value.Visible != vis) { kv.Value.Visible = vis; kv.Value.SetProcess(vis); } }
    }
    bool noMusic, idleApplied;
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
        styles["neon"] = new NeonLayer(); styles["karaoke"] = new KaraokeLayer(); styles["vinyl"] = new VinylLayer(); styles["terminal"] = new TerminalLayer(); styles["pulse"] = new PulseLayer();
        foreach (var s in styles.Values) { s.Engine = engine; s.SetAnchorsPreset(LayoutPreset.FullRect); s.Modulate = new Color(1, 1, 1, 0); AddChild(s); s.Visible = false; s.SetProcess(false); }
        ApplyStyle();
        precip = new PrecipLayer(); precip.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(precip);
        clock = new ClockLayer(); clock.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(clock);
        intro = new IntroLayer(); intro.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(intro);
        dock = new DockLayer { OnButton = DockButton }; dock.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(dock);
        info = new Label { Position = new Vector2(40, 40), Text = "" }; info.AddThemeFontSizeOverride("font_size", 22);
        info.Visible = Array.IndexOf(args, "--debug") >= 0; AddChild(info);
        if (!demo) udp.Bind(47800, "127.0.0.1"); else DemoSetup(args);
        Engine.MaxFps = 30;
        if (Array.IndexOf(args, "--test") >= 0) GetTree().CreateTimer(40).Timeout += () => GetTree().Quit();
    }

    void SetCover(Image img)
    {
        // средний цвет и яркий цвет для неона
        AnalyzeCover(img);
        img.GenerateMipmaps();
        prevTex = curTex; curTex = ImageTexture.CreateFromImage(img); foreach (var s in styles.Values) s.Cover = curTex; dock.Cover = intro.Cover = curTex;
        mat.SetShaderParameter("cover_prev", prevTex ?? curTex);
        mat.SetShaderParameter("cover", curTex);
        mat.SetShaderParameter("has_cover", true);
        prevMix = prevTex != null ? 1f : 0f;
    }

    void Receive()
    {
        while (udp.GetAvailablePacketCount() > 0)
        {
            var v = Json.ParseString(udp.GetPacket().GetStringFromUtf8()).AsGodotDictionary(); if (v.ContainsKey("au")) { AudioPacket(v); continue; }
            ExtraPacket(v);
            if (v.ContainsKey("ctl")) { ApplyGame(v["game"].AsBool()); continue; }   // instant pause/resume from the bridge's fast watcher
            ApplyGame(v.ContainsKey("game") && v["game"].AsBool());
            dock.Playing = v.ContainsKey("playing") && v["playing"].AsBool();
            if (v.ContainsKey("wxT")) { clock.Temp = v["wxT"].AsDouble(); clock.Code = (int)v["wxC"].AsDouble(); if (v.ContainsKey("wxN")) clock.City = v["wxN"].AsString(); precip.Code = testWx >= 0 ? testWx : clock.Code; }
            if (!v.ContainsKey("has") || !v["has"].AsBool()) { info.Text = "нет музыки"; noMusic = true; if (engine.Lines != null) engine.Load(""); lastLyrVer = -1; continue; }
            noMusic = false;
            curArtist = v["artist"].AsString(); curTitle = v["title"].AsString(); songKey = curArtist + "|" + curTitle;
            foreach (var s in styles.Values) { s.SongKey = songKey; s.Artist = curArtist; s.Title = curTitle; }
            posS = v["pos"].AsDouble(); posAtMs = v["posAt"].AsDouble(); endS = v["end"].AsDouble(); playing = v["playing"].AsBool();
            lyrDone = v["lyrDone"].AsBool(); int lv = (int)v["lyrVer"].AsDouble();
            if (lv != lastLyrVer) { lastLyrVer = lv; engine.Load(v["lyr"].AsString()); GD.Print("текст: " + (engine.Lines != null ? engine.Lines.Count + " строк" : "нет")); }
            info.Text = $"{v["artist"].AsString()} — {v["title"].AsString()}  {(int)v["pos"].AsDouble()}/{(int)v["end"].AsDouble()}  bass {bass:F2}";
            int cv = (int)v["coverVer"].AsDouble();
            if (cv != lastCoverVer)
            {
                lastCoverVer = cv; var path = v["cover"].AsString();
                if (path != "" && System.IO.File.Exists(path))
                {
                    var bytes = System.IO.File.ReadAllBytes(path); var img = new Image();
                    var err = img.LoadPngFromBuffer(bytes);
                    if (err != Error.Ok) err = img.LoadJpgFromBuffer(bytes);
                    if (err == Error.Ok) SetCover(img);
                }
            }
        }
    }

    public override void _Process(double delta)
    {
        Pointer.Update(DisplayServer.ScreenGetPosition(DisplayServer.GetPrimaryScreen()));
        if (demo) DemoTick();
        Receive(); ExtraFps();
        if (Time.GetTicksMsec() > trimAt) { trimAt = Time.GetTicksMsec() + (gamePaused ? 60000.0 : 10000.0); GC.Collect(); EmptyWorkingSet(System.Diagnostics.Process.GetCurrentProcess().Handle); }   // also while paused: that is when a game needs the memory
        if (gamePaused) return;
        float dt = (float)delta; tm += dt;
        { float ta = (playing && !noMusic && !clockDuringSong) ? 0f : 1f; clockA += (ta - clockA) * Math.Min(1f, dt * 3f); clock.Modulate = new Color(1, 1, 1, clockA); }
        if (noMusic) { IdlePalette(); mat.SetShaderParameter("has_cover", false); idleApplied = true; }
        else if (idleApplied) { mat.SetShaderParameter("has_cover", curTex != null); idleApplied = false; }
        double nowU = Time.GetUnixTimeFromSystem() * 1000, cp = playing ? posS + Math.Max(0, nowU - posAtMs) / 1000.0 : posS; if (endS > 0) cp = Math.Min(cp, endS);
        if (!demo && Time.GetTicksMsec() > settingsAt) { settingsAt = Time.GetTicksMsec() + 2000; LoadSettings(); }
        dock.Cur = cp; dock.End = endS;
        learnedCur = Mathf.MoveToward(learnedCur, learned, dt * 0.25f); cp += hasLearned ? -learnedCur : textLead;   // общий сдвиг из настроек: больше нуля — текст раньше
        double nudge = songOffsets.TryGetValue(songKey, out var nv) ? nv : 0;
        cp -= nudge; dock.Offset = nudge; engine.Update(cp); FeedLayers(dt);
        tone += ((engine.Lines != null && style == "poster" ? 1f : 0f) - tone) * Math.Min(1f, dt * 2f);
        foreach (var s in styles.Values) { s.Neon = neon; s.Beat = beat; }
        mat.SetShaderParameter("poster_tone", tone);
        bassSm += (bass - bassSm) * Mathf.Min(1f, dt * 12f);
        if (bass - bassSm > 0.18f && Time.GetTicksMsec() > beatAt) { beat = 1f; beatAt = Time.GetTicksMsec() + 280; }   // не чаще 3–4 раз в секунду, чтобы неон не мерцал
        beat = Mathf.Max(0f, beat - dt * 3f);
        prevMix = Mathf.Max(0f, prevMix - dt / 2.2f); ExtraProcess(dt);
        float k = Mathf.Min(1f, dt * 2f);
        tint = tint.Lerp(tintTarget, k); neon = neon.Lerp(neonTarget, k);
        mat.SetShaderParameter("tm", tm);
        mat.SetShaderParameter("bass", bassSm);
        mat.SetShaderParameter("beat", beat);
        mat.SetShaderParameter("mix_prev", prevMix);
        mat.SetShaderParameter("tint", new Vector3(tint.R, tint.G, tint.B));
        mat.SetShaderParameter("neon", new Vector3(neon.R, neon.G, neon.B));
    }
}
































