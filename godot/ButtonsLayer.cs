using Godot;
using System;

// Buttons ⏮ ⏯ ⏭ on the wallpaper. Clicks are caught by the bridge (a window under the icons gets no mouse input);
// positions are the same screen fractions as in Buttons.cs. Animations: hover grow + glow, press spring, click ripple,
// ▶/❚❚ morph, skip arrows nudge.
public partial class ButtonsLayer : Control
{
    public const double CX = 0.5, CY = 0.885, GAP = 0.0531, R = 0.0182;
    public bool Playing; public Color Tint = Colors.White; public long BtnAt; public int Btn; long seenAt;
    readonly float[] hover = new float[3]; readonly double[] pressAt = { -1, -1, -1 };
    float morph; double lastT;

    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Process(double delta)
    {
        if (BtnAt != seenAt) { seenAt = BtnAt; if (Btn >= 1 && Btn <= 3) pressAt[Btn - 1] = Time.GetTicksMsec(); }
        QueueRedraw();
    }
    static float Ease(float k) => 1 - MathF.Pow(1 - Math.Clamp(k, 0, 1), 3);
    public override void _Draw()
    {
        double now = Time.GetTicksMsec(); float dt = (float)Math.Min(0.05, lastT == 0 ? 0.016 : (now - lastT) / 1000.0); lastT = now;
        float W = Size.X, H = Size.Y, r = (float)(R * W);
        morph += ((Playing ? 1f : 0f) - morph) * (1 - MathF.Exp(-dt * 14));
        var cream = new Color(0.96f, 0.93f, 0.86f);
        for (int i = 0; i < 3; i++)
        {
            var c = new Vector2((float)((CX + (i - 1) * GAP) * W), (float)(CY * H));
            bool over = Pointer.OnDesktop && Pointer.Pos.DistanceTo(c) <= r * 1.1f;
            hover[i] += ((over ? 1f : 0f) - hover[i]) * (1 - MathF.Exp(-dt * 16)); float h = hover[i];
            float t = pressAt[i] < 0 ? 99 : (float)((now - pressAt[i]) / 1000.0);
            float spring = t < 1.2f ? 1 - 0.16f * MathF.Exp(-8 * t) * MathF.Cos(14 * t) : 1;   // shrinks on press, then overshoots and settles
            float sc = (1 + 0.10f * h) * spring, rr = r * sc;
            // soft glow behind the button on hover
            if (h > 0.01f) for (int g = 3; g >= 1; g--) DrawCircle(c, rr + g * r * 0.16f, new Color(cream, 0.05f * h * (4 - g)));
            DrawCircle(c, rr, new Color(0, 0, 0, 0.30f + 0.18f * h));
            DrawCircle(c, rr * 0.98f, new Color(cream, 0.05f + 0.10f * h));
            DrawArc(c, rr, 0, Mathf.Tau, 56, new Color(cream, 0.28f + 0.5f * h), 2f + h, true);
            // click ripple
            if (t < 0.55f) { float k = Ease(t / 0.55f); DrawArc(c, r * (1 + 0.9f * k), 0, Mathf.Tau, 56, new Color(cream, 0.6f * (1 - k)), 3f * (1 - k) + 1f, true); }
            var ic = new Color(cream, 0.85f + 0.15f * h); float u = rr * 0.38f;
            if (i == 1)
            {   // ▶ ↔ ❚❚: two quads morph into each other
                Vector2[] pa = { new(-0.75f, -1), new(-0.2f, -1), new(-0.2f, 1), new(-0.75f, 1) }, pb = { new(0.2f, -1), new(0.75f, -1), new(0.75f, 1), new(0.2f, 1) };
                Vector2[] ta = { new(-0.6f, -1), new(0.35f, -0.5f), new(0.35f, 0.5f), new(-0.6f, 1) }, tb = { new(0.35f, -0.5f), new(0.95f, -0.02f), new(0.95f, 0.02f), new(0.35f, 0.5f) };
                var q1 = new Vector2[4]; var q2 = new Vector2[4];
                for (int k = 0; k < 4; k++) { q1[k] = c + ta[k].Lerp(pa[k], morph) * u; q2[k] = c + tb[k].Lerp(pb[k], morph) * u; }
                DrawColoredPolygon(q1, ic); DrawColoredPolygon(q2, ic);
            }
            else
            {
                float s = i == 0 ? 1 : -1;   // ⏮ points left, ⏭ points right
                float nudge = t < 0.5f ? -s * 7f * MathF.Sin(t / 0.5f * MathF.PI) * (1 - t / 0.5f) : 0;   // arrows slide in their direction and return
                var off = new Vector2(nudge, 0);
                DrawColoredPolygon(new[] { c + off + new Vector2(s * u * 0.8f, -u * 0.9f), c + off + new Vector2(-s * u * 0.1f, 0), c + off + new Vector2(s * u * 0.8f, u * 0.9f) }, ic);
                DrawColoredPolygon(new[] { c + off + new Vector2(s * u * 0.1f, -u * 0.9f), c + off + new Vector2(-s * u * 0.8f, 0), c + off + new Vector2(s * u * 0.1f, u * 0.9f) }, ic);
                DrawRect(new Rect2(c.X + off.X + (s > 0 ? -u * 0.75f - u * 0.18f : u * 0.75f), c.Y - u * 0.9f, u * 0.18f, u * 1.8f), ic);
            }
        }
    }
}

