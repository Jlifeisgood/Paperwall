using Windows.Storage.Streams;

// Cover of the song. Players name a new song first and give its cover later (4 songs of 10), sometimes the old cover comes with the new name.
// So it is asked for several times, and what belongs to the previous song does not stay on the screen.
class CoverWatch
{
    static readonly double[] Plan = { 0, 0.4, 0.9, 1.4, 1.9, 2.5, 3.5, 5, 7, 10, 14, 20 };   // seconds after the change
    const double NoneAfter = 2.4;
    double start, next; int step; ulong shown, before; bool got; double gotAt;
    public string Path = ""; public int Ver; public readonly string Dir; public Action<string> Log = _ => { };
    public CoverWatch(string dir) { Dir = dir; }
    public void Song(double now) { start = now; step = 0; next = now; before = shown; got = false; }
    public bool Due(double now) => now >= next;
    static ulong Hash(byte[] b) { ulong h = 14695981039346656037; foreach (var x in b) h = (h ^ x) * 1099511628211; return h | 1; }

    // what the player gives at this moment: null means no cover
    public void Take(byte[]? b, double now)
    {
        double el = now - start; while (step < Plan.Length && Plan[step] <= el) step++;
        if (b is { Length: > 0 })
        {
            ulong h = Hash(b); bool other = h != before;
            if (h != shown)
            {
                Ver++; Path = System.IO.Path.Combine(Dir, $"cover{Ver % 2}.img"); File.WriteAllBytes(Path, b); shown = h; Log($"обложка: {b.Length} байт, через {el:0.0} с");
            }
            if (other && !got) { got = true; gotAt = now; }
        }
        else if (el >= NoneAfter && shown != 0 && (shown == before && !got)) { Ver++; Path = ""; shown = 0; Log("обложка: плеер её не дал"); }
        // the right one is here: two more looks. The same as before (an album) or none: to the end of the plan, then rarely
        next = got ? now - gotAt < 1.9 ? gotAt + 2 : now - gotAt < 5.9 ? gotAt + 6 : double.MaxValue : step < Plan.Length ? start + Plan[step] : b == null ? now + 5 : double.MaxValue;
    }

    public static async Task<byte[]?> Read(IRandomAccessStreamReference? r)
    {
        if (r == null) return null; using var s = await r.OpenReadAsync(); if (s.Size == 0) return null; if (s.Size > 12_000_000) throw new Exception($"size {s.Size}");
        var b = new byte[s.Size]; using var d = new DataReader(s); await d.LoadAsync((uint)s.Size); d.ReadBytes(b); return b;
    }
}
