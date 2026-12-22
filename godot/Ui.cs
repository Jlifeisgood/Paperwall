using Godot;
using System;
using System.Collections.Generic;

// Shared look: one palette, one type family, a few drawing helpers. Sizes are given in pixels of a 1080-high screen and multiplied by u = H / 1080.
public static class Ui
{
    public static readonly Color Text = new(0.97f, 0.97f, 0.985f), Glass = new(0.045f, 0.045f, 0.065f);
    // every font object keeps its own copy of the file and glyph textures (the emoji file alone is 12 MB), so equal ones are shared
    static readonly Dictionary<string, SystemFont> fonts = new(); static readonly SystemFont emoji = new() { FontNames = new[] { "Segoe UI Emoji" } };
    public static SystemFont F(int w, params string[] n)
    {
        string k = w + string.Join("|", n); if (fonts.TryGetValue(k, out var f)) return f;
        f = new SystemFont { FontNames = n, FontWeight = w, Antialiasing = TextServer.FontAntialiasing.Gray }; f.Fallbacks = new Godot.Collections.Array<Font> { emoji }; return fonts[k] = f;
    }
    public static readonly Font Bold = F(700, "Segoe UI Variable Display", "Segoe UI"), Semi = F(600, "Segoe UI Variable Text", "Segoe UI Semibold", "Segoe UI"), Light = F(300, "Segoe UI Variable Display", "Segoe UI Light", "Segoe UI");
    public static Color A(Color c, float a) => new(c.R, c.G, c.B, a);
    // accent for controls and marks: the cover colour, lifted so that it is readable on dark glass
    public static Color Accent(Color neon) => new(0.28f + 0.72f * neon.R, 0.28f + 0.72f * neon.G, 0.28f + 0.72f * neon.B);
    public static float Ease(float k) => 1 - MathF.Pow(1 - Math.Clamp(k, 0, 1), 3);
    public static float W(Font f, string t, float px) => f.GetStringSize(t, HorizontalAlignment.Left, -1, (int)MathF.Max(4, px)).X;
    public static string Fit(Font f, string t, float px, float max) { t = t.Trim(); if (W(f, t, px) <= max) return t; while (t.Length > 1 && W(f, t + "…", px) > max) t = t[..^1].TrimEnd(); return t + "…"; }
    public static void Pill(CanvasItem c, Rect2 r, Color fill, float radius, Color? border = null, int shadow = 0, float shadowA = 0.35f)
    {
        var sb = new StyleBoxFlat { BgColor = fill, ShadowSize = shadow, ShadowColor = new Color(0, 0, 0, shadow > 0 ? shadowA : 0), CornerDetail = 10 }; sb.SetCornerRadiusAll((int)MathF.Min(radius, MathF.Min(r.Size.X, r.Size.Y) / 2));
        if (border != null) { sb.SetBorderWidthAll(1); sb.BorderColor = border.Value; }
        c.DrawStyleBox(sb, r);
    }
    public static void Tex(CanvasItem c, Texture2D t, Vector2[] pts, Vector2[] uv, float a) => c.DrawPolygon(pts, new[] { new Color(1, 1, 1, a) }, uv, t);
    // picture with rounded corners
    public static void Cover(CanvasItem c, Texture2D t, Rect2 r, float rad, float a)
    {
        if (t == null) { Pill(c, r, new Color(1, 1, 1, 0.08f * a), rad); return; }
        var p = new List<Vector2>(); var uv = new List<Vector2>();
        for (int q = 0; q < 4; q++)
        {
            var o = new Vector2(q is 0 or 3 ? r.Position.X + rad : r.End.X - rad, q < 2 ? r.Position.Y + rad : r.End.Y - rad);
            for (int i = 0; i <= 8; i++) { float an = MathF.PI + q * MathF.PI / 2 + i / 8f * MathF.PI / 2; var v = o + new Vector2(MathF.Cos(an), MathF.Sin(an)) * rad; p.Add(v); uv.Add((v - r.Position) / r.Size); }
        }
        Tex(c, t, p.ToArray(), uv.ToArray(), a);
    }
    // round picture, turned by "rot"
    public static void Disc(CanvasItem c, Texture2D t, Vector2 o, float rad, float rot, float a)
    {
        if (t == null) { c.DrawCircle(o, rad, new Color(1, 1, 1, 0.1f * a)); return; }
        var p = new Vector2[56]; var uv = new Vector2[56];
        for (int i = 0; i < 56; i++) { float an = i / 56f * Mathf.Tau; p[i] = o + new Vector2(MathF.Cos(an + rot), MathF.Sin(an + rot)) * rad; uv[i] = new Vector2(0.5f + MathF.Cos(an) * 0.5f, 0.5f + MathF.Sin(an) * 0.5f); }
        Tex(c, t, p, uv, a);
    }
}
