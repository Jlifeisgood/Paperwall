using Godot;
using System;
using System.Collections.Generic;

// Демо-режим для скриншотов README: выдуманный трек, текст и обложка, без плеера и без встраивания под значки.
// Запуск: Godot --path godot -- --demo --style=spotify --shot=путь.png
public partial class Main
{
    bool demo; string demoShot = ""; double demoAt;
    void DemoSetup(string[] args)
    {
        string st = "poster"; double after = 6;
        foreach (var a in args) { if (a.StartsWith("--style=")) st = a[8..]; else if (a.StartsWith("--shot=")) demoShot = a[7..]; else if (a.StartsWith("--pointer=")) { var q = a[10..].Split(','); Pointer.Fake = true; Pointer.OnDesktop = true; Pointer.Pos = new Vector2(float.Parse(q[0], System.Globalization.CultureInfo.InvariantCulture) * 1920, float.Parse(q[1], System.Globalization.CultureInfo.InvariantCulture) * 1080); } else if (a.StartsWith("--after=")) after = double.Parse(a[8..], System.Globalization.CultureInfo.InvariantCulture); }
        demoAt = Time.GetTicksMsec() + after * 1000; styleSetting = st; style = st; ApplyStyle();
        // обложка: цветные пятна (рисуем сами, чужих изображений нет)
        var img = Image.CreateEmpty(512, 512, false, Image.Format.Rgb8);
        for (int y = 0; y < 512; y++) for (int x = 0; x < 512; x++)
        {
            float u = x / 512f, v = y / 512f;
            float a1 = MathF.Exp(-((u - 0.3f) * (u - 0.3f) + (v - 0.35f) * (v - 0.35f)) * 9f), a2 = MathF.Exp(-((u - 0.75f) * (u - 0.75f) + (v - 0.7f) * (v - 0.7f)) * 7f);
            img.SetPixel(x, y, new Color(0.10f + 0.85f * a1 + 0.2f * a2, 0.08f + 0.35f * a1 + 0.45f * a2, 0.25f + 0.2f * a1 + 0.7f * a2));
        }
        SetCover(img);
        curArtist = "Demo Artist"; curTitle = "Paper Skies"; songKey = curArtist + "|" + curTitle;
        foreach (var s in styles.Values) { s.SongKey = songKey; s.Artist = curArtist; s.Title = curTitle; }
        string[] txt = {
            "Paper skies are folding in the evening light", "Every window learns the color of the night", "We keep the engine humming low and slow",
            "Neon on the edges where the quiet colors grow", "Say it once and let the echo carry on", "Say it twice, we are the ones who stayed up long",
            "Hold the line, the morning is a song", "Turn the volume up and let the city glow", "Paper skies are folding in the evening light",
            "Every window learns the color of the night", "We keep the engine humming low and slow", "Neon on the edges where the quiet colors grow" };
        var lines = new List<LLine>(); double t = 6;
        foreach (var s in txt) { lines.Add(new LLine { T = t, Text = s }); t += 3.6; }
        engine.Lines = lines; engine.Approx = false;
        posS = 22.2; posAtMs = Time.GetUnixTimeFromSystem() * 1000; endS = 180; playing = true; autoLead = 0.0;
        clock.Temp = 4; clock.Code = 3; clock.City = "ДЕМО"; noMusic = false; bass = 0.5f; tbNow = tbTarget = 0f; buttons.Playing = true;
    }
    void DemoTick()
    {
        bass = 0.45f + 0.35f * MathF.Sin((float)Time.GetTicksMsec() * 0.011f);
        if (demoShot != "" && Time.GetTicksMsec() > demoAt)
        {
            var im = GetViewport().GetTexture().GetImage(); im.SavePng(demoShot); GD.Print("скриншот: " + demoShot); GetTree().Quit();
        }
    }
}


