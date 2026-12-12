using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public class LWord { public string Text = ""; public double T0, T1; }
public class LLine { public double T; public string Text = ""; public List<LWord>? Words; }

// Текст песни: строки по времени + слова по всплескам голоса (порт wordsDue / vocalOnset из index.html)
public class LyricsEngine
{
    public List<LLine>? Lines; public bool Approx; public double LyrT; public int Idx = -2;
    string schedKey = ""; int schedN; double schedLast; long schedOnset;
    public double LastReveal;
    // Line snapping to the voice: the free LRC timings come from some other version of the song, so each line start is aligned
    // to the first vocal onset heard near its listed time (after a short pause). Original times stay available for calibration.
    public List<double>? Onsets; public double Lead; double[]? origT; bool[]? snapTried;
    // Several synced versions of one song exist; once ~45 s have been heard, the one whose line starts match the real vocals best wins.
    public List<List<LLine>> Alts = new(); public bool Upgraded; public double Nudge; double nextEval;
    double VoiceScore(IList<double> times, double upTo)
    {
        if (Onsets == null || Onsets.Count < 8) return -1;
        var starts = new List<double>(); for (int k = 0; k < Onsets.Count; k++) { double prev = k > 0 ? Onsets[k - 1] : -99; if (Onsets[k] - prev >= 0.35) starts.Add(Onsets[k] + Lead); }
        var deltas = new List<double>();
        foreach (var t in times) { if (t < 2 || t > upTo - 2.5) continue; double best = 99; foreach (var s in starts) { double dlt = s - t; if (Math.Abs(dlt) < Math.Abs(best)) best = dlt; } if (Math.Abs(best) <= 2.5) deltas.Add(best); }
        if (deltas.Count < 6) return -1;
        var sorted = deltas.OrderBy(x => x).ToList(); double med = sorted[sorted.Count / 2];
        return deltas.Count(x => Math.Abs(x - med) <= 0.35) / (double)deltas.Count;
    }
    void TryUpgrade(double t)
    {
        if (Alts.Count == 0 || Upgraded || Lines == null || origT == null || t < 45) return;
        double main = VoiceScore(origT, t); if (main < 0) return;
        int bestAlt = -1; double bestScore = main + 0.15;
        for (int a = 0; a < Alts.Count; a++) { double sc = VoiceScore(Alts[a].Select(x => x.Text == "" ? -99 : x.T).ToList(), t); if (sc >= 0.5 && sc > bestScore) { bestScore = sc; bestAlt = a; } }
        if (t >= 70 || bestAlt >= 0) Upgraded = true;
        if (bestAlt >= 0) { Lines = Alts[bestAlt]; origT = Lines.Select(x => x.T).ToArray(); snapTried = new bool[Lines.Count]; Idx = -2; Godot.GD.Print($"lyrics: switched to alternative version {bestAlt} (voice match {bestScore:P0} vs {main:P0})"); }
    }
    public double OrigT(int i) => origT != null && i >= 0 && i < origT.Length ? origT[i] : Lines![i].T;
    void TrySnap(double t)
    {
        if (Lines == null || Onsets == null || snapTried == null) return;
        int n = Idx + 1; if (n < 0) n = 0; if (n >= Lines.Count || snapTried[n]) return;
        double tn = Lines[n].T; if (t < tn - 1.2) return;
        double prevT = n > 0 ? Lines[n - 1].T : -1e9;
        for (int k = 0; k < Onsets.Count; k++)
        {
            double o = Onsets[k] + Lead; if (o < tn - 1.2) continue; if (o > t || o > tn + 1.5) break;
            double prev = k > 0 ? Onsets[k - 1] + Lead : -1e9;
            if (o - prev >= 0.35 && o >= prevT + 0.5) { Lines[n].T = o; snapTried[n] = true; return; }
        }
        if (t > tn + 1.5) snapTried[n] = true;   // no clear voice start near the listed time: keep it as is
    }

    public void Load(string path)
    {
        Lines = null; Idx = -2;
        if (path == "" || !System.IO.File.Exists(path)) return;
        var d = Json.ParseString(System.IO.File.ReadAllText(path)).AsGodotDictionary();
        Approx = d["approx"].AsBool();
        var l = new List<LLine>();
        foreach (var v in d["lines"].AsGodotArray()) { var o = v.AsGodotDictionary(); l.Add(new LLine { T = o["t"].AsDouble(), Text = o["text"].AsString() }); }
        if (l.Count > 3) { Lines = l; origT = l.Select(x => x.T).ToArray(); snapTried = new bool[l.Count]; }
        Alts.Clear(); Upgraded = false; nextEval = 0;
        if (Lines != null && d.ContainsKey("alts"))
            foreach (var av in d["alts"].AsGodotArray()) { var ad = av.AsGodotDictionary(); var al = new List<LLine>(); foreach (var v in ad["lines"].AsGodotArray()) { var o = v.AsGodotDictionary(); al.Add(new LLine { T = o["t"].AsDouble(), Text = o["text"].AsString() }); } if (al.Count > 3) Alts.Add(al); }
    }

    static int Vowels(string w) { int n = 0; bool prev = false; foreach (var ch in w.ToLowerInvariant()) { bool v = "аеёиоуыэюяaeiouyўӯәіїєáéíóúäöü".IndexOf(ch) >= 0; if (v && !prev) n++; prev = v; } return Math.Max(1, n); }

    void Build(LLine L, int i)
    {
        double gap = (i + 1 < Lines!.Count ? Lines[i + 1].T : L.T + 6) - L.T;
        var words = L.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var list = new List<(string w, double wgt)>(); int nSyl = 0;
        foreach (var w in words) { int s = Vowels(w); nSyl += s; double sum = 0; for (int k = 0; k < s; k++) sum += 1 + (k == s - 1 ? 0.35 : 0) + Math.Min(0.5, (double)w.Length / s * 0.06); list.Add((w, sum)); }
        double est = nSyl * 0.22 + 0.25, dur = Math.Min(gap * 0.92, Math.Max(est, Math.Min(gap * 0.45, est * 1.3)));
        double tot = list.Sum(x => x.wgt); if (tot <= 0) tot = 1; double acc = 0;
        L.Words = new();
        foreach (var (w, g) in list) { L.Words.Add(new LWord { Text = w, T0 = L.T + dur * acc / tot, T1 = L.T + dur * (acc + g) / tot }); acc += g; }
    }

    public void Update(double t)
    {
        LyrT = t; if (Lines == null) return;
        if (t > nextEval) { nextEval = t + 5; TryUpgrade(t + Nudge); }
        TrySnap(t + Nudge);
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
        if (Approx) { int up = -1; for (int i = 0; i < all.Count; i++) if (LyrT >= all[i].T0 - 0.1) up = i; if (up >= 0) LastReveal = nowMs; return up; }
        if (LyrT < L.T - 0.15) return schedN - 1;
        double lineEnd = Idx + 1 < Lines!.Count ? Lines[Idx + 1].T : L.T + 6;
        if (schedN == 0) { schedN = 1; schedLast = nowMs; schedOnset = onsetMs; LastReveal = nowMs; }
        while (schedN < all.Count)
        {
            double est = all[schedN].T0; int left = all.Count - schedN;
            double mustBy = Math.Min(est + 0.3, lineEnd - 0.1 - left * 0.13);
            bool heard = onsetMs > schedOnset && nowMs - onsetMs < 160 && nowMs - schedLast > 90 && LyrT >= est - 0.45;
            if (LyrT >= mustBy) { schedN++; schedLast = nowMs; LastReveal = nowMs; continue; }
            if (heard) { schedN++; schedLast = nowMs; schedOnset = onsetMs; LastReveal = nowMs; }
            break;
        }
        return schedN - 1;
    }
}


