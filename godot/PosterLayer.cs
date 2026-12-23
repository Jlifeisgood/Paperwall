using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// Стиль «poster»: главное слово огромное, мелкие над ним, слово после — на плашке, рядом эмодзи
public partial class PosterLayer : StyleBase
{
    Font font = null!;
    class Chunk { public List<int> Pre = new(); public int Hero, Post = -1, Start, End; }
    string key = ""; List<LWord>? words; List<Chunk>? chunks; int cur = -1; List<double?> born = new(); (string e, int at)? emoji; int dir = 1; double curAt;
    (Chunk c, List<LWord> w, List<double?> born, (string e, int at)? emoji, int dir)? prev; double prevAt;
    long clock;

    public override void _Ready()
    {
        base._Ready();
        font = Ui.F(800, "Segoe UI Variable Display", "Segoe UI", "Arial"); MouseFilter = MouseFilterEnum.Ignore;
    }

    static List<Chunk> Cut(List<LWord> w)
    {
        int Len(int j) => w[j].Text.Count(char.IsLetterOrDigit);
        var outl = new List<Chunk>(); int i = 0;
        while (i < w.Count)
        {
            int win = Math.Min(3, w.Count - i), h = i;
            for (int j = i; j < i + win; j++) if (Len(j) >= Len(h)) h = j;
            var c = new Chunk { Hero = h, Start = i };
            for (int j = i; j < h; j++) c.Pre.Add(j);
            int nx = h + 1;
            if (nx < w.Count && w.Count - nx != 2 && Len(nx) <= 9 && c.Pre.Count < 2) { c.Post = nx; nx++; }
            if (w.Count - nx == 1 && Len(nx) <= 3 && c.Post < 0) { c.Post = nx; nx++; }
            c.End = nx - 1; outl.Add(c); i = nx;
        }
        return outl;
    }
    static float BackOut(float k) { const float c1 = 1.70158f, c3 = c1 + 1; return 1 + c3 * MathF.Pow(k - 1, 3) + c1 * MathF.Pow(k - 1, 2); }


    public override void _Draw()
    {
        if (Engine?.Lines == null) return;
        long nowMs = (long)(Time.GetUnixTimeFromSystem() * 1000); double now = Time.GetTicksMsec();
        var L = Engine.Current;
        var all = L != null && Engine.LyrT >= L.T - 0.15 ? Engine.CurrentWords() : null;
        string k = SongKey + "|" + Engine.Idx;
        if (k != key)
        {
            if (chunks != null && cur >= 0 && words != null) { prev = (chunks[cur], words, born.ToList(), emoji, dir); prevAt = now; }
            key = k; words = all; chunks = all != null ? Cut(all) : null; cur = -1; born = new(); emoji = null;
        }
        if (words == null && all != null) { words = all; chunks = Cut(all); }
        int upto = all != null ? Engine.WordsDue(all, SongKey, nowMs, OnsetMs) : -1;
        while (born.Count <= upto) born.Add(null);
        for (int i = 0; i <= upto; i++) if (born[i] == null) born[i] = now;
        if (chunks != null)
        {
            int ci = chunks.FindIndex(c => upto >= c.Start && upto <= c.End);
            if (ci >= 0 && ci != cur)
            {
                if (cur >= 0) { prev = (chunks[cur], words!, born.ToList(), emoji, dir); prevAt = now; }
                cur = ci; dir = -dir; curAt = now; var c = chunks[ci]; emoji = null;
                var order = new List<int> { c.Hero }; order.AddRange(c.Pre); order.Add(c.Post);
                foreach (int j in order) if (j >= 0 && emoji == null) { var e = EmojiDict.For(words![j].Text); if (e != null) emoji = (e, j); }
            }
        }
        float W = Size.X, H = Size.Y, S = MathF.Round(H * 0.215f), AX = W * 0.5f, AY = H * 0.485f;
        var cream = Mono ? new Color(0.94f, 0.94f, 0.95f) : new Color((244 * 0.8f + Neon.R * 255 * 0.2f) / 255, (236 * 0.8f + Neon.G * 255 * 0.2f) / 255, (214 * 0.8f + Neon.B * 255 * 0.2f) / 255);
        var ink = new Color(Neon.R * 0.12f, Neon.G * 0.12f, Neon.B * 0.12f);
        DrawPrint(W, H, cream); DrawSubtitles(all, upto, W, H);
        if (prev != null) { float kk = (float)((now - prevAt) / 260); if (kk < 1) DrawChunk(prev.Value.c, prev.Value.w, prev.Value.born, prev.Value.emoji, kk, prev.Value.dir, 0, now, S, AX, AY, cream, ink); else prev = null; }
        if (chunks != null && cur >= 0)
        {
            var c = chunks[cur]; DrawChunk(c, words!, born, emoji, 0, dir, curAt, now, S, AX, AY, cream, ink);
            double th = c.Hero < born.Count && born[c.Hero] != null ? now - born[c.Hero]!.Value : -1;
            if (th >= 0 && th < 160) DrawRect(new Rect2(0, 0, W, H), new Color(cream, 0.09f * (1 - (float)th / 160)));
        }
    }
    // the cover as a printed sheet behind the word: it swings to the other side with every new word
    float sideX = 1; double lastT;
    void DrawPrint(float W, float H, Color cream)
    {
        double t = Time.GetTicksMsec(); float dt = (float)Math.Min(0.06, (t - lastT) / 1000); lastT = t; sideX += (dir - sideX) * (1 - MathF.Exp(-dt * 5)); if (Cover == null) return;
        float s = H * 0.52f * (1 + 0.02f * Beat); var acc = Ui.Accent(Neon); var at = new Vector2(W * (0.5f - 0.17f * sideX), H * 0.375f);
        DrawSetTransform(at, -0.075f * sideX, Vector2.One); float o = H * 0.018f;
        DrawRect(new Rect2(-s / 2 - o * sideX, -s / 2 + o, s, s), new Color(acc.R * 0.72f, acc.G * 0.72f, acc.B * 0.72f, 0.9f));
        DrawTextureRect(Cover, new Rect2(-s / 2, -s / 2, s, s), false, new Color(0.50f + 0.08f * Neon.R, 0.50f + 0.08f * Neon.G, 0.50f + 0.08f * Neon.B)); DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
    public static float SubSize = 0.042f, SubY = 0.70f;

    // читаемая строка целиком внизу: спетые слова яркие, остальные приглушены; ниже — следующая строка
    void DrawSubtitles(List<LWord>? all, int upto, float W, float H)
    {
        var lines = Engine.Lines!; int idx = Engine.Idx;
        float fs = MathF.Round(H * SubSize), maxW = W * 0.78f, y = H * SubY;
        var cur = new Color(0.97f, 0.94f, 0.86f);
        if (all != null)
        {
            var rows = new List<List<int>> { new() }; float rw = 0, sp = Measure(" ", fs).X;
            for (int i = 0; i < all.Count; i++)
            {
                float ww = Measure(all[i].Text, fs).X;
                if (rw + ww > maxW && rows[^1].Count > 0) { rows.Add(new()); rw = 0; }
                rows[^1].Add(i); rw += ww + sp;
            }
            float ry = y - (rows.Count - 1) * fs * 1.25f;
            foreach (var row in rows)
            {
                float total = row.Sum(i => Measure(all[i].Text, fs).X) + sp * (row.Count - 1), x = (W - total) / 2;
                bool rtl = row.Any(i => Rtl(all[i].Text));
                foreach (int i in row)
                {
                    bool sung = i <= upto;
                    var p = new Vector2(rtl ? W - x - Measure(all[i].Text, fs).X : x, ry);
                    DrawString(font, p + new Vector2(0, fs * 0.06f), all[i].Text, HorizontalAlignment.Left, -1, (int)fs, new Color(0, 0, 0, sung ? 0.55f : 0.3f));
                    DrawString(font, p, all[i].Text, HorizontalAlignment.Left, -1, (int)fs, new Color(cur, sung ? 1f : 0.42f));
                    x += Measure(all[i].Text, fs).X + sp;
                }
                ry += fs * 1.25f;
            }
        }
        int n = Math.Max(0, idx + 1); while (n < lines.Count && lines[n].Text == "") n++;
        if (n < lines.Count)
        {
            float fs2 = MathF.Round(fs * 0.72f); var t = lines[n].Text; float tw = Measure(t, fs2).X;
            if (tw > maxW) { fs2 = MathF.Round(fs2 * maxW / tw); tw = Measure(t, fs2).X; }
            DrawString(font, new Vector2((W - tw) / 2, H * SubY + fs * 1.5f + (all != null && Measure(string.Join(" ", all.Select(w => w.Text)), fs).X > maxW ? fs * 1.25f : 0)), t, HorizontalAlignment.Left, -1, (int)fs2, new Color(cur, 0.38f));
        }
    }

    Vector2 Measure(string t, float px) => new(Ui.W(font, t, px), 0);
    void Txt(string t, float px, Vector2 p, Color c) { DrawString(font, p, t, HorizontalAlignment.Left, -1, (int)MathF.Max(4, px), c); }
    void Shadowed(string t, float px, Vector2 p, Color c, float blur) { DrawString(font, p + new Vector2(0, blur * 0.25f), t, HorizontalAlignment.Left, -1, (int)MathF.Max(4, px), new Color(0, 0, 0, 0.45f * c.A)); Txt(t, px, p, c); }

    void DrawChunk(Chunk c, List<LWord> w, List<double?> born, (string e, int at)? emo, float outK, int dr, double inAt, double now, float S, float AX, float AY, Color cream, Color ink)
    {
        float W = Size.X;
        string heroT = w[c.Hero].Text.TrimEnd(',', '.', ';', ':');
        float hw = Measure(heroT, S).X, hs = S; if (hw > W * 0.84f) { hs = S * W * 0.84f / hw; hw = W * 0.84f; }
        float ik = outK > 0 ? 1 : Math.Min(1, (float)((now - inAt) / 240)), ie = 1 - MathF.Pow(1 - ik, 3), oe = outK * outK;
        var pos = new Vector2(AX + dr * (1 - ie) * W * 0.1f - dr * oe * W * 0.35f, AY - oe * S * 0.4f);
        float rot = -dr * oe * 0.25f + (outK > 0 ? 0 : dr * Beat * 0.025f);
        float os = (1 + oe * 0.25f) * (outK > 0 ? 1 : 1 + Beat * 0.06f);
        DrawSetTransform(pos, rot, new Vector2(os, os)); // скос добавим ниже через матрицу
        var xf = new Transform2D(rot, new Vector2(os, os), -0.05f, pos); DrawSetTransformMatrix(xf);
        float fade = 1 - outK, left = -hw / 2;
        double Since(int j) => j < born.Count && born[j] != null ? now - born[j]!.Value : -1;
        if (c.Pre.Count > 0)
        {
            float x = left + S * 0.08f;
            bool rtl = c.Pre.Any(j => Rtl(w[j].Text));
            foreach (int j in rtl ? c.Pre.AsEnumerable().Reverse() : c.Pre)
            {
                double t = Since(j); if (t < 0) { if (rtl) x += Measure(w[j].Text + " ", S * 0.3f).X; continue; }
                float kk = Math.Min(1, (float)t / 160), e = 1 - MathF.Pow(1 - kk, 3);
                Shadowed(w[j].Text, S * 0.3f, new Vector2(x - dr * (1 - e) * S * 0.6f, -hs * 0.86f), new Color(cream, fade * e * 0.92f), S * 0.08f);
                x += Measure(w[j].Text + " ", S * 0.3f).X;
            }
        }
        double th = Since(c.Hero);
        if (th >= 0)
        {
            float kk = Math.Min(1, (float)th / 200), e = BackOut(kk), sc = 1.9f - 0.9f * e;
            DrawSetTransformMatrix(xf * new Transform2D(0, new Vector2(sc, sc), 0, Vector2.Zero));
            if (kk < 1) for (int g = 1; g <= 4; g++) Txt(heroT, hs, new Vector2(left + dr * g * S * 0.22f * (1 - kk), 0), new Color(cream, 0.13f * fade * (1 - kk) * (5 - g) / 4));
            if (outK <= 0) { DrawSetTransformMatrix(xf * new Transform2D(0, new Vector2(2.7f, 2.7f), 0, new Vector2(0, S * 0.55f))); Txt(heroT, hs, new Vector2(left, 0), new Color(cream, 0.035f * e)); DrawSetTransformMatrix(xf * new Transform2D(0, new Vector2(sc, sc), 0, Vector2.Zero)); }
            DrawStringOutline(font, new Vector2(left, 0), heroT, HorizontalAlignment.Left, -1, (int)hs, (int)(hs * 0.09f), new Color(ink, 0.55f * fade * Math.Min(1, kk * 3)));
            Shadowed(heroT, hs, new Vector2(left, 0), new Color(cream, fade * Math.Min(1, kk * 3)), S * 0.12f);
            DrawSetTransformMatrix(xf);
        }
        if (c.Post >= 0)
        {
            double t = Since(c.Post);
            if (t >= 0)
            {
                float kk = Math.Min(1, (float)t / 200), e = 1 - MathF.Pow(1 - kk, 3);
                string tx = w[c.Post].Text; float fs = S * 0.36f, tw = Measure(tx, fs).X, pad = S * 0.09f, bh = S * 0.42f;
                float bx = MathF.Max(left, left + hw - tw - pad * 2 - S * 0.05f), by = S * 0.12f;
                var tf = xf * new Transform2D(-0.035f - 0.3f * (1 - e), new Vector2(1 + 0.5f * (1 - e), 1 + 0.5f * (1 - e)), 0.14f, new Vector2(bx, by));
                DrawSetTransformMatrix(tf);
                DrawRect(new Rect2(0, 0, (tw + pad * 2) * e, bh), new Color(cream, fade));
                if (e > 0.6f) Txt(tx, fs, new Vector2(pad, bh * 0.78f), new Color(ink, fade));
                DrawSetTransformMatrix(xf);
            }
        }
        if (emo != null && Since(emo.Value.at) >= 0)
        {
            double t = Since(emo.Value.at); float kk = Math.Min(1, (float)t / 260), e = BackOut(kk), es = S * 0.5f * e;
            DrawSetTransformMatrix(xf * new Transform2D(-0.25f * (1 - e) + MathF.Sin((float)now * 0.003f) * 0.06f, Vector2.One, 0, new Vector2(left - S * 0.38f, -hs * 0.32f)));
            DrawString(font, new Vector2(-es * 0.5f, es * 0.35f), emo.Value.e, HorizontalAlignment.Left, -1, (int)MathF.Max(4, es), new Color(1, 1, 1, fade * Math.Min(1, kk * 2)));
            DrawSetTransformMatrix(xf);
        }
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
}






