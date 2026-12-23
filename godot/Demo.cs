using Godot;
using System;
using System.Collections.Generic;

// Демо-режим для скриншотов README: выдуманный трек, текст и обложка, без плеера и без встраивания под значки.
// Запуск: Godot --path godot -- --demo --style=spotify --shot=путь.png
public partial class Main
{
    bool demo; string demoShot = "", demoLang = "en"; double demoAt, demoPos = 22.2;
    void DemoSetup(string[] args)
    {
        string st = "poster"; double after = 6;
        foreach (var a in args) { if (a.StartsWith("--style=")) st = a[8..]; else if (a.StartsWith("--shot=")) demoShot = a[7..]; else if (a.StartsWith("--pointer=")) { var q = a[10..].Split(','); Pointer.Fake = true; Pointer.OnDesktop = true; Pointer.Pos = new Vector2(float.Parse(q[0], System.Globalization.CultureInfo.InvariantCulture) * 1920, float.Parse(q[1], System.Globalization.CultureInfo.InvariantCulture) * 1080); } else if (a.StartsWith("--pos=")) demoPos = double.Parse(a[6..], System.Globalization.CultureInfo.InvariantCulture); else if (a.StartsWith("--after=")) after = double.Parse(a[8..], System.Globalization.CultureInfo.InvariantCulture); }
        demoAt = Time.GetTicksMsec() + after * 1000; if (Array.IndexOf(args, "--idle") >= 0) { noMusic = true; } styleSetting = st; style = st; ApplyStyle();
        // обложка: цветные пятна (рисуем сами, чужих изображений нет)
        var img = Image.CreateEmpty(512, 512, false, Image.Format.Rgb8);
        for (int y = 0; y < 512; y++) for (int x = 0; x < 512; x++)
        {
            float u = x / 512f, v = y / 512f;
            float a1 = MathF.Exp(-((u - 0.3f) * (u - 0.3f) + (v - 0.35f) * (v - 0.35f)) * 9f), a2 = MathF.Exp(-((u - 0.75f) * (u - 0.75f) + (v - 0.7f) * (v - 0.7f)) * 7f);
            img.SetPixel(x, y, new Color(0.10f + 0.85f * a1 + 0.2f * a2, 0.08f + 0.35f * a1 + 0.45f * a2, 0.25f + 0.2f * a1 + 0.7f * a2));
        }
        SetCover(img); demoCover = img; DemoMoments(args);
        curArtist = "Demo Artist"; curTitle = "Paper Skies"; songKey = curArtist + "|" + curTitle;
        foreach (var s in styles.Values) { s.SongKey = songKey; s.Artist = curArtist; s.Title = curTitle; }
        if (Array.IndexOf(args, "--ru") >= 0) { demoLang = "ru"; curArtist = "Демо Артист"; curTitle = "Бумажное небо"; }
        foreach (var a in args) if (a.StartsWith("--made=")) { var t0 = Time.GetTicksUsec(); img = MadeCover(a[7..]); GD.Print($"made cover {(Time.GetTicksUsec() - t0) / 1000} ms"); SetCover(img); }
        foreach (var a in args) if (a.StartsWith("--cover=")) { var by = System.IO.File.ReadAllBytes(a[8..]); img = new Image(); if (by[0] == 0x89) img.LoadPngFromBuffer(by); else img.LoadJpgFromBuffer(by); SetCover(img); }
        if (Array.IndexOf(args, "--mono") >= 0) { img.AdjustBcs(0.8f, 1.1f, 0f); SetCover(img); }
        songKey = curArtist + "|" + curTitle; foreach (var s in styles.Values) { s.SongKey = songKey; s.Artist = curArtist; s.Title = curTitle; }
        string[] txt = demoLang == "ru" ? new[] {
            "Бумажное небо сложили в вечерний свет", "Каждое окно запомнит этот цвет", "Мы держим мотор негромко и не спеша", "По самому краю неоном горит душа",
            "Скажи один раз, пусть эхо летит домой", "Скажи ещё раз, пока этот город не спит, не молчит и поёт со мной", "Держись, это утро поёт для нас",
            "Прибавь погромче, пусть город горит сейчас", "Бумажное небо сложили в вечерний свет", "Каждое окно запомнит этот цвет", "Мы держим мотор негромко и не спеша", "По самому краю неоном горит душа" } : new[] {
            "Paper skies are folding in the evening light", "Every window learns the color of the night", "We keep the engine humming low and slow",
            "Neon on the edges where the quiet colors grow", "Say it once and let the echo carry on", "Say it twice, we are the ones who stayed up long",
            "Hold the line, the morning is a song", "Turn the volume up and let the city glow", "Paper skies are folding in the evening light",
            "Every window learns the color of the night", "We keep the engine humming low and slow", "Neon on the edges where the quiet colors grow" };
        var lines = new List<LLine>(); double t = 6;
        foreach (var s in txt) { lines.Add(new LLine { T = t, Text = s }); t += 3.6; }
        ClipLayer.Check = true;
        foreach (var a in args) if (a.StartsWith("--layout=")) ClipLayer.Only = int.Parse(a[9..]);
        foreach (var a in args) if (a.StartsWith("--lyrics=")) { engine.Load(a[9..], true); lines = engine.Lines; }
        foreach (var a in args) if (a.StartsWith("--pos=")) demoPos = double.Parse(a[6..], System.Globalization.CultureInfo.InvariantCulture);
        demoLines = lines; engine.Lines = Array.IndexOf(args, "--nolyrics") >= 0 ? null : lines; engine.Approx = false;
        posS = demoPos; posAtMs = Time.GetUnixTimeFromSystem() * 1000; endS = 180; playing = true;
        clock.Temp = 4; clock.Code = 3; clock.City = demoLang == "ru" ? "Город" : "City"; noMusic = Array.IndexOf(args, "--idle") >= 0; bass = 0.5f; tbNow = tbTarget = 0f; dock.Playing = true; lyrDone = true; clock.Lang = demoLang; if (noMusic) { songKey = ""; engine.Lines = null; dock.Playing = playing = false; }
    }
    // --seq=folder,step ms,count saves frames one after another; --do=what@ms,what@ms plays the short movements at these moments
    string seqDir = ""; int seqStep, seqLeft, seqN; double seqAt; readonly List<(string what, double at)> plan = new();
    void DemoMoments(string[] args)
    {
        foreach (var a in args)
        {
            if (a.StartsWith("--seq=")) { var q = a[6..].Split(','); seqDir = q[0]; seqStep = int.Parse(q[1]); seqLeft = int.Parse(q[2]); seqAt = q.Length > 3 ? int.Parse(q[3]) : 0; demoShot = ""; }
            if (a.StartsWith("--under=")) DemoUnder = a[8..];
            if (a.StartsWith("--do=")) foreach (var x in a[5..].Split(',')) { var q = x.Split('@'); plan.Add((q[0], double.Parse(q[1]))); }
        }
        if (seqDir == "") { wakeT = 100; Put(uWake, 1); }   // still pictures are taken without the opening
    }
    double demoClock; Image demoCover; List<LLine> demoLines;
    void DemoDo(string w)
    {
        switch (w)
        {
            case "song": curArtist = "Another Artist"; curTitle = "Second Song"; var im = (Image)demoCover.Duplicate(); im.AdjustBcs(1, 1, 1); for (int y = 0; y < 512; y += 1) for (int x = 0; x < 512; x += 1) { var c = im.GetPixel(x, y); im.SetPixel(x, y, new Color(c.G, c.B, c.R)); } SetCover(im); break;
            case "drop": dropV = 1; break; case "back": SetCover((Image)demoCover.Duplicate()); break; case "lyrics": engine.Lines = demoLines; break;
            case "mode": dock.Btn = 4; dock.BtnAt++; break; case "next": dock.Btn = 3; dock.BtnAt++; break;
            case "pause": dock.Btn = 2; dock.BtnAt++; playing = dock.Playing = false; posS += (Time.GetUnixTimeFromSystem() * 1000 - posAtMs) / 1000; break;
            case "play": dock.Btn = 2; dock.BtnAt++; noMusic = false; playing = dock.Playing = true; posAtMs = Time.GetUnixTimeFromSystem() * 1000; break;
            case "welcome": welcome.Start(clock.Lang); break; case "bye": byeAt = Time.GetTicksMsec(); break; case "minute": clock.Shift++; break;
        }
    }
    void DemoTick()
    {
        demoClock += Math.Min(GetProcessDeltaTime(), 0.05) * 1000; for (int i = plan.Count - 1; i >= 0; i--) if (demoClock >= plan[i].at) { DemoDo(plan[i].what); plan.RemoveAt(i); }
        if (seqLeft > 0 && demoClock >= seqAt) { seqAt = demoClock + seqStep; seqLeft--; var im = GetViewport().GetTexture().GetImage(); im.Resize(960, 540); im.SaveJpg($"{seqDir}/{seqN++:000}.jpg", 0.9f); if (seqLeft == 0) GetTree().Quit(); }
        bass = 0.45f + 0.35f * MathF.Sin((float)Time.GetTicksMsec() * 0.011f);
        for (int i = 0; i < 32; i++) bandsIn[i] = Math.Clamp((0.75f - i * 0.013f) * (0.55f + 0.45f * MathF.Sin(i * 1.9f + (float)Time.GetTicksMsec() * 0.006f)), 0, 1);
        if (demoShot != "" && Time.GetTicksMsec() > demoAt)
        {
            var im = GetViewport().GetTexture().GetImage(); im.SavePng(demoShot); GD.Print("скриншот: " + demoShot); GetTree().Quit();
        }
    }
}


