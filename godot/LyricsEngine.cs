using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public class LWord { public string Text = ""; public double T0, T1; }
public class LLine { public double T; public string Text = ""; public List<LWord>? Words; public bool Timed; }   // Timed: the words have times measured in the sound of the song

// Текст песни: строки по времени + слова по всплескам голоса (порт wordsDue / vocalOnset из index.html)
public class LyricsEngine
{
    public List<LLine>? Lines; public bool Approx; public double LyrT; public int Idx = -2;
    string schedKey = ""; int schedN; double schedLast; long schedOnset;
    public double LastReveal; public long Ver; double rate = 4.5;   // Ver: LRCLIB id of the chosen version; rate: syllables per second of this song
    public bool Aligned;   // the times were checked against the sound: no other corrections are needed
    // Lyrics of the base are usually a little ahead of the voice (0.07-0.35 s in all measured songs). Until a song is measured, the usual lag of the measured ones is used.
    public double Lag; static readonly System.Text.RegularExpressions.Regex Head = new("\"off\":(-?[0-9.]+),\"sure\":true");
    static double UsualLag(string dir)
    {
        var v = new List<double> { 0.13, 0.13, 0.13 };
        try
        {
            var buf = new char[200];
            foreach (var f in new System.IO.DirectoryInfo(dir).GetFiles("*.words.json").OrderByDescending(f => f.LastWriteTimeUtc).Take(40))
            {
                using var r = new System.IO.StreamReader(f.FullName); var m = Head.Match(new string(buf, 0, r.ReadBlock(buf, 0, buf.Length)));
                if (m.Success && double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var o) && Math.Abs(o) < 0.6) v.Add(o);   // more is another cut of the song
            }
        }
        catch { }
        v.Sort(); return Math.Clamp(v[v.Count / 2], 0, 0.3);
    }
    // keep: the same song gets better times while it plays, the line on the screen must not jump
    public void Load(string path, bool words = false, bool keep = false)
    {
        var shown = keep ? Current : null; int shownIdx = Idx;
        Lines = null; Idx = -2; Ver = 0; Aligned = false; Lag = 0;
        if (path == "" || !System.IO.File.Exists(path) || new System.IO.FileInfo(path).Length > 1_000_000) return;
        var d = Json.ParseString(System.IO.File.ReadAllText(path)).AsGodotDictionary();
        Approx = d["approx"].AsBool();
        var l = new List<LLine>();
        foreach (var v in d["lines"].AsGodotArray()) { var o = v.AsGodotDictionary(); l.Add(new LLine { T = o["t"].AsDouble(), Text = o["text"].AsString() }); }
        if (d.ContainsKey("ver")) Ver = d["ver"].AsInt64();
        if (l.Count <= 3) return;
        Lines = l; rate = SongRate(l); if (words && !Approx) try { Exact(System.IO.Path.ChangeExtension(path, null) + ".words.json", l); } catch (Exception e) { GD.Print("words: " + e.Message); }
        if (!Aligned && !Approx) { Lag = UsualLag(System.IO.Path.GetDirectoryName(path)!); GD.Print($"lyrics: not measured yet, usual lag {Lag:0.00} s"); }
        if (shown != null && shownIdx < l.Count && l[shownIdx].Text == shown.Text) { var n = l[shownIdx]; n.T = shown.T; n.Words = shown.Words; n.Timed = shown.Timed; Idx = shownIdx; }
    }

    // word times found by the neural network (Paperwall-Align): { ver, off, sure, lines: [ { t: [start of every word] } | null ] }
    void Exact(string f, List<LLine> l)
    {
        if (!System.IO.File.Exists(f)) return; var d = Json.ParseString(System.IO.File.ReadAllText(f)).AsGodotDictionary(); var a = d["lines"].AsGodotArray();
        if (d["ver"].AsInt64() != Ver || a.Count != l.Count || !d["sure"].AsBool()) return;
        double off = d["off"].AsDouble(); var at = new double[l.Count][]; var pattern = new Dictionary<string, double[]>(); Aligned = true;
        for (int i = 0; i < l.Count; i++)
        {
            l[i].T += off; if (a[i].VariantType != Variant.Type.Dictionary) continue; var t = a[i].AsGodotDictionary()["t"].AsGodotArray().Select(x => x.AsDouble()).ToArray();
            if (t.Length == 0 || t.Length != Split(l[i].Text).Length || d["v"].AsInt32() < 2 && t[0] < l[i].T - 0.5) continue; at[i] = t; l[i].T = t[0] - 0.06; l[i].Timed = true; pattern[l[i].Text.ToLowerInvariant()] = t;
        }
        // the lines between the found ones only moved by the common offset: keep the order
        for (int i = 1; i < l.Count; i++) { double min = at[i - 1] != null ? at[i - 1][^1] + 0.15 : l[i - 1].T + 0.05; if (l[i].T < min) l[i].T = min; }
        for (int i = l.Count - 2; i >= 0; i--) if (at[i] == null && l[i].T > l[i + 1].T - 0.05) l[i].T = l[i + 1].T - 0.05;
        for (int i = 0; i < l.Count; i++)
        {
            var t = at[i]; if (t == null) { if (!pattern.TryGetValue(l[i].Text.ToLowerInvariant(), out var p)) continue; t = p.Select(x => x - p[0] + l[i].T).ToArray(); if (i + 1 < l.Count && t[^1] > l[i + 1].T - 0.1) continue; }   // a chorus heard once has the same rhythm next time
            var w = Split(l[i].Text); l[i].Words = new(); double next = i + 1 < l.Count ? l[i + 1].T : t[^1] + 6;
            for (int k = 0; k < w.Length; k++) { double say = Vowels(w[k]) / rate + 0.15, e = k + 1 < w.Length ? t[k + 1] : Math.Max(t[k] + 0.1, next); l[i].Words!.Add(new LWord { Text = w[k], T0 = t[k], T1 = e - t[k] < Math.Max(1.5, say * 2) && k + 1 < w.Length ? e : Math.Min(e, t[k] + Math.Max(0.35, say * 1.3)) }); }
        }
    }
    static string[] Split(string s) => s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    static int Vowels(string w) { int n = 0; bool prev = false; foreach (var ch in w.ToLowerInvariant()) { bool v = "аеёиоуыэюяaeiouyўӯәіїєáéíóúäöü".IndexOf(ch) >= 0; if (v && !prev) n++; prev = v; } return Math.Max(1, n); }

    // singing speed: in most songs the fast quarter of the lines is sung without pauses, so its syllables per second is the real pace.
    // (A fixed 4.5 per second made slow songs finish each line about twice as fast as the singer.)
    static double SongRate(List<LLine> l)
    {
        var r = new List<double>();
        for (int i = 0; i + 1 < l.Count; i++) { double gap = l[i + 1].T - l[i].T; if (l[i].Text == "" || gap < 0.3 || gap > 12) continue; r.Add(l[i].Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Sum(Vowels) / gap); }
        if (r.Count < 5) return 4; r.Sort(); return Math.Clamp(r[(int)(r.Count * 0.75)], 1.5, 8);
    }
    void Build(LLine L, int i)
    {
        double gap = (i + 1 < Lines!.Count ? Lines[i + 1].T : L.T + 6) - L.T;
        var words = L.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var list = new List<(string w, double wgt)>(); int nSyl = 0;
        foreach (var w in words) { int s = Vowels(w); nSyl += s; double sum = 0; for (int k = 0; k < s; k++) sum += 1 + (k == s - 1 ? 0.35 : 0) + Math.Min(0.5, (double)w.Length / s * 0.06); list.Add((w, sum)); }
        double dur = Math.Min(gap * 0.92, nSyl / rate * 0.92 + 0.1);
        double tot = list.Sum(x => x.wgt); if (tot <= 0) tot = 1; double acc = 0;
        L.Words = new();
        foreach (var (w, g) in list) { L.Words.Add(new LWord { Text = w, T0 = L.T + dur * acc / tot, T1 = L.T + dur * (acc + g) / tot }); acc += g; }
    }

    public void Update(double t)
    {
        LyrT = t; if (Lines == null) return;
        int i = -1; while (i + 1 < Lines.Count && Lines[i + 1].T <= t) i++;
        Idx = i;
    }

    public LLine? Current => Lines != null && Idx >= 0 ? Lines[Idx] : null;
    public List<LWord>? CurrentWords()
    {
        var L = Current; if (L == null || L.Text == "") return null;
        if (L.Words == null) Build(L, Idx);
        return L.Words;
    }

    // сколько слов текущей строки уже "спеты" (индекс последнего), -1 — ни одного
    public int WordsDue(List<LWord> all, string songKey, long nowMs, long onsetMs)
    {
        var L = Current; string key = songKey + "|" + Idx;
        if (key != schedKey) { schedKey = key; schedN = 0; schedLast = 0; schedOnset = onsetMs; }
        if (L == null) return -1;
        if (L.Timed) { int up = 0; while (up < all.Count && LyrT >= all[up].T0 - 0.05) up++; if (up > schedN) LastReveal = nowMs; schedN = up; return up - 1; }
        if (Approx) { int up = -1; for (int i = 0; i < all.Count; i++) if (LyrT >= all[i].T0 - 0.1) up = i; if (up >= 0) LastReveal = nowMs; return up; }
        if (LyrT < L.T - 0.15) return schedN - 1;
        double lineEnd = Idx + 1 < Lines!.Count ? Lines[Idx + 1].T : L.T + 6;
        if (schedN == 0) { schedN = 1; schedLast = nowMs; schedOnset = onsetMs; LastReveal = nowMs; }
        while (schedN < all.Count)
        {
            double est = all[schedN].T0; int left = all.Count - schedN;
            double mustBy = Math.Min(est + 0.3, lineEnd - 0.1 - left * 0.13);
            bool heard = onsetMs > schedOnset && nowMs - onsetMs < 250 && nowMs - schedLast > 90 && LyrT >= est - 0.1;   // окно узкое: при всплесках 4–6 раз в секунду широкое открывало слова на 0,4 с раньше
            if (LyrT >= mustBy) { schedN++; schedLast = nowMs; LastReveal = nowMs; continue; }
            if (heard) { schedN++; schedLast = nowMs; schedOnset = onsetMs; LastReveal = nowMs; }
            break;
        }
        return schedN - 1;
    }
}


