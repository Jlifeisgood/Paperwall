using System.Diagnostics;
using System.Text.Json;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

// Paperwall-Align: finds when every word of the known lyrics is sung.
//   Paperwall-Align.exe model.onnx job.json
// job.json: { pcm: 16 kHz mono int16 file indexed by song position, ranges: [[from,to],..] seconds really heard, lyrics: LRCLIB cache file, words: result file (earlier results are kept and merged) }
class Line { public double T; public string Text = ""; public string[] W = Array.Empty<string>(); public double[]? At; public double Score; public bool Heard; }
class Program
{
    const int Hz = 16000, Hop = 320, Core = 15 * Hz, Pad = Hz, Win = Core + 2 * Pad, V = 28; const double F = 0.02;
    const string Labels = "-aienoutsrmkldghybpwcvjzf'qx";
    const float Star = -0.7f; const double MinScore = 0.08;

    static int Main(string[] a)
    {
        var sw = Stopwatch.StartNew(); string log = "";
        try
        {
            try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
            using var job = JsonDocument.Parse(File.ReadAllText(a[1])); var j = job.RootElement; string S(string k) => j.GetProperty(k).GetString()!;
            using var ld = JsonDocument.Parse(File.ReadAllText(S("lyrics")));
            var L = ld.RootElement.GetProperty("lines").EnumerateArray().Select(l => new Line { T = l.GetProperty("t").GetDouble(), Text = l.GetProperty("text").GetString() ?? "" }).ToList();
            foreach (var l in L) l.W = l.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            var bytes = File.ReadAllBytes(S("pcm")); var x = new float[bytes.Length / 2]; for (int i = 0; i < x.Length; i++) x[i] = BitConverter.ToInt16(bytes, i * 2) / 32768f;
            var ranges = j.GetProperty("ranges").EnumerateArray().Select(r => (a: r[0].GetDouble(), b: r[1].GetDouble())).ToList();
            string ep = "", dbg = Environment.GetEnvironmentVariable("PAPERWALL_ALIGN_EM") ?? ""; double load = 0, net = 0; float[] em;
            if (dbg != "" && File.Exists(dbg)) { var eb = File.ReadAllBytes(dbg); em = new float[eb.Length / 4]; Buffer.BlockCopy(eb, 0, em, 0, eb.Length); foreach (var i in Enumerable.Range(0, em.Length / V)) if (!ranges.Any(q => i * F >= q.a && i * F <= q.b)) em.AsSpan(i * V, V).Fill(float.NaN); }
            else { em = Emissions(a[0], x, ranges, j.TryGetProperty("em", out var ej) ? ej.GetString()! : "", out ep, out load, out net); if (dbg != "") { var eb = new byte[em.Length * 4]; Buffer.BlockCopy(em, 0, eb, 0, eb.Length); File.WriteAllBytes(dbg, eb); } }
            long ver = ld.RootElement.TryGetProperty("ver", out var ve) ? ve.GetInt64() : 0; int full = 0; double prev = 0; bool hadPrev = false; string wf = S("words"); var old = Previous(wf, ver, L, ref prev, ref hadPrev, ref full);
            // 1. how far this recording is from the listed times
            double heard = ranges.Sum(r => r.b - r.a), total = x.Length / (double)Hz; double off = prev; int votes = 0; double near = 0;
            // the offset on which most of the clearly recognised lines agree
            void Vote(double win, double around)
            {
                Align(em, L, ranges, win, around); var d = L.Where(l => l.At != null && l.Score > 0.4).Select(l => l.At![0] - l.T).OrderBy(v => v).ToList(); votes = d.Count; near = 0; if (votes < 5) return;
                var best = d.Select(c => d.Where(v => Math.Abs(v - c) < 0.5).ToList()).MaxBy(g => g.Count)!; near = best.Count / (double)votes; off = best[best.Count / 2];
            }
            // few lines, but so close to each other that it cannot be an accident (checked on wrong lyrics: 0 of 210)
            bool Tight()
            {
                var d = L.Where(l => l.At != null && l.Score > 0.3 && l.W.Sum(w => Romanize.Word(w).Length) >= 4).Select(l => l.At![0] - l.T).OrderBy(v => v).ToList(); int n = d.Count; if (n < 3) return false;
                var g = d.Select(c => d.Where(v => Math.Abs(v - c) <= 0.25).ToList()).MaxBy(x => x.Count)!; int k = g.Count; if (k < 3 || k < n * 0.6) return false;
                double p = 0.1, t = 0; for (int i = k - 1; i < n; i++) { double c = 1; for (int q = 0; q < i; q++) c = c * (n - 1 - q) / (q + 1); t += c * Math.Pow(p, i) * Math.Pow(1 - p, n - 1 - i); }
                if (t * n >= 0.01) return false; off = g[k / 2]; votes = n; near = k / (double)n; return true;
            }
            Vote(2.5, prev); bool ok = votes >= 5 && near >= 0.6 || Tight();
            if (!ok && heard > total * 0.75) { Vote(0, 0); ok = votes * near >= 5 && near >= 0.4; }        // another cut of the song: search without hints
            if (!ok) { off = prev; if (!hadPrev) { foreach (var l in L) l.At = null; } }     // not confirmed: a wrong place looks like a result too, so nothing is accepted
            // 2. the words
            if (ok || hadPrev) Align(em, L, ranges, 1.5, off);
            foreach (var l in L) if (l.At != null && (l.Score < MinScore || !Plausible(l, off))) l.At = null;
            int fresh = L.Count(l => l.At != null); Merge(L, old); int all = L.Count(l => l.At != null);
            log = $"строк с временем слов {all} из {L.Count(l => l.W.Length > 0)} (сейчас {fresh}), сдвиг {off:+0.00;-0.00;0.00} с ({votes} строк, согласны {near * 100:0}%), звук {heard:0} из {total:0} с; {ep}, загрузка {load:0.0} с, сеть {net:0.0} с, всего {sw.Elapsed.TotalSeconds:0.0} с";
            var o = JsonSerializer.Serialize(new { v = 2, ver, full = full + (heard > total * 0.85 ? 1 : 0), off = Math.Round(off, 2), sure = ok || hadPrev, log, lines = L.Select(l => l.At == null ? null : new { t = l.At.Select(v => Math.Round(v, 2)), s = Math.Round(l.Score, 2) }) });
            File.WriteAllText(wf + ".tmp", o); File.Move(wf + ".tmp", wf, true); File.WriteAllText(a[1] + ".log", log); return 0;
        }
        catch (Exception e) { try { File.WriteAllText(a[1] + ".log", "ошибка: " + e.Message); } catch { } return 1; }
    }

    static bool Plausible(Line l, double off)
    {
        double d = l.At![0] - l.T - off; if (Math.Abs(d) > 1.4) return false;
        for (int i = 1; i < l.At.Length; i++) if (l.At[i] - l.At[i - 1] > 6) return false;      // a word torn away from its line
        return true;
    }
    record Old(double[] At, double Score);
    static Dictionary<int, Old> Previous(string f, long ver, List<Line> L, ref double off, ref bool sure, ref int full)
    {
        var r = new Dictionary<int, Old>(); if (!File.Exists(f)) return r;
        try
        {
            using var d = JsonDocument.Parse(File.ReadAllText(f)); var e = d.RootElement; if (e.GetProperty("ver").GetInt64() != ver || e.GetProperty("lines").GetArrayLength() != L.Count) return r; full = e.GetProperty("full").GetInt32(); sure = e.GetProperty("sure").GetBoolean(); if (sure) off = e.GetProperty("off").GetDouble(); int i = 0; if (e.GetProperty("v").GetInt32() < 2) { full = 0; return r; }   // before v2 the first words after a break could be too early
            foreach (var l in e.GetProperty("lines").EnumerateArray()) { if (l.ValueKind == JsonValueKind.Object && i < L.Count) { var t = l.GetProperty("t").EnumerateArray().Select(v => v.GetDouble()).ToArray(); if (t.Length == L[i].W.Length) r[i] = new Old(t, l.GetProperty("s").GetDouble()); } i++; }
        }
        catch { }
        return r;
    }
    static void Merge(List<Line> L, Dictionary<int, Old> old) { foreach (var (i, o) in old) if (L[i].At == null || o.Score > L[i].Score) { L[i].At = o.At; L[i].Score = o.Score; } }

    // letters heard in every 20 ms: log-probabilities, NaN where nothing was recorded
    // keep: file with what was found earlier in this listening, so that a part of the song is worked on once
    static float[] Emissions(string model, float[] x, List<(double a, double b)> ranges, string keep, out string ep, out double load, out double net)
    {
        var sw = Stopwatch.StartNew(); InferenceSession ses; ep = "DirectML";
        InferenceSession Cpu() { var o = new SessionOptions { LogSeverityLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_ERROR, IntraOpNumThreads = Math.Max(1, Environment.ProcessorCount / 2) }; return new InferenceSession(model, o); }
        if (Environment.GetEnvironmentVariable("PAPERWALL_ALIGN_CPU") == "1") { ep = "CPU"; ses = Cpu(); }
        else try { var so = new SessionOptions { LogSeverityLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_ERROR, EnableMemoryPattern = false, ExecutionMode = ExecutionMode.ORT_SEQUENTIAL }; so.AppendExecutionProvider_DML(0); ses = new InferenceSession(model, so); } catch (Exception e) { ep = "CPU (" + e.Message.Split('\n')[0] + ")"; ses = Cpu(); }
        load = sw.Elapsed.TotalSeconds; sw.Restart();
        int T = x.Length / Hop; var em = new float[T * V]; Array.Fill(em, float.NaN); int parts = (x.Length + Core - 1) / Core; var done = new byte[parts];
        if (keep != "" && File.Exists(keep)) try { var k = File.ReadAllBytes(keep); if (k.Length == parts + em.Length * 4) { Buffer.BlockCopy(k, 0, done, 0, parts); Buffer.BlockCopy(k, parts, em, 0, em.Length * 4); } } catch { }
        for (int c = 0; c < parts; c++) if (done[c] == 0) em.AsSpan(c * (Core / Hop) * V, Math.Min(Core / Hop, T - c * (Core / Hop)) * V).Fill(float.NaN);
        using (ses) for (int c = 0; c < x.Length; c += Core)
        {
            double t0 = c / (double)Hz, t1 = Math.Min(x.Length, c + Core) / (double)Hz; if (done[c / Core] != 0 || !ranges.Any(r => r.b > t0 + 0.5 && r.a < t1 - 0.5)) continue;
            var y = new float[Win]; double mean = 0, sd = 0; int n = 0;
            for (int i = 0; i < Win; i++) { int k = c - Pad + i; if (k >= 0 && k < x.Length) { y[i] = x[k]; mean += y[i]; n++; } }
            mean /= n; for (int i = 0; i < Win; i++) { int k = c - Pad + i; if (k >= 0 && k < x.Length) { double v = y[i] - mean; sd += v * v; } } sd = Math.Sqrt(sd / n + 1e-9);
            var h = new Float16[Win]; for (int i = 0; i < Win; i++) { int k = c - Pad + i; h[i] = k >= 0 && k < x.Length ? (Float16)(float)((y[i] - mean) / sd) : (Float16)0f; }
            using var r2 = ses.Run(new[] { NamedOnnxValue.CreateFromTensor("x", new DenseTensor<Float16>(h, new[] { 1, Win })) }); var o = ((DenseTensor<float>)r2[0].AsTensor<float>()).Buffer.Span; int fr = o.Length / V;
            for (int f = 0; f < Core / Hop && c / Hop + f < T; f++) { int q = Pad / Hop + f; if (q >= fr) break; double t = (c / Hop + f) * F; if (ranges.Any(r => t >= r.a && t <= r.b)) o.Slice(q * V, V).CopyTo(em.AsSpan((c / Hop + f) * V)); }
            if (ranges.Any(r => r.a <= Math.Max(0, t0 - 1) + 0.05 && r.b >= Math.Min(x.Length / (double)Hz, t1 + 1) - 0.05)) done[c / Core] = 1;
        }
        if (keep != "") try { var k = new byte[parts + em.Length * 4]; Buffer.BlockCopy(done, 0, k, 0, parts); Buffer.BlockCopy(em, 0, k, parts, em.Length * 4); File.WriteAllBytes(keep, k); } catch { }
        net = sw.Elapsed.TotalSeconds; return em;
    }

    // CTC alignment of the whole text at once: letters in order, anything may sound between the lines; with win > 0 a line stays within +-win of its listed time + off
    static void Align(float[] em, List<Line> L, List<(double a, double b)> ranges, double win, double off)
    {
        int T = em.Length / V; var st = new List<int> { -1 }; var own = new List<int> { -1 }; var lo = new List<int> { 0 }; var hi = new List<int> { int.MaxValue }; var words = new List<(Line l, int w)>();
        for (int i = 0; i < L.Count; i++)
        {
            var l = L[i]; l.At = null; l.Score = 0; if (l.W.Length == 0) continue;
            double end = i + 1 < L.Count ? Math.Max(L[i + 1].T, l.T + 1) : l.T + 12, a = l.T + off, b = end + off;
            if (win > 0) { a -= win; b += win; if (!ranges.Any(r => r.a <= Math.Max(0, a + win - 0.3) && r.b >= Math.Min(b - win, T * F) - 0.3)) continue; } else { a = 0; b = 1e6; }   // only lines heard completely
            var rom = l.W.Select(Romanize.Word).ToArray(); if (rom.All(r => r == "")) continue;
            for (int w = 0; w < rom.Length; w++)
            {
                if (rom[w] == "") continue; words.Add((l, w));
                foreach (var ch in rom[w]) { st.Add(Labels.IndexOf(ch)); own.Add(words.Count - 1); lo.Add((int)(a / F)); hi.Add((int)(b / F)); st.Add(0); own.Add(-1); lo.Add((int)(a / F)); hi.Add((int)(b / F)); }
            }
            st[^1] = -1; lo[^1] = 0; hi[^1] = int.MaxValue;
        }
        if (words.Count == 0) return; if ((long)T * st.Count > 1_200_000_000) throw new Exception("the lyrics are too long");   // a normal song needs about 0.1 billion
        int N = st.Count; var s = new float[N]; var q = new float[N]; Array.Fill(s, -1e9f); s[0] = 0; var bp = new byte[(long)T * N];
        for (int t = 0; t < T; t++)
        {
            // silence costs the same between the lines and inside them: otherwise the first word after a break is drawn to the beginning of the silence
            int row = t * V; bool gap = float.IsNaN(em[row]); float any = gap ? Star : Math.Max(Star, em[row] - 0.001f); long bo = (long)t * N;
            for (int n = 0; n < N; n++)
            {
                float m = s[n]; byte p = 0; if (n > 0 && s[n - 1] > m) { m = s[n - 1]; p = 1; } if (n > 1 && st[n] > 0 && st[n - 1] == 0 && st[n - 2] != st[n] && s[n - 2] > m) { m = s[n - 2]; p = 2; }
                bp[bo + n] = p; q[n] = t < lo[n] || t > hi[n] ? -1e9f : m + (st[n] < 0 ? any : gap ? -12f : em[row + st[n]]);
            }
            (s, q) = (q, s);
        }
        int c = N - 1; if (s[c] < -1e8f) return; var at = new int[words.Count]; Array.Fill(at, -1); var sum = new double[words.Count]; var cnt = new int[words.Count];
        for (int t = T - 1; t >= 0; t--) { int o = own[c]; if (o >= 0) { at[o] = t; sum[o] += Math.Exp(em[t * V + st[c]]); cnt[o]++; } c -= bp[(long)t * N + c]; }
        foreach (var g in words.Select((w, i) => (w.l, w.w, i)).GroupBy(z => z.l))
        {
            if (g.Any(z => at[z.i] < 0)) continue; var l = g.Key; var r = new double[l.W.Length]; Array.Fill(r, double.NaN); foreach (var z in g) r[z.w] = at[z.i] * F;
            l.Score = g.Average(z => sum[z.i] / cnt[z.i]); if (double.IsNaN(l.Score)) continue;
            // numbers and signs have no letters: they share the time between the neighbours
            for (int i = 0; i < r.Length; i++) if (double.IsNaN(r[i])) { int e = i; while (e < r.Length && double.IsNaN(r[e])) e++; double A = i > 0 ? r[i - 1] : (e < r.Length ? r[e] - 0.25 * (e - i) - 0.25 : 0), B = e < r.Length ? r[e] : A + 0.3 * (e - i + 1); for (int k = i; k < e; k++) r[k] = A + (B - A) * (k - i + 1) / (e - i + 1); }
            l.At = r;
        }
    }
}
