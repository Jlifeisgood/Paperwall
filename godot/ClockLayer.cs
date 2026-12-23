using Godot;
using System;

// Часы, дата и погода города из настроек (левый верхний угол, правее колонок значков)
public partial class ClockLayer : Control
{
    public string Lang = "en"; public string City = ""; public double Temp = -999; public int Code = -1; public Color Tint = Colors.White; public bool Show = true, Dark;
    static readonly Font Digits = new SystemFont { FontNames = new[] { "Segoe UI Variable Display", "Segoe UI Semibold", "Segoe UI" }, FontWeight = 650, Antialiasing = TextServer.FontAntialiasing.Gray };
    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; }
    static string Cap(string s) => s.Length < 2 ? s : s[..1] + s[1..].ToLower();
    // drawn again only when something on it changes
    (int, double, int, string, string, bool, bool, Color) drawn; public int Shift; double checkAt, rollAt = -1e6, wxAt = -1e6; int minute; string shownHm = "", oldHm = "";
    public override void _Process(double delta)
    {
        if (!Visible) return; double ms = Time.GetTicksMsec(); if (ms > checkAt) { checkAt = ms + 500; minute = (int)(DateTime.Now.Ticks / TimeSpan.TicksPerMinute) + Shift; }
        static float Q(float x) => MathF.Round(x * 100) / 100; if (ms - rollAt < 900 || ms - wxAt < 900) QueueRedraw(); var n = (minute, Temp, Code, City, Lang, Dark, Show, new Color(Q(Tint.R), Q(Tint.G), Q(Tint.B))); if (n == drawn) return; if (n.minute != drawn.Item1 && drawn.Item1 != 0) rollAt = ms; if ((n.Code != drawn.Item3 || n.Temp != drawn.Item2) && Temp > -900) wxAt = ms; drawn = n; QueueRedraw();
    }
    public override void _Draw()
    {
        if (!Show) return;
        float H = Size.Y, u = H / 1080f; var now = Time.GetDatetimeDictFromUnixTime((long)(Time.GetUnixTimeFromSystem() + (long)Time.GetTimeZoneFromSystem()["bias"] * 60 + Shift * 60));
        string hm = $"{(int)now["hour"]:00}:{(int)now["minute"]:00}"; var org = new Vector2(215 * u, 132 * u); float px = 118 * u;
        var fg = Dark ? new Color(0.07f, 0.08f, 0.11f) : Ui.Text; var accent = Dark ? fg : Ui.Accent(Tint);
        // changed digits roll: the old one leaves upwards, the new one comes from below
        double ms = Time.GetTicksMsec(); if (hm != shownHm) { oldHm = shownHm; shownHm = hm; }
        void Digit(string d, Vector2 p, float a) { DrawString(Digits, p + new Vector2(0, 4 * u), d, HorizontalAlignment.Left, -1, (int)px, Dark ? new Color(1, 1, 1, 0.5f * a) : new Color(0, 0, 0, 0.35f * a)); DrawString(Digits, p, d, HorizontalAlignment.Left, -1, (int)px, Ui.A(fg, 0.97f * a)); }
        for (int i = 0; i < hm.Length; i++)
        {
            var p0 = org + new Vector2(Ui.W(Digits, hm[..i], px), 0); float k = oldHm.Length == hm.Length && oldHm[i] != hm[i] ? Math.Clamp((float)(ms - rollAt - (4 - i) * 60) / 520, 0, 1) : 1, e = k * k * (3 - 2 * k);
            if (k >= 1) { Digit(hm[i].ToString(), p0, 1); continue; }
            Digit(oldHm[i].ToString(), p0 - new Vector2(0, 0.42f * px * e), MathF.Max(0, 1 - 1.7f * k)); Digit(hm[i].ToString(), p0 + new Vector2(0, 0.42f * px * (1 - e)), Math.Clamp(1.7f * k - 0.7f, 0, 1));
        }
        string date = Loc.Date(Lang, (int)now["day"], (int)now["month"]); date = Lang is "en" ? Cap(date) : Lang is "de" or "tr" ? string.Join(" ", Array.ConvertAll(date.Split(' '), Cap)) : date.ToLower();
        string day = Cap(Loc.Day(Lang, (int)now["weekday"])) + ", "; float dp = 27 * u; var p = org + new Vector2(5 * u, 46 * u);
        DrawString(Ui.Semi, p, day, HorizontalAlignment.Left, -1, (int)dp, accent); DrawString(Ui.Semi, p + new Vector2(Ui.W(Ui.Semi, day + " ", dp) - Ui.W(Ui.Semi, " ", dp) * 0.2f, 0), date, HorizontalAlignment.Left, -1, (int)dp, Ui.A(fg, 0.85f));
        if (Temp <= -900) return; float wk = Ui.Ease((float)(ms - wxAt) / 700); org += new Vector2(-16 * u * (1 - wk), 0); fg = Ui.A(fg, wk);
        // weather capsule
        string t = $"{(Temp >= 0.5 ? "+" : Temp <= -0.5 ? "−" : "")}{Math.Abs((int)Math.Round(Temp))}°", w = Cap(Loc.Weather(Lang, Code)) + (City != "" ? $"  ·  {City}" : ""); float tp = 23 * u, wp = 18 * u, tw = Ui.W(Ui.Bold, t, tp), ww = Ui.W(Ui.Semi, w, wp);
        var r = new Rect2(org + new Vector2(2 * u, 70 * u), new Vector2(tw + ww + 50 * u, 44 * u)); Ui.Pill(this, r, Dark ? new Color(1, 1, 1, 0.5f * wk) : Ui.A(Ui.Glass, 0.34f * wk), 22 * u, Ui.A(fg, 0.1f * wk));
        DrawString(Ui.Bold, r.Position + new Vector2(18 * u, 30 * u), t, HorizontalAlignment.Left, -1, (int)tp, Ui.A(fg, 0.97f * wk)); DrawString(Ui.Semi, r.Position + new Vector2(30 * u + tw, 29 * u), w, HorizontalAlignment.Left, -1, (int)wp, Ui.A(fg, 0.72f * wk));
    }
}
