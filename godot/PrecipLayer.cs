using Godot;
using System;

// Осадки по реальной погоде: снег, дождь, туман. Лёгкие частицы, рисуются прямо на холсте.
public partial class PrecipLayer : Control
{
    public int Code = -1; public bool Enabled = true; public float Bass;
    struct P { public float X, Y, V, S, Ph; }
    P[] p = new P[0]; string mode = ""; readonly Random rnd = new(); Texture2D soft = null!; double fogT;
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        var g = new Gradient { Colors = new[] { new Color(1, 1, 1, 0.5f), new Color(1, 1, 1, 0) }, Offsets = new[] { 0f, 1f } };
        soft = new GradientTexture2D { Gradient = g, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f), Width = 128, Height = 128 };
    }
    static string ModeOf(int c) => c switch { >= 71 and <= 77 or 85 or 86 => "snow", >= 51 and <= 67 or >= 80 and <= 82 or >= 95 => "rain", 45 or 48 => "fog", _ => "" };
    void Reset(string m)
    {
        mode = m; int n = m == "snow" ? 150 : m == "rain" ? 170 : 0; p = new P[n];
        for (int i = 0; i < n; i++) p[i] = new P { X = (float)rnd.NextDouble(), Y = (float)rnd.NextDouble(), V = 0.5f + (float)rnd.NextDouble(), S = 0.5f + (float)rnd.NextDouble(), Ph = (float)rnd.NextDouble() * 6.28f };
    }
    public override void _Process(double delta)
    {
        var m = Enabled ? ModeOf(Code) : ""; if (m != mode) { Reset(m); QueueRedraw(); } if (mode == "") return;
        float dt = (float)delta, ms = (float)Time.GetTicksMsec();
        for (int i = 0; i < p.Length; i++)
        {
            ref P q = ref p[i];
            if (mode == "snow") { q.Y += q.V * 0.045f * dt; q.X += MathF.Sin(q.Ph + ms * 0.0007f) * 0.004f * dt; }
            else { q.Y += q.V * 0.9f * dt; q.X -= 0.12f * dt * q.V; }
            if (q.Y > 1.02f) { q.Y = -0.02f; q.X = (float)rnd.NextDouble(); }
            if (q.X < -0.02f) q.X += 1.04f; if (q.X > 1.02f) q.X -= 1.04f;
        }
        fogT += dt; QueueRedraw();
    }
    public override void _Draw()
    {
        float W = Size.X, H = Size.Y, u = H / 1080f;
        if (mode == "snow") foreach (var q in p) { float r = (1.5f + 3.5f * q.S) * u; DrawCircle(new Vector2(q.X * W, q.Y * H), r, new Color(1, 1, 1, 0.35f + 0.4f * q.S * 0.5f)); }
        else if (mode == "rain") foreach (var q in p) { var a = new Vector2(q.X * W, q.Y * H); DrawLine(a, a + new Vector2(-6, 18) * u * (0.6f + q.S * 0.6f), new Color(0.8f, 0.88f, 1f, 0.22f + 0.2f * q.S), 1.2f * u); }
        else if (mode == "fog")
            for (int i = 0; i < 5; i++)
            {
                float t = (float)fogT * 0.02f + i * 1.7f, sz = H * (0.9f + 0.25f * (i % 3)), x = W * (0.5f + 0.55f * MathF.Sin(t * 0.7f + i)) - sz / 2, y = H * (0.5f + 0.25f * MathF.Cos(t * 0.5f + i * 2f)) - sz / 2;
                DrawTextureRect(soft, new Rect2(x, y, sz * 1.6f, sz), false, new Color(0.85f, 0.88f, 0.95f, 0.26f));
            }
    }
}

