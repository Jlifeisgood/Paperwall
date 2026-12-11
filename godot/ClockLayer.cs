using Godot;
using System;

// Часы, дата и погода города из настроек (левый верхний угол, правее колонок значков)
public partial class ClockLayer : Control
{
    public string City = ""; public double Temp = -999; public int Code = -1; Font thin = null!, med = null!; public Color Tint = Colors.White; public bool Show = true, Dark;
    static readonly string[] Days = { "ВОСКРЕСЕНЬЕ", "ПОНЕДЕЛЬНИК", "ВТОРНИК", "СРЕДА", "ЧЕТВЕРГ", "ПЯТНИЦА", "СУББОТА" };
    static readonly string[] Months = { "ЯНВАРЯ", "ФЕВРАЛЯ", "МАРТА", "АПРЕЛЯ", "МАЯ", "ИЮНЯ", "ИЮЛЯ", "АВГУСТА", "СЕНТЯБРЯ", "ОКТЯБРЯ", "НОЯБРЯ", "ДЕКАБРЯ" };
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        thin = new SystemFont { FontNames = new[] { "Segoe UI Light", "Segoe UI" }, FontWeight = 200, Antialiasing = TextServer.FontAntialiasing.Gray };
        med = new SystemFont { FontNames = new[] { "Segoe UI Semibold", "Segoe UI" }, FontWeight = 600, Antialiasing = TextServer.FontAntialiasing.Gray };
    }
    static string Wx(int c) => c switch
    {
        0 => "ЯСНО", 1 => "МАЛООБЛАЧНО", 2 => "ПЕРЕМЕННАЯ ОБЛАЧНОСТЬ", 3 => "ПАСМУРНО", 45 or 48 => "ТУМАН", >= 51 and <= 57 => "МОРОСЬ", >= 61 and <= 67 => "ДОЖДЬ",
        >= 71 and <= 77 => "СНЕГ", >= 80 and <= 82 => "ЛИВЕНЬ", 85 or 86 => "СНЕГОПАД", >= 95 => "ГРОЗА", _ => ""
    };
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
        float x = Spaced(Days[wd], med, (int)(21 * u), org + new Vector2(0, 58 * u), 7 * u, new Color(0.95f, 0.25f, 0.28f, 0.95f));
        Spaced($"  ·  {day} {Months[mo - 1]}", med, (int)(21 * u), new Vector2(x, org.Y + 58 * u), 7 * u, fg2);
        if (Temp > -900)
        {
            string w = $"{(Temp > 0 ? "+" : Temp < 0 ? "−" : "")}{Math.Abs((int)Math.Round(Temp))}°  ·  {Wx(Code)}" + (City != "" ? $"  ·  {City}" : "");
            Spaced(w, med, (int)(18 * u), org + new Vector2(0, 100 * u), 6 * u, fg3);
        }
    }
}




