using Godot;
using System;
using System.Runtime.InteropServices;

// Short movements: opening at the start, fading out on exit, the ring from a pressed button, calm on pause. At rest they send nothing to the GPU.
public partial class Main
{
    WelcomeLayer welcome; float wakeT, waveT = -1, calm; double byeAt; bool under; const float WakeSec = 1.9f;
    static readonly StringName waveAt = "wave_at", underN = "under"; Godot.Collections.Array<Node> parts; float[] partA; public static string DemoUnder;
    [DllImport("user32", CharSet = CharSet.Unicode, EntryPoint = "SystemParametersInfoW")] static extern bool Spi(int a, int n, System.Text.StringBuilder s, int f);
    [DllImport("user32")] static extern int GetSysColor(int i);
    // The picture that Windows itself shows, cut like Windows does ("fill"). It is in memory only while the wallpaper opens or closes.
    void Under()
    {
        under = true; Image img = null; string path = DemoUnder;
        try
        {
            if (!demo) { var b = new System.Text.StringBuilder(520); if (Spi(0x73, 520, b, 0)) path = b.ToString(); }
            if (!string.IsNullOrEmpty(path) && System.IO.File.Exists(path) && new System.IO.FileInfo(path).Length < 60_000_000)
            {
                var d = System.IO.File.ReadAllBytes(path); img = new Image(); var e = d.Length < 4 ? Error.Failed : d[0] == 0xFF ? img.LoadJpgFromBuffer(d) : d[0] == 0x89 ? img.LoadPngFromBuffer(d) : d[0] == 'B' ? img.LoadBmpFromBuffer(d) : Error.Failed; if (e != Error.Ok || img.IsEmpty()) img = null;
            }
            if (img != null) { int w = img.GetWidth(), h = img.GetHeight(); float a = Size.X / Size.Y; int cw = Math.Clamp((int)(h * a), 1, w), ch = Math.Clamp((int)(w / a), 1, h); img = img.GetRegion(new Rect2I((w - cw) / 2, (h - ch) / 2, cw, ch)); if (cw > Size.X) img.Resize((int)Size.X, (int)Size.Y, Image.Interpolation.Bilinear); }
        }
        catch (Exception e) { GD.Print("ordinary wallpaper: " + e.Message); img = null; }
        if (img == null) { int c = demo ? 0 : GetSysColor(1); img = Image.CreateEmpty(1, 1, false, Image.Format.Rgb8); img.Fill(Color.Color8((byte)c, (byte)(c >> 8), (byte)(c >> 16))); }   // a plain colour instead of a picture
        mat.SetShaderParameter(underN, ImageTexture.CreateFromImage(img));
    }
    // x, y in the pixels of a 1080-high screen, x from the centre
    void Wave(float x, float y) { waveT = 0; mat.SetShaderParameter(waveAt, new Vector2(0.5f + x * Size.Y / 1080f / Size.X, y / 1080f)); }
    void Moments(float dt)
    {
        if (byeAt != 0) return; dt = Math.Min(dt, 0.05f);   // a long first frame must not swallow the beginning
        if (wakeT < WakeSec + 0.6f)
        {
            if (!under) Under(); wakeT += dt; float k = Math.Clamp(wakeT / WakeSec, 0, 1); Put(uWake, k >= 1 ? 1 : k * k * (3 - 2 * k) * 0.55f + k * 0.45f);
            Enter(dock, new Vector2(0, 90), (wakeT - 0.35f) / 0.9f); Enter(clock, new Vector2(-70, 0), (wakeT - 0.95f) / 0.9f, false);
        }
        else if (under) { under = false; mat.SetShaderParameter(underN, default); }
        if (waveT >= 0) { waveT += dt / 1.15f; if (waveT >= 1) waveT = -1; Put(uWave, waveT < 0 ? 0 : 0.02f + 0.98f * Ui.Ease(waveT) * 0.75f + 0.245f * waveT); }
        calm = Mathf.MoveToward(calm, !playing && !noMusic ? 1 : 0, dt * 1.6f); Put(uCalm, calm * calm * (3 - 2 * calm));
    }
    // slides to its place; ends exactly at zero, because the bridge checks clicks by the fixed geometry
    void Enter(Control c, Vector2 from, float k, bool fade = true) { k = Math.Clamp(k, 0, 1); float e = 1 - MathF.Pow(1 - k, 4), u = Size.Y / 1080f; c.Position = k >= 1 ? Vector2.Zero : from * u * (1 - e); if (fade) c.Modulate = new Color(1, 1, 1, Math.Min(1, k * 2.2f)); else c.SelfModulate = new Color(1, 1, 1, Math.Min(1, k * 1.6f)); }
    // on exit the picture closes into the player button and the ordinary wallpaper stays
    void Bye()
    {
        if (gamePaused) { GetTree().Quit(); return; }   // nobody sees it
        if (parts == null) { Under(); parts = GetChildren(); partA = new float[parts.Count]; for (int i = 0; i < partA.Length; i++) partA[i] = parts[i] is CanvasItem c ? c.Modulate.A : 0; byeAt = Time.GetTicksMsec(); Engine.MaxFps = 60; }
        float k = Math.Clamp((float)((Time.GetTicksMsec() - byeAt) / 650), 0, 1), a = Math.Max(0, 1 - k * 2.6f); Put(uWake, (1 - k * k * (3 - 2 * k)) * 0.9f);
        for (int i = 1; i < partA.Length; i++) if (parts[i] is CanvasItem c && c != dock) c.Modulate = new Color(1, 1, 1, partA[i] * a);   // 0 is the picture itself
        float d = Math.Clamp(k * 1.5f - 0.4f, 0, 1); dock.Modulate = new Color(1, 1, 1, partA[parts.IndexOf(dock)] * (1 - d)); dock.Position = new Vector2(0, 60 * d * d);
        if (k >= 1) GetTree().Quit();
    }
}

// Shown once, the first time the wallpaper is seen: the mark, the name and what to do next.
public partial class WelcomeLayer : Control
{
    static readonly System.Collections.Generic.Dictionary<string, (string a, string b)> Say = new()
    {
        ["en"] = ("Play any song", "The wallpaper comes alive with it. The controls are down here"), ["ru"] = ("Включите любую песню", "Обои оживут вместе с ней. Управление внизу экрана"), ["uz"] = ("Istalgan qo‘shiqni yoqing", "Fon rasmi u bilan jonlanadi. Boshqaruv pastda"),
        ["tr"] = ("Bir şarkı açın", "Duvar kağıdı onunla canlanır. Kontroller aşağıda"), ["es"] = ("Pon cualquier canción", "El fondo cobra vida con ella. Los controles están abajo"), ["de"] = ("Spiel einen Song ab", "Der Hintergrund erwacht mit ihm. Die Steuerung ist unten"), ["fr"] = ("Lancez une chanson", "Le fond d’écran s’anime avec elle. Les commandes sont en bas"),
    };
    float t = -1; string lang = "en"; const float Len = 7.2f; public Color Neon = Colors.White; public bool On => t >= 0 && t < Len - 0.6f;
    public void Start(string l) { lang = Say.ContainsKey(l) ? l : "en"; t = 0; }
    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Process(double d) { if (t < 0) return; t += (float)Math.Min(d, 0.05); if (t > Len) t = -1; QueueRedraw(); }
    static float K(float t, float from, float len) => Ui.Ease((t - from) / len);
    // the mark of the program: a disc in the colours of a sunset with an open ring, the same as in the tray and in the installer
    public static void Mark(CanvasItem c, Vector2 o, float r, float ring, float a, float turn)
    {
        const int N = 64; var p = new Vector2[N]; var col = new Color[N];
        for (int i = 0; i < N; i++) { float an = i / (float)N * Mathf.Tau; p[i] = o + new Vector2(MathF.Cos(an), MathF.Sin(an)) * r; float k = Math.Clamp(0.5f + 0.5f * MathF.Cos(an - 1.05f), 0, 1); col[i] = Ui.A(new Color(1f, 0.78f, 0.47f).Lerp(new Color(0.55f, 0.27f, 0.80f), k), a); }
        c.DrawPolygon(p, col); c.DrawArc(o, r, 0, Mathf.Tau, 72, Ui.A(new Color(0.8f, 0.55f, 0.65f), 0.35f * a), 1.5f, true);
        if (ring > 0) { float w = r * 0.17f, a0 = Mathf.DegToRad(200) + turn, a1 = a0 + Mathf.DegToRad(280) * ring; var ink = new Color(1, 1, 1, 0.95f * a); c.DrawArc(o, r * 0.5f, a0, a1, 48, ink, w, true); foreach (var x in new[] { a0, a1 }) c.DrawCircle(o + new Vector2(MathF.Cos(x), MathF.Sin(x)) * r * 0.5f, w / 2, ink, true, -1, true); }
    }
    public override void _Draw()
    {
        if (t < 0) return; float u = Size.Y / 1080f, cx = Size.X / 2, outK = Math.Clamp((t - (Len - 0.7f)) / 0.7f, 0, 1), a = 1 - outK * outK, up = -30 * u * outK * outK;
        float m = K(t, 0.1f, 0.8f), r = 74 * u * (0.6f + 0.4f * m) * (1 + 0.02f * MathF.Sin(t * 2.4f)); var o = new Vector2(cx, 330 * u + up);
        for (int i = 0; i < 3; i++) { float k = (t - 0.35f - i * 0.28f) / 1.6f; if (k is > 0 and < 1) DrawArc(o, r + 230 * u * Ui.Ease(k), 0, Mathf.Tau, 80, Ui.A(new Color(1, 0.72f, 0.62f), 0.35f * (1 - k) * a), 2.5f * u * (1 - k) + 0.5f, true); }
        Mark(this, o, r, K(t, 0.45f, 1.1f), m * a, -2.2f * (1 - K(t, 0.45f, 1.4f)));
        const string name = "Paperwall"; float px = 104 * u, x = cx - Ui.W(Ui.Bold, name, px) / 2;
        for (int i = 0; i < name.Length; i++)
        {
            float k = Math.Clamp((t - 0.75f - i * 0.055f) / 0.75f, 0, 1), e = 1 - MathF.Pow(1 - k, 4); if (k > 0) DrawString(Ui.Bold, new Vector2(x + Ui.W(Ui.Bold, name[..i], px), 540 * u + 46 * u * (1 - e) + up), name[i].ToString(), HorizontalAlignment.Left, -1, (int)px, Ui.A(Ui.Text, Math.Min(1, k * 1.8f) * a));
        }
        var (s1, s2) = Say[lang]; Line(Ui.Semi, s1, 36, 622, 1.7f); Line(Ui.Semi, s2, 23, 668, 1.95f, 0.62f);
        void Line(Font f, string s, float size, float y, float at, float op = 0.95f) { float k = K(t, at, 0.8f); if (k > 0) DrawString(f, new Vector2(cx - Ui.W(f, s, size * u) / 2, (y + 18 * (1 - k)) * u + up), s, HorizontalAlignment.Left, -1, (int)(size * u), Ui.A(Ui.Text, op * k * a)); }
        // light dots run down to the player button
        for (int i = 0; i < 4; i++) { float k = ((t - 2.6f) * 0.75f + i * 0.25f) % 1f; if (t > 2.6f) DrawCircle(new Vector2(cx, (720 + 150 * k) * u), 3.2f * u, new Color(1, 1, 1, MathF.Sin(k * MathF.PI) * 0.55f * a * Math.Min(1, (t - 2.6f) * 2)), true, -1, true); }
    }
}
