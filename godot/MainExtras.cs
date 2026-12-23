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
    readonly Dictionary<string, double> songOffsets = new(); string styleSetting = "auto"; readonly Dictionary<string, string> artistStyles = new();
    float level, lvFast, lvSlow, dropV; double dropCool, cpuSys, ecoLimit = 70; int fpsNow = -1;

    void ExtraSettings(Godot.Collections.Dictionary d)
    {
        if (d.ContainsKey("style")) styleSetting = d["style"].AsString();
        clock.Lang = Loc.Resolve(d.ContainsKey("language") ? d["language"].AsString() : "auto");
        if (d.ContainsKey("mode_change_sec")) modeChange = d["mode_change_sec"].AsDouble();
        if (d.ContainsKey("eco_cpu_threshold")) ecoLimit = d["eco_cpu_threshold"].AsDouble();
        songOffsets.Clear();
        if (d.ContainsKey("song_offsets")) { var so = d["song_offsets"].AsGodotDictionary(); foreach (var k in so.Keys) songOffsets[k.AsString()] = so[k].AsDouble(); }
        artistStyles.Clear();
        if (d.ContainsKey("artist_styles")) { var m = d["artist_styles"].AsGodotDictionary(); foreach (var k in m.Keys) artistStyles[k.AsString()] = m[k].AsString(); }
    }
    // кадры: игра — 2, система занята (>порога) — 15, иначе 30
    void ExtraFps()
    {
        int want = gamePaused ? 4 : (cpuSys > ecoLimit ? 15 : (cpuSys < ecoLimit - 10 ? 30 : (fpsNow == 15 ? 15 : 30)));
        if (want != fpsNow) { fpsNow = want; if (!gamePaused) GD.Print("кадры: " + want); }
        int now = want == 30 && style == "clip" && ClipLayer.Busy ? 60 : want; if (Engine.MaxFps != now) Engine.MaxFps = now;   // a flying camera needs smooth steps, the rest of the time 30 are enough
    }
    float tbTarget = 0.043f, tbNow = 0.043f; double sizeLogAt;
    // Pause = render at 4 FPS and keep the window visible (the last frame stays on screen, so there is never a blank desktop when a covering window goes away)
    void ApplyGame(bool game)
    {
        if (game == gamePaused) return;
        gamePaused = game; fpsNow = -1; if (game && wakeT < 0.7f) wakeT = 0;   // covered before it was seen: open again later
        GD.Print(game ? "paused" : "running");
    }
    void ExtraProcess(float dt)
    {
        if (Time.GetTicksMsec() > sizeLogAt && sizeLogAt >= 0) { sizeLogAt = -1; { var prog = FindWindow("Progman", null); GetWindowRect(prog, out var pr); GetWindowRect(hwnd, out var gr); GetClientRect(prog, out var pc); var dv = FindWindowEx(prog, IntPtr.Zero, "SHELLDLL_DefView", null); GetWindowRect(dv, out var dr); GD.Print($"Progman [{pr.L},{pr.T},{pr.R},{pr.B}] клиент [{pc.R},{pc.B}] DefView [{dr.L},{dr.T},{dr.R},{dr.B}] наше [{gr.L},{gr.T},{gr.R},{gr.B}]"); } GD.Print($"окно: {DisplayServer.WindowGetSize()}, вьюпорт: {GetViewport().GetVisibleRect().Size}, экран: {DisplayServer.ScreenGetSize()}"); }
        tbNow += (tbTarget - tbNow) * Mathf.Min(1f, dt * 4f); Put(uBar, tbNow);
        double nowMs = Time.GetTicksMsec();
        // дроп: резкий скачок громкости после спокойного участка
        lvFast += (level - lvFast) * Mathf.Min(1f, dt * 8f); lvSlow += (level - lvSlow) * Mathf.Min(1f, dt * 0.25f);
        if (playing && nowMs > dropCool && lvFast > lvSlow * 1.8f && lvFast > 0.15f && lvSlow > 0.03f) { dropV = 1f; dropCool = nowMs + 10000; GD.Print("дроп"); }
        dropV = Mathf.Max(0f, dropV - dt / 1.4f); Put(uDrop, dropV); GrainsLayer.Drop = dropV; GrainsLayer.Clock = tm;
        PickMode(nowMs);
    }
}













