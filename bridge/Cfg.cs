using System.Text.Json;
using System.Text.Json.Nodes;

// Settings file: %LOCALAPPDATA%\Pepel\settings.json. English keys; old Russian keys are migrated automatically.
static class Cfg
{
    public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pepel");
    public static string FilePath => Path.Combine(Dir, "settings.json");
    static string OldPath => Path.Combine(Dir, "настройки.json");
    static readonly (string ru, string en)[] Map = {
        ("стиль", "style"), ("город", "city"), ("широта", "latitude"), ("долгота", "longitude"), ("сдвиг_текста_сек", "lyrics_offset_sec"),
        ("размер_строки", "line_size"), ("положение_строки", "line_position"), ("часы", "clock"), ("часы_во_время_песен", "clock_during_song"),
        ("осадки", "weather_effects"), ("ползунок", "seek_bar"), ("эко_порог_cpu", "eco_cpu_threshold"), ("скрывать_интерфейс", "hide_ui_during_song"),
        ("стили_исполнителей", "artist_styles"), ("погода_тест", "weather_test") };
    static readonly JsonSerializerOptions Opt = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    static JsonObject Normalize(JsonObject n)
    {
        foreach (var (ru, en) in Map) { if (n.ContainsKey(ru)) { var v = n[ru]; n.Remove(ru); if (!n.ContainsKey(en)) n[en] = v; } }
        return n;
    }
    public static JsonObject Load()
    {
        try { var f = File.Exists(FilePath) ? FilePath : File.Exists(OldPath) ? OldPath : null; if (f != null) return Normalize(JsonNode.Parse(File.ReadAllText(f))!.AsObject()); } catch { }
        return new JsonObject();
    }
    public static void Save(JsonObject n) { Directory.CreateDirectory(Dir); File.WriteAllText(FilePath, n.ToJsonString(Opt)); }
    public static void Migrate()
    {
        try
        {
            if (!File.Exists(FilePath) && File.Exists(OldPath)) Save(Load());
            var n = Load(); if (n.Count == 0 && File.Exists(FilePath)) return;   // unreadable file: do not overwrite it
            if (n["settings_version"] != null) return;
            // up to 0.3.8 a +1 s offset was written automatically; it came from a faulty measurement
            if (n["lyrics_offset_sec"] == null || n["lyrics_offset_sec"]!.GetValue<double>() == 1.0) n["lyrics_offset_sec"] = 0.0;
            n["style"] ??= "auto"; n["settings_version"] = 2; Save(n);
        }
        catch { }
    }
    public static void Set(string key, JsonNode? v) { var n = Load(); n[key] = v; Save(n); }
}
