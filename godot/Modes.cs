using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// Which mode is on screen. "auto" is a shuffled deck: every mode comes up once before any repeats, a new one for every song and again after a minute
// (at a line start). The deck is kept between runs. Tempo only rules out bad fits; without lyrics the cover modes are used ("clip" waits for a song with words).
public partial class Main
{
    static readonly string[] AllModes = { "clip", "grains", "horizon", "spotify", "neon", "poster", "karaoke", "vinyl", "duo", "terminal", "stack", "pulse", "book", "chat" }, NoLyricModes = { "clip", "grains", "horizon", "vinyl", "pulse" };
    static readonly string Kp = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "Pepel", "modes.json");
    List<string> deck; string modeSong = "", chosen = "", lastMode = ""; bool chosenLyr, byHand; double chosenAt, songAt, wps; int chosenLine; double modeChange = 60; readonly Random rng = new();

    bool Fits(string m) => m switch { "book" => wps < 2.8, "poster" => wps > 0.9, "terminal" => wps > 0.8, _ => true };
    string Draw(Func<string, bool> ok)
    {
        if (deck == null) { try { deck = System.Text.Json.JsonSerializer.Deserialize<List<string>>(System.IO.File.ReadAllText(Kp)).Where(AllModes.Contains).ToList(); } catch { deck = new(); } Newcomers(); }
        string m = deck.FirstOrDefault(x => ok(x) && x != lastMode);
        if (m == null) { deck.AddRange(AllModes.OrderBy(_ => rng.Next()).Where(x => !deck.Contains(x))); m = deck.FirstOrDefault(x => ok(x) && x != lastMode) ?? "spotify"; }
        deck.Remove(m); lastMode = m; if (!demo) try { System.IO.File.WriteAllText(Kp, System.Text.Json.JsonSerializer.Serialize(deck)); } catch { }
        return m;
    }
    // modes that this computer has not seen yet come first, not after the whole old deck
    static readonly string Np = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Kp)!, "modes-known.json"), First11 = "spotify neon poster karaoke vinyl duo terminal stack pulse book chat";
    void Newcomers()
    {
        List<string> known; try { known = System.Text.Json.JsonSerializer.Deserialize<List<string>>(System.IO.File.ReadAllText(Np)); } catch { known = System.IO.File.Exists(Kp) ? First11.Split(' ').ToList() : AllModes.ToList(); }
        foreach (var n in AllModes) if (!known.Contains(n)) { deck.Remove(n); deck.Insert(0, n); GD.Print("new mode: " + n); }
        if (!demo) try { System.IO.File.WriteAllText(Np, System.Text.Json.JsonSerializer.Serialize(AllModes)); } catch { }
    }
    static double WordsPerSecond(List<LLine> l)
    {
        double w = 0, d = 0; for (int i = 0; i < l.Count; i++) { if (string.IsNullOrWhiteSpace(l[i].Text)) continue; w += l[i].Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length; d += Math.Min((i + 1 < l.Count ? l[i + 1].T : l[i].T + 5) - l[i].T, 6); }
        return d > 0 ? w / d : 0;
    }
    void PickMode(double nowMs)
    {
        bool lyr = engine.Lines != null;
        if (songKey != modeSong) { modeSong = songKey; chosen = ""; byHand = false; songAt = nowMs; }
        // wait for the lyrics (the title card is shown meanwhile); after 7 s go on without them
        if (chosen == "" && (lyr || lyrDone || nowMs - songAt > 7000)) Choose(nowMs, lyr);
        else if (chosen != "" && lyr && !chosenLyr) chosenLyr = true;   // lyrics arrived late: the cover modes can show them too
        else if (chosen != "" && lyr && !byHand && playing && modeChange > 0 && nowMs - chosenAt > modeChange * 1000 && engine.Idx != chosenLine && engine.Current?.Text != "" && AutoNow) Choose(nowMs, lyr);
        chosenLine = engine.Idx;
        string eff = byHand ? chosen : styleSetting != "auto" ? styleSetting : artistStyles.TryGetValue(curArtist, out var o) ? o : chosen;
        if (!lyr && !NoLyricModes.Contains(eff) && lyrDone) eff = NoLyricModes[1 + Math.Abs(songKey.GetHashCode() % (NoLyricModes.Length - 1))];
        if (eff == "") eff = style; if (!styles.ContainsKey(eff)) eff = "spotify";
        if (eff != style) { style = eff; ApplyStyle(); }
        var first = lyr ? engine.Lines.FirstOrDefault(l => l.Text != "") : null;
        intro.ToDock = !noMusic; intro.On = !noMusic && !welcome.On && songKey != "" && (chosen == "" || lyr && first != null && engine.LyrT < first.T - 0.9);
    }
    bool AutoNow => styleSetting == "auto" && !artistStyles.ContainsKey(curArtist);
    void Choose(double nowMs, bool lyr)
    {
        wps = lyr ? WordsPerSecond(engine.Lines) : 0; chosenAt = nowMs; chosenLyr = lyr;
        chosen = !AutoNow ? "spotify" : Draw(m => lyr ? Fits(m) : m != "clip" && NoLyricModes.Contains(m)); GD.Print($"mode: {chosen} ({wps:F1} words/s)");
    }
    void DockButton(int b)
    {
        if (b == 4 && !noMusic)
        {   // next mode by hand: stays until the end of the song
            var list = engine.Lines != null ? AllModes : NoLyricModes; chosen = list[(Array.IndexOf(list, style) + 1) % list.Length]; byHand = true; lastMode = chosen; Wave((DockLayer.ModeX0 + DockLayer.ModeX1) / 2, 956); dock.Toast(Loc.Mode(clock.Lang, chosen));
        }
        else if ((b == 5 || b == 6) && engine.Lines != null)
        {   // the bridge writes the value to settings.json, here it is applied at once
            double v = Math.Round((songOffsets.TryGetValue(NudgeKey, out var x) ? x : 0) + (b == 5 ? -0.25 : 0.25), 2); songOffsets[NudgeKey] = v; settingsAt = Time.GetTicksMsec() + 1500; dock.Toast($"{Loc.Word(clock.Lang, b == 5 ? 1 : 2)}  {(v > 0 ? "+" : v < 0 ? "−" : "")}{Math.Abs(v):0.00}");
        }
    }
    double stoppedAt = -1e6; bool wasOn;
    void FeedLayers(float dt)
    {
        // music starts: a ring runs from the play button (not between the songs of a list, where some players report a short stop)
        bool on = playing && !noMusic; double ms = Time.GetTicksMsec(); if (on && !wasOn && ms - stoppedAt > 700 && wakeT > WakeSec) Wave(0, DockLayer.BtnY); if (!on && wasOn) stoppedAt = ms; wasOn = on;
        for (int i = 0; i < 32; i++) { float t = playing ? bandsIn[i] : 0, c = LineStyle.Bands[i]; LineStyle.Bands[i] = c + (t - c) * (1 - MathF.Exp(-dt * (t > c ? 30 : 8))); }
        LineStyle.Playing = playing; dock.HasMusic = !noMusic && songKey != ""; dock.HasLyrics = engine.Lines != null; dock.Title = intro.Title = curTitle; dock.Artist = intro.Artist = curArtist; dock.Mode = style; dock.Lang = clock.Lang;
        dock.Neon = intro.Neon = clock.Tint = neon; intro.Beat = beat; FadeStyles(dt);
    }
}
