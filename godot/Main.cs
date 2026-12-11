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
    int testWx = -1; ProgressLayer progress; PrecipLayer precip; ClockLayer clock; ButtonsLayer buttons; LyricsEngine engine = new(); PosterLayer poster; Dictionary<string, StyleBase> styles = new(); string style = "poster"; string curTitle = "", curArtist = ""; int lastLyrVer = -1; string songKey = ""; double posS, posAtMs, endS; bool playing; float tone;
    double? autoLead; List<double> deltas = new(); List<double> onsets = new(); long lastOnsetSeen; int diagLine = -2; string diagKey = "";
    void Diag(double cp, double nowU)
    {
        long on = poster.OnsetMs;
        if (on != lastOnsetSeen && on > 0) { lastOnsetSeen = on; onsets.Add(cp - (nowU - on) / 1000.0); if (onsets.Count > 400) onsets.RemoveAt(0); }
        if (engine.Lines == null || !playing) return;
        if (diagKey != songKey) { diagKey = songKey; diagLine = -2; onsets.Clear(); deltas.Clear(); autoLead = null; System.IO.File.AppendAllText(Dp, $"# {songKey}\n"); }
        // строка L закончилась «слушать» через 1.6 с после своего времени
        int i = engine.Idx - 0; if (i < 0 || i == diagLine) return;
        // оцениваем предыдущую строку, когда прошло достаточно времени
        int j = i - 1; if (j < 0 || engine.Lines[j].Text == "") { diagLine = i; return; }
        double tl = engine.Lines[j].T;
        if (cp < tl + 1.6) return;
        diagLine = i;
        double? first = null;
        for (int k = 0; k < onsets.Count; k++) { double o = onsets[k]; if (o < tl - 1.2 || o > tl + 1.6) continue; double prev = k > 0 ? onsets[k - 1] : -99; if (o - prev >= 0.35) { first = o; break; } }
        if (first != null)
        {
            double dl = first.Value - tl; deltas.Add(dl); if (deltas.Count > 7) deltas.RemoveAt(0);
            if (deltas.Count >= 4)
            {   // подстраиваем сдвиг: первый всплеск голоса должен приходить сразу после времени строки
                var s = deltas.OrderBy(x => x).ToList(); double med = s[s.Count / 2];
                double target = Math.Clamp(0.1 - med, -1.0, 3.0); autoLead = (autoLead ?? textLead) + 0.4 * (target - (autoLead ?? textLead));
            }
            System.IO.File.AppendAllText(Dp, $"{tl:F2}\t{dl:+0.00;-0.00}\tсдвиг={(autoLead ?? textLead):F2}\t{engine.Lines[j].Text}\n");
        }
    }
    static readonly string Dp = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "Pepel", "sync.txt");
    double textLead = 1.0, settingsAt; static readonly string Sp = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "Pepel", "settings.json");
    void LoadSettings()
    {
        try
        {
            if (!System.IO.File.Exists(Sp)) System.IO.File.WriteAllText(Sp, "{\n  \"lyrics_offset_sec\": 1.0,\n  \"line_size\": 0.042,\n  \"line_position\": 0.70\n}\n");
            var d = Json.ParseString(System.IO.File.ReadAllText(Sp)).AsGodotDictionary();
            if (d.ContainsKey("lyrics_offset_sec")) textLead = d["lyrics_offset_sec"].AsDouble();
            ExtraSettings(d);
            testWx = d.ContainsKey("weather_test") ? (int)d["weather_test"].AsDouble() : -1;
            if (d.ContainsKey("weather_effects")) precip.Enabled = d["weather_effects"].AsBool();
            if (d.ContainsKey("seek_bar")) progress.Show = d["seek_bar"].AsBool();
            clockDuringSong = d.ContainsKey("clock_during_song") && d["clock_during_song"].AsBool();
            if (d.ContainsKey("clock")) clock.Show = d["clock"].AsBool();
            if (d.ContainsKey("line_size")) PosterLayer.SubSize = (float)d["line_size"].AsDouble();
            if (d.ContainsKey("line_position")) PosterLayer.SubY = (float)d["line_position"].AsDouble();
        } catch { }
    }
    void ApplyStyle() { if (clock != null) clock.Dark = style == "book"; foreach (var kv in styles) { bool on = kv.Key == style; kv.Value.Visible = on; kv.Value.SetProcess(on); } GD.Print("стиль: " + style); }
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
    bool gamePaused; int lastCoverVer = -1; double trimAt;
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
        var scr = DisplayServer.ScreenGetSize();
        DisplayServer.WindowSetSize(scr);
        DisplayServer.WindowSetPosition(Vector2I.Zero);
        hwnd = (IntPtr)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle);
        var prog = FindWindow("Progman", null);
        SendMessageTimeout(prog, 0x052C, IntPtr.Zero, IntPtr.Zero, 0, 1000, out _);
        var dv = FindWindowEx(prog, IntPtr.Zero, "SHELLDLL_DefView", null);
        long st = (long)GetWL(hwnd, -16);
        st = (st & ~0x80000000L & ~0x00C00000L) | 0x40000000L | 0x10000000L | 0x04000000L;
        SetWL(hwnd, -16, (IntPtr)st);
        SetParent(hwnd, prog);
        long ex = (long)GetWL(hwnd, -20);
        ex |= 0x80 | 0x8000000 | (layered ? 0x80000 : 0);
        SetWL(hwnd, -20, (IntPtr)ex);
        if (layered) SetLayeredWindowAttributes(hwnd, 0, 255, 2);
        SetWindowPos(hwnd, dv, 0, 0, scr.X, scr.Y, 0x0010 | 0x0040 | 0x0020);
        GD.Print($"embedded hwnd={hwnd:X} parent={prog:X} layered={layered}");
        } else { DisplayServer.WindowSetSize(new Vector2I(1920, 1080)); DisplayServer.WindowSetPosition(new Vector2I(20, 20)); }

        var bg = new ColorRect { Color = Colors.Black }; bg.SetAnchorsPreset(LayoutPreset.FullRect);
        mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/liquid.gdshader") };
        bg.Material = mat; AddChild(bg);
        poster = new PosterLayer();
        styles["poster"] = poster; styles["duo"] = new DuoLayer(); styles["stack"] = new StackLayer(); styles["book"] = new BookLayer(); styles["chat"] = new ChatLayer(); styles["spotify"] = new SpotifyLayer();
        foreach (var s in styles.Values) { s.Engine = engine; s.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(s); }
        ApplyStyle();
        precip = new PrecipLayer(); precip.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(precip);
        clock = new ClockLayer(); clock.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(clock);
        progress = new ProgressLayer(); progress.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(progress);
        buttons = new ButtonsLayer(); buttons.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(buttons);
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
        prevTex = curTex; curTex = ImageTexture.CreateFromImage(img); foreach (var s in styles.Values) s.Cover = curTex;
        mat.SetShaderParameter("cover_prev", prevTex ?? curTex);
        mat.SetShaderParameter("cover", curTex);
        mat.SetShaderParameter("has_cover", true);
        prevMix = prevTex != null ? 1f : 0f;
    }

    void Receive()
    {
        while (udp.GetAvailablePacketCount() > 0)
        {
            var v = Json.ParseString(udp.GetPacket().GetStringFromUtf8()).AsGodotDictionary(); ExtraPacket(v);
            bool game = v.ContainsKey("game") && v["game"].AsBool();
            if (game != gamePaused)
            {
                gamePaused = game;
                ShowWindow(hwnd, game ? 0 : 5);
                fpsNow = -1;
                GD.Print(game ? "ПАУЗА" : "работаем");
            }
            if (v.ContainsKey("btnAt")) { buttons.BtnAt = (long)v["btnAt"].AsDouble(); buttons.Btn = (int)v["btn"].AsDouble(); }
            if (v.ContainsKey("drag")) progress.Drag = (float)v["drag"].AsDouble();
            buttons.Playing = v.ContainsKey("playing") && v["playing"].AsBool();
            if (v.ContainsKey("wxT")) { clock.Temp = v["wxT"].AsDouble(); clock.Code = (int)v["wxC"].AsDouble(); if (v.ContainsKey("wxN")) clock.City = v["wxN"].AsString().ToUpperInvariant(); precip.Code = testWx >= 0 ? testWx : clock.Code; }
            if (v.ContainsKey("bass")) bass = (float)v["bass"].AsDouble();
            if (!v.ContainsKey("has") || !v["has"].AsBool()) { info.Text = "нет музыки"; noMusic = true; if (engine.Lines != null) engine.Load(""); lastLyrVer = -1; continue; }
            noMusic = false;
            curArtist = v["artist"].AsString(); curTitle = v["title"].AsString(); songKey = curArtist + "|" + curTitle;
            foreach (var s in styles.Values) { s.SongKey = songKey; s.Artist = curArtist; s.Title = curTitle; }
            posS = v["pos"].AsDouble(); posAtMs = v["posAt"].AsDouble(); endS = v["end"].AsDouble(); playing = v["playing"].AsBool(); foreach (var s in styles.Values) s.OnsetMs = (long)v["onset"].AsDouble();
            int lv = (int)v["lyrVer"].AsDouble();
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
        if (demo) DemoTick();
        Receive(); ExtraFps();
        if (gamePaused) return;
        float dt = (float)delta; tm += dt;
        { float ta = (playing && !noMusic && !clockDuringSong) ? 0f : 1f; clockA += (ta - clockA) * Math.Min(1f, dt * 3f); clock.Modulate = new Color(1, 1, 1, clockA); }
        if (noMusic) { IdlePalette(); mat.SetShaderParameter("has_cover", false); idleApplied = true; }
        else if (idleApplied) { mat.SetShaderParameter("has_cover", curTex != null); idleApplied = false; }
        double nowU = Time.GetUnixTimeFromSystem() * 1000, cp = playing ? posS + Math.Max(0, nowU - posAtMs) / 1000.0 : posS; if (endS > 0) cp = Math.Min(cp, endS);
        if (!demo && Time.GetTicksMsec() > settingsAt) { settingsAt = Time.GetTicksMsec() + 2000; LoadSettings(); }
        double rawCp = cp; progress.Cur = cp; progress.End = endS;
        cp += autoLead ?? textLead;   // позиция от плеера отстаёт от звука
        engine.Update(cp); Diag(rawCp, nowU);
        tone += ((engine.Lines != null && style == "poster" ? 1f : 0f) - tone) * Math.Min(1f, dt * 2f);
        foreach (var s in styles.Values) { s.Neon = neon; s.Beat = beat; }
        mat.SetShaderParameter("poster_tone", tone);
        bassSm += (bass - bassSm) * Mathf.Min(1f, dt * 12f);
        if (bass - bassSm > 0.18f) beat = 1f;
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
        if (Time.GetTicksMsec() > trimAt) { trimAt = Time.GetTicksMsec() + 10000; GC.Collect(); EmptyWorkingSet(System.Diagnostics.Process.GetCurrentProcess().Handle); }
    }
}


























