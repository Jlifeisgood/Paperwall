using Godot;
using System;

// Seek bar. Animations: smooth glide of the fill, hover grow + hover time bubble, drag pulse, soft pulsing knob glow while playing.
public partial class ProgressLayer : Control
{
    public const double BX0 = 0.32, BX1 = 0.68, BY = 0.838;
    public double Cur, End; public float Drag = -1; public bool Show = true, Playing; Font font = null!;
    float shown = -1, hover, dragK, appear; double lastT;
    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; font = new SystemFont { FontNames = new[] { "Segoe UI Semibold", "Segoe UI" }, FontWeight = 600, Antialiasing = TextServer.FontAntialiasing.Gray }; }
    public override void _Process(double delta) { if (Show && Visible) QueueRedraw(); }
    static string Fmt(double s) { s = Math.Max(0, s); return $"{(int)(s / 60)}:{(int)(s % 60):00}"; }
    public override void _Draw()
    {
        double now = Time.GetTicksMsec(); float dt = (float)Math.Min(0.05, lastT == 0 ? 0.016 : (now - lastT) / 1000.0); lastT = now;
        appear += (((Show && End > 0) ? 1f : 0f) - appear) * (1 - MathF.Exp(-dt * 6));
        if (!Show || appear < 0.01f) return;
        float W = Size.X, H = Size.Y, u = H / 1080f, x0 = (float)(BX0 * W), x1 = (float)(BX1 * W), y = (float)(BY * H) + (1 - appear) * 12 * u;
        bool drag = Drag >= 0;
        float target = drag ? Drag : (End > 0 ? (float)Math.Clamp(Cur / End, 0, 1) : 0);
        if (shown < 0 || drag) shown = target; else shown += (target - shown) * (1 - MathF.Exp(-dt * (MathF.Abs(target - shown) > 0.02f ? 9 : 30)));   // glides on seeks, tracks tightly otherwise
        bool over = Pointer.OnDesktop && Pointer.Pos.X >= x0 - 14 * u && Pointer.Pos.X <= x1 + 14 * u && Math.Abs(Pointer.Pos.Y - (float)(BY * H)) <= 16 * u;
        hover += ((over || drag ? 1f : 0f) - hover) * (1 - MathF.Exp(-dt * 14)); dragK += ((drag ? 1f : 0f) - dragK) * (1 - MathF.Exp(-dt * 18));
        float th = (5 + 4 * hover + 1 * dragK) * u, xk = x0 + (x1 - x0) * shown; var cream = new Color(0.97f, 0.94f, 0.87f); float a = appear;
        DrawRect(new Rect2(x0, y - th / 2 + 1.5f * u, x1 - x0, th), new Color(0, 0, 0, 0.25f * a));
        DrawRect(new Rect2(x0, y - th / 2, x1 - x0, th), new Color(1, 1, 1, (0.20f + 0.08f * hover) * a));
        // hover preview: lighter band up to the cursor
        if (hover > 0.02f && !drag) { float hx = Math.Clamp(Pointer.Pos.X, x0, x1); if (hx > xk) DrawRect(new Rect2(xk, y - th / 2, hx - xk, th), new Color(1, 1, 1, 0.16f * hover * a)); }
        DrawRect(new Rect2(x0, y - th / 2, xk - x0, th), new Color(cream, 0.95f * a));
        // knob with glow (pulses softly while playing)
        float pulse = Playing ? 0.5f + 0.5f * MathF.Sin((float)now * 0.004f) : 0.3f, kr = (6.5f + 4 * hover + 3 * dragK) * u;
        for (int g = 3; g >= 1; g--) DrawCircle(new Vector2(xk, y), kr + g * 3.5f * u, new Color(cream, (0.05f + 0.07f * pulse + 0.06f * hover) * (4 - g) / 3f * a));
        DrawCircle(new Vector2(xk, y), kr, new Color(cream, a));
        int px = (int)(19 * u); double shownT = (drag ? Drag : shown) * End;
        string s1 = Fmt(shownT), s2 = Fmt(End);
        DrawString(font, new Vector2(x0 - 16 * u - font.GetStringSize(s1, HorizontalAlignment.Left, -1, px).X, y + 6 * u), s1, HorizontalAlignment.Left, -1, px, new Color(1, 1, 1, (0.72f + 0.28f * hover) * a));
        DrawString(font, new Vector2(x1 + 16 * u, y + 6 * u), s2, HorizontalAlignment.Left, -1, px, new Color(1, 1, 1, (0.55f + 0.3f * hover) * a));
        // time bubble above the cursor (hover) or above the knob (drag)
        if (hover > 0.02f)
        {
            float bx = drag ? xk : Math.Clamp(Pointer.Pos.X, x0, x1); double bt = ((bx - x0) / (x1 - x0)) * End; string bs = Fmt(bt);
            int bp = (int)(18 * u); var bsz = font.GetStringSize(bs, HorizontalAlignment.Left, -1, bp); float bw = bsz.X + 20 * u, bh = 30 * u, by = y - 30 * u - bh - (1 - hover) * 6 * u;
            var sb = new StyleBoxFlat { BgColor = new Color(0.08f, 0.08f, 0.1f, 0.78f * hover * a), ShadowColor = new Color(0, 0, 0, 0.3f * hover * a), ShadowSize = (int)(6 * u) }; sb.SetCornerRadiusAll((int)(bh / 2));
            DrawStyleBox(sb, new Rect2(bx - bw / 2, by, bw, bh));
            DrawString(font, new Vector2(bx - bsz.X / 2, by + bh / 2 + bsz.Y * 0.3f), bs, HorizontalAlignment.Left, -1, bp, new Color(1, 1, 1, hover * a));
        }
    }
}
