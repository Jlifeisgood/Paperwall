using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

// Поиск текста песни в LRCLIB. Результат кладётся в файл-кэш: %LOCALAPPDATA%\Pepel\lyrics\<hash>.json
static class Lyrics
{
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 8 * 1024 * 1024 };
    // anyone can add lyrics to the base: sizes are limited, otherwise one bad entry could take all the memory
    const int MaxLines = 600, MaxChars = 300, MaxText = 120_000; static string Cut(string s) => s.Length > MaxChars ? s[..MaxChars] : s;
    static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pepel", "lyrics");
    public static Action<string> Log = _ => { };

    static string Norm(string? t) => Regex.Replace((t ?? "").ToLowerInvariant().Replace('ё', 'е'), "[^a-zа-я0-9ўқғҳ]+", " ").Trim();
    // the same name in Cyrillic and in Latin letters: "Тохир Содиков" and "Tohir Sodiqov", "Who.I.AM" and "WHOiAM"
    static readonly string[] Lat = "a b v g d e zh z i y k l m n o p r s t u f h ts ch sh sch  y  e yu ya".Split(' ');
    static string Plain(string t)
    {
        var o = new StringBuilder(); foreach (var c in Norm(new string((t ?? "").Normalize(NormalizationForm.FormD).Where(x => x < 0x300 || x > 0x36f).ToArray()))) if (c is >= 'а' and <= 'я') o.Append(Lat[c - 'а']); else if (c != ' ') o.Append(c switch { 'ў' => 'u', 'қ' => 'q', 'ғ' => 'g', 'ҳ' => 'h', _ => c });
        return o.ToString();
    }
    static bool Alike(string a, string b)
    {
        a = Plain(a); b = Plain(b); if (a.Length > 60) a = a[..60]; if (b.Length > 60) b = b[..60]; if (a == "" || b == "") return false; if (a.Length >= 4 && b.Contains(a) || b.Length >= 4 && a.Contains(b)) return true;
        var d = Enumerable.Range(0, b.Length + 1).ToArray(); for (int i = 1; i <= a.Length; i++) { int diag = d[0]; d[0] = i; for (int j = 1; j <= b.Length; j++) { int was = d[j]; d[j] = Math.Min(Math.Min(d[j], d[j - 1]) + 1, diag + (a[i - 1] == b[j - 1] ? 0 : 1)); diag = was; } }
        return d[b.Length] <= Math.Max(a.Length, b.Length) * 0.35;
    }
    // a slowed or sped up version has its own timings: only an entry of the same kind and the same length fits
    static readonly Regex Slow = new(@"slowed|reverb|замедл", RegexOptions.IgnoreCase), Fast = new(@"sped ?up|speed ?up|nightcore|ускор", RegexOptions.IgnoreCase);
    static int Tempo(string t) => Fast.IsMatch(t) ? 1 : Slow.IsMatch(t) ? -1 : 0;
    static string Bare(string t) { t = Regex.Replace(t, @"\(.*?\)|\[.*?\]", " "); var m = Regex.Match(t, @"[\s\-–—|+/,&]*\b((super|ultra|extra|perfectly|best part) *)*(slowed|reverb|sped ?up|speed ?up|nightcore|замедл|ускор).*$", RegexOptions.IgnoreCase); return (m.Success && m.Index > 0 ? t[..m.Index] : t).Trim(); }
    public record Line(double t, string text);
    record Cand(int id, string track, string artist, double duration, string? synced, string? plain, bool instrumental);

    static string CachePath(string key) => Path.Combine(Dir, Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes("v5|" + key)))[..16] + ".json");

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
        // без совпадения исполнителя годится только точное попадание в длину, достаточно длинное название и похожее имя (другим алфавитом)
        if (sc > -50 && !artistOk && !(endSec > 0 && r.duration > 0 && Math.Abs(r.duration - endSec) < 2.5 && tn.Length >= 8 && Alike(r.artist, an))) return -99;
        if (artistOk) sc += 2;
        if (endSec > 0 && r.duration > 0) { var d = Math.Abs(r.duration - endSec); sc += d < 2.5 ? 4 : d < 6 ? 1.5 : (d > 15 && !artistOk) ? -3 : 0; }
        if (cyr && !Regex.IsMatch((r.synced ?? r.plain ?? "")[..Math.Min(600, (r.synced ?? r.plain ?? "").Length)], "[а-яё]", RegexOptions.IgnoreCase)) sc -= 4;
        if (r.synced != null) sc += 1.5;
        return sc;
    }

    static readonly Regex Note = new(@"^\W*(intro|outro|verse|chorus|bridge|hook|refrain|pre-?chorus|interlude|instrumental|skit|припев|куплет|интро|аутро|бридж|проигрыш|вступление)\b", RegexOptions.IgnoreCase);
    static List<Line>? ParseLrc(string txt)
    {
        var res = new List<Line>(); if (txt.Length > MaxText) return null;
        foreach (var line in txt.Split('\n'))
        {
            if (res.Count >= MaxLines) break;
            var m = Regex.Match(line.TrimEnd('\r'), @"^((?:\[\d+:\d+(?:[.:]\d+)?\])+)(.*)$"); if (!m.Success) continue;
            var text = Cut(m.Groups[2].Value.Trim());
            foreach (Match st in Regex.Matches(m.Groups[1].Value, @"\[(\d+):(\d+(?:[.:]\d+)?)\]"))
            {
                if (res.Count >= MaxLines || st.Groups[1].Length > 4 || st.Groups[2].Length > 12) break;
                res.Add(new Line(int.Parse(st.Groups[1].Value) * 60 + double.Parse(st.Groups[2].Value.Replace(':', '.'), System.Globalization.CultureInfo.InvariantCulture), text));
            }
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
        if (txt?.Length > MaxText) return null; var lines = (txt ?? "").Split('\n').Select(x => Cut(x.Trim())).Where(x => x != "").Take(MaxLines).ToList();
        if (lines.Count < 4 || endSec <= 20) return null;
        double t0 = endSec * 0.07, t1 = endSec * 0.96, tot = lines.Sum(l => l.Length + 8.0), acc = 0; var o = new List<Line>();
        foreach (var l in lines) { o.Add(new Line(t0 + (t1 - t0) * acc / tot, l)); acc += l.Length + 8; }
        return o;
    }

    // One song usually has several synced versions in LRCLIB, and their timings differ by up to 1-2 s. The version most others agree with is taken,
    // and every line gets the median time of the agreeing versions. The first item is the version chosen by title/artist/length: it wins ties.
    static (long id, List<Line>? lines, string note) Agree(List<(int id, List<Line> l)> v)
    {
        var u = new List<(int id, List<Line> l, string[] n)>();   // copies of the same file count once
        foreach (var (id, l) in v) if (l.Count(x => x.text != "") >= 6 && !u.Any(x => x.l.Count == l.Count && x.l.Zip(l).All(p => Math.Abs(p.First.t - p.Second.t) < 0.02))) u.Add((id, l, l.Select(x => Norm(x.text)).ToArray()));
        if (u.Count < 2) return (0, null, "");
        // shift of every version against every other one, by lines with the same text
        double?[,] d = new double?[u.Count, u.Count]; var pairs = new List<(int, int)>[u.Count, u.Count];
        for (int a = 0; a < u.Count; a++) for (int b = 0; b < u.Count; b++)
        {
            if (a == b) { d[a, b] = 0; continue; }
            var m = pairs[a, b] = Match(u[a].n, u[b].n); if (m.Count < 6) continue; var df = m.Select(p => u[b].l[p.Item2].t - u[a].l[p.Item1].t).OrderBy(x => x).ToList(); double med = df[df.Count / 2];
            if (df.Count(x => Math.Abs(x - med) < 0.8) >= df.Count * 0.7) d[a, b] = med;
        }
        int best = 0, bestN = 0; for (int a = 0; a < u.Count; a++) { int n = Enumerable.Range(0, u.Count).Count(b => d[a, b] is double x && Math.Abs(x) <= 0.2); if (n > bestN) { bestN = n; best = a; } }
        if (bestN < 2) return (0, null, $", версий {u.Count}, согласия нет");
        var res = u[best].l.ToList(); int moved = 0;
        for (int i = 0; i < res.Count; i++)
        {
            if (res[i].text == "") continue; var ts = new List<double> { res[i].t };
            for (int b = 0; b < u.Count; b++) if (b != best && d[best, b] is double x && Math.Abs(x) <= 0.2) foreach (var (p, q) in pairs[best, b]) if (p == i && Math.Abs(u[b].l[q].t - res[i].t) < 1.2) ts.Add(u[b].l[q].t);
            if (ts.Count < 3) continue; ts.Sort(); double t = ts.Count % 2 == 1 ? ts[ts.Count / 2] : (ts[ts.Count / 2] + ts[ts.Count / 2 - 1]) / 2;
            if (Math.Abs(t - res[i].t) > 0.1) moved++; if ((i == 0 || t > res[i - 1].t) && (i + 1 >= res.Count || t < res[i + 1].t)) res[i] = res[i] with { t = Math.Round(t, 2) };
        }
        return (u[best].id, res, $", версий {u.Count}, согласны {bestN}, взята {u[best].id}{(best == 0 ? "" : $" (сдвиг к первой {d[0, best]:+0.00;-0.00} с)")}, уточнено строк {moved}");
    }
    // longest common subsequence of equal lines
    static List<(int, int)> Match(string[] a, string[] b)
    {
        var L = new int[a.Length + 1, b.Length + 1]; for (int i = a.Length - 1; i >= 0; i--) for (int j = b.Length - 1; j >= 0; j--) L[i, j] = a[i] != "" && a[i] == b[j] ? L[i + 1, j + 1] + 1 : Math.Max(L[i + 1, j], L[i, j + 1]);
        var r = new List<(int, int)>(); for (int i = 0, j = 0; i < a.Length && j < b.Length;) if (a[i] != "" && a[i] == b[j] && L[i, j] == L[i + 1, j + 1] + 1) r.Add((i++, j++)); else if (L[i + 1, j] >= L[i, j + 1]) i++; else j++;
        return r;
    }

    // Возвращает путь к файлу с текстом либо "" (нет текста). null — база не ответила (повторить позже).
    // end: длина, по которой выбран текст; 0 — плеер её не сообщил, -1 — текст из кэша. again: искать, даже если текст уже есть в кэше.
    public static async Task<(string? path, double end)> Find(string title, string artist, Func<double> endSec, bool again = false)
    {
        Directory.CreateDirectory(Dir); title = Cut(title ?? ""); artist = Cut(artist ?? "");
        var key = Norm(artist) + "|" + Norm(title);
        var cp = CachePath(key); string old = "";
        if (File.Exists(cp))
        {
            var age = DateTime.Now - File.GetLastWriteTime(cp);
            using var doc = JsonDocument.Parse(File.ReadAllText(cp));
            bool empty = doc.RootElement.GetProperty("lines").GetArrayLength() == 0;
            // before 0.6.1 a text could be chosen by the length of the previous song or by the title alone: such doubtful ones are looked for once more
            bool doubt = !doc.RootElement.TryGetProperty("end", out _) && (empty || Regex.Match(doc.RootElement.GetProperty("src").GetString() ?? "", @"оценка (\d+)") is { Success: true } sc && int.Parse(sc.Groups[1].Value) < 9);
            if (!empty) old = cp; if (!again && !doubt && (!empty || age.TotalHours < 24)) { Log($"текст: из кэша ({(empty ? "нет" : "есть")})"); return (empty ? "" : cp, -1); }
        }
        int tempo = Tempo(title);
        var clean = tempo != 0 ? Bare(title) : Regex.Replace(title, @"\(.*?\)|\[.*?\]", "").Trim(); if (clean == "") clean = title;
        var a1 = Regex.Split(artist ?? "", @",|&|feat\.?|ft\.?", RegexOptions.IgnoreCase)[0].Trim();
        var clean2 = Regex.Replace(Regex.Replace(clean, @"\s+[-–—|].*$", ""), @"\s+\d{1,2}$", "").Trim();
        var qs = new List<Dictionary<string, string>> {
            new() { ["track_name"] = clean, ["artist_name"] = a1 }, new() { ["q"] = a1 + " " + clean }, new() { ["track_name"] = clean } };
        if (clean2 != "" && clean2 != clean) { qs.Add(new() { ["track_name"] = clean2, ["artist_name"] = a1 }); qs.Add(new() { ["q"] = a1 + " " + clean2 }); }
        if (tempo != 0) qs[2] = new() { ["q"] = a1 + " " + clean + (tempo > 0 ? " sped up" : " slowed") };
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
        if (failed == qs.Count) return (old != "" ? old : null, -1);
        // длину трека SMTC иногда сообщает с задержкой — ждём до 6 секунд
        double end = endSec(); for (int i = 0; i < 12 && end <= 0; i++) { await Task.Delay(500); end = endSec(); }
        string tn = Norm(clean), an = Norm(a1); bool cyr = Regex.IsMatch(clean, "[а-яё]", RegexOptions.IgnoreCase);
        if (tempo != 0) list = list.Values.Where(r => Tempo(r.track) == tempo && end > 0 && Math.Abs(r.duration - end) < 2.5).ToDictionary(r => r.id, r => r with { track = Bare(r.track) });
        // equal marks are common: the order must not depend on which answer came first, otherwise the same song gets other timings next time
        Cand? best = null; double bs = -99;
        foreach (var r in list.Values.OrderBy(r => Math.Round(Math.Abs(r.duration - end))).ThenByDescending(r => (r.synced ?? r.plain ?? "").Count(c => c == '\n')).ThenBy(r => r.id)) { var v = Score(r, tn, Norm(clean2), an, cyr, end); if (v > bs) { bs = v; best = r; } }
        List<Line>? lines = null; bool approx = false; string why = "";
        if (best != null && bs >= (end > 0 ? 4.5 : 5))
        {
            lines = best.synced != null ? ParseLrc(best.synced) : null;
            if (lines == null && end > 0) { lines = PlainToTimed(best.plain, end); approx = lines != null; }
            why = $"{best.artist} — {best.track} (id {best.id}, оценка {bs:F1}, {(approx ? "без таймингов" : "синхронный")}, кандидатов {list.Count})";
        }
        else why = $"подходящего нет (кандидатов {list.Count}, лучший {bs:F1})";
        long ver = best?.id ?? 0;
        if (lines != null && best != null && !approx)
        {
            var rivals = list.Values.Where(r => r.synced != null && (end <= 0 || r.duration <= 0 || Math.Abs(r.duration - end) <= 4)).Select(r => (r, sc: Score(r, tn, Norm(clean2), an, cyr, end)))
                .Where(x => x.r.id == best.id || x.sc >= Math.Max(4.5, bs - 3)).OrderByDescending(x => x.r.id == best.id ? 99 : x.sc).ThenBy(x => x.r.id).Take(24).Select(x => (x.r.id, l: ParseLrc(x.r.synced!)!)).Where(x => x.l != null).ToList();
            var (id, l, note) = Agree(rivals); if (l != null) { lines = l; ver = id; why += note; }
        }
        Log("текст: " + why);
        if (lines == null && failed > 0) return (null, end);   // part of the requests failed: ask again later instead of remembering "no lyrics"
        File.WriteAllText(cp, JsonSerializer.Serialize(new { key, approx, src = why, ver, end, lines = (lines ?? new()).Select(l => new { t = l.t, text = l.text }) }));
        return (lines == null ? "" : cp, end);
    }
}



