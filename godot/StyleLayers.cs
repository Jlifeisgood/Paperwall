using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// Общая основа стилей текста песни
public abstract partial class StyleBase : Control
{
    public LyricsEngine Engine = null!; public string SongKey = ""; public Color Neon = Colors.White; public float Beat, Fade; public long OnsetMs;
    public bool Mono; public Texture2D? Cover; public string Artist = "", Title = "";
    protected static SystemFont MakeFont(int weight, params string[] names) => Ui.F(weight, names);
    protected float Tw(Font f, string t, float px) => Ui.W(f, t, px);
    protected void T(Font f, string t, float px, Vector2 p, Color c) => DrawString(f, p, t, HorizontalAlignment.Left, -1, (int)MathF.Max(4, px), c);
    protected void TS(Font f, string t, float px, Vector2 p, Color c, float sh) { T(f, t, px, p + new Vector2(0, sh), new Color(0, 0, 0, 0.45f * c.A)); T(f, t, px, p, c); }
    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Process(double delta) { if (Visible && Changed()) QueueRedraw(); }
    protected virtual bool Changed() => true;   // modes that stand still between the words say so
    // what is on the screen depends only on this (and on the running movement)
    (object lines, int idx, int upto, bool started, string song) drawnState;
    protected bool NewState() { if (Engine?.Lines == null) { bool had = drawnState.lines != null; drawnState = default; return had; } var (_, upto, started, _) = Tick(); var n = ((object)Engine.Lines, Engine.Idx, upto, started, SongKey); if (n == drawnState) return false; drawnState = n; return true; }
    protected static float BackOut(float k) { const float c1 = 1.70158f, c3 = c1 + 1; return 1 + c3 * MathF.Pow(k - 1, 3) + c1 * MathF.Pow(k - 1, 2); }

    // right-to-left writing; letters that change with their neighbours must not be drawn one by one
    protected static bool Rtl(string s) { foreach (var c in s) if (c is >= '\u0590' and <= '\u08FF' or >= '\uFB1D' and <= '\uFDFF' or >= '\uFE70' and <= '\uFEFC') return true; return false; }
    protected static bool Joined(string s) { foreach (var c in s) if (c is >= '\u0300' and <= '\u036F' or >= '\u0590' and <= '\u10FF' or >= '\u1780' and <= '\u18AF' or >= '\uD800' and <= '\uDFFF' or >= '\uFB1D' and <= '\uFDFF' or >= '\uFE00' and <= '\uFEFC' or '\u200D') return true; return false; }
    // слова текущей строки и сколько из них уже спето
    protected (List<LWord>? all, int upto, bool started, long nowMs) Tick()
    {
        long nowMs = (long)(Time.GetUnixTimeFromSystem() * 1000);
        var L = Engine.Current; bool started = L != null && Engine.LyrT >= L.T - 0.15;
        var all = started ? Engine.CurrentWords() : null;
        int upto = all != null ? Engine.WordsDue(all, SongKey, nowMs, OnsetMs) : -1;
        return (all, upto, started, nowMs);
    }
    // читаемая строка внизу (для стилей, где слов на экране мало)
    protected void Sub(Font f, List<LWord>? all, int upto, Color col, float y)
    {
        float W = Size.X, H = Size.Y, fs = MathF.Round(H * PosterLayer.SubSize), maxW = W * 0.78f;
        if (all == null) return;
        var rows = new List<List<int>> { new() }; float rw = 0, sp = Tw(f, " ", fs);
        for (int i = 0; i < all.Count; i++) { float ww = Tw(f, all[i].Text, fs); if (rw + ww > maxW && rows[^1].Count > 0) { rows.Add(new()); rw = 0; } rows[^1].Add(i); rw += ww + sp; }
        float ry = y - (rows.Count - 1) * fs * 1.25f;
        foreach (var row in rows)
        {
            float total = row.Sum(i => Tw(f, all[i].Text, fs)) + sp * (row.Count - 1), x = (W - total) / 2;
            bool rtl = row.Any(i => Rtl(all[i].Text)); foreach (int i in row) { bool sung = i <= upto; TS(f, all[i].Text, fs, new Vector2(rtl ? W - x - Tw(f, all[i].Text, fs) : x, ry), new Color(col, sung ? 1f : 0.42f), fs * 0.06f); x += Tw(f, all[i].Text, fs) + sp; }
            ry += fs * 1.25f;
        }
    }
}

// ---------- дуотон: плоский фон и огромное слово контрастного цвета, цвета меняются местами с каждой строкой ----------
public partial class DuoLayer : StyleBase
{
    Font font = null!, subFont = null!; string key = ""; int line = -1; Color? prevBg; double wipeAt; List<double?> born = new(); List<LWord>? words;
    public override void _Ready() { base._Ready(); font = MakeFont(900, "Cooper Black", "Arial Black", "Segoe UI Black", "Impact"); subFont = MakeFont(800, "Segoe UI Variable Display", "Segoe UI"); }
    (Color, Color) Pair()
    {
        float r = Neon.R, g = Neon.G, b = Neon.B, mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b));
        Color C(string h) => new Color(h);
        if (Mono) return (C("#0a0a0c"), C("#f2f2f2"));
        if (mx - mn < 0.1f) return (C("#1c1a92"), C("#c6ff3b"));
        float h2 = mx == r ? ((g - b) / (mx - mn)) % 6 : mx == g ? (b - r) / (mx - mn) + 2 : (r - g) / (mx - mn) + 4; h2 = (h2 * 60 + 360) % 360;
        return h2 < 18 ? (C("#d3241c"), C("#ffeccd")) : h2 < 45 ? (C("#ff5b1f"), C("#141443")) : h2 < 70 ? (C("#16163f"), C("#ffd93b")) : h2 < 160 ? (C("#0f3b2c"), C("#ff8c40"))
             : h2 < 200 ? (C("#06364a"), C("#7dffd8")) : h2 < 255 ? (C("#1c1a92"), C("#c6ff3b")) : h2 < 300 ? (C("#3b0f6c"), C("#ffd640")) : h2 < 340 ? (C("#0c0c0e"), C("#ff48a8")) : (C("#d3241c"), C("#ffeccd"));
    }
    public override void _Draw()
    {
        if (Engine?.Lines == null) return;
        var (all, upto, started, _) = Tick(); double now = Time.GetTicksMsec(); float W = Size.X, H = Size.Y;
        var (c0, c1) = Pair(); string k = SongKey + "|" + Engine.Idx;
        if (k != key && upto >= 0) { bool wasInv = line >= 0 && line % 2 == 1; prevBg = line >= 0 ? (wasInv ? c1 : c0) : null; key = k; line = Engine.Idx; wipeAt = now; born = new(); words = all; }
        while (born.Count <= upto) born.Add(null); for (int i = 0; i <= upto; i++) if (born[i] == null) born[i] = now;
        bool inv = line >= 0 && line % 2 == 1; var bg = inv ? c1 : c0; var fg = inv ? c0 : c1;
        float wk = Math.Min(1, (float)((now - wipeAt) / 260));
        if (prevBg != null) DrawRect(new Rect2(0, 0, W, H), prevBg.Value);
        if (prevBg != null && wk < 1) DrawCircle(new Vector2(W / 2, H * 0.5f), MathF.Sqrt(W * W + H * H) * 0.55f * (1 - MathF.Pow(1 - wk, 3)), bg); else DrawRect(new Rect2(0, 0, W, H), bg);
        if (wk >= 1) prevBg = null;
        if (words == null) return;
        int last = Math.Min(upto, words.Count - 1); if (last < 0) return;
        float Fd = MathF.Round(H * 0.18f), AX = W * 0.5f, AY = H * 0.56f;
        for (int kk = 1; kk <= 2; kk++) { int j = last - kk; if (j < 0) break; float px = Fd * (kk == 1 ? 0.3f : 0.21f); string t = words[j].Text; T(font, t, px, new Vector2(AX + (kk == 1 ? -1 : 1) * Fd * 0.12f - Tw(font, t, px) / 2, AY - Fd * (kk == 1 ? 0.78f : 1.06f)), new Color(fg, kk == 1 ? 0.95f : 0.6f)); }
        string txt = words[last].Text; double age = born[last] != null ? now - born[last]!.Value : 0;
        float tw = Tw(font, txt, Fd) * 1.12f, sz = tw > W * 0.82f ? W * 0.82f / tw : 1;
        float p = Math.Min(1, (float)(age / 230)), e = 1 - MathF.Pow(1 - p, 3); float tilt = ((last * 7919) % 9 - 4) * 0.012f;
        float s2 = 1.12f * sz * (1 + Beat * 0.06f), s3 = sz * (1 + Beat * 0.06f);
        var xf = new Transform2D(tilt * (0.4f + 0.6f * (1 - e)), new Vector2(s2, s3), 0, new Vector2(AX, AY - Beat * Fd * 0.05f));
        DrawSetTransformMatrix(xf); float hw = Tw(font, txt, Fd) / 2;
        if (p < 1) for (int g = -3; g <= 3; g++) { if (g == 0) continue; T(font, txt, Fd, new Vector2(-hw, g * Fd * 0.42f * (1 - e)), new Color(fg, 0.16f * (1 - e) * (4 - Math.Abs(g)) / 3)); }
        T(font, txt, Fd, new Vector2(-hw, 0), new Color(fg, Math.Min(1, p * 3)));
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        Sub(subFont, all, upto, fg, H * PosterLayer.SubY);
    }
}

// ---------- flight: the sung word comes from the depth to the middle, the earlier ones fly past the viewer ----------
public partial class StackLayer : LineStyle
{
    const int Rays = 64;
    Font font = null!; readonly Random rnd = new(); string song = ""; float travel; int nth; (int line, int word) seen = (-1, -1); readonly List<Fly> fly = new(); readonly Vector2[] pts = new Vector2[Rays * 2]; readonly Color[] cols = new Color[Rays]; readonly float[] ang = new float[Rays], pha = new float[Rays];
    class Fly { public string Text = ""; public double Born, Left = -1; public float Size, W, Rot; public Vector2 Dir; public bool Loud; }
    public override void _Ready() { base._Ready(); font = MakeFont(800, "Segoe UI Variable Display", "Segoe UI", "Arial"); for (int i = 0; i < Rays; i++) { ang[i] = (i + (float)rnd.NextDouble()) / Rays * Mathf.Tau; pha[i] = (float)rnd.NextDouble(); } }
    void Push(string raw, float S, float W)
    {
        string t = raw.Trim().TrimEnd('.', ',', ';', ':'); if (t == "") return; double now = Now; if (fly.Count > 0) fly[^1].Left = now;
        bool loud = raw.EndsWith('!') || raw.EndsWith('?') || t.Length > 1 && t == t.ToUpperInvariant() && t.Any(char.IsLetter); float fs = MathF.Round(S * (loud ? 1.15f : t.Length < 3 ? 0.85f : 1)), w = Tw(font, t, fs); if (w > W * 0.82f) { fs = MathF.Floor(fs * W * 0.82f / w); w = Tw(font, t, fs); }
        nth++; float x = (nth % 2 == 0 ? 1 : -1) * (0.55f + 0.75f * (float)rnd.NextDouble()); fly.Add(new Fly { Text = t, Born = now, Size = fs, W = w, Loud = loud, Dir = new Vector2(x, -0.95f - 0.25f * (float)rnd.NextDouble()), Rot = x * 0.10f }); if (fly.Count > 7) fly.RemoveAt(0);
    }
    public override void _Draw()
    {
        int upto = Follow(); float W = Size.X, H = Size.Y, S = MathF.Round(H * 0.19f); var C = new Vector2(W * 0.5f, H * 0.40f); var acc = Ui.Accent(Neon); float bass = (Bands[1] + Bands[2] + Bands[3]) / 3;
        if (SongKey != song) { song = SongKey; fly.Clear(); seen = (-1, -1); }
        // light running past: faster on the bass
        travel += Dt * (Playing ? 0.10f + 0.55f * bass : 0.03f);
        for (int i = 0; i < Rays; i++)
        {
            float f = pha[i] + travel; f -= MathF.Floor(f); float r = 0.07f + f * f * 0.75f, len = 0.012f + r * (0.10f + 0.30f * bass); var d = new Vector2(MathF.Cos(ang[i]), MathF.Sin(ang[i]));
            pts[i * 2] = C + d * r * W; pts[i * 2 + 1] = C + d * (r + len) * W; cols[i] = Ui.A(acc, MathF.Min(1, f * 3) * (0.10f + 0.34f * bass));
        }
        DrawMultilineColors(pts, cols, MathF.Max(1.5f, H * 0.0022f), true);
        if (Engine?.Lines == null) { DrawTitle(S * 0.55f, W * 0.5f, H * 0.56f); return; }
        if (Cur != null && upto >= 0) { int from = seen.line == LineNo ? seen.word + 1 : 0; for (int i = upto - from > 1 ? upto : from; i <= upto; i++) Push(Cur[i].Text, S, W); seen = (LineNo, upto); }
        double now = Now; fly.RemoveAll(f => f.Left > 0 && now - f.Left > 1500);
        float quiet = fly.Count == 0 ? 0 : 1 - Math.Clamp((float)(now - fly[^1].Born - 4500) / 1500, 0, 1); var tint = Ui.Text.Lerp(acc, 0.25f);
        foreach (var f in fly)
        {
            float s = (float)(now - f.Born) / 1000, k = Ui.Ease(s / 0.24f), fresh = MathF.Exp(-5 * s), z = (0.10f + 0.90f * k) * (1 + 0.012f * MathF.Min(s, 6)) * (1 + 0.035f * Beat), a = k * quiet; var p = C + new Vector2(0, S * 0.12f); float rot = 0;
            if (f.Left > 0) { float u = (float)(now - f.Left) / 1000, g = MathF.Exp(u * 1.5f); p += f.Dir * H * (0.20f * Ui.Ease(u / 0.22f) + 0.13f * (g - 1)); z *= 0.62f + 0.38f * g; z *= 1 - 0.28f * Ui.Ease(u / 0.2f) * MathF.Exp(-u * 1.2f); a *= 0.62f * MathF.Exp(-u * 1.9f) * (1 - Math.Clamp((u - 1.1f) / 0.4f, 0, 1)); rot = f.Rot * Ui.Ease(u / 0.5f); }
            if (a < 0.01f) continue; DrawSetTransform(p, rot, new Vector2(z, z)); var o = new Vector2(-f.W / 2, f.Size * 0.35f); int fs = (int)f.Size;
            if (f.Left <= 0) { if (fresh > 0.03f) DrawStringOutline(font, o, f.Text, HorizontalAlignment.Left, -1, fs, (int)(fs * 0.16f), Ui.A(acc, 0.28f * fresh)); DrawStringOutline(font, o + new Vector2(0, fs * 0.02f), f.Text, HorizontalAlignment.Left, -1, fs, (int)(fs * 0.06f), new Color(0, 0, 0, 0.40f * a)); }
            T(font, f.Text, fs, o, Ui.A(f.Left > 0 ? tint : Ui.Text.Lerp(acc, Math.Clamp(fresh * 1.2f + (f.Loud ? 0.35f : 0), 0, 0.8f)), a));
        }
        DrawSetTransform(Vector2.Zero, 0, Vector2.One); if (Cur != null) Sub(font, Cur, upto, new Color(0.96f, 0.95f, 0.93f), H * PosterLayer.SubY);
    }
    void DrawTitle(float S, float AX, float AY)
    {
        if (SongKey == "") return; string t = Title.Trim(); float px = MathF.Round(S * 0.8f); while (t.Length > 3 && Tw(font, t, px) > Size.X * 0.7f) t = t[..^2].Trim() + "…";
        TS(font, t, px, new Vector2(AX - Tw(font, t, px) / 2, AY), Colors.White, px * 0.05f);
        float p2 = MathF.Round(S * 0.32f); T(font, Artist.Trim(), p2, new Vector2(AX - Tw(font, Artist.Trim(), p2) / 2, AY - S * 0.95f), new Color(0.92f, 0.92f, 0.96f, 0.75f));
    }
}

// ---------- книга: слова песни спрятаны в странице, выделяются маркером по мере пения ----------
public partial class BookLayer : StyleBase
{
    Font reg = null!, bold = null!; string song = ""; float? cam; double lastT, wordAt; float camLeft; Dictionary<string, double> born = new();
    protected override bool Changed() => NewState() || camLeft > 0.05f || Time.GetTicksMsec() - wordAt < 230;
    static readonly string[] Txt = ("The evening came slowly over the river and the lamps along the bridge were lit one by one. Nobody on the street seemed to notice how quiet the city had become, how the wind had settled in the trees. She kept the letter folded in her coat for three days before she finally opened it at the station. There was a smell of rain in the air, and somewhere far away a radio was playing an old song. He remembered the summer they had spent by the sea, the long afternoons and the warm sand under their feet. The train was late again, so the passengers stood along the platform watching the empty rails. In the morning the fog lifted from the fields and the whole valley appeared, green and silent. Every window in the house was open, and the curtains moved as if someone had just walked past them. They talked until the candles burned down, and neither of them wanted to be the first to leave. Outside the snow kept falling, covering the roofs, the cars and the small garden behind the fence. The old clock in the hall struck midnight, and for a moment the whole street seemed to hold its breath. When the music stopped, the crowd stayed where it was, as though waiting for something more to happen.").Split(' ', StringSplitOptions.RemoveEmptyEntries);
    public override void _Ready() { base._Ready(); reg = MakeFont(400, "Georgia", "Times New Roman"); bold = MakeFont(700, "Georgia", "Times New Roman"); }
    static IEnumerable<string> Filler(int row, int n) { int N = Txt.Length, st = (((row * 53 + 11) % N) + N) % N; for (int i = 0; i < n; i++) yield return Txt[(st + i) % N]; }
    public override void _Draw()
    {
        if (Engine?.Lines == null) return;
        double now = Time.GetTicksMsec(); float W = Size.X, H = Size.Y; float dt = (float)Math.Min(60, now - (lastT == 0 ? now : lastT)); lastT = now;
        if (SongKey != song) { song = SongKey; cam = null; born.Clear(); }
        float Fb = MathF.Round(H * 0.072f), lh = Fb * 1.36f; int idx = Engine.Idx;
        var (all, upto, started, _) = Tick();
        for (int i = 0; i <= upto; i++) { string k = idx + "|" + i; if (!born.ContainsKey(k)) born[k] = wordAt = now; }
        DrawRect(new Rect2(0, 0, W, H), new Color("#e4e9ed"));
        float target = (started ? idx : Math.Max(0, idx - 1)) * 2 * lh; cam ??= target; cam += (target - cam.Value) * (1 - MathF.Exp(-dt / 160)); camLeft = MathF.Abs(target - cam.Value);
        DrawSetTransformMatrix(new Transform2D(-0.012f, Vector2.One, 0, new Vector2(0, H * 0.5f - cam.Value)));
        int r0 = (int)MathF.Floor((cam.Value - H * 0.62f) / lh), r1 = (int)MathF.Ceiling((cam.Value + H * 0.62f) / lh); float sp = Tw(reg, " ", Fb);
        for (int r = r0; r <= r1; r++)
        {
            float y = r * lh; int li = r % 2 == 0 ? r / 2 : -1;
            bool isLyric = li >= 0 && li <= idx && li < Engine.Lines.Count && (li < idx || started) && Engine.Lines[li].Text != "";
            float x = -((((r * 97) % 7) + 7) % 7) * Fb * 0.55f;
            void Fill(int n) { foreach (var w in Filler(r, n)) { if (x > W + 20) break; T(reg, w, Fb, new Vector2(x, y), new Color(0.157f, 0.2f, 0.25f, 0.78f)); x += Tw(reg, w, Fb) + sp; } }
            if (!isLyric) { Fill(40); continue; }
            Fill(2 + ((r * 7) % 4));
            var lw = li == idx && all != null ? all.Select(w => w.Text).ToList() : System.Text.RegularExpressions.Regex.Replace(Engine.Lines[li].Text, "<[^>]*>", "").Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
            bool rtl = lw.Any(Rtl); float x0 = x, all0 = lw.Sum(w => Tw(bold, w, Fb) + sp) - sp;
            for (int i = 0; i < lw.Count; i++)
            {
                float ww = Tw(bold, lw[i], Fb), X = rtl ? 2 * x0 + all0 - x - ww : x; bool sung = li < idx || i <= upto;
                if (sung)
                {
                    float kk = li < idx || !born.TryGetValue(li + "|" + i, out var t0) ? 1 : Math.Min(1, (float)((now - t0) / 170));
                    float hx = X - sp * 0.35f + (rtl ? (ww + sp * 0.7f) * (1 - kk) : 0), hy = y - Fb * 0.8f, hw = (ww + sp * 0.7f) * kk, hh = Fb * 1.02f;
                    if (hw > 8) DrawColoredPolygon(new[] { new Vector2(hx + 4, hy + 2), new Vector2(hx + hw, hy), new Vector2(hx + hw - 3, hy + hh), new Vector2(hx, hy + hh - 2) }, new Color(0.87f, 1f, 0.19f, li == idx ? 0.92f : 0.55f));
                }
                T(bold, lw[i], Fb, new Vector2(X, y), sung ? new Color(0.08f, 0.09f, 0.12f, 0.95f) : new Color(0.157f, 0.2f, 0.25f, 0.55f)); x += ww + sp;
            }
            Fill(30);
        }
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        // размытие по краям страницы
        DrawRect(new Rect2(0, 0, W, H * 0.22f), new Color(0.78f, 0.82f, 0.86f, 0.55f)); DrawRect(new Rect2(0, H * 0.82f, W, H * 0.18f), new Color(0.67f, 0.7f, 0.75f, 0.6f));
    }
}

// ---------- чат: каждая строка приходит пузырём мессенджера, слова загораются по мере пения ----------
public partial class ChatLayer : StyleBase
{
    Font font = null!, small = null!; string song = "";
    class Bub { public int I, Side; public double Born; public float? Y; public float H, Wd, Ty; public List<(string t, float x, int row, int i)> Words = new(); public int Rows; public bool Typing; }
    Dictionary<int, Bub> bubbles = new(); Bub? typing; double lastT;
    public override void _Ready() { base._Ready(); font = MakeFont(600, "Segoe UI Variable Text", "Segoe UI", "Arial"); small = MakeFont(500, "Segoe UI", "Arial"); }
    void Layout(Bub b, string text, float F, float maxW)
    {
        float sp = Tw(font, " ", F), rw = 0; int row = 0, i = 0; float wmax = 0;
        foreach (var w in text.Split(' ', StringSplitOptions.RemoveEmptyEntries)) { float ww = Tw(font, w, F); if (rw > 0 && rw + sp + ww > maxW) { row++; rw = 0; } float x = rw == 0 ? 0 : rw + sp; b.Words.Add((w, x, row, i++)); rw = x + ww; wmax = Math.Max(wmax, rw); }
        b.Rows = row + 1; b.Wd = wmax; if (Rtl(text)) b.Words = b.Words.Select(q => (q.t, wmax - q.x - Tw(font, q.t, F), q.row, q.i)).ToList();
    }
    public override void _Draw()
    {
        if (Engine?.Lines == null) return;
        double now = Time.GetTicksMsec(); float W = Size.X, H = Size.Y; float dt = (float)Math.Min(60, now - (lastT == 0 ? now : lastT)); lastT = now;
        if (SongKey != song) { song = SongKey; bubbles.Clear(); typing = null; }
        float F = MathF.Round(H * 0.037f), padX = F * 0.72f, padY = F * 0.5f, lh = F * 1.28f, rad = F * 1.05f, colW = Math.Min(W * 0.54f, H * 1.1f), CX = W * 0.5f, maxTW = colW * 0.72f, bottom = H * 0.77f, topLimit = H * 0.22f;
        float ease = 1 - MathF.Exp(-dt / 70); int idx = Engine.Idx; var (all, upto, started, _) = Tick();
        var items = new List<Bub>(); int first = Math.Max(0, idx - 5);
        for (int i = first; i <= idx && i < Engine.Lines.Count; i++)
        {
            if (i < 0 || (i == idx && !started)) continue; string text = System.Text.RegularExpressions.Regex.Replace(Engine.Lines[i].Text, "<[^>]*>", "").Trim(); if (text == "") continue;
            if (!bubbles.TryGetValue(i, out var b)) { b = new Bub { I = i, Side = i % 2, Born = now }; Layout(b, text, F, maxTW); bubbles[i] = b; }
            items.Add(b);
        }
        foreach (var k in bubbles.Keys.ToList()) if (k < first - 1 || k > idx) bubbles.Remove(k);
        bool isTyping = false; var L = Engine.Current;
        if (started && L != null && idx + 1 < Engine.Lines.Count) { var nx = Engine.Lines[idx + 1]; double endEst = all != null && all.Count > 0 ? all[^1].T0 + 0.9 : L.T + 2; isTyping = nx.T - L.T > 3.2 && Engine.LyrT > endEst && nx.T - Engine.LyrT > 0.35; }
        if (isTyping && typing == null) typing = new Bub { Side = (idx + 1) % 2, Born = now, Typing = true, Rows = 1, Wd = F * 2.6f };
        if (!isTyping) typing = null; if (typing != null) items.Add(typing);
        float yb = bottom;
        for (int n = items.Count - 1; n >= 0; n--) { var b = items[n]; b.H = b.Rows * lh + padY * 2; b.Ty = yb - b.H; yb = b.Ty - F * (n > 0 && items[n - 1].Side == b.Side ? 0.28f : 0.6f); b.Y ??= b.Ty + F * 0.6f; b.Y += (b.Ty - b.Y.Value) * ease; }
        float hy = H * 0.13f, hr = H * 0.034f; DrawCircle(new Vector2(CX, hy), hr * 1.08f, new Color(1, 1, 1, 0.25f), true, -1, true); Ui.Disc(this, Cover, new Vector2(CX, hy), hr, 0, 1);
        string who = (Artist != "" ? Artist : Title).Trim() + "  ›"; T(small, who, F * 0.55f, new Vector2(CX - Tw(small, who, F * 0.55f) / 2, hy + hr + F * 0.85f), new Color(0.92f, 0.92f, 0.95f, 0.85f));
        T(small, Title.Trim(), F * 0.45f, new Vector2(CX - Tw(small, Title.Trim(), F * 0.45f) / 2, hy + hr + F * 1.55f), new Color(0.78f, 0.78f, 0.82f, 0.55f));
        float[] rankA = { 1, 0.92f, 0.78f, 0.6f, 0.42f, 0.25f, 0.12f };
        for (int n = 0; n < items.Count; n++)
        {
            var b = items[n]; int rank = items.Count - 1 - n; float y = b.Y!.Value, bw = b.Wd + padX * 2;
            float fadeTop = Math.Clamp((y - topLimit) / (F * 2.5f), 0, 1); float al = fadeTop * rankA[Math.Min(6, rank)]; if (al < 0.01f) continue;
            double age = now - b.Born; float pop = Math.Min(1, (float)(age / 320)), sc = 0.55f + 0.45f * BackOut(pop); al *= Math.Min(1, (float)(age / 110));
            float x = b.Side == 0 ? CX - colW / 2 : CX + colW / 2 - bw; float ox = b.Side == 0 ? x : x + bw, oy = y + b.H;
            DrawSetTransformMatrix(new Transform2D(0, new Vector2(sc, sc), 0, new Vector2(ox, oy) - new Vector2(ox, oy) * sc));
            bool live = b.I == idx && !b.Typing;
            var fill = b.Side == 1 ? new Color(0.1f, 0.5f, 1f, 0.97f * al) : new Color(0.15f, 0.15f, 0.17f, 0.94f * al);
            Ui.Box(this, new Rect2(x, y, bw, b.H), fill, (int)MathF.Min(rad, b.H / 2), null, (int)(F * (live ? 0.8f + Beat * 0.5f : 0.4f)), live ? new Color(Neon, 0.55f * al) : new Color(0, 0, 0, 0.35f * al), 8);
            if (b.Typing) for (int d = 0; d < 3; d++) { float ph = (float)now * 0.006f - d * 0.9f, s = MathF.Max(0, MathF.Sin(ph)); DrawCircle(new Vector2(x + padX + F * 0.25f + d * F * 0.7f, y + b.H / 2 - s * F * 0.18f), F * 0.17f, new Color(0.9f, 0.9f, 0.93f, al * (0.45f + 0.55f * s))); }
            else foreach (var (t, wx, row, wi) in b.Words) { bool sung = !live || wi <= upto; T(font, t, F, new Vector2(x + padX + wx, y + padY + row * lh + F * 0.98f), new Color(0.96f, 0.96f, 0.97f, al * (sung ? 1 : 0.38f))); }
        }
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
}

// ---------- как в Spotify: все строки столбцом, текущая яркая и крупная, остальные приглушены, плавная прокрутка ----------
public partial class SpotifyLayer : LineStyle
{
    Font font = null!; string song = ""; float layFs, layW, left; bool lively; float[] pos = Array.Empty<float>(), vel = Array.Empty<float>(), act = Array.Empty<float>(); bool placed; double drawnAt;
    // still between the words: nothing is painted again
    protected override bool Changed() { bool n = NewState(); return n || lively || left > 0.05f || Time.GetTicksMsec() - drawnAt > 900; }
    class LL { public List<(string t, float x, int row, float w)> Words = new(); public int Rows; public float Y, H, Z = 1; public bool Rtl; }
    List<LL>? lay; object layOf;
    public override void _Ready() { base._Ready(); font = MakeFont(800, "Segoe UI Variable Display", "Segoe UI", "Arial"); }
    void Layout(float fs, float maxW)
    {
        lay = new(); float lh = fs * 1.20f, gap = fs * 0.66f, y = 0, sp = Tw(font, " ", fs);
        foreach (var line in Engine.Lines!)
        {
            var l = new LL { Y = y }; string text = System.Text.RegularExpressions.Regex.Replace(line.Text, "<[^>]*>", "").Trim(); if (text == "") text = "♪";
            float rw = 0; int row = 0; var parts = text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries); l.Rtl = Rtl(text); l.Z = Math.Min(1, maxW / Math.Max(1, parts.Max(w => Tw(font, w, fs))));
            foreach (var w in parts) { float ww = Tw(font, w, fs); if (rw > 0 && rw + sp + ww > maxW / l.Z) { row++; rw = 0; } float x = rw == 0 ? 0 : rw + sp; l.Words.Add((w, l.Rtl ? -x - ww : x, row, ww)); rw = x + ww; }
            l.Rows = row + 1; l.H = l.Rows * lh; y += l.H + gap; lay.Add(l);
        }
        layFs = fs; layW = maxW; layOf = Engine.Lines; if (pos.Length != lay.Count) { pos = new float[lay.Count]; vel = new float[lay.Count]; act = new float[lay.Count]; placed = false; }
    }
    public override void _Draw()
    {
        if (Engine?.Lines == null) return; int upto = Follow(); float W = Size.X, H = Size.Y, fs = MathF.Round(H * 0.070f), maxW = W * 0.60f, lh = fs * 1.20f; drawnAt = Now;
        if (SongKey != song) { song = SongKey; lay = null; placed = false; }
        if (lay == null || !ReferenceEquals(layOf, Engine.Lines) || MathF.Abs(layFs - fs) > 0.5f || MathF.Abs(layW - maxW) > 1) Layout(fs, maxW);
        int idx = Math.Clamp(Engine.Idx, 0, lay!.Count - 1); float target = lay[idx].Y + lay[idx].H * 0.5f - H * 0.40f, x0 = W * 0.17f; left = 0; lively = false; if (!placed) { Array.Fill(pos, target); Array.Clear(vel); placed = true; }
        var hot = Ui.Accent(Neon).Lerp(Colors.White, 0.55f);
        for (int i = 0; i < lay.Count; i++)
        {
            // every line hangs on its own spring, the further down, the later it follows
            float d = i - idx, far = Math.Clamp(d + 1, 0, 7), k = 120 / (1 + far * 0.42f), c = 2 * MathF.Sqrt(k) * 0.80f; if (MathF.Abs(target - pos[i]) > H * 1.5f) { pos[i] = target; vel[i] = 0; }
            for (int n = 0; n < 2; n++) { vel[i] += ((target - pos[i]) * k - vel[i] * c) * Dt / 2; pos[i] += vel[i] * Dt / 2; }
            bool cur = i == Engine.Idx && Cur != null; act[i] += ((cur ? 1 : 0) - act[i]) * (1 - MathF.Exp(-Dt * 9)); if (MathF.Abs(d) < 9) left = Math.Max(left, MathF.Abs(target - pos[i]) + MathF.Abs(vel[i]) * 0.02f + MathF.Abs((cur ? 1 : 0) - act[i]) * 3);
            var l = lay[i]; float y = l.Y - pos[i]; if (y + l.H < -fs || y > H + fs) continue;
            float a = d < 0 ? Math.Max(0.12f, 0.40f + d * 0.09f) : Math.Max(0.12f, 0.50f - d * 0.09f), edge = Math.Clamp((y + l.H * 0.5f - H * 0.05f) / (H * 0.12f), 0, 1) * Math.Clamp((H * 0.83f - (y + l.H)) / (H * 0.07f), 0, 1); if (act[i] < 0.02f && a * edge < 0.02f) continue;
            float z = 0.86f + 0.14f * act[i] - Math.Min(0.10f, Math.Max(0, MathF.Abs(d) - 1) * 0.02f); z *= l.Z; DrawSetTransform(new Vector2(l.Rtl ? x0 + maxW : x0, y + l.H * 0.5f), 0, new Vector2(z, z)); float top = -l.H * 0.5f + fs * 0.90f;
            for (int w = 0; w < l.Words.Count; w++)
            {
                var (t, wx, row, ww) = l.Words[w]; var p = new Vector2(wx, top + row * lh); float rest = Mathf.Lerp(a * edge, 0.42f, act[i]);
                if (!cur || w >= Cur!.Count) { TS(font, t, fs, p, new Color(1, 1, 1, rest), fs * 0.03f); continue; }
                float s = Since(w), len = (float)Math.Clamp(Cur[w].T1 - Cur[w].T0, 0.12, 4); bool sung = s >= 0 && w <= upto; if (!sung) { TS(font, t, fs, p, new Color(1, 1, 1, rest), fs * 0.03f); continue; }
                float fill = s / len, up = -fs * 0.045f * Ui.Ease(s / 0.35f), held = len > 0.5f ? Math.Min(1, (len - 0.45f) / 0.45f) * Math.Min(1, s / 0.25f) * Math.Clamp((len + 0.5f - s) / 0.5f, 0, 1) : 0; if (fill < 1.25f || held > 0) lively = true; else lively |= s < 0.4f;
                if (fill >= 1.25f && held <= 0) { TS(font, t, fs, p + new Vector2(0, up), Colors.White, fs * 0.04f); continue; }
                if (Joined(t)) { TS(font, t, fs, p + new Vector2(0, up), new Color(1, 1, 1, rest + (1 - rest) * Math.Clamp(fill * 1.6f, 0, 1)).Lerp(new Color(hot, 1), held * 0.35f), fs * 0.04f); continue; }
                // light runs through the letters; a long note glows and its letters swell one after another
                float x = 0; for (int n = 0; n < t.Length; n++)
                {
                    int len2 = char.IsHighSurrogate(t[n]) && n + 1 < t.Length ? 2 : 1; string ch = t.Substring(n, len2); float next = Tw(font, t[..(n + len2)], fs), lit = Math.Clamp(fill * (t.Length + 2.2f) / 2.2f - n / 2.2f, 0, 1), swell = held * MathF.Exp(-MathF.Pow((fill * t.Length - n) / 1.6f, 2)); var q = p + new Vector2(x, up * lit - swell * fs * 0.05f);
                    if (held * lit > 0.03f) for (int r = 5; r >= 1; r--) DrawStringOutline(font, q, ch, HorizontalAlignment.Left, -1, (int)fs, (int)(fs * 0.13f * r), Ui.A(hot, 0.15f / r * held * lit));
                    T(font, ch, fs, q + new Vector2(0, fs * 0.035f), new Color(0, 0, 0, 0.40f * (rest + (1 - rest) * lit))); T(font, ch, fs, q, new Color(1, 1, 1, rest + (1 - rest) * lit).Lerp(new Color(hot, 1), swell * 0.35f)); x = next; n += len2 - 1;
                }
            }
        }
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
}