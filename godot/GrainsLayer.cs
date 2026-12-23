using Godot;
using System;
using System.Linq;

// ---------- grains: the cover is made of 40 000 grains with depth; songs flow into each other, every sung word sends a wave through them ----------
// All the movement is computed by the video card (shaders/grains.gdshader), here only a few numbers per frame are sent.
public partial class GrainsLayer : LineStyle
{
    public static float Clock, Drop;
    const int Cols = 180, Total = 40000;
    Font font; MultiMeshInstance2D cloud; ShaderMaterial m; Texture2D now, old; float morph = 1, side = -1, cy, wx = 0.5f, wy = 0.7f, wForce; double wAt = -1e6; int seen = -1, seenLine = -1; Vector2 sized; Vector3 box, shownBox;
    static readonly StringName nCover = "cover", nPrev = "cover_prev", nT = "t", nMorph = "morph", nLow = "low", nHigh = "high", nDrop = "drop", nWord = "word", nNeon = "neon", nCentre = "centre", nSide = "side", nScreen = "screen", nText = "text_box";
    public override void _Ready() { base._Ready(); font = MakeFont(800, "Segoe UI Variable Display", "Segoe UI"); Still.Add(this, true, c => c.DrawRect(new Rect2(0, 0, c.Size.X, c.Size.Y), new Color(0.008f, 0.008f, 0.016f, 0.76f))); }
    void Build()
    {   // made when the mode is shown for the first time: until then it takes no memory
        var quad = new ArrayMesh(); var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = new Vector2[] { new(0, 0), new(1, 0), new(1, 1), new(0, 1) }; a[(int)Mesh.ArrayType.TexUV] = new Vector2[] { new(0, 0), new(1, 0), new(1, 1), new(0, 1) }; a[(int)Mesh.ArrayType.Index] = new[] { 0, 1, 2, 0, 2, 3 };
        quad.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform2D, Mesh = quad, InstanceCount = Total }; var buf = new float[Total * 8]; for (int i = 0; i < Total; i++) buf[i * 8] = buf[i * 8 + 5] = 1; mm.Buffer = buf;
        m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/grains.gdshader") }; m.SetShaderParameter("cols", Cols); m.SetShaderParameter("total", Total);
        cloud = new MultiMeshInstance2D { Multimesh = mm, Material = m, ShowBehindParent = true }; AddChild(cloud);
        RenderingServer.CanvasItemSetCustomRect(cloud.GetCanvasItem(), true, new Rect2(-4000, -4000, 16000, 12000));   // the shader moves the grains, so the engine must not decide by itself that they are off the screen
        now = Cover; m.SetShaderParameter(nCover, now); m.SetShaderParameter(nPrev, now);
    }
    static float Avg(int a, int b) { float s = 0; for (int i = a; i <= b; i++) s += Bands[i]; return s / (b - a + 1); }
    public override void _Draw()
    {
        if (cloud == null) Build(); int upto = Follow(); float W = Size.X, H = Size.Y; bool lyr = Engine?.Lines != null; var acc = Ui.Accent(Neon);
        if (sized != Size) { sized = Size; m.SetShaderParameter(nScreen, Size); }
        if (Cover != now)
        {   // caught in the middle: go on from the same place, the grains never jump
            if (morph >= 0.5f) { old = now; morph = morph >= 1 ? 0 : 1 - morph; m.SetShaderParameter(nPrev, old); }
            now = Cover; m.SetShaderParameter(nCover, now);
        }
        if (morph < 1) { morph = Math.Min(1, morph + Dt / 2.6f); if (morph >= 1) { old = null; m.SetShaderParameter(nPrev, now); } m.SetShaderParameter(nMorph, morph); }
        float toSide = lyr ? 0.52f : 0.60f, toY = lyr ? 0.335f : 0.37f; if (side < 0) { side = toSide; cy = toY; } float k = 1 - MathF.Exp(-Dt * 2); side += (toSide - side) * k; cy += (toY - cy) * k;
        m.SetShaderParameter(nSide, side * (1 + 0.025f * Beat)); m.SetShaderParameter(nCentre, new Vector2(0.5f, cy)); m.SetShaderParameter(nT, Clock); m.SetShaderParameter(nDrop, Drop); m.SetShaderParameter(nNeon, new Vector3(acc.R, acc.G, acc.B));
        m.SetShaderParameter(nLow, new Vector4(Avg(0, 1), Avg(2, 3), Avg(4, 6), Avg(7, 10))); m.SetShaderParameter(nHigh, new Vector4(Avg(11, 14), Avg(15, 19), Avg(20, 25), Avg(26, 31)));
        if (!lyr) { TitleCard(W, H); box = new Vector3(0.765f, 0.05f, 0.3f); }
        else if (Cur != null) Words(upto, W, H, acc);
        else box = Vector3.Zero;
        shownBox = shownBox.Lerp(box, 1 - MathF.Exp(-Dt * 6)); m.SetShaderParameter(nText, shownBox);
        m.SetShaderParameter(nWord, new Vector4(wx, wy, (float)Math.Min(9, (Now - wAt) / 1000), wForce));
    }
    void Words(int upto, float W, float H, Color acc)
    {
        var w = Cur.Select(q => q.Text).ToList(); var (fs, at, wd) = Wrap(font, w, MathF.Round(H * 0.074f), W * 0.82f, 2); float lh = fs * 1.18f, y0 = H * 0.715f - (wd.Count - 1) * lh / 2; box = new Vector3(0.715f - 0.35f * fs / H, 0.62f * lh * wd.Count / H, wd.Max() / W / 2);
        foreach (var (i, x, row) in at)
        {
            float s = Since(i), k = i <= upto ? Ui.Ease(s / 0.22f) : 0, ww = Tw(font, w[i], fs), fresh = i <= upto ? MathF.Exp(-4.5f * s) : 0; var p = new Vector2((W - wd[row]) / 2 + x, y0 + row * lh);
            if (i == upto && (seen != i || seenLine != LineNo)) { seen = i; seenLine = LineNo; wAt = Now; wx = (p.X + ww / 2) / W; wy = (p.Y - fs * 0.35f) / H; wForce = 0.55f + 0.45f * Math.Clamp(w[i].Length / 7f, 0, 1); }
            float z = 1 + 0.10f * fresh; DrawSetTransform(new Vector2(p.X + ww / 2, p.Y - fs * 0.35f), 0, new Vector2(z, z)); var o = new Vector2(-ww / 2, fs * 0.35f - (1 - k) * fs * 0.06f);
            if (fresh > 0.03f) DrawStringOutline(font, o, w[i], HorizontalAlignment.Left, -1, (int)fs, (int)(fs * 0.22f), Ui.A(acc, 0.20f * fresh * Fade));
            DrawStringOutline(font, o + new Vector2(0, fs * 0.03f), w[i], HorizontalAlignment.Left, -1, (int)fs, (int)(fs * 0.10f), new Color(0, 0, 0, 0.42f * Fade));
            T(font, w[i], fs, o, Ui.A(Ui.Text.Lerp(acc, Math.Clamp(fresh * 1.1f, 0, 0.8f)), (0.34f + 0.66f * k) * Fade));
        }
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
    void TitleCard(float W, float H)
    {
        string t = Title.Trim(); float px = MathF.Round(H * 0.056f); while (px > H * 0.03f && Tw(font, t, px) > W * 0.8f) px -= 2; t = Ui.Fit(font, t, px, W * 0.8f); TS(font, t, px, new Vector2((W - Tw(font, t, px)) / 2, H * 0.755f), Ui.Text, px * 0.04f);
        string ar = Ui.Fit(Ui.Semi, Artist, H * 0.026f, W * 0.6f); T(Ui.Semi, ar, H * 0.026f, new Vector2((W - Tw(Ui.Semi, ar, H * 0.026f)) / 2, H * 0.798f), Ui.A(Ui.Text, 0.62f));
    }
}
