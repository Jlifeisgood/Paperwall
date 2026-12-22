using Godot;
using System;

// Часы, дата и погода города из настроек (левый верхний угол, правее колонок значков)
public partial class ClockLayer : Control
{
    public string Lang = "en"; public string City = ""; public double Temp = -999; public int Code = -1; public Color Tint = Colors.White; public bool Show = true, Dark;
    static readonly Font Digits = new SystemFont { FontNames = new[] { "Segoe UI Variable Display", "Segoe UI Semibold", "Segoe UI" }, FontWeight = 650, Antialiasing = TextServer.FontAntialiasing.Gray };
    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; }
    static string Cap(string s) => s.Length < 2 ? s : s[..1] + s[1..].ToLower();
    public override void _Process(double delta) { if (Show) QueueRedraw(); }
    public override void _Draw()
    {
        if (!Show) return;
        float H = Size.Y, u = H / 1080f; var now = Time.GetDatetimeDictFromSystem(false);
        string hm = $"{(int)now["hour"]:00}:{(int)now["minute"]:00}"; var org = new Vector2(215 * u, 132 * u); float px = 118 * u;
        var fg = Dark ? new Color(0.07f, 0.08f, 0.11f) : Ui.Text; var accent = Dark ? fg : Ui.Accent(Tint);
        DrawString(Digits, org + new Vector2(0, 4 * u), hm, HorizontalAlignment.Left, -1, (int)px, Dark ? new Color(1, 1, 1, 0.5f) : new Color(0, 0, 0, 0.35f));
        DrawString(Digits, org, hm, HorizontalAlignment.Left, -1, (int)px, Ui.A(fg, 0.97f));
        string date = Loc.Date(Lang, (int)now["day"], (int)now["month"]); date = Lang is "en" ? Cap(date) : Lang is "de" or "tr" ? string.Join(" ", Array.ConvertAll(date.Split(' '), Cap)) : date.ToLower();
        string day = Cap(Loc.Day(Lang, (int)now["weekday"])) + ", "; float dp = 27 * u; var p = org + new Vector2(5 * u, 46 * u);
        DrawString(Ui.Semi, p, day, HorizontalAlignment.Left, -1, (int)dp, accent); DrawString(Ui.Semi, p + new Vector2(Ui.W(Ui.Semi, day + " ", dp) - Ui.W(Ui.Semi, " ", dp) * 0.2f, 0), date, HorizontalAlignment.Left, -1, (int)dp, Ui.A(fg, 0.85f));
        if (Temp <= -900) return;
        // weather capsule
        string t = $"{(Temp >= 0.5 ? "+" : Temp <= -0.5 ? "−" : "")}{Math.Abs((int)Math.Round(Temp))}°", w = Cap(Loc.Weather(Lang, Code)) + (City != "" ? $"  ·  {City}" : ""); float tp = 23 * u, wp = 18 * u, tw = Ui.W(Ui.Bold, t, tp), ww = Ui.W(Ui.Semi, w, wp);
        var r = new Rect2(org + new Vector2(2 * u, 70 * u), new Vector2(tw + ww + 50 * u, 44 * u)); Ui.Pill(this, r, Dark ? new Color(1, 1, 1, 0.5f) : Ui.A(Ui.Glass, 0.34f), 22 * u, Ui.A(fg, 0.1f));
        DrawString(Ui.Bold, r.Position + new Vector2(18 * u, 30 * u), t, HorizontalAlignment.Left, -1, (int)tp, Ui.A(fg, 0.97f)); DrawString(Ui.Semi, r.Position + new Vector2(30 * u + tw, 29 * u), w, HorizontalAlignment.Left, -1, (int)wp, Ui.A(fg, 0.72f));
    }
}
