using Godot;
using System;
using System.Collections.Generic;

// Дополнения: эко-режим, дроп, автовыбор стиля текста
public partial class Main
{
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct RC { public int L, T, R, B; }
    [System.Runtime.InteropServices.DllImport("user32")] static extern bool GetWindowRect(IntPtr h, out RC r);
    [System.Runtime.InteropServices.DllImport("user32")] static extern bool GetClientRect(IntPtr h, out RC r);
    bool clockDuringSong; float clockA = 1f;
    readonly Dictionary<string, double> songOffsets = new(); string styleSetting = "poster"; readonly Dictionary<string, string> artistStyles = new(); string? autoPick; string autoSong = "";
    double songStartMs; int onsetCnt; long lastOnsetSeen2; double levelSum; int levelN;
    float level, lvFast, lvSlow, dropV; double dropCool, cpuSys, ecoLimit = 70; int fpsNow = -1;

    void ExtraSettings(Godot.Collections.Dictionary d)
    {
        if (d.ContainsKey("style")) styleSetting = d["style"].AsString();
        clock.Lang = Loc.Resolve(d.ContainsKey("language") ? d["language"].AsString() : "auto");
        if (d.ContainsKey("eco_cpu_threshold")) ecoLimit = d["eco_cpu_threshold"].AsDouble();
        songOffsets.Clear();
        if (d.ContainsKey("song_offsets")) { var so = d["song_offsets"].AsGodotDictionary(); foreach (var k in so.Keys) songOffsets[k.AsString()] = so[k].AsDouble(); }
        artistStyles.Clear();
        if (d.ContainsKey("artist_styles")) { var m = d["artist_styles"].AsGodotDictionary(); foreach (var k in m.Keys) artistStyles[k.AsString()] = m[k].AsString(); }
    }
    void ExtraPacket(Godot.Collections.Dictionary v)
    {
        if (v.ContainsKey("level")) level = (float)v["level"].AsDouble();
        if (v.ContainsKey("imm")) tbTarget = v["imm"].AsBool() ? 0f : 0.043f;
        if (v.ContainsKey("cpu")) cpuSys = v["cpu"].AsDouble();
    }
    // кадры: игра — 2, система занята (>порога) — 15, иначе 30
    void ExtraFps()
    {
        int want = gamePaused ? 4 : (cpuSys > ecoLimit ? 15 : (cpuSys < ecoLimit - 10 ? 30 : (fpsNow == 15 ? 15 : 30)));
        if (want != fpsNow) { fpsNow = want; Engine.MaxFps = want; if (!gamePaused) GD.Print("кадры: " + want); }
    }
    float tbTarget = 0.043f, tbNow = 0.043f; double sizeLogAt;
    // Pause = render at 4 FPS and keep the window visible (the last frame stays on screen, so there is never a blank desktop when a covering window goes away)
    void ApplyGame(bool game)
    {
        if (game == gamePaused) return;
        gamePaused = game; fpsNow = -1;
        GD.Print(game ? "paused" : "running");
    }
    // Automatic style from the lyrics themselves (known as soon as they are loaded): words per second and line length
    string? lyricPick; string lyricPickSong = "";
    void OnLyricsLoaded()
    {
        lyricPick = null; if (engine.Lines == null) return;
        double words = 0, dur = 0;
        for (int i = 0; i < engine.Lines.Count; i++)
        {
            var t = engine.Lines[i].Text; if (string.IsNullOrWhiteSpace(t)) continue;
            double d = Math.Min((i + 1 < engine.Lines.Count ? engine.Lines[i + 1].T : engine.Lines[i].T + 5) - engine.Lines[i].T, 6);
            words += t.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length; dur += d;
        }
        double wps = dur > 0 ? words / dur : 0;
        lyricPick = wps > 3.4 ? "poster" : wps > 2.7 ? "duo" : wps > 2.0 ? "spotify" : wps > 1.3 ? "stack" : "book";
        autoPick = lyricPick; lyricPickSong = songKey; GD.Print($"auto style from lyrics: {wps:F2} words/s -> {lyricPick}");
    }
    void ExtraProcess(float dt)
    {
        if (Time.GetTicksMsec() > sizeLogAt && sizeLogAt >= 0) { sizeLogAt = -1; { var prog = FindWindow("Progman", null); GetWindowRect(prog, out var pr); GetWindowRect(hwnd, out var gr); GetClientRect(prog, out var pc); var dv = FindWindowEx(prog, IntPtr.Zero, "SHELLDLL_DefView", null); GetWindowRect(dv, out var dr); GD.Print($"Progman [{pr.L},{pr.T},{pr.R},{pr.B}] клиент [{pc.R},{pc.B}] DefView [{dr.L},{dr.T},{dr.R},{dr.B}] наше [{gr.L},{gr.T},{gr.R},{gr.B}]"); } GD.Print($"окно: {DisplayServer.WindowGetSize()}, вьюпорт: {GetViewport().GetVisibleRect().Size}, экран: {DisplayServer.ScreenGetSize()}"); }
        tbNow += (tbTarget - tbNow) * Mathf.Min(1f, dt * 4f); mat.SetShaderParameter("taskbar", tbNow);
        double nowMs = Time.GetTicksMsec();
        // дроп: резкий скачок громкости после спокойного участка
        lvFast += (level - lvFast) * Mathf.Min(1f, dt * 8f); lvSlow += (level - lvSlow) * Mathf.Min(1f, dt * 0.25f);
        if (playing && nowMs > dropCool && lvFast > lvSlow * 1.8f && lvFast > 0.15f && lvSlow > 0.03f) { dropV = 1f; dropCool = nowMs + 10000; GD.Print("дроп"); }
        dropV = Mathf.Max(0f, dropV - dt / 1.4f); mat.SetShaderParameter("drop", dropV);
        // автостиль: за первые 20 секунд считаем плотность всплесков голоса и громкость
        long on = poster.OnsetMs;
        if (songKey != autoSong) { autoSong = songKey; songStartMs = nowMs; onsetCnt = 0; levelSum = 0; levelN = 0; autoPick = lyricPickSong == songKey ? lyricPick : null; lastOnsetSeen2 = on; }
        if (playing)
        {
            if (on != lastOnsetSeen2) { lastOnsetSeen2 = on; onsetCnt++; }
            levelSum += level; levelN++;
            double el = (nowMs - songStartMs) / 1000.0;
            if (autoPick == null && lyricPick == null && el >= 20 && levelN > 0)
            {
                double dens = onsetCnt / el, lv = levelSum / levelN;
                autoPick = dens > AutoHi && lv > 0.2 ? "poster" : dens > AutoMid ? "duo" : dens > AutoLo ? "stack" : "book";
                GD.Print($"автостиль: плотность {dens:F2}/с, громкость {lv:F2} -> {autoPick}");
            }
        }
        string eff = styleSetting == "auto" ? (artistStyles.TryGetValue(curArtist, out var o) ? o : (autoPick ?? "spotify")) : styleSetting;
        if (!styles.ContainsKey(eff)) eff = "spotify";
        if (eff != style) { style = eff; ApplyStyle(); }
    }
    double AutoHi = 2.6, AutoMid = 1.7, AutoLo = 0.9;
}













