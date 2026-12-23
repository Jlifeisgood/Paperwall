using Godot;
using System;

// Player dock at the bottom: cover, title, ⏮ ⏯ ⏭, seek bar, lyrics timing (− / +) and the mode button.
// Clicks are caught by the bridge (a window under the icons gets no mouse input), so the geometry below must be the same as in bridge/Buttons.cs:
// offsets from the horizontal centre and distances from the top, in pixels of a 1080-high screen.
public partial class DockLayer : Control
{
    public const float X0 = -560, X1 = 560, Y0 = 900, Y1 = 1012, BtnY = 938, BtnGap = 74, PlayR = 28, SkipR = 22, BarX0 = -165, BarX1 = 165, BarY = 986,
        NudgeY = 956, Nudge1 = 282, Nudge2 = 386, NudgeR = 19, ModeX0 = 424, ModeX1 = 540, ModeY0 = 936, ModeY1 = 976;
    public double Cur, End, Offset; public float Drag = -1; public bool ShowBar = true, Playing, HasMusic, HasLyrics, OverLight; public string Title = "", Artist = "", Mode = "", Lang = "en"; public Texture2D Cover; public Color Neon = Colors.White;
    public long BtnAt; public int Btn; public Action<int> OnButton; long seenAt = -1;
    readonly float[] hover = new float[7]; readonly double[] pressAt = { -1e6, -1e6, -1e6, -1e6, -1e6, -1e6, -1e6 };
    float shown = -1, barHover, dragK, morph, act, music, lyr, solid; double lastT, toastAt = -1e6, wakeAt = -1e6; string toast = "";

    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; }
    public void Toast(string t) { toast = t; toastAt = Time.GetTicksMsec(); }
    public override void _Process(double delta)
    {
        if (seenAt < 0) seenAt = BtnAt;
        if (BtnAt != seenAt) { seenAt = BtnAt; if (Btn >= 1 && Btn <= 6) { pressAt[Btn] = wakeAt = Time.GetTicksMsec(); if (Btn is 1 or 3) dir = Btn == 1 ? -1 : 1; OnButton?.Invoke(Btn); } }
        // at rest the panel changes only by the slow seek bar: 5 times a second is enough; any movement, hover or press brings back every frame
        double ms = Time.GetTicksMsec(); var n = (Title, Artist, Mode, Lang, (object)Cover, Playing, HasMusic, HasLyrics, OverLight, ShowBar, Offset, Drag, End, new Vector3I((int)(Neon.R * 80), (int)(Neon.G * 80), (int)(Neon.B * 80)));
        // a new song: the old title leaves to the side of the pressed arrow, the new one follows; the cover comes later than the title
        if ((Title, Artist) != (curT, curA)) { if (HasMusic && curT != "") { oldT = curT; oldA = curA; textAt = ms; } else textAt = -1e6; curT = Title; curA = Artist; }
        if (Cover != curC) { oldC = curC; curC = Cover; coverAt = oldC != null ? ms : -1e6; }
        if (ms - textAt > 900) dir = 1; if (ms - coverAt > 900) oldC = null;
        bool near = Pointer.OnDesktop && Pointer.Pos != seenPos && (InPanel(Pointer.Pos) || InPanel(seenPos)); seenPos = Pointer.Pos;
        if (moving || near || Pointer.OnDesktop != seenDesk || !n.Equals(drawn) || ms - drawnAt > 200 || ms - wakeAt < 1300 || ms - textAt < 800 || ms - coverAt < 800 || ms - LandAt < 700 || ms - toastAt < 2400) { drawn = n; seenDesk = Pointer.OnDesktop; drawnAt = ms; QueueRedraw(); }
    }
    public double LandAt = -1e6; double textAt = -1e6, coverAt = -1e6; int dir = 1; string curT = "", curA = "", oldT = "", oldA = ""; Texture2D curC, oldC;
    bool moving = true, seenDesk; double drawnAt; Vector2 seenPos; (string, string, string, string, object, bool, bool, bool, bool, bool, double, float, double, Vector3I) drawn;
    bool InPanel(Vector2 p) { float u = Size.Y / 1080f, x = (p.X - Size.X / 2) / u, y = p.Y / u; return x > X0 - 20 && x < X1 + 20 && y > Y0 - 70 && y < Y1 + 20; }
    static string Fmt(double s) { s = Math.Max(0, s); return $"{(int)(s / 60)}:{(int)(s % 60):00}"; }
    void T(Font f, string t, float px, Vector2 p, Color c) => DrawString(f, p, t, HorizontalAlignment.Left, -1, (int)px, c);
    void TC(Font f, string t, float px, Vector2 p, Color c) => T(f, t, px, p - new Vector2(Ui.W(f, t, px) / 2, 0), c);

    public override void _Draw()
    {
        double now = Time.GetTicksMsec(); float dt = (float)Math.Min(0.05, lastT == 0 ? 0.016 : (now - lastT) / 1000.0); lastT = now;
        float H = Size.Y, u = H / 1080f, cx = Size.X / 2; Vector2 P(float x, float y) => new(cx + x * u, y * u);
        moving = false; float To(float v, float t, float k) { if (MathF.Abs(t - v) > 0.004f) moving = true; return v + (t - v) * (1 - MathF.Exp(-dt * k)); }
        bool desk = Pointer.OnDesktop; var m = new Vector2((Pointer.Pos.X - cx) / u, Pointer.Pos.Y / u);
        bool inside = desk && m.X > X0 && m.X < X1 && m.Y > Y0 && m.Y < Y1; if (inside) wakeAt = now;
        music = To(music, HasMusic ? 1 : 0, 6); lyr = To(lyr, HasMusic && HasLyrics ? 1 : 0, 6); solid = To(solid, OverLight ? 1 : 0, 6);
        act = To(act, now - wakeAt < 2500 || !Playing || Drag >= 0 ? 1 : 0, 5); morph = To(morph, Playing ? 1 : 0, 14);
        var acc = Ui.Accent(Neon); float quiet = 0.74f + 0.26f * act;

        // panel: full size with music, a small capsule with one button without it
        float grow = Ui.Ease(music), half = Mathf.Lerp(46, X1, grow), top = Mathf.Lerp(910, Y0, grow), bot = Mathf.Lerp(1002, Y1, grow);
        Ui.Pill(this, new Rect2(P(-half, top), new Vector2(half * 2, bot - top) * u), Ui.A(Ui.Glass, Mathf.Lerp(0.40f + 0.24f * act, 0.95f, solid)), Mathf.Lerp(46, 32, grow) * u, new Color(1, 1, 1, 0.07f + 0.07f * act), (int)(22 * u), 0.28f);

        if (music > 0.02f)
        {
            float a = music * quiet;
            float ck = Math.Clamp((float)(now - coverAt) / 650, 0, 1), ce = Ui.Ease(ck), lt = (float)(now - LandAt) / 650, land = lt is >= 0 and < 1 ? 0.10f * MathF.Sin(lt * MathF.PI) * (1 - lt) : 0;
            void Cov(Texture2D t, float z, float dx, float al) { float s = 84 * z; Ui.Cover(this, t, new Rect2(P(X0 + 14 + (84 - s) / 2 + dx, Y0 + 14 + (84 - s) / 2), new Vector2(s, s) * u), 20 * z * u, al * music); }
            if (ck < 1 && oldC != null) Cov(oldC, 1 - 0.25f * ce, -26 * dir * ce, 1 - ce); Cov(Cover, (0.82f + 0.18f * ce) * (1 + land), 14 * dir * (1 - ce), ck < 1 ? MathF.Min(1, ck * 1.8f) : 1);
            void Row(Font f, string now1, string old, float px, float y, float op, float delay)
            {
                float k = Math.Clamp((float)(now - textAt - delay) / 420, 0, 1), o = MathF.Max(0, 1 - k * 2.2f), e = Ui.Ease((k - 0.25f) / 0.75f);
                if (k < 1 && o > 0) T(f, Ui.Fit(f, old, px * u, 222 * u), px * u, P(X0 + 116 - 26 * dir * (1 - o), y), Ui.A(Ui.Text, op * a * o));
                if (k >= 1 || k > 0.25f) T(f, Ui.Fit(f, now1, px * u, 222 * u), px * u, P(X0 + 116 + 26 * dir * (1 - e), y), Ui.A(Ui.Text, op * a * e));
            }
            Row(Ui.Bold, Title, oldT, 22, 950, 0.97f, 0); Row(Ui.Semi, Artist, oldA, 16, 977, 0.6f, 70);
            if (ShowBar && End > 0) Bar(P, u, m, desk, a, acc, dt, now, To);
            // lyrics timing: − shows the words earlier, + later
            if (lyr > 0.02f)
            {
                float la = lyr * (0.5f + 0.5f * act); float mid = (Nudge1 + Nudge2) / 2;
                Round(5, P(Nudge1, NudgeY), NudgeR * u, m, desk, new Vector2(Nudge1, NudgeY), NudgeR, la, now, To, false, acc);
                Round(6, P(Nudge2, NudgeY), NudgeR * u, m, desk, new Vector2(Nudge2, NudgeY), NudgeR, la, now, To, false, acc);
                foreach (var x in new[] { Nudge1, Nudge2 }) DrawRect(new Rect2(P(x - 6.5f, NudgeY - 1.1f), new Vector2(13, 2.2f) * u), Ui.A(Ui.Text, la));
                DrawRect(new Rect2(P(Nudge2 - 1.1f, NudgeY - 6.5f), new Vector2(2.2f, 13) * u), Ui.A(Ui.Text, la));
                TC(Ui.Semi, Loc.Word(Lang, 0), 12 * u, P(mid, 950), Ui.A(Ui.Text, 0.55f * la));
                TC(Ui.Bold, Math.Abs(Offset) < 0.005 ? "0" : $"{(Offset > 0 ? "+" : "−")}{Math.Abs(Offset):0.00}", 17 * u, P(mid, 971 + 5 * (MathF.Exp(-9 * (float)(now - pressAt[6]) / 1000) - MathF.Exp(-9 * (float)(now - pressAt[5]) / 1000))), Ui.A(Ui.Text, 0.95f * la));
            }
            // mode button
            {
                bool over = desk && m.X >= ModeX0 && m.X <= ModeX1 && m.Y >= ModeY0 && m.Y <= ModeY1; hover[4] = To(hover[4], over ? 1 : 0, 16);
                float t = (float)((now - pressAt[4]) / 1000), g = 2 * MathF.Exp(-9 * t); float ma = music * (0.62f + 0.38f * act);
                Ui.Pill(this, new Rect2(P(ModeX0 + g, ModeY0 + g), new Vector2(ModeX1 - ModeX0 - 2 * g, ModeY1 - ModeY0 - 2 * g) * u), Ui.A(acc.Lerp(Colors.White, 0.15f * hover[4]), (0.16f + 0.2f * hover[4] + 0.5f * MathF.Exp(-6 * t)) * ma), 20 * u, Ui.A(acc, 0.45f * ma));
                TC(Ui.Semi, Ui.Fit(Ui.Semi, Loc.Mode(Lang, Mode), 15 * u, 100 * u), 15 * u, P((ModeX0 + ModeX1) / 2, 961), Ui.A(Ui.Text, 0.95f * ma));
            }
        }
        // transport: skip arrows are plain glyphs, play is a filled disc in the cover colour
        float by = Mathf.Lerp((Y0 + Y1) / 2, BtnY, music), sk = music;
        if (sk > 0.02f) for (int s = -1; s <= 1; s += 2)
        {
            int id = s < 0 ? 1 : 3; var c = P(s * BtnGap, by); Round(id, c, SkipR * u, m, desk, new Vector2(s * BtnGap, by), SkipR, sk * quiet, now, To, false, acc);
            float t = (float)((now - pressAt[id]) / 1000), n = t < 0.45f ? s * 7 * u * MathF.Sin(t / 0.45f * MathF.PI) : 0, q = 8.5f * u; var o = c + new Vector2(n, 0); var ic = Ui.A(Ui.Text, 0.95f * sk * quiet);
            DrawColoredPolygon(new[] { o + new Vector2(-s * q, -q), o + new Vector2(s * q * 0.55f, 0), o + new Vector2(-s * q, q) }, ic);
            DrawRect(new Rect2(o.X + (s > 0 ? q * 0.68f : -q * 0.68f - 2.8f * u), o.Y - q, 2.8f * u, q * 2), ic);
        }
        {
            var c = P(0, by); bool over = desk && (m - new Vector2(0, by)).Length() <= PlayR; hover[2] = To(hover[2], over ? 1 : 0, 16); float t = (float)((now - pressAt[2]) / 1000);
            float r = PlayR * u * (1 + 0.07f * hover[2]) * (t < 1.2f ? 1 - 0.14f * MathF.Exp(-8 * t) * MathF.Cos(14 * t) : 1), a = 0.82f + 0.18f * act;
            for (int g = 3; g >= 1; g--) DrawCircle(c, r + g * 5 * u, Ui.A(acc, (0.03f + 0.05f * hover[2]) * (4 - g)));
            DrawCircle(c, r, Ui.A(acc.Lerp(Colors.White, 0.12f + 0.2f * hover[2]), a), true, -1, true);
            if (t < 0.5f) { float k = Ui.Ease(t / 0.5f); DrawArc(c, PlayR * u * (1 + 0.8f * k), 0, Mathf.Tau, 48, Ui.A(acc, 0.7f * (1 - k)), 3 * u * (1 - k) + 1, true); }
            Vector2[] pa = { new(-0.72f, -1), new(-0.22f, -1), new(-0.22f, 1), new(-0.72f, 1) }, pb = { new(0.22f, -1), new(0.72f, -1), new(0.72f, 1), new(0.22f, 1) };
            Vector2[] ta = { new(-0.55f, -1), new(0.3f, -0.48f), new(0.3f, 0.48f), new(-0.55f, 1) }, tb = { new(0.3f, -0.48f), new(1.05f, -0.02f), new(1.05f, 0.02f), new(0.3f, 0.48f) };
            var q1 = new Vector2[4]; var q2 = new Vector2[4]; float z = 10.5f * u; for (int k = 0; k < 4; k++) { q1[k] = c + ta[k].Lerp(pa[k], morph) * z; q2[k] = c + tb[k].Lerp(pb[k], morph) * z; }
            var ink = new Color(0.05f, 0.05f, 0.07f, 0.95f); DrawColoredPolygon(q1, ink); DrawColoredPolygon(q2, ink);
        }
        // short message above the dock: mode name, timing change
        float ta2 = (float)((now - toastAt) / 1000); if (ta2 < 2.2f && toast != "")
        {
            float a = Math.Min(1, ta2 / 0.18f) * Math.Clamp((2.2f - ta2) / 0.4f, 0, 1), w = Ui.W(Ui.Semi, toast, 19 * u) / u + 44, y = Y0 - 58 - 6 * Ui.Ease(ta2 / 0.3f);
            Ui.Pill(this, new Rect2(P(-w / 2, y), new Vector2(w, 42) * u), Ui.A(Ui.Glass, 0.86f * a), 21 * u, Ui.A(acc, 0.5f * a), (int)(12 * u), 0.3f * a);
            TC(Ui.Semi, toast, 19 * u, P(0, y + 28), Ui.A(Ui.Text, a));
        }
    }
    // round hover plate + click ripple
    void Round(int id, Vector2 c, float r, Vector2 m, bool desk, Vector2 at, float hitR, float a, double now, Func<float, float, float, float> to, bool always, Color acc)
    {
        bool over = desk && (m - at).Length() <= hitR; hover[id] = to(hover[id], over ? 1 : 0, 16); float t = (float)((now - pressAt[id]) / 1000);
        DrawCircle(c, r * (1 - 0.1f * MathF.Exp(-9 * t)), new Color(1, 1, 1, (0.07f + 0.13f * hover[id]) * a), true, -1, true);
        if (t < 0.5f) { float k = Ui.Ease(t / 0.5f); DrawArc(c, r * (1 + 0.6f * k), 0, Mathf.Tau, 40, Ui.A(acc, 0.7f * (1 - k) * a), 2.5f * (1 - k) + 0.5f, true); }
    }
    void Bar(Func<float, float, Vector2> P, float u, Vector2 m, bool desk, float a, Color acc, float dt, double now, Func<float, float, float, float> to)
    {
        bool drag = Drag >= 0, over = desk && m.X >= BarX0 - 12 && m.X <= BarX1 + 12 && MathF.Abs(m.Y - BarY) <= 14;
        float target = drag ? Drag : (float)Math.Clamp(Cur / End, 0, 1); if (shown < 0 || drag) shown = target; else shown = to(shown, target, MathF.Abs(target - shown) > 0.02f ? 9 : 30);
        barHover = to(barHover, over || drag ? 1 : 0, 14); dragK = to(dragK, drag ? 1 : 0, 18);
        float th = 4 + 3 * barHover, xk = Mathf.Lerp(BarX0, BarX1, shown);
        Ui.Pill(this, new Rect2(P(BarX0, BarY - th / 2), new Vector2(BarX1 - BarX0, th) * u), new Color(1, 1, 1, 0.2f * a), th * u);
        if (xk - BarX0 > 1) Ui.Pill(this, new Rect2(P(BarX0, BarY - th / 2), new Vector2(MathF.Max(th, xk - BarX0), th) * u), Ui.A(acc, a), th * u);
        DrawCircle(P(xk, BarY), (4.5f + 3.5f * barHover + 2 * dragK) * u, new Color(1, 1, 1, a), true, -1, true);
        string s1 = Fmt((drag ? Drag : shown) * End), s2 = Fmt(End); var c = Ui.A(Ui.Text, 0.62f * a);
        T(Ui.Semi, s1, 14 * u, P(BarX0 - 12, BarY + 5) - new Vector2(Ui.W(Ui.Semi, s1, 14 * u), 0), c); T(Ui.Semi, s2, 14 * u, P(BarX1 + 12, BarY + 5), c);
        if (barHover > 0.02f)
        {
            float bx = drag ? xk : Math.Clamp(m.X, BarX0, BarX1); string bs = Fmt((bx - BarX0) / (BarX1 - BarX0) * End); float w = Ui.W(Ui.Semi, bs, 15 * u) / u + 20;
            Ui.Pill(this, new Rect2(P(bx - w / 2, BarY - 42), new Vector2(w, 26) * u), new Color(0.02f, 0.02f, 0.03f, 0.92f * barHover), 13 * u); TC(Ui.Semi, bs, 15 * u, P(bx, BarY - 24), Ui.A(Ui.Text, barHover));
        }
    }
}

// Title card for the seconds before the first line is sung (and while the lyrics are being looked up): the screen is never empty.
// It comes in by parts; when the singing starts, the cover flies to its place on the panel.
public partial class IntroLayer : Control
{
    public bool On; public string Title = "", Artist = ""; public Texture2D Cover; public Color Neon = Colors.White; public float Beat; public Action Landed; bool was, landed = true; float outA; double inAt = -1e6, outAt = -1e6; const double Fly = 820;
    public bool ToDock = true; (string, string) shown;
    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Process(double d)
    {
        double ms = Time.GetTicksMsec(); if (On && (!was || shown != (Title, Artist))) { inAt = ms; shown = (Title, Artist); landed = true; } if (!On && was) { outAt = ms; landed = !ToDock; outA = In(ms, 0, 500); } was = On;
        if (!landed && ms - outAt > Fly) { landed = true; Landed?.Invoke(); } if (On || ms - outAt < Fly + 100) QueueRedraw();
    }
    float In(double ms, double delay, double len) => Math.Clamp((float)((ms - inAt - delay) / len), 0, 1);
    public override void _Draw()
    {
        double ms = Time.GetTicksMsec(); if (!On && ms - outAt >= Fly) return; float W = Size.X, u = Size.Y / 1080f, o = On ? 0 : Math.Clamp((float)((ms - outAt) / Fly), 0, 1), ot = MathF.Max(0, 1 - o * 3.2f); if (!On) ot *= outA;
        float k = In(ms, 0, 900), e = 1 - MathF.Pow(1 - k, 4), a = Math.Min(1, k * 2.5f) * (On ? 1 : ToDock ? 1 : ot), s = 330 * u * (0.86f + 0.14f * e) * (1 + 0.015f * Beat * (1 - o)); var c = new Vector2(W / 2, (370 + 50 * (1 - e)) * u); float rad = 34 * u;
        if (!On && ToDock)
        {   // on an arc, first slowly, into the cover of the panel
            float f = o * o * (3 - 2 * o); f = f * f * (3 - 2 * f); var to = new Vector2(W / 2 + (DockLayer.X0 + 56) * u, (DockLayer.Y0 + 56) * u); c = c.Lerp(to, f) + new Vector2(-150 * u * MathF.Sin(f * MathF.PI), 0); s = Mathf.Lerp(s, 84 * u, f); rad = Mathf.Lerp(rad, 20 * u, f); a *= outA;
        }
        for (int g = 4; g >= 1; g--) Ui.Pill(this, new Rect2(c - new Vector2(s, s) / 2 - new Vector2(g, g) * 9 * u, new Vector2(s, s) + new Vector2(g, g) * 18 * u), Ui.A(Neon, 0.035f * a * (1 - o)), rad + 16 * u);
        Ui.Cover(this, Cover, new Rect2(c - new Vector2(s, s) / 2, new Vector2(s, s)), rad, a);
        if (ot <= 0) return;
        float px = 68 * u; string t = Title.Trim(); while (px > 34 * u && Ui.W(Ui.Bold, t, px) > W * 0.76f) px -= 4 * u; t = Ui.Fit(Ui.Bold, t, px, W * 0.76f); string ar = Ui.Fit(Ui.Semi, Artist, 28 * u, W * 0.6f);
        float k1 = In(ms, 220, 650), e1 = Ui.Ease(k1), k2 = In(ms, 340, 650), e2 = Ui.Ease(k2);
        var p = new Vector2((W - Ui.W(Ui.Bold, t, px)) / 2, (640 + 34 * (1 - e1)) * u); DrawString(Ui.Bold, p + new Vector2(0, 3 * u), t, HorizontalAlignment.Left, -1, (int)px, new Color(0, 0, 0, 0.4f * k1 * ot)); DrawString(Ui.Bold, p, t, HorizontalAlignment.Left, -1, (int)px, Ui.A(Ui.Text, k1 * ot));
        DrawString(Ui.Semi, new Vector2((W - Ui.W(Ui.Semi, ar, 28 * u)) / 2, (690 + 26 * (1 - e2)) * u), ar, HorizontalAlignment.Left, -1, (int)(28 * u), Ui.A(Ui.Text, 0.66f * k2 * ot));
    }
}
