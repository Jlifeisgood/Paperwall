using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

// Поиск текста песни в LRCLIB. Результат кладётся в файл-кэш: %LOCALAPPDATA%\Pepel\lyrics\<hash>.json
static class Lyrics
{
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(10) };
    static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pepel", "lyrics");
    public static Action<string> Log = _ => { };

    static string Norm(string? t) => Regex.Replace((t ?? "").ToLowerInvariant().Replace('ё', 'е'), "[^a-zа-я0-9ўқғҳ]+", " ").Trim();
    public record Line(double t, string text);
    record Cand(int id, string track, string artist, double duration, string? synced, string? plain, bool instrumental);

    static string CachePath(string key) => Path.Combine(Dir, Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes("v4|" + key)))[..16] + ".json");

    static double Score(Cand r, string tn, string tn2, string an, bool cyr, double endSec)
    {
        double a = Score1(r, tn, an, cyr, endSec);
        if (tn2 != tn && tn2 != "") a = Math.Max(a, Score1(r, tn2, an, cyr, endSec));
        return a;
    }
    static double Score1(Cand r, string tn, string an, bool cyr, double endSec)
    {
        if (r.synced == null && r.plain == null) return -99;
        var tr = Norm(r.track); var all = Norm(r.artist + " " + r.track);
        double sc = tr == tn ? 3 : (tr.StartsWith(tn) || tr.EndsWith(tn)) ? 2.2 : all.Contains(tn) ? 1.6 : -99;
        bool artistOk = an != "" && all.Contains(an);
        // без совпадения исполнителя годится только точное попадание в длину и достаточно длинное название
        if (sc > -50 && !artistOk && !(endSec > 0 && r.duration > 0 && Math.Abs(r.duration - endSec) < 2.5 && tn.Length >= 8)) return -99;
        if (artistOk) sc += 2;
        if (endSec > 0 && r.duration > 0) { var d = Math.Abs(r.duration - endSec); sc += d < 2.5 ? 4 : d < 6 ? 1.5 : (d > 15 && !artistOk) ? -3 : 0; }
        if (cyr && !Regex.IsMatch((r.synced ?? r.plain ?? "")[..Math.Min(600, (r.synced ?? r.plain ?? "").Length)], "[а-яё]", RegexOptions.IgnoreCase)) sc -= 4;
        if (r.synced != null) sc += 1.5;
        return sc;
    }

    static readonly Regex Note = new(@"^\W*(intro|outro|verse|chorus|bridge|hook|refrain|pre-?chorus|interlude|instrumental|skit|припев|куплет|интро|аутро|бридж|проигрыш|вступление)\b", RegexOptions.IgnoreCase);
    static List<Line>? ParseLrc(string txt)
    {
        var res = new List<Line>();
        foreach (var line in txt.Split('\n'))
        {
            var m = Regex.Match(line.TrimEnd('\r'), @"^((?:\[\d+:\d+(?:[.:]\d+)?\])+)(.*)$"); if (!m.Success) continue;
            var text = m.Groups[2].Value.Trim();
            foreach (Match st in Regex.Matches(m.Groups[1].Value, @"\[(\d+):(\d+(?:[.:]\d+)?)\]"))
                res.Add(new Line(int.Parse(st.Groups[1].Value) * 60 + double.Parse(st.Groups[2].Value.Replace(':', '.'), System.Globalization.CultureInfo.InvariantCulture), text));
        }
        for (int i = 0; i < res.Count; i++)
        {
            var x = Regex.Replace(res[i].text, "<[^>]*>", "").Trim();
            if (x != "" && ((Note.IsMatch(x) && x.Length < 70) || Regex.IsMatch(x, @"sampled|prod\.? by|lyrics by", RegexOptions.IgnoreCase)
                || (Regex.IsMatch(x, @"^[\[(].*[\])]$") && x.Length < 40 && Regex.IsMatch(x, @"intro|outro|verse|chorus|bridge|припев|куплет|x\d|\d+x", RegexOptions.IgnoreCase))))
                res[i] = res[i] with { text = "" };
            else res[i] = res[i] with { text = x };
        }
        res = res.OrderBy(l => l.t).ToList();
        return res.Count > 3 ? res : null;
    }
    static List<Line>? PlainToTimed(string? txt, double endSec)
    {
        var lines = (txt ?? "").Split('\n').Select(x => x.Trim()).Where(x => x != "").ToList();
        if (lines.Count < 4 || endSec <= 20) return null;
        double t0 = endSec * 0.07, t1 = endSec * 0.96, tot = lines.Sum(l => l.Length + 8.0), acc = 0; var o = new List<Line>();
        foreach (var l in lines) { o.Add(new Line(t0 + (t1 - t0) * acc / tot, l)); acc += l.Length + 8; }
        return o;
    }

    // Возвращает путь к файлу с текстом либо "" (нет текста). null — база не ответила (повторить позже).
    public static async Task<string?> Find(string title, string artist, Func<double> endSec)
    {
        Directory.CreateDirectory(Dir);
        var key = Norm(artist) + "|" + Norm(title);
        var cp = CachePath(key);
        if (File.Exists(cp))
        {
            var age = DateTime.Now - File.GetLastWriteTime(cp);
            using var doc = JsonDocument.Parse(File.ReadAllText(cp));
            bool empty = doc.RootElement.GetProperty("lines").GetArrayLength() == 0;
            if (!empty || age.TotalHours < 24) { Log($"текст: из кэша ({(empty ? "нет" : "есть")})"); return empty ? "" : cp; }
        }
        if (Regex.IsMatch(title, @"slowed|reverb|sped ?up|speed ?up|nightcore|замедл|ускор", RegexOptions.IgnoreCase)) { Log("текст: версия с изменённым темпом — не ищем"); return ""; }
        var clean = Regex.Replace(title, @"\(.*?\)|\[.*?\]", "").Trim(); if (clean == "") clean = title;
        var a1 = Regex.Split(artist ?? "", @",|&|feat\.?|ft\.?", RegexOptions.IgnoreCase)[0].Trim();
        var clean2 = Regex.Replace(Regex.Replace(clean, @"\s+[-–—|].*$", ""), @"\s+\d{1,2}$", "").Trim();
        var qs = new List<Dictionary<string, string>> {
            new() { ["track_name"] = clean, ["artist_name"] = a1 }, new() { ["q"] = a1 + " " + clean }, new() { ["track_name"] = clean } };
        if (clean2 != "" && clean2 != clean) { qs.Add(new() { ["track_name"] = clean2, ["artist_name"] = a1 }); qs.Add(new() { ["q"] = a1 + " " + clean2 }); }
        var list = new Dictionary<int, Cand>(); int failed = 0;
        await Task.WhenAll(qs.Select(async q =>
        {
            try
            {
                var url = "https://lrclib.net/api/search?" + string.Join("&", q.Select(kv => kv.Key + "=" + Uri.EscapeDataString(kv.Value)));
                using var req = new HttpRequestMessage(HttpMethod.Get, url); req.Headers.UserAgent.ParseAdd("PepelWallpaper/0.1");
                var r = await http.SendAsync(req);
                for (int tryN = 0; tryN < 3 && (int)r.StatusCode == 429; tryN++)
                {
                    await Task.Delay(1500 * (tryN + 1));
                    using var rq2 = new HttpRequestMessage(HttpMethod.Get, url); rq2.Headers.UserAgent.ParseAdd("PepelWallpaper/0.1");
                    r = await http.SendAsync(rq2);
                }
                r.EnsureSuccessStatusCode();
                using var d = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
                foreach (var e in d.RootElement.EnumerateArray())
                {
                    string? S(string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                    int id = e.GetProperty("id").GetInt32();
                    lock (list) list[id] = new Cand(id, S("trackName") ?? "", S("artistName") ?? "", e.TryGetProperty("duration", out var du) && du.ValueKind == JsonValueKind.Number ? du.GetDouble() : 0,
                        S("syncedLyrics"), S("plainLyrics"), e.TryGetProperty("instrumental", out var ins) && ins.ValueKind == JsonValueKind.True);
                }
            }
            catch (Exception ex) { Interlocked.Increment(ref failed); Log("текст: запрос не удался: " + ex.Message); }
        }));
        if (failed == qs.Count) return null;
        // длину трека SMTC иногда сообщает с задержкой — ждём до 3 секунд
        double end = endSec(); for (int i = 0; i < 6 && end <= 0; i++) { await Task.Delay(500); end = endSec(); }
        string tn = Norm(clean), an = Norm(a1); bool cyr = Regex.IsMatch(clean, "[а-яё]", RegexOptions.IgnoreCase);
        Cand? best = null; double bs = -99;
        foreach (var r in list.Values) { var v = Score(r, tn, Norm(clean2), an, cyr, end); if (v > bs) { bs = v; best = r; } }
        List<Line>? lines = null; bool approx = false; string why = "";
        if (best != null && bs >= (end > 0 ? 4.5 : 5))
        {
            lines = best.synced != null ? ParseLrc(best.synced) : null;
            if (lines == null && end > 0) { lines = PlainToTimed(best.plain, end); approx = lines != null; }
            why = $"{best.artist} — {best.track} (id {best.id}, оценка {bs:F1}, {(approx ? "без таймингов" : "синхронный")}, кандидатов {list.Count})";
        }
        else why = $"подходящего нет (кандидатов {list.Count}, лучший {bs:F1})";
        Log("текст: " + why);
        // other synced versions of the same song: the wallpaper compares them with the real vocals and may switch to a better one
        var alts = new List<object>();
        if (lines != null && best != null)
            foreach (var (r, sc) in list.Values.Where(r => r.id != best.id && r.synced != null && (end <= 0 || r.duration <= 0 || Math.Abs(r.duration - end) <= 4))
                         .Select(r => (r, Score(r, tn, Norm(clean2), an, cyr, end))).Where(x => x.Item2 >= Math.Max(4.5, bs - 3)).OrderByDescending(x => x.Item2).Take(3))
            {
                var al = ParseLrc(r.synced!); if (al != null && al.Count > 3) alts.Add(new { src = $"{r.artist} — {r.track} (id {r.id}, {sc:F1})", lines = al.Select(l => new { t = l.t, text = l.text }) });
            }
        if (alts.Count > 0) Log($"lyrics: {alts.Count} alternative version(s) kept for verification");
        File.WriteAllText(cp, JsonSerializer.Serialize(new { key, approx, src = why, lines = (lines ?? new()).Select(l => new { t = l.t, text = l.text }), alts }));
        return lines == null ? "" : cp;
    }
}



