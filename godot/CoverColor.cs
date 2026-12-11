using Godot;
using System;

// Определение цвета обложки: средний цвет для фона, «акцентный» (яркие насыщенные пиксели) для неона,
// и признак «чёрно-белая обложка» — тогда всё остаётся нейтральным (чёрный, белый, серый), без выдуманных оттенков.
public partial class Main
{
    float coverSat; bool mono;
    void AnalyzeCover(Image img)
    {
        var small = (Image)img.Duplicate(); small.Resize(24, 24, Image.Interpolation.Bilinear);
        double ar = 0, ag = 0, ab = 0, wr = 0, wg = 0, wb = 0, ws = 0, satv = 0; int n = 0;
        for (int y = 0; y < 24; y++)
            for (int x = 0; x < 24; x++)
            {
                var c = small.GetPixel(x, y); float mx = Mathf.Max(c.R, Mathf.Max(c.G, c.B)), mn = Mathf.Min(c.R, Mathf.Min(c.G, c.B));
                float s = mx <= 0.001f ? 0 : (mx - mn) / mx, w = s * s * mx;
                ar += c.R; ag += c.G; ab += c.B; wr += c.R * w; wg += c.G * w; wb += c.B * w; ws += w; satv += s * mx; n++;
            }
        tintTarget = new Color((float)(ar / n), (float)(ag / n), (float)(ab / n));
        coverSat = (float)(satv / n);                 // насыщенность, взвешенная по яркости: тёмный «шум» не считается
        mono = coverSat < 0.12f;
        if (mono) neonTarget = new Color(0.9f, 0.9f, 0.92f);
        else
        {
            // акцент — среднее по самым насыщенным и светлым пикселям; яркость доводим до максимума, насыщенность оставляем
            var acc = ws > 1e-4 ? new Color((float)(wr / ws), (float)(wg / ws), (float)(wb / ws)) : tintTarget;
            float mx = Mathf.Max(acc.R, Mathf.Max(acc.G, Mathf.Max(acc.B, 0.01f)));
            float r = acc.R / mx, g = acc.G / mx, b = acc.B / mx, lo = Mathf.Min(r, Mathf.Min(g, b)) * 0.3f;
            var vivid = new Color(r - lo, g - lo, b - lo);
            // слабая насыщенность — ближе к нейтральному, а не к выдуманному цвету
            float k = Mathf.Clamp((coverSat - 0.12f) / 0.25f, 0.25f, 1f);
            neonTarget = new Color(0.9f, 0.9f, 0.92f).Lerp(vivid, k);
        }
        foreach (var s in styles.Values) s.Mono = mono;
        mat.SetShaderParameter("cover_sat", coverSat);
        GD.Print($"цвет обложки: насыщенность {coverSat:F2}, {(mono ? "чёрно-белая" : "цветная")}");
    }
}
