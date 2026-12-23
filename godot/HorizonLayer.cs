using Godot;
using System;
using System.Linq;

// ---------- horizon: the last seconds of the sound fly at the viewer as hills, the sun is the cover, the words stand over the valley ----------
public partial class HorizonLayer : LineStyle
{
    const int Rows = 60, Cols = 88; const float RowsPerSec = 13f;
    Font font; MeshInstance2D land; ColorRect sky; ShaderMaterial mL, mS; Image img; ImageTexture hist; readonly byte[] data = new byte[32 * 64]; int head; float part, turn, sunMix; Texture2D now; double wAt = -1e6; int seen = -1, seenLine = -1; Vector2 sized;
    static readonly StringName nHead = "head", nPart = "part", nSway = "sway", nNeon = "neon", nDeep = "deep", nBeat = "beat", nHit = "hit", nDrop = "drop", nT = "t", nBass = "bass", nMix = "mixp", nCover = "cover", nPrev = "cover_prev", nScreen = "screen", nRad = "rad";
    public override void _Ready() { base._Ready(); font = MakeFont(800, "Segoe UI Variable Display", "Segoe UI"); }
    void Build()
    {
        mS = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/sun.gdshader") }; sky = new ColorRect { Material = mS, ShowBehindParent = true, MouseFilter = MouseFilterEnum.Ignore }; AddChild(sky); sky.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var v = new Vector2[Rows * (Cols + 1)]; for (int r = 0; r < Rows; r++) for (int c = 0; c <= Cols; c++) v[r * (Cols + 1) + c] = new Vector2(c * 2f / Cols - 1, r);
        var ix = new int[(Rows - 1) * Cols * 6]; int n = 0; for (int r = 0; r < Rows - 1; r++) for (int c = 0; c < Cols; c++) { int a = r * (Cols + 1) + c, b = a + Cols + 1; ix[n++] = a; ix[n++] = a + 1; ix[n++] = b; ix[n++] = a + 1; ix[n++] = b + 1; ix[n++] = b; }
        var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max); arr[(int)Mesh.ArrayType.Vertex] = v; arr[(int)Mesh.ArrayType.Index] = ix; var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
        for (int r = 0; r < 64; r++) for (int i = 0; i < 32; i++) data[r * 32 + i] = (byte)(60 + 34 * MathF.Sin(i * 1.7f + r * 0.6f) * MathF.Cos(r * 0.37f - i * 0.5f));   // low hills until the first sound has come
        img = Image.CreateFromData(32, 64, false, Image.Format.R8, data); hist = ImageTexture.CreateFromImage(img); mL = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/terrain.gdshader") }; mL.SetShaderParameter("hist", hist);
        land = new MeshInstance2D { Mesh = mesh, Material = mL, ShowBehindParent = true }; AddChild(land); RenderingServer.CanvasItemSetCustomRect(land.GetCanvasItem(), true, new Rect2(-4000, -4000, 16000, 12000));
        now = Cover; mS.SetShaderParameter(nCover, now); mS.SetShaderParameter(nPrev, now);
    }
    public override void _Draw()
    {
        if (land == null) Build(); int upto = Follow(); float W = Size.X, H = Size.Y; bool lyr = Engine?.Lines != null; var acc = Ui.Accent(Neon); float bass = (Bands[1] + Bands[2] + Bands[3]) / 3;
        if (sized != Size) { sized = Size; mL.SetShaderParameter(nScreen, Size); mS.SetShaderParameter("asp", W / H); }
        if (Cover != now) { if (sunMix <= 0.5f) { mS.SetShaderParameter(nPrev, now); sunMix = 1 - sunMix; } now = Cover; mS.SetShaderParameter(nCover, now); }   // two changes in a row: no jump
        if (sunMix > 0) { sunMix = Math.Max(0, sunMix - Dt / 1.6f); mS.SetShaderParameter(nMix, sunMix); if (sunMix == 0) mS.SetShaderParameter(nPrev, now); }
        part += Dt * RowsPerSec * (Playing ? 1 : 0.25f); bool add = part >= 1; while (part >= 1) { part--; head = (head + 1) % 64; for (int i = 0; i < 32; i++) data[head * 32 + i] = (byte)Math.Clamp(Bands[i] * 255, 0, 255); }
        if (add) { img.SetData(32, 64, false, Image.Format.R8, data); hist.Update(img); }
        turn = MathF.Sin(GrainsLayer.Clock * 0.13f); var deep = Mono ? new Color(0.30f, 0.32f, 0.36f) : Color.FromHsv((Neon.H + 0.92f) % 1f, Math.Clamp(Neon.S + 0.3f, 0.55f, 0.9f), 0.62f);
        var glow = Mono ? new Color(0.86f, 0.90f, 0.98f) : Color.FromHsv(Neon.H, Math.Clamp(Neon.S * 1.25f, 0.55f, 0.88f), 1f); var vn = new Vector3(glow.R, glow.G, glow.B); var vd = new Vector3(deep.R, deep.G, deep.B); double hit = Math.Min(9, (Now - wAt) / 1000);
        mL.SetShaderParameter(nHead, (float)head); mL.SetShaderParameter(nPart, part); mL.SetShaderParameter(nSway, turn); mL.SetShaderParameter(nNeon, vn); mL.SetShaderParameter(nDeep, vd); mL.SetShaderParameter(nBeat, Beat); mL.SetShaderParameter(nHit, (float)hit); mL.SetShaderParameter(nDrop, GrainsLayer.Drop);
        mS.SetShaderParameter(nNeon, vn); mS.SetShaderParameter(nDeep, vd); mS.SetShaderParameter(nT, GrainsLayer.Clock); mS.SetShaderParameter(nBass, bass); mS.SetShaderParameter(nRad, 0.215f * (1 + 0.03f * Beat));
        if (!lyr)
        {
            string t = Title.Trim(); float px = MathF.Round(H * 0.062f); while (px > H * 0.03f && Tw(font, t, px) > W * 0.8f) px -= 2; t = Ui.Fit(font, t, px, W * 0.8f); DrawStringOutline(font, new Vector2((W - Tw(font, t, px)) / 2, H * 0.705f), t, HorizontalAlignment.Left, -1, (int)px, (int)(px * 0.16f), new Color(0, 0, 0, 0.5f)); T(font, t, px, new Vector2((W - Tw(font, t, px)) / 2, H * 0.705f), Ui.Text);
            string ar = Ui.Fit(Ui.Semi, Artist, H * 0.028f, W * 0.6f); T(Ui.Semi, ar, H * 0.028f, new Vector2((W - Tw(Ui.Semi, ar, H * 0.028f)) / 2, H * 0.755f), Ui.A(Ui.Text, 0.7f)); return;
        }
        if (Cur == null) return;
        var w = Cur.Select(q => q.Text).ToList(); var (fs, at, wd) = Wrap(font, w, MathF.Round(H * 0.080f), W * 0.80f, 2); float lh = fs * 1.16f, y0 = H * 0.70f - (wd.Count - 1) * lh / 2;
        foreach (var (i, x, row) in at)
        {   // words come from the depth of the valley
            float s = Since(i), k = i <= upto ? Ui.Ease(s / 0.26f) : 0, ww = Tw(font, w[i], fs), fresh = i <= upto ? MathF.Exp(-4.5f * s) : 0; var p = new Vector2((W - wd[row]) / 2 + x, y0 + row * lh);
            if (i == upto && (seen != i || seenLine != LineNo)) { seen = i; seenLine = LineNo; wAt = Now; }
            float z = i <= upto ? 0.95f + 0.05f * k + 0.07f * fresh : 0.95f; DrawSetTransform(new Vector2(p.X + ww / 2, p.Y - fs * 0.35f), 0, new Vector2(z, z)); var o = new Vector2(-ww / 2, fs * 0.35f);
            DrawStringOutline(font, o, w[i], HorizontalAlignment.Left, -1, (int)fs, (int)(fs * 0.20f), new Color(0.01f, 0.01f, 0.03f, 0.62f * Fade));
            if (fresh > 0.03f) DrawStringOutline(font, o, w[i], HorizontalAlignment.Left, -1, (int)fs, (int)(fs * 0.16f), Ui.A(acc, 0.30f * fresh * Fade));
            T(font, w[i], fs, o, Ui.A(Ui.Text.Lerp(acc, Math.Clamp(fresh * 1.1f, 0, 0.8f)), (0.38f + 0.62f * k) * Fade));
        }
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
}
