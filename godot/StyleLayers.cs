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
            foreach (int i in row) { bool sung = i <= upto; TS(f, all[i].Text, fs, new Vector2(x, ry), new Color(col, sung ? 1f : 0.42f), fs * 0.06f); x += Tw(f, all[i].Text, fs) + sp; }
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

// ---------- стопка слов: поёмое слово большое в центре, прежние уменьшаются и уплывают вверх ----------
public partial class StackLayer : StyleBase
{
    Font font = null!;
    class SW { public string Text = ""; public string[] Letters = Array.Empty<string>(); public float Big; public int Line; public double Born; public float? X, Y; public float S, A, Side, Rot; public float[]? Wid; public float Tot; }
    List<SW> stack = new(); string song = ""; HashSet<string> seen = new(); double lastT, lastWordAt; readonly Random rnd = new();
    static readonly float[][] Slots = { new[] { 0f, 1, 1, 0 }, new[] { -0.78f, 0.48f, 0.82f, 1 }, new[] { -1.22f, 0.34f, 0.5f, -1 }, new[] { -1.55f, 0.26f, 0.25f, 1 }, new[] { -1.8f, 0.2f, 0, -1 } };
    public override void _Ready() { base._Ready(); font = MakeFont(800, "Segoe UI Variable Display", "Segoe UI", "Arial"); }
    void Push(string text, double now, int line)
    {
        string clean = text.TrimEnd('.', ',', ';', ':'); var letters = System.Globalization.StringInfo.GetTextElementEnumerator(clean); var l = new List<string>(); while (letters.MoveNext()) l.Add((string)letters.Current);
        bool loud = text.EndsWith('!') || text.EndsWith('?') || (clean.Length > 1 && clean == clean.ToUpperInvariant() && clean.Any(char.IsLetter));
        float big = Math.Max(0.72f, Math.Min(1.12f, 0.6f + l.Count * 0.07f)) * (loud ? 1.15f : 1);
        stack.Insert(0, new SW { Text = clean, Letters = l.ToArray(), Big = big, Line = line, Born = now, Side = (rnd.NextDouble() < 0.5 ? -1 : 1) * (0.25f + (float)rnd.NextDouble() * 0.35f), Rot = ((float)rnd.NextDouble() - 0.5f) * 0.09f });
        if (stack.Count > Slots.Length) stack.RemoveRange(Slots.Length, stack.Count - Slots.Length); lastWordAt = now;
    }
    public override void _Draw()
    {
        double now = Time.GetTicksMsec(); float W = Size.X, H = Size.Y, S = MathF.Round(H * 0.105f), AX = W * 0.5f, AY = H * 0.56f; float dt = (float)Math.Min(60, now - (lastT == 0 ? now : lastT)); lastT = now;
        if (SongKey != song) { stack.Clear(); seen.Clear(); song = SongKey; }
        if (Engine?.Lines == null) { DrawTitle(S, AX, AY); return; }
        var (all, upto, _, _) = Tick();
        if (all != null) for (int i = 0; i <= upto; i++) { string k = SongKey + "|" + Engine.Idx + "|" + i; if (!seen.Add(k)) continue; if (upto - i < 3) Push(all[i].Text.Trim(), now, Engine.Idx); }
        if (seen.Count > 600) seen.Clear();
        if (stack.Count == 0) return;
        float quiet = Math.Clamp((float)(now - lastWordAt - 4000) / 1500, 0, 1), ease = 1 - MathF.Exp(-dt / 45);
        var tint = new Color(1 - (1 - Neon.R) * 0.35f, 1 - (1 - Neon.G) * 0.35f, 1 - (1 - Neon.B) * 0.35f); int curLine = stack[0].Line;
        for (int rk = stack.Count - 1; rk >= 0; rk--)
        {
            var w = stack[rk]; var slot = Slots[rk]; bool old = w.Line != curLine;
            float tx = AX + slot[3] * w.Side * S * 1.1f, ty = AY + slot[0] * S - (old ? S * 0.55f : 0), ts = slot[1] * (rk == 0 ? w.Big : 1), ta = slot[2] * (1 - quiet) * (old ? 0.3f : 1);
            if (w.X == null) { w.X = tx; w.Y = ty; w.S = ts; }
            w.X += (tx - w.X.Value) * ease; w.Y += (ty - w.Y!.Value) * ease; w.S += (ts - w.S) * ease; w.A += (ta - w.A) * (rk == 0 ? 1 : ease);
            if (w.A < 0.01f) continue;
            float sc = w.S * (rk == 0 ? 1 + Beat * 0.04f : 1);
            if (w.Wid == null) { w.Wid = new float[w.Letters.Length]; float acc = 0; for (int i = 0; i < w.Letters.Length; i++) { w.Wid[i] = acc; acc += Tw(font, w.Letters[i], S); } w.Tot = acc; }
            DrawSetTransformMatrix(new Transform2D(rk == 0 ? w.Rot * 0.4f : w.Rot, new Vector2(sc, sc), 0, new Vector2(w.X.Value, w.Y.Value)));
            double age = now - w.Born; int n = w.Letters.Length; float stagger = Math.Min(22, 150f / Math.Max(1, n)), dur = 170;
            for (int i = 0; i < n; i++)
            {
                float k = rk == 0 ? Math.Clamp((float)(age - i * stagger) / dur, 0, 1) : 1; if (k <= 0) continue; float e = 1 - MathF.Pow(1 - k, 3);
                var p = new Vector2(w.Wid[i] - w.Tot / 2, (1 - e) * S * 0.5f);
                var col = rk == 0 ? tint : new Color(0.93f, 0.93f, 0.96f);
                if (e < 1) T(font, w.Letters[i], S, p + new Vector2(0, S * 0.2f * (1 - e)), new Color(col, w.A * 0.18f * (1 - e)));
                TS(font, w.Letters[i], S, p, new Color(col, w.A * e), S * (rk == 0 ? 0.07f : 0.03f));
            }
        }
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        Sub(font, all, upto, new Color(0.96f, 0.94f, 0.9f), H * PosterLayer.SubY);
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
            for (int i = 0; i < lw.Count; i++)
            {
                float ww = Tw(bold, lw[i], Fb); bool sung = li < idx || i <= upto;
                if (sung)
                {
                    float kk = li < idx || !born.TryGetValue(li + "|" + i, out var t0) ? 1 : Math.Min(1, (float)((now - t0) / 170));
                    float hx = x - sp * 0.35f, hy = y - Fb * 0.8f, hw = (ww + sp * 0.7f) * kk, hh = Fb * 1.02f;
                    if (hw > 8) DrawColoredPolygon(new[] { new Vector2(hx + 4, hy + 2), new Vector2(hx + hw, hy), new Vector2(hx + hw - 3, hy + hh), new Vector2(hx, hy + hh - 2) }, new Color(0.87f, 1f, 0.19f, li == idx ? 0.92f : 0.55f));
                }
                T(bold, lw[i], Fb, new Vector2(x, y), sung ? new Color(0.08f, 0.09f, 0.12f, 0.95f) : new Color(0.157f, 0.2f, 0.25f, 0.55f)); x += ww + sp;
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
        b.Rows = row + 1; b.Wd = wmax;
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
public partial class SpotifyLayer : StyleBase
{
    Font font = null!; string song = ""; float? scroll; double lastT; float layFs, layW, left;
    protected override bool Changed() => NewState() || left > 0.05f;
    class LL { public List<(string t, float x, int row)> Words = new(); public int Rows; public float Y, H; }
    List<LL>? lay;
    public override void _Ready() { base._Ready(); font = MakeFont(800, "Segoe UI Variable Display", "Segoe UI", "Arial"); }
    void Layout(float fs, float maxW)
    {
        lay = new(); float lh = fs * 1.22f, gap = fs * 0.62f, y = 0, sp = Tw(font, " ", fs);
        foreach (var line in Engine.Lines!)
        {
            var l = new LL { Y = y }; string text = System.Text.RegularExpressions.Regex.Replace(line.Text, "<[^>]*>", "").Trim(); if (text == "") text = "♪";
            float rw = 0; int row = 0;
            foreach (var w in text.Split(' ', StringSplitOptions.RemoveEmptyEntries)) { float ww = Tw(font, w, fs); if (rw > 0 && rw + sp + ww > maxW) { row++; rw = 0; } float x = rw == 0 ? 0 : rw + sp; l.Words.Add((w, x, row)); rw = x + ww; }
            l.Rows = row + 1; l.H = l.Rows * lh + 0; y += l.H + gap; lay.Add(l);
        }
        layFs = fs; layW = maxW;
    }
    public override void _Draw()
    {
        if (Engine?.Lines == null) return;
        double now = Time.GetTicksMsec(); float W = Size.X, H = Size.Y; float dt = (float)Math.Min(60, now - (lastT == 0 ? now : lastT)); lastT = now;
        float fs = MathF.Round(H * 0.062f), maxW = W * 0.5f, lh = fs * 1.22f;
        if (SongKey != song) { song = SongKey; lay = null; scroll = null; }
        if (lay == null || lay.Count != Engine.Lines.Count || MathF.Abs(layFs - fs) > 0.5f || MathF.Abs(layW - maxW) > 1) Layout(fs, maxW);
        var (all, upto, started, _) = Tick(); int idx = Math.Max(0, Engine.Idx); if (idx >= lay!.Count) return;
        float target = lay[idx].Y - H * 0.38f; scroll ??= target; scroll += (target - scroll.Value) * (1 - MathF.Exp(-dt / 220)); left = MathF.Abs(target - scroll.Value);
        float x0 = W * 0.27f;
        for (int i = 0; i < lay.Count; i++)
        {
            var l = lay[i]; float y = l.Y - scroll.Value;
            if (y + l.H < -fs || y > H + fs) continue;
            bool cur = i == Engine.Idx && started; float d = i - Engine.Idx;
            float a = cur ? 1f : d < 0 ? Math.Max(0.16f, 0.42f + d * 0.07f) : Math.Max(0.14f, 0.48f - d * 0.08f);
            float edge = Math.Clamp((y - H * 0.17f) / (H * 0.1f), 0, 1) * Math.Clamp((H * 0.82f - (y + l.H)) / (H * 0.08f), 0, 1); a *= edge; if (a < 0.02f) continue;
            float sc = cur ? 1f : 0.9f;
            DrawSetTransformMatrix(new Transform2D(0, new Vector2(sc, sc), 0, new Vector2(x0, y)));
            for (int k = 0; k < l.Words.Count; k++)
            {
                var (t, wx, row) = l.Words[k]; float alpha = a;
                if (cur && all != null) alpha = k <= upto ? 1f : 0.45f;
                TS(font, t, fs, new Vector2(wx, row * lh + fs * 0.9f), new Color(1, 1, 1, alpha), fs * 0.04f);
            }
        }
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
}





