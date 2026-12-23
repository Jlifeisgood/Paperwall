using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// ---------- clip: a lyric video made on the fly. Every line is set as its own sheet of type, a camera flies from sheet to sheet and lands on the first sung word ----------
// The view is kept as similarities of the screen (turn + scale + shift). A sheet stores where it is on the screen now, a move carries all the sheets at once,
// so the camera can also dive into the hole of a letter: after the landing the new sheet simply has normal numbers again.
public partial class ClipLayer : LineStyle
{
    public struct Sim
    {
        public Vector2 A, B; public Sim(Vector2 a, Vector2 b) { A = a; B = b; }
        public static readonly Sim One = new(new Vector2(1, 0), Vector2.Zero);
        static Vector2 Mul(Vector2 x, Vector2 y) => new(x.X * y.X - x.Y * y.Y, x.X * y.Y + x.Y * y.X);
        public Vector2 On(Vector2 z) => Mul(A, z) + B; public float Scale => A.Length(); public float Turn => A.Angle();
        public static Sim operator *(Sim f, Sim g) => new(Mul(f.A, g.A), Mul(f.A, g.B) + f.B);
        public Sim Inv() { var c = new Vector2(A.X, -A.Y) / A.LengthSquared(); return new Sim(c, -Mul(c, B)); }
        public static Sim About(Vector2 p, float scale, float turn) { var a = Vector2.FromAngle(turn) * scale; return new Sim(a, p - Mul(a, p)); }
        // the same movement done only to the part s: turning and scaling keep one still point, a shift goes along a line
        public Sim Part(float s)
        {
            var d = A - new Vector2(1, 0); if (d.LengthSquared() < 1e-6f) return new Sim(One.A, B * s);
            var a = Vector2.FromAngle(Turn * s) * MathF.Pow(Scale, s); var n = a - new Vector2(1, 0); return new Sim(a, Mul(B, Mul(n, new Vector2(d.X, -d.Y) / d.LengthSquared())));
        }
        public Transform2D T => new(A, new Vector2(-A.Y, A.X), B);
    }
    class Item { public string Text = ""; public Font F = null!; public float Fs, Rot, Width; public Vector2 Pos; public int W, Enter; public bool Key, Tape, Small, Other; }
    class World { public Color Bg, Ink, Hot, Shade; public float Pat; public bool Flat; }
    partial class Sheet : Node2D
    {
        public ClipLayer O = null!; public List<Item> Items = new(); public Rect2 Box; public Sim S = Sim.One; public int Line, Kind, Active, Seed; public World C = null!; public double Left = -1, At; public float Radius, Alpha = 1; public bool Still, Quick; public List<Rect2> Stops; public List<float> Rots; public Control Card;
        public override void _Draw() => O.Paint(this);
    }

    public static bool Busy;   // the camera is flying: worth 60 frames per second
    public static float Aside; public static bool DarkInk;   // the clock is on the screen: make room for it
    public static bool Check;  // demo: say when a sung word leaves the screen
    const int Lockup = 0, Giant = 1, Track = 2, Stairs = 3, Tower = 4, Echo = 5, Ring = 6, Picture = 7, TitleCard = 8, TitleLine = -9, Column = 10, Slant = 11, Crescendo = 12, Wave = 13, Rays = 14, Cross = 15, Plates = 16, Mirror = 17, Corner = 18, Halves = 19;
    public static int Only = -1;   // demo: show just this layout
    readonly List<int> recent = new();
    static readonly char[] High = "ЙЁЎÁÉÍÓÚÄÖÜÑÂÊÎÔÛĞİÀÈÇ".ToCharArray();
    const string Holes = "OОQ0ӨDРP";
    static readonly StringName nTilt = "tilt", nCentre = "centre", nUnit = "unit", nWipe = "wipe", nT = "t", nBass = "bass", nBeat = "beat", nFlash = "flash";
    Font heavy = null!, serif = null!, plain = null!; float cap = 0.79f; Font impact = null!, black = null!; ColorRect back = null!; ShaderMaterial mBack = null!, mText = null!; Control hud = null!;
    readonly List<Sheet> sheets = new(); Sheet cur; string song = ""; Vector2 sized; World world = null!; bool[] chorus = Array.Empty<bool>(); object chorusOf; int lastWay = -1; float wipe = 1, flash, shake; Vector3 tilt, tiltTo; Color hueOf; string hudKey = ""; double said, worldAt; bool dive; Sim live = Sim.One;
    Sim move = Sim.One; double moveAt; float moveDur = 1, moveS = 1; bool moving, softMove;

    public override void _Ready()
    {
        base._Ready();
        impact = Sharp(400, "Impact"); black = Sharp(900, "Segoe UI Black", "Arial Black", "Segoe UI"); heavy = impact; serif = Sharp(700, "Georgia", "Times New Roman"); ((SystemFont)serif).FontItalic = true; plain = Ui.F(600, "Bahnschrift", "Segoe UI Semibold", "Segoe UI");
        mBack = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/clip_bg.gdshader") }; back = new ColorRect { Material = mBack, MouseFilter = MouseFilterEnum.Ignore }; AddChild(back); back.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        mText = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/clip_text.gdshader") };
        hud = new Control { MouseFilter = MouseFilterEnum.Ignore, ZIndex = 1 }; AddChild(hud); hud.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); hud.Draw += DrawHud;
    }
    // outlines instead of pictures of letters: sharp at any size from one small texture
    static SystemFont Sharp(int w, params string[] n) => new() { FontNames = n, FontWeight = w, MultichannelSignedDistanceField = true, MsdfSize = 72, MsdfPixelRange = 12, Fallbacks = new Godot.Collections.Array<Font> { new SystemFont { FontNames = new[] { "Segoe UI Emoji" } } } };
    static int Hash(string s) { uint h = 2166136261; foreach (var c in s) h = (h ^ c) * 16777619; return (int)(h >> 3); }
    static float Smooth(float k) { k = Math.Clamp(k, 0, 1); return k < 0.5f ? 8 * k * k * k * k : 1 - MathF.Pow(-2 * k + 2, 4) / 2; }
    float U(Font f, string t) => Tw(f, t, 100) / 100;   // width at size 1
    float CapOf(Font f) => f == impact ? 0.79f : 0.70f;

    // ---- colours ----
    static float Lin(float c) => c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
    static float Lum(Color c) => 0.2126f * Lin(c.R) + 0.7152f * Lin(c.G) + 0.0722f * Lin(c.B);
    World Make(int k, int seed)
    {
        float h = Neon.H, s = Mono ? 0 : Math.Clamp(Neon.S * 1.3f, 0.62f, 0.9f); var paper = new Color(0.965f, 0.95f, 0.915f); var ink = new Color(0.035f, 0.035f, 0.045f);
        var vivid = Color.FromHsv(h, s, 0.96f); bool darkInk = Lum(vivid) > 0.27f; float top = darkInk ? 0.40f : 0.125f; for (int i = 0; i < 40 && Lum(vivid) > top; i++) vivid = Color.FromHsv(h, s, vivid.V * 0.96f);
        var bright = Mono ? paper : Color.FromHsv(h, s * 0.80f, 1f); for (int i = 0; i < 30 && Lum(bright) < 0.32f; i++) bright = bright.Lerp(Colors.White, 0.08f);
        float pat = 1 + seed % 4;
        if (k == 1) return new World { Bg = vivid, Ink = darkInk ? ink : paper, Hot = darkInk ? ink : paper, Shade = darkInk ? paper : ink, Pat = pat, Flat = true };
        if (k == 2) return new World { Bg = new Color(0.030f, 0.030f, 0.038f), Ink = bright, Hot = paper, Shade = Color.FromHsv(h, s, 0.34f), Pat = pat, Flat = true };
        return new World { Bg = new Color(0.01f, 0.01f, 0.02f, 0.46f), Ink = paper, Hot = bright, Shade = Color.FromHsv(h, s, 0.30f), Pat = 0 };
    }
    void SetWorld(World w, Vector2 from, int seed, bool jump)
    {
        if (ReferenceEquals(w, world)) return; var old = world ?? w; world = w; worldAt = Now;
        mBack.SetShaderParameter("col_a", old.Bg); mBack.SetShaderParameter("col_b", w.Bg); mBack.SetShaderParameter("pat", new Vector2(old.Pat, w.Pat)); mBack.SetShaderParameter("from", from / Size); mBack.SetShaderParameter("kind", (float)(seed % 4)); wipe = jump ? 1 : 0; mBack.SetShaderParameter(nWipe, wipe); hudKey = "";
    }

    // ---- parts of the song: a run of lines that comes back later is the chorus ----
    static string Plain(string s) => new string(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
    void FindChorus()
    {
        var L = Engine.Lines!; chorusOf = L; chorus = new bool[L.Count]; var key = L.Select(l => Plain(l.Text)).ToArray(); var where = new Dictionary<string, List<int>>();
        for (int i = 0; i < key.Length; i++) if (key[i] != "") { if (!where.TryGetValue(key[i], out var w)) where[key[i]] = w = new(); w.Add(i); }
        for (int i = 0; i < key.Length; i++)
        {
            if (key[i] == "" || where[key[i]].Count < 2) continue;
            bool pair = (i + 1 < key.Length && key[i + 1] != "" && where[key[i]].Any(j => j != i && j + 1 < key.Length && key[j + 1] == key[i + 1])) || (i > 0 && key[i - 1] != "" && where[key[i]].Any(j => j != i && j > 0 && key[j - 1] == key[i - 1]));
            chorus[i] = pair || where[key[i]].Count > 2;
        }
        int all = key.Count(k => k != ""), on = chorus.Count(c => c); if (on <= all * 0.7) return;
        int most = where.Max(w => w.Value.Count); if (most >= 3) for (int i = 0; i < key.Length; i++) chorus[i] = chorus[i] && where[key[i]].Count >= most;   // nearly everything repeats: keep only the hook
        if (chorus.Count(c => c) > all * 0.7) for (int i = 0; i < chorus.Length; i++) chorus[i] = chorus[i] && i / 8 % 2 == 1;
    }
    World WorldOf(int line, int seed)
    {
        if (line < 0 || line >= chorus.Length || !chorus[line]) return world is { Flat: false } || world != null && Now - worldAt < 2500 && line >= 0 ? world : Make(0, seed);
        int n = 0; for (int i = line - 1; i >= 0 && (chorus[i] || Engine.Lines![i].Text == ""); i--) if (chorus[i]) n++;
        int k = n / 2 % 2 == 0 ? 1 : 2; if (world is { Flat: true } && (n % 2 == 1 || Now - worldAt < 6000)) return world; return Make(k, seed);
    }

    // ---- setting a line ----
    static readonly HashSet<string> Weak = new("а и в во на не но он я ты мы вы с со к ко у о об от до за из по то же бы ли как что это the a an and of to in on at is it i you we he she my me be or so for with that this va bu ham bir men sen u".Split(' '));
    static string Clean(string w) { var t = w.Trim("\"«»()[]“”„.,;:…-—–".ToCharArray()); return (t == "" ? w : t).ToUpperInvariant(); }
    int KeyWord(string[] w, List<LWord> timed)
    {
        int best = 0; float top = -1; for (int i = 0; i < w.Length; i++)
        {
            float v = Math.Min(w[i].Length, 9) * 0.12f + (Weak.Contains(w[i].ToLowerInvariant()) ? -0.8f : 0) + (float)i / w.Length * 0.15f; if (timed != null && i < timed.Count) v += (float)Math.Clamp(timed[i].T1 - timed[i].T0, 0, 1.6) * 0.9f; if (v > top) { top = v; best = i; }
        }
        return best;
    }
    Item Word(string t, Font f, float fs, float x, float y, int w, bool key = false, bool small = false) => new() { Text = t, F = f, Fs = fs, Pos = new Vector2(x, y), W = w, Key = key, Small = small, Width = U(f, t) * fs };
    // rows of the same width: the way to cut the words into rows is chosen by the shape of the whole block
    List<Item> Block(string[] w, int first, int key, float width, float aspect, out Vector2 size)
    {
        bool rtl = w.Any(Rtl); int n = w.Length; float gap = 0.055f, sp = U(heavy, " ") * 0.85f; var u = w.Select(x => U(heavy, x)).ToArray(); long best = 0; float top = 1e9f;
        for (long m = 0; m < 1L << Math.Min(n - 1, 13); m++)
        {
            float h = 0, big = 0, small = 1e9f, bad = 0; int a = 0, rows = 0;
            for (int i = 0; i < n; i++) if (i == n - 1 || (m >> i & 1) != 0) { float rw = sp * (i - a); for (int j = a; j <= i; j++) rw += u[j]; float fs = Math.Min(1 / rw, 0.62f); if (1 / rw > 0.62f) bad += 0.5f; h += fs * (cap + gap); big = Math.Max(big, fs); small = Math.Min(small, fs); if (a == i && i == key) bad -= 0.35f; a = i + 1; rows++; }
            bad += MathF.Abs(MathF.Log(1 / h / aspect)) * 1.6f + Math.Max(0, big / small - 3.4f) * 0.4f - Math.Min(big / small, 2.4f) * 0.12f + Math.Max(0, rows - 4) * 0.35f; if (bad < top) { top = bad; best = m; }
        }
        var res = new List<Item>(); float y = 0; int s = 0;
        for (int i = 0; i < n; i++) if (i == n - 1 || (best >> i & 1) != 0)
        {
            float rw = sp * (i - s); for (int j = s; j <= i; j++) rw += u[j]; float fs = Math.Min(1 / rw, 0.62f) * width, x = 0; if (s > 0 && Enumerable.Range(s, i - s + 1).Any(j => w[j].IndexOfAny(High) >= 0)) y += fs * 0.12f; if (s > 0 && rtl) y += fs * 0.24f; y += fs * cap;
            for (int j = s; j <= i; j++) { res.Add(Word(w[j], heavy, fs, rtl ? rw * fs - x - u[j] * fs : x, y, first + j, j == key)); x += (u[j] + sp) * fs; }
            y += gap * width * 0.62f; s = i + 1;
        }
        size = new Vector2(width, y - gap * width * 0.62f); return res;
    }
    // words crossing at a common letter; null when these words do not cross
    static List<(int w, char ch, int x, int y)> Crossword(string[] w)
    {
        var cells = new Dictionary<(int, int), char>(); var res = new List<(int, char, int, int)>(); int px = 0, py = 0;
        for (int i = 0; i < w.Length; i++)
        {
            bool down = i % 2 == 1; int dx = down ? 0 : 1, dy = 1 - dx; (int x, int y)? at = i == 0 ? (0, 0) : null;
            if (i > 0) for (int a = w[i - 1].Length - 1; a >= 0 && at == null; a--) for (int k = 0; k < w[i].Length && at == null; k++)
            {
                if (w[i][k] != w[i - 1][a]) continue; int cx = px + (down ? a : 0), cy = py + (down ? 0 : a), x = cx - dx * k, y = cy - dy * k; bool ok = !cells.ContainsKey((x - dx, y - dy)) && !cells.ContainsKey((x + dx * w[i].Length, y + dy * w[i].Length));
                for (int q = 0; q < w[i].Length && ok; q++) { int ux = x + dx * q, uy = y + dy * q; if (q == k) continue; ok = !cells.ContainsKey((ux, uy)) && !cells.ContainsKey((ux + dy, uy + dx)) && !cells.ContainsKey((ux - dy, uy - dx)); }
                if (ok) at = (x, y);
            }
            if (at == null) return null; (px, py) = at.Value; for (int q = 0; q < w[i].Length; q++) { int ux = px + dx * q, uy = py + dy * q; cells[(ux, uy)] = w[i][q]; res.Add((i, w[i][q], ux, uy)); }
        }
        return res;
    }
    Sheet Set(int line)
    {
        var L = Engine.Lines![line]; var raw = L.Text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries); var w = raw.Select(Clean).ToArray(); int n = w.Length, seed = Hash(Plain(L.Text)); string all = string.Join(" ", w);
        heavy = all.All(c => c < 0x250 || c is >= 'А' and <= 'я' or 'Ё' or 'ё' || !char.IsLetter(c)) && !all.Contains('ʻ') ? impact : black; cap = CapOf(heavy);
        bool rtl = w.Any(Rtl), joined = w.Any(Joined); int key = KeyWord(w, L.Words), longest = w.Max(x => x.Length); double next = line + 1 < Engine.Lines.Count ? Engine.Lines[line + 1].T : L.T + 5; float pace = (float)((next - L.T) / Math.Max(1, n)); int chars = all.Length;
        var sh = new Sheet { O = this, Line = line, Seed = seed, Active = -1, Quick = pace < 0.24f };
        var can = new List<int>(); bool loud = line < chorus.Length && chorus[line];
        if (n <= 3 && chars <= 20) { can.Add(Echo); can.Add(Lockup); if (n >= 2) can.Add(Stairs); }
        else { can.Add(Lockup); if (n <= 11) can.Add(Picture); if (n <= 5 && chars <= 32) can.Add(Stairs); if (n <= 9 && w[key].Length >= 3) { can.Add(Giant); if ((key == 0 || key == n - 1) && longest <= 12) can.Add(Tower); } if (n is >= 4 and <= 9 && pace > 0.30f) can.Add(Track); if (n >= 4 && chars is >= 16 and <= 46 && pace > 0.22f && !joined) can.Add(Ring); if (loud) can.Add(Lockup); }
        if (n is >= 2 and <= 5 && longest <= 12) can.Add(Column); if (n is >= 3 and <= 9) can.Add(Slant); if (n is >= 3 and <= 5 && longest <= 12) can.Add(Crescendo); if (n is >= 3 and <= 9 && chars <= 44) can.Add(Plates); if (n is >= 2 and <= 6 && chars <= 30) can.Add(Mirror);
        List<(int w, char ch, int x, int y)> cross = null;
        if (!rtl && !joined)
        {
            if (n >= 2 && chars is >= 9 and <= 40) can.Add(Wave); if (n is >= 3 and <= 6 && longest <= 11) can.Add(Rays); if (n is >= 3 and <= 8 && pace > 0.36f && longest <= 12) can.Add(Corner); if (n is >= 4 and <= 10) can.Add(Halves);
            if (n is >= 2 and <= 5 && longest <= 9 && w.All(x => x.All(char.IsLetter)) && (cross = Crossword(w)) != null) { can.Add(Cross); can.Add(Cross); }   // rare, so it goes first when it is possible
        }
        if (Cover == null) can.Remove(Picture); if (Only >= 0 && can.Contains(Only)) can = new() { Only }; for (int q = recent.Count - 1; q >= 0; q--) if (can.Any(k => k != recent[q])) can.RemoveAll(k => k == recent[q]);
        int kind = can[seed % can.Count]; recent.Add(kind); if (recent.Count > 6) recent.RemoveAt(0); sh.Kind = kind; var it = sh.Items; float Above(string x) => x.IndexOfAny(High) >= 0 ? 0.14f : 0;
        switch (kind)
        {
            case Giant:
            {
                float fs = Math.Min(1000 / U(heavy, w[key]), 520), kw = U(heavy, w[key]) * fs, sm = Math.Clamp(fs * 0.24f, 66, 120), hs = fs * cap;
                void Row(int a, int b, float y, bool right) { if (a > b) return; float ww = 0, sp = U(serif, " ") * sm; for (int i = a; i <= b; i++) ww += U(serif, raw[i]) * sm + sp; float k = Math.Min(1, 1000 / ww), x = right ? kw - ww * k : 0; if (kw < ww * k) x = (kw - ww * k) / 2; float x1 = x; for (int i = a; i <= b; i++) { it.Add(Word(raw[i], serif, sm * k, rtl ? 2 * x1 + ww * k - x - U(serif, raw[i]) * sm * k : x, y, i, false, true)); x += (U(serif, raw[i]) * sm + sp) * k; } }
                Row(0, key - 1, -hs - sm * 0.42f, false); it.Add(Word(w[key], heavy, fs, 0, 0, key, true)); Row(key + 1, n - 1, sm * 0.98f, true); break;
            }
            case Track:
            {   // words follow each other to the right and down, the camera goes along
                float x = 0, y = 0, fs = 300, sp = U(heavy, " ") * fs; sh.Stops = new();
                for (int i = 0; i < n; i++)
                {
                    float f = Weak.Contains(w[i].ToLowerInvariant()) ? fs * 0.62f : i == key ? fs * 1.25f : fs, ww = U(heavy, w[i]) * f; if (i > 0 && (seed >> i & 3) == 0) { x -= sp + ww * 0.4f; y += f * cap + 46; } it.Add(Word(w[i], heavy, f, rtl ? -x - ww : x, y, i, i == key)); sh.Stops.Add(new Rect2(rtl ? -x - ww : x, y - f * cap, ww, f * cap)); x += ww + sp;
                }
                break;
            }
            case Stairs:
            {
                float x = 0, y = 0; for (int i = 0; i < n; i++) { float fs = i == key ? 250 : 190, ww = U(heavy, w[i]) * fs; y += fs * cap; it.Add(Word(w[i], heavy, fs, rtl ? -x - ww : x, y, i, i == key)); x += Math.Min(ww * 0.62f, 340); y += 26; } break;
            }
            case Tower:
            {   // the main word stands on its end, the others are set beside it
                var rest = Enumerable.Range(0, n).Where(i => i != key).ToArray(); var b = Block(rest.Select(i => w[i]).ToArray(), 0, -1, 760, 1.15f, out var sz); foreach (var i in b) i.W = rest[i.W];
                float fs = Math.Min(sz.Y / U(heavy, w[key]), 330), len = U(heavy, w[key]) * fs, th = fs * cap; float k = Math.Min(1, sz.Y / len); bool left = key < n / 2.0;
                foreach (var i in b) i.Pos.X += left ? th + 44 : 0; it.AddRange(b); var kw = Word(w[key], heavy, fs * k, 0, 0, key, true); kw.Rot = left ? -MathF.PI / 2 : MathF.PI / 2; kw.Pos = left ? new Vector2(th * k, sz.Y) : new Vector2(760 + 44, 0); it.Add(kw); break;
            }
            case Echo:
            {
                float fs = 260, x = 0, sp = U(heavy, " ") * fs; for (int i = 0; i < n; i++) { it.Add(Word(w[i], heavy, fs, x, 0, i, i == key)); x += U(heavy, w[i]) * fs + sp; } sh.Radius = x - sp; if (rtl) foreach (var i in it) i.Pos.X = sh.Radius - i.Pos.X - i.Width; break;
            }
            case Ring:
            {
                float fs = 150, sp = U(heavy, " ") * 1.5f * fs, total = 0; for (int i = 0; i < n; i++) total += U(heavy, w[i]) * fs * 1.03f + sp; float r = sh.Radius = Math.Max(430, (total + fs * 1.6f) / Mathf.Tau), at = 0; sh.Stops = new();
                for (int i = 0; i < n; i++)
                {
                    float a0 = at; for (int c = 0; c < w[i].Length; c++) { string ch = w[i][c].ToString(); float cw = U(heavy, ch) * fs * 1.03f, an = (at + cw / 2) / r; it.Add(new Item { Text = ch, F = heavy, Fs = fs, Width = cw / 1.03f, W = i, Rot = an, Pos = new Vector2(MathF.Sin(an), -MathF.Cos(an)) * r, Enter = 9, Key = i == key }); at += cw; }
                    sh.Stops.Add(new Rect2((a0 + at) / 2 / r, 0, 0, 0)); at += sp;
                }
                break;
            }
            case Column:
            {   // one word in a row, all of one size, on the middle line
                float fs = Math.Min(1000 / w.Max(x => U(heavy, x)), 260), y = 0; for (int i = 0; i < n; i++) { float ww = U(heavy, w[i]) * fs; y += fs * (cap + (i > 0 ? 0.10f + Above(w[i]) + (rtl ? 0.24f : 0) : 0)); it.Add(Word(w[i], heavy, fs, (1000 - ww) / 2, y, i, i == key)); } break;
            }
            case Slant:
            {
                float a = seed % 2 == 0 ? -0.20f : 0.17f; it.AddRange(Block(w, 0, key, 1000, 2.5f, out _)); foreach (var i in it) { i.Pos = i.Pos.Rotated(a); i.Rot = a; } break;
            }
            case Crescendo:
            {   // from a whisper to a shout
                float y = 0, wide = 1000; for (int i = 0; i < n; i++) { float fs = Math.Min(96 * MathF.Pow(3.6f, (float)i / (n - 1)), wide / U(heavy, w[i])), ww = U(heavy, w[i]) * fs; y += fs * (cap + (i > 0 ? 0.09f + Above(w[i]) + (rtl ? 0.24f : 0) : 0)); it.Add(Word(w[i], heavy, fs, rtl ? wide - ww : 0, y, i, i == n - 1)); } break;
            }
            case Plates:
            {   // every word is a sticker of its own
                float fs = 170, pad = fs * 0.10f, x = 0, y = 0, wide = Math.Max(900, (float)Math.Sqrt(w.Sum(q => U(heavy, q) * fs + 60) * fs * 2.4f)); int from = 0; void Shift(int to) { float over = (wide - x) / 2; for (int q = from; q < to; q++) it[q].Pos.X = rtl ? wide - over - it[q].Pos.X - it[q].Width : it[q].Pos.X + over; from = to; }
                for (int i = 0; i < n; i++) { float ww = U(heavy, w[i]) * fs; if (x > 0 && x + ww > wide) { Shift(i); x = 0; y += fs * cap + pad * 2 + 30; } var q = Word(w[i], heavy, fs, x, y, i, i == key); q.Tape = true; q.Other = i != key && (seed >> i & 1) == 0; q.Rot = ((seed >> i * 2) % 5 - 2) * 0.014f; it.Add(q); x += ww + pad * 2 + 24; } Shift(n); break;
            }
            case Mirror: it.AddRange(Block(w, 0, key, 1000, 3.4f, out var ms)); sh.Radius = ms.Y + 26; break;
            case Wave:
            {   // the words ride on a wave
                float fs = 190, sp = U(heavy, " ") * 1.3f * fs, full = w.Sum(q => U(heavy, q) * fs * 1.13f + sp); int rows = full > 2300 ? 2 : 1, row = 0; float x = 0, k = Mathf.Tau / (full / rows), amp = Math.Min(0.17f / (fs * cap * k * k), 170);
                for (int i = 0; i < n; i++)
                {
                    if (row + 1 < rows && x > full / rows * 0.92f - U(heavy, w[i]) * fs * 0.5f) { row++; x = 0; }
                    foreach (char ch0 in w[i]) { string ch = ch0.ToString(); float cw = U(heavy, ch) * fs * 1.13f, q = (x + cw / 2) * k; it.Add(new Item { Text = ch, F = heavy, Fs = fs, Width = cw / 1.13f, W = i, Rot = MathF.Atan(MathF.Cos(q) * amp * k), Pos = new Vector2(x + cw / 2, MathF.Sin(q) * amp + row * fs * 1.25f), Enter = 9, Key = i == key }); x += cw; } x += sp;
                }
                break;
            }
            case Rays:
            {   // rays of the round cover
                float fs = 140, da = 0.25f, r0 = fs * cap * 1.22f / da; sh.Radius = r0; for (int i = 0; i < n; i++) { float a = (i - (n - 1) / 2f) * da; var d = Vector2.FromAngle(a); var q = Word(w[i], heavy, fs, 0, 0, i, i == key); q.Pos = d * r0 + new Vector2(-d.Y, d.X) * fs * cap / 2; q.Rot = a; it.Add(q); } break;
            }
            case Cross:
            {
                float fs = 150, cx = fs * 0.80f, cy = fs * 0.98f; foreach (var q in cross) { string ch = q.ch.ToString(); it.Add(new Item { Text = ch, F = heavy, Fs = fs, Width = U(heavy, ch) * fs, W = q.w, Pos = new Vector2(q.x * cx, q.y * cy), Enter = 9, Key = q.w == key }); } sh.Radius = fs; break;
            }
            case Corner:
            {   // the text turns round corners and the camera turns with it
                float x = 0, y = 0, fs = 280, g = 46; sh.Stops = new(); sh.Rots = new(); bool side = false, up = false;
                for (int i = 0; i < n; i++)
                {
                    float f = i == key ? fs * 1.2f : fs, ww = U(heavy, w[i]) * f, h = f * cap; var q = Word(w[i], heavy, f, x, y, i, i == key);
                    if (!side) { if (up) q.Pos.Y = y += h; x += ww + g; up = (seed >> i & 1) == 0; q.Rot = 0; if (!up) y -= h; }
                    else if (up) { q.Rot = -MathF.PI / 2; q.Pos = new Vector2(x + h, y); x += h + g; y -= ww; } else { q.Rot = MathF.PI / 2; q.Pos = new Vector2(x, y); x += h + g; y += ww; }
                    side = !side; it.Add(q); sh.Stops.Add(new Rect2(q.Pos + new Vector2(ww / 2, -h / 2).Rotated(q.Rot), new Vector2(ww, h))); sh.Rots.Add(q.Rot);
                }
                break;
            }
            case Halves:
            {   // question on the left, answer on the right
                int m = (n + 1) / 2; var l = Block(w[..m], 0, key, 600, 1.15f, out var ls); var rr = Block(w[m..], m, key - m, 600, 1.15f, out var rs); foreach (var i in l) i.Pos.Y -= ls.Y / 2; foreach (var i in rr) i.Pos += new Vector2(700, -rs.Y / 2); it.AddRange(l); it.AddRange(rr); sh.Radius = Math.Max(ls.Y, rs.Y); break;
            }
            default:
            {
                bool pic = kind == Picture; it.AddRange(Block(w, 0, key, 1000, pic ? 1.35f : 2.0f, out var sz));
                if (pic) { float s = Math.Max(sz.Y * 1.18f, 640); bool left = seed % 2 == 0; var p = new Vector2(left ? -s * 0.62f : 1000 - s * 0.38f, (sz.Y - s) / 2); sh.Card = Print(p, s, 1); sh.AddChild(sh.Card); }
                break;
            }
        }
        // a strip of colour under the main word
        if (kind is Lockup or Stairs or Column && n > 1 && (seed >> 7) % 5 < 2) foreach (var i in it) if (i.Key) i.Tape = true;
        if (it.Any(i => i.Tape)) sh.Items = it = it.OrderBy(i => i.Tape ? 0 : 1).ToList();   // the strip lies under the other words
        foreach (var i in it) if (i.Enter != 9) i.Enter = i.Key ? 0 : (seed >> (i.W % 5) * 2) % 5;
        Bounds(sh); if (kind >= Column && kind != Corner && it.Min(i => i.Fs) * Target(sh, 0).Scale < Size.Y * 0.046f && Only != kind) { sh.Free(); recent.Add(Lockup); return SetPlain(line); } return sh;
    }
    // the letters came out too small: the same line as a plain block
    Sheet SetPlain(int line) { int o = Only; Only = Lockup; try { return Set(line); } finally { Only = o; } }
    void Bounds(Sheet sh)
    {
        if (sh.Kind == Echo) { sh.Box = new Rect2(0, -260 * cap, sh.Radius, 260 * cap); return; }
        Vector2 a = new(1e9f, 1e9f), b = -a; void P(Vector2 p) { a = new(Math.Min(a.X, p.X), Math.Min(a.Y, p.Y)); b = new(Math.Max(b.X, p.X), Math.Max(b.Y, p.Y)); }
        foreach (var i in sh.Items) foreach (var c in Corners(i)) P(c);
        if (sh.Card != null) { P(sh.Card.Position + sh.Card.Size * 0.12f); P(sh.Card.Position + sh.Card.Size * 0.88f); } if (sh.Kind == Mirror) P(new Vector2(0, sh.Radius * 1.75f)); if (sh.Kind == Rays) P(Vector2.Zero); sh.Box = new Rect2(a, b - a);
    }
    Vector2[] Corners(Item i) { float h = i.Fs * CapOf(i.F); var r = Vector2.FromAngle(i.Rot); Vector2 At(float x, float y) => i.Pos + r * x + new Vector2(-r.Y, r.X) * y; float l = i.Enter == 9 ? -i.Width / 2 : 0; return new[] { At(l, 0), At(l + i.Width, 0), At(l, -h), At(l + i.Width, -h) }; }
    Control Print(Vector2 p, float s, float ink)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/clip_card.gdshader") }; m.SetShaderParameter("cover", Cover); m.SetShaderParameter("ink", ink);
        return new ColorRect { Material = m, Position = p, Size = new Vector2(s, s), ShowBehindParent = true, MouseFilter = MouseFilterEnum.Ignore };
    }
    // title of the song: before the first line, in long pauses and when there are no lyrics
    Sheet SetTitle()
    {
        string t = Clean(Title.Trim() == "" ? "♪" : Title.Trim()); var w = t.Split((char[])null, StringSplitOptions.RemoveEmptyEntries); if (w.Length > 9) { w = w.Take(9).ToArray(); w[8] += "…"; } int key = KeyWord(w, null);
        heavy = t.All(c => c < 0x250 || c is >= 'А' and <= 'я' or 'Ё' or 'ё' || !char.IsLetter(c)) ? impact : black; cap = CapOf(heavy);
        var sh = new Sheet { O = this, Line = TitleLine, Kind = TitleCard, Seed = Hash(t) }; float x0 = Cover != null ? 700 : 0; sh.Items.AddRange(Block(w, 0, key, 860, 2.1f, out var sz)); float top = (620 - sz.Y - 120) / 2; if (top < 0) top = 0;
        foreach (var i in sh.Items) { i.Pos += new Vector2(x0, top); i.W = -1; i.Enter = 0; } string ar = Ui.Fit(serif, Artist, 66, 860); if (ar != "") { var a = Word(ar, serif, 66, x0, top + sz.Y + 96, -1, false, true); sh.Items.Add(a); }
        if (Cover != null) { sh.Card = Print(Vector2.Zero, 620, 0); sh.AddChild(sh.Card); } sh.Box = new Rect2(0, 0, x0 + 860, Math.Max(620, sz.Y + 130) + 140); return sh;
    }

    // ---- where a sheet must stand ----
    Vector2 Mid => new(Size.X * 0.5f, Size.Y * 0.425f);
    Sim Fit(Rect2 r, float wide, float high, float max) { float s = Math.Min(Math.Min(Size.X * wide / Math.Max(1, r.Size.X), Size.Y * high / Math.Max(1, r.Size.Y)), max); return new Sim(new Vector2(s, 0), Mid - r.GetCenter() * s); }
    Sim Target(Sheet s, int word)
    {
        float u = Size.Y / 1080; if (s.Kind == Ring) { float k = Size.Y * 0.125f / (150 * 0.79f), a = -s.Stops![Math.Clamp(word, 0, s.Stops.Count - 1)].Position.X; return new Sim(Vector2.FromAngle(a) * k, new Vector2(Size.X / 2, Size.Y * 0.30f + s.Radius * k)); }
        if (s.Kind == Corner) { int k = Math.Clamp(word, 0, s.Stops!.Count - 1); var q = s.Stops[k]; float z = Math.Min(Math.Min(Size.X * 0.56f / q.Size.X, Size.Y * 0.28f / q.Size.Y), 1.35f * u); var a = new Sim(Vector2.FromAngle(-s.Rots[k]) * z, Vector2.Zero); return new Sim(a.A, Mid - a.On(q.Position)); }
        if (s.Kind == Track) { var r = s.Stops![Math.Clamp(word, 0, s.Stops.Count - 1)]; var f = Fit(r, 0.60f, 0.30f, 1.35f * u); float t = ((s.Seed >> word % 6) % 3 - 1) * 0.035f; return Sim.About(Mid, 1, t) * f; }
        return Sim.About(Mid, 1, ((s.Seed >> 4) % 5 - 2) * 0.014f) * Fit(s.Box, 0.74f, s.Kind == Rays ? 0.68f : s.Kind == Column ? 0.56f : 0.60f, 2.6f * u);
    }
    Sim Now_ => moving ? move.Part(moveS) : Sim.One;
    void Land() { if (!moving) return; var m = move.Part(moveS); foreach (var s in sheets) s.S = m * s.S; moving = false; move = Sim.One; }
    void Move(Sim m, float dur, bool soft) { Land(); move = m; moveDur = dur; moveAt = Now; moveS = 0; moving = true; softMove = soft; }

    void Go(Sheet n, float dur)
    {
        Land(); double now = Now; var old = cur; int at = Engine?.Lines != null && n.Line == Engine.Idx ? Math.Max(0, Born.Count - 1) : 0; if (n.Stops != null) n.Active = at; var target = Target(n, at); var c = WorldOf(n.Line, n.Seed); bool flip = !ReferenceEquals(c, world); n.C = c; n.At = now; cur = n; n.Material = mText; AddChild(n); MoveChild(hud, -1); sheets.Add(n);
        if (n.Card?.Material is ShaderMaterial m) { m.SetShaderParameter(nCentre, Mid); m.SetShaderParameter(nUnit, Size.Y); bool lightBg = Lum(c.Bg) > 0.2f; m.SetShaderParameter("dark", V(c.Flat ? c.Bg.Lerp(Colors.Black, lightBg ? 0.16f : 0.5f) : new Color(0.03f, 0.03f, 0.05f))); m.SetShaderParameter("light", V(c.Flat ? (lightBg ? c.Bg.Lerp(Colors.White, 0.35f) : c.Bg.Lerp(c.Ink, 0.26f)) : c.Hot.Lerp(Colors.Black, 0.60f))); }
        tiltTo = new Vector3(((n.Seed >> 3) % 7 - 3) * 0.030f, ((n.Seed >> 9) % 7 - 3) * 0.052f, 0); if (n.Kind is Ring) tiltTo = new Vector3(0.10f, 0, 0);
        if (old == null) { n.S = target; SetWorld(c, Mid, 0, true); return; }
        old.Left = now; var from = Mid; Sim p; float W = Size.X, H = Size.Y; int way = -1;
        if (dur >= 0.40f && n.Seed % 3 != 1 && !(flip && MathF.Abs(Lum(old.C.Ink) - Lum(c.Bg)) < 0.3f) && Hole(old, out var q, out float slit)) { way = 6; from = q; float a = Math.Clamp(slit * 0.62f / (W * 0.74f), 0.004f, 0.06f); p = new Sim(new Vector2(a, 0), q - Mid * a); }
        else
        {
            way = (n.Seed >> 5) % 9; if (way == lastWay) way = (way + 1) % 9; if (way >= 6) way++; if (n.Quick && way > 3) way = n.Seed % 4;
            p = way switch { 0 => new Sim(Sim.One.A, new Vector2(W * 1.12f, 0)), 1 => new Sim(Sim.One.A, new Vector2(0, H * 1.08f)), 2 => new Sim(Vector2.FromAngle(0.16f), new Vector2(W * 1.10f, H * 0.32f)), 3 => new Sim(Sim.One.A, new Vector2(-W * 1.12f, 0)), 4 => Turned(MathF.PI / 2, new Vector2(W * 1.0f, H * 0.42f)), 7 => Sim.About(Mid - new Vector2(W * 0.14f, H * 0.05f), 0.16f, 0.7f), 8 => Turned(-MathF.PI / 2, new Vector2(-W * 0.2f, H * 1.25f)), 9 => new Sim(Vector2.FromAngle(-0.22f), new Vector2(-W * 0.95f, H * 0.95f)), _ => Sim.About(Mid + new Vector2(W * 0.18f, 0), 5.5f, -0.12f) };
        }
        lastWay = way; if (way is 5 or 7) n.Alpha = 0; n.S = p * target; if (flip) SetWorld(c, from, way == 6 ? 0 : 1 + n.Seed % 3, false); Move(p.Inv(), dur, false); dive = way == 6;
        foreach (var s in sheets.Where(s => s != n && s != old).ToList()) if (sheets.Count > 3) Drop(s);
    }
    static Vector3 V(Color c) => new(c.R, c.G, c.B);
    Sim Turned(float a, Vector2 centre) { var r = Vector2.FromAngle(a); var m = Mid; return new Sim(r, centre - new Vector2(r.X * m.X - r.Y * m.Y, r.X * m.Y + r.Y * m.X)); }
    void Drop(Sheet s) { sheets.Remove(s); s.QueueFree(); }
    // the hole of a round letter that is on the screen now
    bool Hole(Sheet s, out Vector2 q, out float slit)
    {
        q = Mid; slit = 0; float best = 0; if (s.Kind == Ring) return false;
        foreach (var i in s.Items) if (!i.Small && !i.Key && i.Enter != 9) for (int c = 0; c < i.Text.Length; c++) if (Holes.IndexOf(i.Text[c]) >= 0)
        {
            bool half = i.Text[c] is 'P' or 'Р'; float x = U(i.F, i.Text[..c]) * i.Fs, w = U(i.F, i.Text[c].ToString()) * i.Fs, h = i.Fs * CapOf(i.F); var r = Vector2.FromAngle(i.Rot); var l = i.Pos + r * (x + w * 0.5f) + new Vector2(-r.Y, r.X) * (-h * (half ? 0.72f : 0.5f)); var on = s.S.On(l); float px = i.Fs * s.S.Scale * (i.F == impact ? 0.095f : 0.20f);
            if (on.X < Size.X * 0.12f || on.X > Size.X * 0.88f || on.Y < Size.Y * 0.08f || on.Y > Size.Y * 0.80f || half && px < 24) continue; if (px > best) { best = px; q = on; slit = px; }
        }
        return best > 11;
    }

    // ---- every frame ----
    void Clear() { foreach (var s in sheets) s.QueueFree(); sheets.Clear(); cur = null; moving = false; move = Sim.One; world = null; lastWay = -1; recent.Clear(); }
    protected override bool Changed() => false;
    public override void _Process(double delta)
    {
        if (!Visible || Size.X < 10) { Busy = false; return; }
        int upto = Follow(); double now = Now; float bass = (Bands[1] + Bands[2] + Bands[3]) / 3;
        if (sized != Size) { sized = Size; Clear(); mBack.SetShaderParameter("asp", Size.X / Size.Y); mText.SetShaderParameter(nCentre, Mid); mText.SetShaderParameter(nUnit, Size.Y); }
        if (SongKey != song) { song = SongKey; Clear(); chorusOf = null; hueOf = Neon; }
        if (Engine?.Lines != null && !ReferenceEquals(Engine.Lines, chorusOf)) { FindChorus(); if (cur != null && cur.Line >= 0) Clear(); }
        if (Math.Abs(hueOf.H - Neon.H) + Math.Abs(hueOf.S - Neon.S) > 0.12f && wipe >= 1 && world != null) { hueOf = Neon; int k = !world.Flat ? 0 : Lum(world.Bg) > 0.02f ? 1 : 2; var w = Make(k, (int)world.Pat + 3); w.Pat = world.Pat; foreach (var s in sheets) if (ReferenceEquals(s.C, world)) { s.C = w; s.Still = false; } SetWorld(w, Mid, 1, false); }
        Choose(upto, now);
        if (moving) { float k = (float)((now - moveAt) / 1000 / moveDur); moveS = softMove ? Ui.Ease(k) : Smooth(k); if (k >= 1) { moveS = 1; Land(); } }
        if (wipe < 1) { wipe = Math.Min(1, wipe + Dt / 0.42f); mBack.SetShaderParameter(nWipe, Ui.Ease(wipe) * 0.5f + wipe * 0.5f); }
        if (GrainsLayer.Drop > 0.97f) { flash = 1; shake = 1; } flash = Math.Max(0, flash - Dt * 3.5f); shake *= MathF.Exp(-Dt * 5);
        float speed = moving && !softMove ? MathF.Sin(moveS * MathF.PI) : 0; tilt += (tiltTo - tilt) * (1 - MathF.Exp(-Dt * 5)); var sway = new Vector3(MathF.Sin(GrainsLayer.Clock * 0.31f) * 0.022f, MathF.Sin(GrainsLayer.Clock * 0.23f + 1) * 0.035f, 0.05f + 0.16f * speed);
        float flat = dive && moving ? Math.Clamp(1 - moveS / 0.10f, 0, 1) + Math.Clamp((moveS - 0.92f) / 0.08f, 0, 1) : 1; sway = (tilt + sway) * flat; mText.SetShaderParameter(nTilt, sway); mBack.SetShaderParameter(nT, GrainsLayer.Clock); mBack.SetShaderParameter(nBass, bass); mBack.SetShaderParameter(nBeat, Beat); mBack.SetShaderParameter(nFlash, flash);
        // slow push in, a small kick on the beat
        float aside = Aside * Aside * (3 - 2 * Aside); hud.Modulate = new Color(1, 1, 1, 1 - aside); DarkInk = world is { Flat: true } && Lum(world.Ink) < 0.2f; float age = cur == null ? 0 : (float)(now - cur.At) / 1000; live = Sim.About(Mid + new Vector2(MathF.Sin((float)now * 0.09f), MathF.Cos((float)now * 0.11f)) * shake * 26, (1 - 0.22f * aside) * (1 + 0.05f * (1 - MathF.Exp(-age / 5)) + 0.014f * Beat + 0.10f * shake * shake), 0.008f * MathF.Sin(GrainsLayer.Clock * 0.4f)) * Now_; if (aside > 0.001f) live = new Sim(Sim.One.A, new Vector2(Size.X * 0.108f, Size.Y * 0.02f) * aside) * live;
        bool busy = moving || wipe < 1 || shake > 0.05f;
        for (int i = sheets.Count - 1; i >= 0; i--)
        {
            var s = sheets[i]; s.Transform = (live * s.S).T; if (s.Card?.Material is ShaderMaterial m) { m.SetShaderParameter(nTilt, sway); }
            if (s != cur) { float g = (float)(now - s.Left) / 1000; bool cut = !ReferenceEquals(s.C, world); if (dive && g < moveDur + 0.05f) s.Alpha = moving && moveS < 0.92f ? 1 : 0; else { bool soon = cut || lastWay == 5; s.Alpha = 1 - Math.Clamp((g - (soon ? 0.02f : 0.30f)) / (cut ? 0.16f : soon ? 0.26f : 0.4f), 0, 1); } if (g > 1.0f) { Drop(s); continue; } }
            else s.Alpha = Math.Min(1, s.Alpha + Dt * 3.2f);
            float fade = s == cur && s.Line != TitleLine ? 0.25f + 0.75f * Fade : 1; float deep = dive && moving && s != cur && Lum(s.C.Ink) > 0.25f ? 1 - 0.68f * Math.Clamp((moveS - 0.02f) / 0.25f, 0, 1) : 1; s.Modulate = new Color(deep, deep, deep, s.Alpha * fade);   // no white flash inside a letter
            bool anim = s.Line == TitleLine || s.Kind == Ring && moving || s.Kind == Echo || s == cur && s.Line == Engine?.Idx && upto >= 0 && (Since(upto) < (s.Kind is Track or Corner ? 0.5f : 0.6f) || upto < (Cur?.Count ?? 0) && Cur![upto].T1 - Cur[upto].T0 > 0.8 && Engine.LyrT < Cur[upto].T1 + 0.2);
            if (anim || !s.Still) { s.QueueRedraw(); s.Still = !anim; }
        }
        Busy = busy; string hk = song + (int)(Engine?.LyrT ?? 0) + world?.Bg; if (hk != hudKey) { hudKey = hk; hud.QueueRedraw(); }
        if (Check && !moving && cur is { Line: >= 0 } && upto >= 0 && cur.Line == Engine!.Idx && now > said) foreach (var i in cur.Items) if (i.W == upto) foreach (var c in Corners(i)) { var p = Bend((live * cur.S).On(c), sway); if (p.X < Size.X * 0.02f || p.X > Size.X * 0.98f || p.Y < Size.Y * 0.02f || p.Y > Size.Y * 0.835f) { said = now + 1500; GD.Print($"clip: ERROR word «{i.Text}» outside, layout {cur.Kind}, {p}"); break; } }
    }
    Vector2 Bend(Vector2 s, Vector3 k) { var p = (s - Mid) / Size.Y; float z = Math.Max(0.2f, 1 + p.X * k.Y + p.Y * k.X + p.LengthSquared() * k.Z); return Mid + p / z * Size.Y; }
    int NextLine(int i) { var L = Engine.Lines!; for (i = Math.Max(0, i + 1); i < L.Count; i++) if (L[i].Text.Trim() != "") return i; return -1; }
    void Choose(int upto, double now)
    {
        if (Engine?.Lines == null) { if (cur == null || cur.Line != TitleLine) Go(SetTitle(), 0.5f); return; }
        var L = Engine.Lines; int idx = Engine.Idx, want = idx >= 0 && L[idx].Text.Trim() != "" ? idx : TitleLine, n = NextLine(idx); double t = Engine.LyrT, till = n >= 0 ? L[n].T - t : 99; float dur = 0.40f;
        if (cur != null && want == TitleLine && cur.Line == idx - 1 && (till < 3 || t - L[idx].T < 0.4)) want = cur.Line;   // a short empty line: stay
        if (want >= 0 && Cur != null && want == idx && upto >= Cur.Count - 1 && till > 4.5 && t > Cur[^1].T1 + 1.6) want = TitleLine;   // the singer is silent for long
        // leave early, so that the camera arrives together with the voice
        if (n >= 0) { double last = want >= 0 && Cur != null && idx == want && Cur.Count > 0 ? t - Cur[^1].T0 : 9, lead = Math.Min(0.56, Math.Max(0.16, last + till > 0 ? (last + till) * 0.55 : 0.2)); bool sung = want < 0 || Cur == null || idx != want || upto >= Cur.Count - 1; if (till < lead && sung) { want = n; dur = (float)Math.Clamp(till + 0.02, 0.20, 0.56); } }
        if (cur == null || cur.Line != want) { if (cur != null && want >= 0 && cur.Line > want && cur.Line - want == 1 && till < 0.8) return; Go(want == TitleLine ? SetTitle() : Set(want), want == TitleLine ? 0.7f : dur); return; }
        if (cur.Stops == null || cur.Line != idx || Cur == null) return;
        int a = Math.Max(0, upto); if (a + 1 < Cur.Count && upto >= 0 && L[idx].Timed && Cur[a + 1].T0 - t < 0.14) a++; if (a == cur.Active || moving && !softMove && moveS < 0.8f) return;
        cur.Active = a; Land(); Move(Target(cur, a) * cur.S.Inv(), Math.Clamp(a < Cur.Count ? (float)(Cur[a].T1 - Cur[a].T0) * 0.8f : 0.3f, 0.20f, 0.42f), true);
    }

    // ---- drawing a sheet ----
    void Paint(Sheet s)
    {
        if (s.C == null) return; var c = s.C; bool now = s.Line == Engine?.Idx && s == cur, title = s.Line == TitleLine, past = !now && s.Line < (Engine?.Idx ?? 0) || s != cur && s.Line <= (Engine?.Idx ?? 0); double ms = Now;
        if (s.Kind == Ring && Cover != null) { Ui.Disc(s, Cover, Vector2.Zero, s.Radius * 0.86f, 0, c.Flat ? 0.55f : 0.5f); s.DrawArc(Vector2.Zero, s.Radius * 0.90f, 0, Mathf.Tau, 96, Ui.A(c.Ink, 0.35f), 5, true); }
        if (s.Kind == Echo)
        {   // the phrase repeated all over the screen, the rows slide against each other
            float fs = 260, row = fs * CapOf(s.Items[0].F) * 1.16f, step = s.Radius + fs * 0.42f, go = (float)(ms * 0.045 % step); string all = string.Join(" ", s.Items.Select(i => i.Text)); float grow = Ui.Ease((float)(ms - s.At) / 900);
            for (int r = -3; r <= 3; r++) { if (r == 0) continue; float a = 0.15f * grow * (1 - MathF.Abs(r) * 0.12f), x0 = (r % 2 == 0 ? go : -go) - step * 2; for (int k = 0; k < 6; k++) DrawText(s, s.Items[0].F, all, fs, new Vector2(x0 + k * step, r * row), Ui.A(c.Ink, a)); }
        }
        if (s.Kind == Rays && Cover != null) { Ui.Disc(s, Cover, Vector2.Zero, s.Radius * 0.80f, 0, c.Flat ? 0.8f : 0.75f); s.DrawArc(Vector2.Zero, s.Radius * 0.86f, 0, Mathf.Tau, 96, Ui.A(c.Ink, 0.45f), 6, true); }
        if (s.Kind == Cross) foreach (var i in s.Items) { float q = s.Radius; s.DrawRect(new Rect2(i.Pos + new Vector2(-q * 0.40f, -q * (0.49f + CapOf(i.F) / 2)), new Vector2(q * 0.80f, q * 0.98f)), Ui.A(c.Ink, 0.22f), false, 3); }
        if (s.Kind == Halves) { float q = s.Radius * Ui.Ease((float)(ms - s.At) / 700); s.DrawRect(new Rect2(643, -q / 2, 14, q), Ui.A(c.Hot, 0.9f)); }
        if (title) { for (int i = 0; i < 32; i++) { float h = 8 + 92 * Bands[i] * (Playing ? 1 : 0.2f), x = i * s.Box.Size.X / 32; s.DrawRect(new Rect2(x, s.Box.Size.Y - h, s.Box.Size.X / 32 * 0.62f, h), Ui.A(c.Ink, 0.35f)); } }
        foreach (var i in s.Items)
        {
            float t = title ? (float)(ms - s.At) / 1000 - 0.25f : past ? 99 : now ? Since(i.W) : -1; float len = now && i.W >= 0 && Cur != null && i.W < Cur.Count ? (float)(Cur[i.W].T1 - Cur[i.W].T0) : 0; bool hot = now && i.W == Born.Count - 1 && !title;
            float seen = 1; if (i.Enter == 9 && s.Kind == Ring) { float an = MathF.Abs(Mathf.Wrap(i.Rot + (live * s.S).Turn, -MathF.PI, MathF.PI)), side = Mathf.Wrap(i.Rot + (live * s.S).Turn, -MathF.PI, MathF.PI); if (side > 0.9f && i.W < s.Active || side < -0.9f && i.W > s.Active) continue; seen = Math.Clamp((1.95f - an) / 0.5f, 0, 1); if (seen <= 0) continue; }
            if (t < 0) { if (!title) { s.DrawSetTransform(i.Pos, i.Rot, Vector2.One); DrawText(s, i.F, i.Text, i.Fs, i.Enter == 9 ? new Vector2(-i.Width / 2, 0) : Vector2.Zero, Ui.A(c.Ink, seen * (c.Flat ? 0.17f : 0.20f))); } continue; }
            Face(s, i, t, len, hot, c, seen);
            if (s.Kind == Mirror) { s.DrawSetTransformMatrix(new Transform2D(new Vector2(1, 0), new Vector2(0, -1), new Vector2(i.Pos.X, 2 * s.Radius - i.Pos.Y))); DrawText(s, i.F, i.Text, i.Fs, Vector2.Zero, Ui.A(i.Key ? c.Hot : c.Ink, 0.15f * Ui.Ease(t / 0.4f))); }
        }
        s.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
    static void DrawText(CanvasItem s, Font f, string t, float px, Vector2 p, Color c) => s.DrawString(f, p, t, HorizontalAlignment.Left, -1, (int)px, c);
    void Face(Sheet s, Item i, float t, float len, bool hot, World c, float seen)
    {
        float quick = s.Quick ? 0.14f : 0.24f, k = Ui.Ease(t / quick), h = i.Fs * CapOf(i.F); var col = i.Small ? c.Ink : (i.Key && !c.Flat ? c.Hot : c.Ink); if (hot) col = col.Lerp(c.Hot, 1 - Math.Clamp((t - 0.25f) / 0.3f, 0, 1)); col.A = seen * Math.Min(1, t / 0.07f); bool held = hot && len > 0.85f && t > 0.3f;
        if (i.Enter == 9) { float z = 1 + 0.45f * (1 - k) + (held ? 0.05f * MathF.Sin((float)Now * 0.012f + i.Pos.X) : 0); s.DrawSetTransform(i.Pos, i.Rot, new Vector2(z, z)); DrawText(s, i.F, i.Text, i.Fs, new Vector2(-i.Width / 2, 0), i.Key && !c.Flat ? new Color(c.Hot, col.A) : col); return; }
        if (i.Tape)
        {   // printed strip
            float q = Ui.Ease(t / 0.2f), pad = i.Fs * 0.07f; s.DrawSetTransform(i.Pos + new Vector2(i.Width / 2, -h / 2), i.Rot - 0.02f, new Vector2(1.03f, 1.03f)); s.DrawRect(new Rect2(-i.Width / 2 - pad, -h / 2 - pad, (i.Width + pad * 2) * q, h + pad * 2), i.Other ? (c.Flat ? c.Shade : c.Ink) : c.Flat ? c.Ink : c.Hot);
            DrawText(s, i.F, i.Text, i.Fs, new Vector2(-i.Width / 2, h / 2), new Color(c.Flat ? (i.Other ? c.Ink : new Color(c.Bg, 1)) : new Color(0.03f, 0.03f, 0.05f), Math.Clamp((t - 0.05f) / 0.08f, 0, 1))); return;
        }
        bool letters = (i.Enter == 2 && t < 0.6f && i.Text.Length > 1 && !s.Quick) || held; if (letters && Joined(i.Text)) letters = false;
        if (i.Key && !i.Small)
        {   // thickness of the main word: it grows out right after the hit
            float d = Ui.Ease((t - 0.10f) / 0.35f) * i.Fs * 0.085f; const int N = 7; if (d > 0.5f && !letters) for (int n = N; n >= 1; n--) { s.DrawSetTransform(i.Pos + new Vector2(d, d * 0.8f) * n / N, i.Rot, Vector2.One); DrawText(s, i.F, i.Text, i.Fs, Vector2.Zero, Ui.A(c.Shade, col.A)); }
        }
        if (letters)
        {
            for (int n = 0; n < i.Text.Length; n++)
            {
                float x = U(i.F, i.Text[..n]) * i.Fs, w = U(i.F, i.Text[n].ToString()) * i.Fs, q = held ? 1 : Ui.Ease((t - n * 0.028f) / 0.22f), wave = held ? MathF.Sin(t * 7 - n * 0.7f) * i.Fs * 0.030f * Math.Min(1, (t - 0.3f) * 3) : 0; if (q <= 0) continue; var r = Vector2.FromAngle(i.Rot);
                var p = i.Pos + r * (x + w / 2) + new Vector2(-r.Y, r.X) * (h * 0.7f * (1 - q) + wave); if (held && i.Key) { s.DrawSetTransform(p + new Vector2(1, 0.8f) * i.Fs * 0.085f, i.Rot, Vector2.One); DrawText(s, i.F, i.Text[n].ToString(), i.Fs, new Vector2(-w / 2, 0), Ui.A(c.Shade, col.A)); }
                s.DrawSetTransform(p, i.Rot + (1 - q) * 0.5f, new Vector2(1, held ? 1 : 0.4f + 0.6f * q)); DrawText(s, i.F, i.Text[n].ToString(), i.Fs, new Vector2(-w / 2, 0), new Color(col, col.A * q));
            }
            return;
        }
        var mid = i.Pos + (new Vector2(i.Width / 2, -h / 2)).Rotated(i.Rot); var o = new Vector2(-i.Width / 2, h / 2); Vector2 sc = Vector2.One, off = Vector2.Zero; float rot = i.Rot;
        switch (i.Enter) { case 0: sc *= 1 + 0.55f * (1 - k); break; case 1: off = new Vector2(0, h * 0.55f * (1 - k)); break; case 3: rot += -0.22f * (1 - k); off = new Vector2(-h * 0.3f, h * 0.2f) * (1 - k); break; case 4: sc = new Vector2(0.15f + 0.85f * k, 1); off = new Vector2(-i.Width / 2 * (1 - sc.X), 0); break; }
        s.DrawSetTransform(mid + off.Rotated(i.Rot), rot, sc); DrawText(s, i.F, i.Text, i.Fs, o, col);
    }
    // small print in the corners, like on a film sheet
    void DrawHud()
    {
        if (world == null || cur == null) return; float u = Size.Y / 1080, px = 19 * u, m = 46 * u; var c = Ui.A(world.Ink, 0.62f); double t = Math.Max(0, Engine?.LyrT ?? 0); void S(string s, float x, float y, bool right) { s = Ui.Fit(plain, s, px, Size.X * 0.3f); hud.DrawString(plain, new Vector2(right ? x - Tw(plain, s, px) : x, y), s, HorizontalAlignment.Left, -1, (int)px, c); }
        float e = Size.X - m; S(Title.Trim().ToUpperInvariant(), e, m + px * 0.7f, true); S(Artist.Trim().ToUpperInvariant(), e, m + px * 2.0f, true); S($"{(int)t / 60}:{(int)t % 60:00}", e, m + px * 3.3f, true);   // on the right: desktop icons stand on the left
        foreach (var p in new[] { new Vector2(m, Size.Y * 0.80f), new Vector2(Size.X - m, Size.Y * 0.80f) }) { float r = 9 * u; hud.DrawLine(p - new Vector2(r, 0), p + new Vector2(r, 0), c, 2 * u); hud.DrawLine(p - new Vector2(0, r), p + new Vector2(0, r), c, 2 * u); }
    }
}
