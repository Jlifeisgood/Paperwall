using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// Shared state for the newer modes: the last sung line stays on screen until the next one starts, each word remembers when it appeared
public abstract partial class LineStyle : StyleBase
{
    public static float[] Bands = new float[32]; public static bool Playing;
    protected List<LWord> Cur; protected readonly List<double> Born = new(); protected double LineAt; protected int LineNo; protected float Fade; string trackKey = "", trackSong = ""; double lastT; protected float Dt;
    protected double Now => Time.GetTicksMsec();
    protected int Follow()
    {
        double now = Now; Dt = (float)Math.Min(0.06, lastT == 0 ? 0.016 : (now - lastT) / 1000.0); lastT = now;
        if (SongKey != trackSong) { trackSong = SongKey; Cur = null; Born.Clear(); trackKey = ""; LineNo = 0; }
        if (Engine?.Lines == null) { Cur = null; return -1; }
        var (all, upto, _, _) = Tick(); string k = SongKey + "|" + Engine.Idx;
        if (all != null && k != trackKey) { trackKey = k; Cur = all; Born.Clear(); LineAt = now; LineNo++; }
        if (all != null) while (Born.Count <= upto) Born.Add(now);
        bool blank = Engine.Current != null && Engine.Current.Text == ""; Fade += ((blank || Cur == null ? 0 : 1) - Fade) * (1 - MathF.Exp(-Dt * (blank ? 2.5f : 14)));
        return Math.Min(Born.Count - 1, (Cur?.Count ?? 0) - 1);
    }
    protected float Since(int i) => i >= 0 && i < Born.Count ? (float)((Now - Born[i]) / 1000) : -1;
    protected LLine Next() { int n = Math.Max(0, Engine.Idx + 1); while (n < Engine.Lines!.Count && Engine.Lines[n].Text == "") n++; return n < Engine.Lines.Count ? Engine.Lines[n] : null; }
    // line breaking; the size shrinks until the text fits into maxRows
    protected (float fs, List<(int i, float x, int row)> at, List<float> width) Wrap(Font f, IList<string> w, float fs, float maxW, int maxRows)
    {
        while (true)
        {
            var at = new List<(int, float, int)>(); var width = new List<float>(); float x = 0, sp = Tw(f, " ", fs); int row = 0; bool wide = false;
            for (int i = 0; i < w.Count; i++) { float ww = Tw(f, w[i], fs); if (ww > maxW) wide = true; if (x > 0 && x + ww > maxW) { width.Add(x - sp); row++; x = 0; } at.Add((i, x, row)); x += ww + sp; }
            width.Add(Math.Max(0, x - sp)); if (w.Any(Rtl)) for (int j = 0; j < at.Count; j++) at[j] = (at[j].Item1, width[at[j].Item3] - at[j].Item2 - Tw(f, w[j], fs), at[j].Item3); if ((width.Count <= maxRows && !wide) || fs < 22) return (fs, at, width); fs = MathF.Round(fs * 0.9f);
        }
    }
}

// ---------- neon: the line is a sign of glass tubes on a dark wall, every sung word flickers on ----------
public partial class NeonLayer : LineStyle
{
    Font font;
    public override void _Ready()
    {
        base._Ready(); font = MakeFont(700, "Segoe Script", "Segoe Print", "Segoe UI");
        Still.Add(this, true, c =>
        {   // the wall
            float W = c.Size.X, H = c.Size.Y, bh = H / 18; c.DrawRect(new Rect2(0, 0, W, H), new Color(0.018f, 0.016f, 0.03f, 0.74f));
            for (int r = 0; r < 18; r++) { c.DrawLine(new Vector2(0, r * bh), new Vector2(W, r * bh), new Color(1, 1, 1, 0.028f), 2); for (float x = r % 2 * bh * 1.2f; x < W; x += bh * 2.4f) c.DrawLine(new Vector2(x, r * bh), new Vector2(x, (r + 1) * bh), new Color(1, 1, 1, 0.022f), 2); }
        });
    }
    public override void _Draw()
    {
        if (Engine?.Lines == null) return; int upto = Follow(); float W = Size.X, H = Size.Y;
        if (Cur == null) return;
        var words = Cur.Select(w => w.Text).ToList(); var (fs, at, wd) = Wrap(font, words, MathF.Round(H * 0.125f), W * 0.8f, 3); float lh = fs * 1.42f, y0 = H * 0.45f - (wd.Count - 1) * lh / 2 + fs * 0.3f;
        var alt = Mono ? new Color(0.75f, 0.85f, 1f) : Color.FromHsv((Neon.H + 0.38f) % 1f, 0.85f, 1f); var tube = LineNo % 2 == 0 ? alt : Mono ? Colors.White : Color.FromHsv(Neon.H, 0.85f, 1f);
        foreach (var (i, x, row) in at)
        {
            var p = new Vector2((W - wd[row]) / 2 + x, y0 + row * lh); float t = Since(i); int sz = (int)fs;
            float lit = t < 0 || i > upto ? 0 : t < 0.32f ? (MathF.Sin(t * 95) > -0.2f ? 0.35f + t * 2 : 0.08f) : 1; lit *= 0.94f + 0.06f * MathF.Sin((float)Now * 0.013f + i * 1.7f); lit *= 0.86f + 0.14f * Beat;
            DrawString(font, p, words[i], HorizontalAlignment.Left, -1, sz, new Color(0.42f, 0.42f, 0.5f, 0.3f * Fade * (1 - lit)));
            if (lit < 0.02f) continue;
            // the wide glow is blurry anyway: it is drawn from glyphs 4 times smaller, which take 16 times less memory
            float q = sz / 4 / fs; DrawSetTransform(p, 0, Vector2.One / q);
            foreach (var (o, al) in new[] { (70, 0.05f), (44, 0.07f), (24, 0.12f) }) DrawStringOutline(font, Vector2.Zero, words[i], HorizontalAlignment.Left, -1, sz / 4, (int)MathF.Round(o * H / 1080 * q), Ui.A(tube, al * lit * Fade));
            DrawSetTransform(Vector2.Zero, 0, Vector2.One);
            foreach (var (o, al) in new[] { (12, 0.22f), (5, 0.75f) }) DrawStringOutline(font, p, words[i], HorizontalAlignment.Left, -1, sz, (int)(o * H / 1080), Ui.A(tube, al * lit * Fade));
            DrawString(font, p, words[i], HorizontalAlignment.Left, -1, sz, Ui.A(tube.Lerp(Colors.White, 0.72f), lit * Fade));
        }
    }
}

// ---------- karaoke: two big lines take turns, letters are filled with colour, a ball jumps from word to word ----------
public partial class KaraokeLayer : LineStyle
{
    Font font; float ballX = -1;
    public override void _Ready() { base._Ready(); font = MakeFont(900, "Segoe UI Black", "Segoe UI Variable Display", "Segoe UI"); }
    public override void _Draw()
    {
        if (Engine?.Lines == null) return; int upto = Follow(); float W = Size.X, H = Size.Y; var acc = Ui.Accent(Neon); int slot = LineNo % 2;
        DrawRect(new Rect2(0, 0, W, H), new Color(0, 0, 0, 0.22f));
        var nx = Next(); if (nx != null && (Cur == null || nx.T - Engine.LyrT < 8)) Line(nx.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries), Cur == null ? 0 : 1 - slot, -1, 0.5f, acc, W, H);
        if (Cur != null) Line(Cur.Select(w => w.Text).ToArray(), slot, upto, Fade, acc, W, H);
    }
    void Line(string[] words, int slot, int upto, float a, Color acc, float W, float H)
    {
        var (fs, at, wd) = Wrap(font, words, MathF.Round(H * 0.088f), W * 0.84f, 2); float lh = fs * 1.42f, y0 = H * (slot == 0 ? 0.35f : 0.65f) - (wd.Count - 1) * lh / 2; int ol = (int)(fs * 0.2f), sz = (int)fs;
        foreach (var (i, x, row) in at)
        {
            var p = new Vector2((W - wd[row]) / 2 + x, y0 + row * lh); string t = words[i];
            DrawStringOutline(font, p + new Vector2(0, fs * 0.05f), t, HorizontalAlignment.Left, -1, sz, ol, new Color(0.02f, 0.02f, 0.05f, 0.85f * a));
            float s = upto >= 0 ? Since(i) : -1, len = Cur != null && upto >= 0 && i < Cur.Count ? (float)Math.Clamp(Cur[i].T1 - Cur[i].T0, 0.12, 0.7) : 0.3f, fill = i < upto ? 1 : i == upto ? Math.Clamp(s / len, 0, 1) : 0;
            if (fill <= 0 || fill >= 1) DrawString(font, p, t, HorizontalAlignment.Left, -1, sz, fill >= 1 ? Ui.A(acc, a) : new Color(1, 1, 1, a));
            else if (Joined(t)) DrawString(font, p, t, HorizontalAlignment.Left, -1, sz, Ui.A(Colors.White.Lerp(acc, fill), a));
            else for (int k = 0; k < t.Length; k++) { float q = Math.Clamp(fill * t.Length - k, 0, 1); DrawString(font, p + new Vector2(Tw(font, t[..k], fs), 0) * (k == 0 ? 0 : 1), t[k].ToString(), HorizontalAlignment.Left, -1, sz, Ui.A(Colors.White.Lerp(acc, q), a)); }
            if (i == upto)
            {
                float c = p.X + Tw(font, t, fs) / 2; if (ballX < 0 || i == 0 && s < 0.05f) ballX = c; ballX += (c - ballX) * (1 - MathF.Exp(-Dt * 13));
                float jump = MathF.Abs(MathF.Sin(Math.Clamp(s / 0.42f, 0, 1) * MathF.PI)) * fs * 0.3f, r = H * 0.011f; var b = new Vector2(ballX, p.Y - fs * 0.93f - jump); DrawCircle(b, r * 2, Ui.A(acc, 0.22f * a)); DrawCircle(b, r, new Color(1, 1, 1, a), true, -1, true);
            }
        }
    }
}

// ---------- vinyl: a record turns next to its sleeve, lyrics on the right; works without lyrics too ----------
public partial class VinylLayer : LineStyle
{
    Font font; float rot, spin, slide; string song = ""; Still record;
    static float Radius(float H) => H * 0.42f * 0.485f;
    public override void _Ready()
    {
        base._Ready(); font = MakeFont(700, "Segoe UI Variable Display", "Segoe UI"); Still.Add(this, true, c => c.DrawRect(new Rect2(0, 0, c.Size.X, c.Size.Y), new Color(0, 0, 0, 0.16f)));
        record = Still.Add(this, true, c =>
        {   // the disc with its grooves, moved as a whole
            float H = Size.Y, r = Radius(H); var d = Vector2.Zero;
            c.DrawCircle(d + new Vector2(0, H * 0.012f), r * 1.03f, new Color(0, 0, 0, 0.35f), true, -1, true); c.DrawCircle(d, r, new Color(0.035f, 0.035f, 0.042f), true, -1, true);
            for (int g = 0; g < 13; g++) c.DrawArc(d, r * (0.42f + g * 0.043f), 0, Mathf.Tau, 72, new Color(1, 1, 1, g % 4 == 0 ? 0.075f : 0.035f), 1, true);
        });
        record.SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft); Resized += record.QueueRedraw;
    }
    public override void _Draw()
    {
        int upto = Follow(); float W = Size.X, H = Size.Y; if (SongKey != song) { song = SongKey; slide = 0; }
        bool lyr = Engine?.Lines != null; slide += (1 - slide) * (1 - MathF.Exp(-Dt * 2.2f)); spin += ((Playing ? 1 : 0) - spin) * (1 - MathF.Exp(-Dt * 2)); rot = (rot + Dt * 1.9f * spin) % Mathf.Tau;
        float s = H * 0.42f, r = Radius(H); var o = new Vector2(W * (lyr ? 0.22f : 0.26f), H * 0.43f); var d = o + new Vector2(s * (0.08f + 0.47f * slide), 0);
        record.Position = d;
        for (int g = 0; g < 4; g++) for (int q = 0; q < 2; q++) { float an = -0.75f + q * MathF.PI, w = 0.36f - g * 0.08f; DrawArc(d, r * 0.68f, an - w, an + w, 24, new Color(1, 1, 1, 0.022f + 0.012f * Beat), r * 0.54f, true); }
        Ui.Disc(this, Cover, d, r * 0.36f, rot, 1); DrawCircle(d, r * 0.035f, new Color(0.02f, 0.02f, 0.03f), true, -1, true);
        var sl = new Rect2(o - new Vector2(s, s) / 2, new Vector2(s, s)); Ui.Pill(this, sl, new Color(0, 0, 0, 0.4f), H * 0.02f, null, (int)(H * 0.022f), 0.45f); Ui.Cover(this, Cover, sl, H * 0.02f, 1);
        float x0 = W * (lyr ? 0.53f : 0.58f), mw = W * 0.94f - x0; var hi = Ui.Text;
        if (!lyr)
        {
            var (f1, a1, _) = Wrap(font, Title.Trim().Split(' '), MathF.Round(H * 0.082f), mw, 3); var tw = Title.Trim().Split(' '); int rows = a1.Count == 0 ? 1 : a1[^1].row + 1; float yy = H * 0.41f - (rows - 1) * f1 * 0.58f;
            foreach (var (i, x, row) in a1) TS(font, tw[i], f1, new Vector2(x0 + x, yy + row * f1 * 1.16f), hi, f1 * 0.04f);
            T(Ui.Semi, Ui.Fit(Ui.Semi, Artist, H * 0.03f, mw), H * 0.03f, new Vector2(x0, yy + rows * f1 * 1.16f - f1 * 0.35f), Ui.A(hi, 0.65f));
            float bw = mw * 0.72f / 32; for (int i = 0; i < 32; i++) { float hh = H * (0.004f + 0.07f * Bands[i]); Ui.Pill(this, new Rect2(x0 + i * bw, yy + rows * f1 * 1.16f + H * 0.09f - hh, bw * 0.55f, hh), Ui.A(Ui.Accent(Neon), 0.9f), bw); }
            return;
        }
        // previous, current and next lines in one column
        float y = H * 0.40f; if (Cur == null) return; var w0 = Cur.Select(w => w.Text).ToList(); var (fs, at, wd) = Wrap(font, w0, MathF.Round(H * 0.066f), mw, 4); float lh = fs * 1.2f, top = y - (wd.Count - 1) * lh / 2, ent = Ui.Ease((float)(Now - LineAt) / 300);
        foreach (var (i, x, row) in at) { float k = i <= upto ? Ui.Ease(Since(i) / 0.22f) : 0; TS(font, w0[i], fs, new Vector2(x0 + x, top + row * lh + (1 - ent) * fs * 0.5f), Ui.A(hi, (0.36f + 0.64f * k) * ent * Math.Max(0.25f, Fade)), fs * 0.04f); }
        var nx = Next(); if (nx != null) { var nw = nx.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries); var (f2, a2, _) = Wrap(font, nw, MathF.Round(H * 0.036f), mw, 2); foreach (var (i, x, row) in a2) T(font, nw[i], f2, new Vector2(x0 + x, top + (wd.Count - 1) * lh + fs * 1.3f + row * f2 * 1.25f), Ui.A(hi, 0.36f)); }
    }
}

// ---------- terminal: the song is typed into a console ----------
public partial class TerminalLayer : LineStyle
{
    Font font;
    public override void _Ready() { base._Ready(); font = MakeFont(600, "Cascadia Mono", "Consolas", "Courier New"); Still.Add(this, false, c => { float W = c.Size.X, H = c.Size.Y, u = H / 1080; for (float sy = 0; sy < H; sy += 4 * u) c.DrawRect(new Rect2(0, sy, W, 1.4f * u), new Color(0, 0, 0, 0.16f)); }); }
    static string Clock(double t) => $"{(int)(t / 60):00}:{(int)(t % 60):00}";
    public override void _Draw()
    {
        if (Engine?.Lines == null) return; int upto = Follow(); float W = Size.X, H = Size.Y, u = H / 1080; var g = Mono ? new Color(0.85f, 0.95f, 0.88f) : new Color(0.35f, 1f, 0.55f).Lerp(Ui.Accent(Neon), 0.45f);
        DrawRect(new Rect2(0, 0, W, H), new Color(0.008f, 0.02f, 0.016f, 0.9f));
        var box = new Rect2(W * 0.14f, H * 0.12f, W * 0.72f, H * 0.67f); Ui.Pill(this, box, new Color(0.01f, 0.03f, 0.022f, 0.9f), 18 * u, Ui.A(g, 0.35f), (int)(30 * u), 0.5f);
        for (int i = 0; i < 3; i++) DrawCircle(box.Position + new Vector2(28 + i * 24, 26) * u, 7 * u, new[] { new Color(1, 0.37f, 0.34f), new Color(1, 0.74f, 0.2f), new Color(0.2f, 0.8f, 0.3f) }[i], true, -1, true);
        float x0 = box.Position.X + 34 * u, mw = box.Size.X - 68 * u; string head = Ui.Fit(font, $"play \"{Title.Trim()}\" --artist \"{Artist.Trim()}\"", 20 * u, mw - 60 * u); T(font, "$ " + head, 20 * u, new Vector2(x0, box.Position.Y + 82 * u), Ui.A(g, 0.6f));
        // the current line from the bottom, history above it
        float bottom = box.End.Y - 46 * u, fs = MathF.Round(H * 0.05f), y;
        if (Cur != null)
        {
            var w = Cur.Select(q => q.Text).ToList(); var (f, at, wd) = Wrap(font, w, fs, mw - 60 * u, 4); float lh = f * 1.32f; y = bottom - (wd.Count - 1) * lh; T(font, ">", f, new Vector2(x0, y), Ui.A(g, 0.95f)); float cx = x0 + 60 * u, cy = y;
            foreach (var (i, x, row) in at) { if (i > upto) break; int n = i < upto ? w[i].Length : Math.Clamp((int)(Since(i) / 0.028f) + 1, 1, w[i].Length); string t = w[i][..n]; var p = new Vector2(x0 + 60 * u + x, y + row * lh); T(font, t, f, p + new Vector2(0, 0), Ui.A(g, 0.16f)); T(font, t, f, p, Ui.A(g.Lerp(Colors.White, i == upto ? 0.55f : 0.15f), 1)); cx = p.X + Tw(font, t, f); cy = p.Y; }
            if ((int)(Now / 420) % 2 == 0 || Since(upto) < 0.3f) DrawRect(new Rect2(cx + 6 * u, cy - f * 0.78f, f * 0.5f, f * 0.95f), Ui.A(g, 0.9f));
            y -= f * 1.75f;
        }
        else y = bottom;
        float hs = MathF.Round(H * 0.026f), al = 0.62f; for (int i = Engine.Idx - (Engine.Current != null && Cur != null && Engine.Current.Text != "" ? 1 : 0); i >= 0 && y > box.Position.Y + 120 * u; i--) { var l = Engine.Lines[i]; if (l.Text == "" || Cur != null && l.Words == Cur) continue; T(font, Ui.Fit(font, $"[{Clock(l.T)}] {l.Text}", hs, mw), hs, new Vector2(x0, y), Ui.A(g, al)); y -= hs * 1.6f; al *= 0.86f; }
        float sweep = (float)(Now * 0.00012 % 1.3 - 0.15) * H; DrawRect(new Rect2(0, sweep, W, H * 0.09f), Ui.A(g, 0.018f));
    }
}

// ---------- pulse: a ring of spectrum bars around the cover, the line below; works without lyrics too ----------
public partial class PulseLayer : LineStyle
{
    Font font; float rot; readonly Vector2[] ray = new Vector2[192]; readonly Color[] rayC = new Color[96];
    public override void _Ready() { base._Ready(); font = MakeFont(800, "Segoe UI Variable Display", "Segoe UI"); }
    public override void _Draw()
    {
        int upto = Follow(); float W = Size.X, H = Size.Y; bool lyr = Engine?.Lines != null; var acc = Ui.Accent(Neon); rot += Dt * 0.06f; DrawRect(new Rect2(0, 0, W, H), new Color(0, 0, 0, 0.2f));
        var c = new Vector2(W / 2, H * (lyr ? 0.33f : 0.36f)); float r = H * (lyr ? 0.155f : 0.185f) * (1 + 0.035f * Beat), low = (Bands[1] + Bands[2] + Bands[3]) / 3;
        for (int g = 5; g >= 1; g--) DrawCircle(c, r * (1 + g * 0.13f * (0.7f + low)), Ui.A(Neon, 0.03f), true, -1, true);
        for (int i = 0; i < 96; i++)
        {
            int m = i < 48 ? i : 95 - i; float b = m / 47f * 29, f = b - (int)b, v = Mathf.Lerp(Bands[(int)b], Bands[Math.Min(31, (int)b + 1)], f), an = i / 96f * Mathf.Tau - MathF.PI / 2 + rot; var dir = new Vector2(MathF.Cos(an), MathF.Sin(an));
            ray[i * 2] = c + dir * r * 1.09f; ray[i * 2 + 1] = c + dir * (r * 1.12f + H * 0.115f * v); rayC[i] = Ui.A(acc.Lerp(Colors.White, v * 0.5f), 0.55f + 0.45f * v);
        }
        DrawMultilineColors(ray, rayC, H * 0.0048f, true);
        Ui.Disc(this, Cover, c, r, 0, 1); DrawArc(c, r, 0, Mathf.Tau, 72, new Color(1, 1, 1, 0.3f), 2, true);
        if (!lyr)
        {
            string t = Title.Trim(); float px = MathF.Round(H * 0.056f); while (px > H * 0.03f && Tw(font, t, px) > W * 0.8f) px -= 2; t = Ui.Fit(font, t, px, W * 0.8f); TS(font, t, px, new Vector2((W - Tw(font, t, px)) / 2, H * 0.735f), Ui.Text, px * 0.04f);
            string ar = Ui.Fit(Ui.Semi, Artist, H * 0.026f, W * 0.6f); T(Ui.Semi, ar, H * 0.026f, new Vector2((W - Tw(Ui.Semi, ar, H * 0.026f)) / 2, H * 0.78f), Ui.A(Ui.Text, 0.62f)); return;
        }
        if (Cur == null) return; var w = Cur.Select(q => q.Text).ToList(); var (fs, at, wd) = Wrap(font, w, MathF.Round(H * 0.066f), W * 0.8f, 2); float lh = fs * 1.2f, y0 = H * 0.69f - (wd.Count - 1) * lh / 2;
        foreach (var (i, x, row) in at) { float s = Since(i), k = i <= upto ? Ui.Ease(s / 0.2f) : 0, up = i == upto ? MathF.Exp(-5 * s) * fs * 0.12f : 0; TS(font, w[i], fs, new Vector2((W - wd[row]) / 2 + x, y0 + row * lh - up), Ui.A(i == upto ? Colors.White.Lerp(acc, Math.Clamp(1 - s * 2, 0, 1)) : Ui.Text, (0.36f + 0.64f * k) * Fade), fs * 0.04f); }
    }
}
