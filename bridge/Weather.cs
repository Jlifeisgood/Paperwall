using System.Net.Http;
using System.Text.Json;

// Погода выбранного города (Open-Meteo, бесплатно, без ключа). Обновляется раз в 20 минут, последний ответ хранится на диске.
static class Weather
{
    public static string City = ""; static double Lat = double.NaN, Lon = double.NaN; public static volatile int Code = -1; public static double Temp = double.NaN, Wind;
    static readonly string F = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pepel", "погода.json");
    static void ReadCity()
    {
        try
        {
            var n = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(F)!, "настройки.json")));
            City = n?["город"]?.GetValue<string>() ?? City; Lat = n?["широта"]?.GetValue<double>() ?? Lat; Lon = n?["долгота"]?.GetValue<double>() ?? Lon;
        } catch { }
    }
    public static void Start()
    {
        ReadCity(); try { if (File.Exists(F)) Apply(File.ReadAllText(F)); } catch { }
        _ = Task.Run(async () =>
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            while (true)
            {
                try
                {
                    ReadCity(); if (double.IsNaN(Lat) || double.IsNaN(Lon)) { await Task.Delay(TimeSpan.FromMinutes(1)); continue; }
                    var s = await http.GetStringAsync(FormattableString.Invariant($"https://api.open-meteo.com/v1/forecast?latitude={Lat}&longitude={Lon}&current=temperature_2m,weather_code,wind_speed_10m&timezone=auto"));
                    Apply(s); File.WriteAllText(F, s); Program.Log($"погода: {Temp:0}°, код {Code}");
                    await Task.Delay(TimeSpan.FromMinutes(20));
                }
                catch (Exception e) { Program.Log("погода: " + e.Message); await Task.Delay(TimeSpan.FromMinutes(2)); }
            }
        });
    }
    static void Apply(string s)
    {
        using var d = JsonDocument.Parse(s); var c = d.RootElement.GetProperty("current");
        Temp = c.GetProperty("temperature_2m").GetDouble(); Code = c.GetProperty("weather_code").GetInt32(); Wind = c.GetProperty("wind_speed_10m").GetDouble();
    }
}


