using Godot;
using System;

// Часы, дата и погода города из настроек (левый верхний угол, правее колонок значков)
public partial class ClockLayer : Control
{
    public string Lang = "en"; public string City = ""; public double Temp = -999; public int Code = -1; Font thin = null!, med = null!; public Color Tint = Colors.White; public bool Show = true, Dark;
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        thin = new SystemFont { FontNames = new[] { "Segoe UI Light", "Segoe UI" }, FontWeight = 200, Antialiasing = TextServer.FontAntialiasing.Gray };
        med = new SystemFont { FontNames = new[] { "Segoe UI Semibold", "Segoe UI" }, FontWeight = 600, Antialiasing = TextServer.FontAntialiasing.Gray };
    }
    float Spaced(string t, Font f, int px, Vector2 p, float sp, Color c) { foreach (var ch in t) { var s = ch.ToString(); DrawString(f, p, s, HorizontalAlignment.Left, -1, px, c); p.X += f.GetStringSize(s, HorizontalAlignment.Left, -1, px).X + sp; } return p.X; }
    public override void _Process(double delta) { if (Show) QueueRedraw(); }
    public override void _Draw()
    {
        if (!Show) return;
        float H = Size.Y, u = H / 1080f; var now = Time.GetDatetimeDictFromSystem(false);
        string hm = $"{(int)now["hour"]:00}:{(int)now["minute"]:00}";
        var org = new Vector2(215 * u, 112 * u);
        var shadow = Dark ? new Color(1, 1, 1, 0.55f) : new Color(0, 0, 0, 0.45f); var fg = Dark ? new Color(0.07f, 0.08f, 0.11f, 0.95f) : new Color(1, 1, 1, 0.92f); var fg2 = Dark ? new Color(0.07f, 0.08f, 0.11f, 0.8f) : new Color(1, 1, 1, 0.78f); var fg3 = Dark ? new Color(0.07f, 0.08f, 0.11f, 0.7f) : new Color(1, 1, 1, 0.6f);
        DrawString(thin, org + new Vector2(0, 3 * u), hm, HorizontalAlignment.Left, -1, (int)(100 * u), shadow);
        DrawString(thin, org, hm, HorizontalAlignment.Left, -1, (int)(100 * u), fg);
        int wd = (int)now["weekday"], day = (int)now["day"], mo = (int)now["month"];
        float x = Spaced(Loc.Day(Lang, wd), med, (int)(21 * u), org + new Vector2(0, 58 * u), 7 * u, new Color(0.95f, 0.25f, 0.28f, 0.95f));
        Spaced($"  ·  {Loc.Date(Lang, day, mo)}", med, (int)(21 * u), new Vector2(x, org.Y + 58 * u), 7 * u, fg2);
        if (Temp > -900)
        {
            string w = $"{(Temp > 0 ? "+" : Temp < 0 ? "−" : "")}{Math.Abs((int)Math.Round(Temp))}°  ·  {Loc.Weather(Lang, Code)}" + (City != "" ? $"  ·  {City}" : "");
            Spaced(w, med, (int)(18 * u), org + new Vector2(0, 100 * u), 6 * u, fg3);
        }
    }
}





