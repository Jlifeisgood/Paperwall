using Godot;
using System;

// Ползунок времени трека: клик или перетаскивание по полосе перематывает (клики ловит мост)
public partial class ProgressLayer : Control
{
    public const double BX0 = 0.32, BX1 = 0.68, BY = 0.838;
    public double Cur, End; public float Drag = -1; public bool Show = true; Font font = null!;
    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; font = new SystemFont { FontNames = new[] { "Segoe UI Semibold", "Segoe UI" }, FontWeight = 600, Antialiasing = TextServer.FontAntialiasing.Gray }; }
    public override void _Process(double delta) { if (Show && Visible) QueueRedraw(); }
    static string Fmt(double s) { s = Math.Max(0, s); return $"{(int)(s / 60)}:{(int)(s % 60):00}"; }
    public override void _Draw()
    {
        if (!Show || End <= 0) return;
        float W = Size.X, H = Size.Y, u = H / 1080f, x0 = (float)(BX0 * W), x1 = (float)(BX1 * W), y = (float)(BY * H);
        float f = Drag >= 0 ? Drag : (float)Math.Clamp(Cur / End, 0, 1); bool drag = Drag >= 0;
        float th = (drag ? 7 : 5) * u, xk = x0 + (x1 - x0) * f; var cream = new Color(0.97f, 0.94f, 0.87f);
        DrawRect(new Rect2(x0, y - th / 2 + 1.5f * u, x1 - x0, th), new Color(0, 0, 0, 0.25f));
        DrawRect(new Rect2(x0, y - th / 2, x1 - x0, th), new Color(1, 1, 1, 0.22f));
        DrawRect(new Rect2(x0, y - th / 2, xk - x0, th), new Color(cream, 0.95f));
        DrawCircle(new Vector2(xk, y), (drag ? 10 : 7) * u, cream);
        int px = (int)(19 * u); double shown = f * End;
        string a = Fmt(shown), b = Fmt(End);
        DrawString(font, new Vector2(x0 - 16 * u - font.GetStringSize(a, HorizontalAlignment.Left, -1, px).X, y + 6 * u), a, HorizontalAlignment.Left, -1, px, new Color(1, 1, 1, 0.8f));
        DrawString(font, new Vector2(x1 + 16 * u, y + 6 * u), b, HorizontalAlignment.Left, -1, px, new Color(1, 1, 1, 0.6f));
    }
}
