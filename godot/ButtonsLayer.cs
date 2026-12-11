using Godot;
using System;

// Кнопки ⏮ ⏯ ⏭ на обоях. Клики ловит мост (мышь под иконками окно не получает); положение — те же доли экрана, что в Buttons.cs
public partial class ButtonsLayer : Control
{
    public const double CX = 0.5, CY = 0.885, GAP = 0.0531, R = 0.0182;
    public bool Playing; public Color Tint = Colors.White; public long BtnAt; public int Btn; long seenAt; double flashStart = -1; int flashBtn;
    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Process(double delta)
    {
        if (BtnAt != seenAt) { seenAt = BtnAt; flashStart = Time.GetTicksMsec(); flashBtn = Btn; }
        QueueRedraw();
    }
    public override void _Draw()
    {
        float W = Size.X, H = Size.Y, r = (float)(R * W);
        var cream = new Color(0.96f, 0.93f, 0.86f);
        for (int i = 0; i < 3; i++)
        {
            var c = new Vector2((float)((CX + (i - 1) * GAP) * W), (float)(CY * H));
            float f = flashStart > 0 && flashBtn == i + 1 ? Math.Max(0, 1 - (float)((Time.GetTicksMsec() - flashStart) / 350)) : 0;
            float rr = r * (1 + 0.12f * f);
            DrawCircle(c, rr, new Color(0, 0, 0, 0.30f + 0.25f * f));
            DrawArc(c, rr, 0, Mathf.Tau, 48, new Color(cream, 0.28f + 0.6f * f), 2f, true);
            var ic = new Color(cream, 0.85f + 0.15f * f); float u = r * 0.38f;
            if (i == 1)
            {
                if (Playing) { DrawRect(new Rect2(c.X - u * 0.75f, c.Y - u, u * 0.55f, u * 2), ic); DrawRect(new Rect2(c.X + u * 0.2f, c.Y - u, u * 0.55f, u * 2), ic); }
                else DrawColoredPolygon(new[] { c + new Vector2(-u * 0.6f, -u), c + new Vector2(u * 0.95f, 0), c + new Vector2(-u * 0.6f, u) }, ic);
            }
            else
            {
                float s = i == 0 ? 1 : -1;   // ⏮ влево (остриё слева, полоса слева), ⏭ вправо
                DrawColoredPolygon(new[] { c + new Vector2(s * u * 0.8f, -u * 0.9f), c + new Vector2(-s * u * 0.1f, 0), c + new Vector2(s * u * 0.8f, u * 0.9f) }, ic);
                DrawColoredPolygon(new[] { c + new Vector2(s * u * 0.1f, -u * 0.9f), c + new Vector2(-s * u * 0.8f, 0), c + new Vector2(s * u * 0.1f, u * 0.9f) }, ic);
                DrawRect(new Rect2(c.X + (s > 0 ? -u * 0.75f - u * 0.18f : u * 0.75f), c.Y - u * 0.9f, u * 0.18f, u * 1.8f), ic);
            }
        }
    }
}

