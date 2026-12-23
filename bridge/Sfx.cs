using NAudio.Wave;
using NAudio.Wave.SampleProviders;

// Short interface sounds, only in answer to an action of the user. The files are made by tools/make_sounds.py and live inside the exe.
// The output is opened for the first sound and closed 4 s after the last one, so at rest it costs nothing.
static class Sfx
{
    public static volatile bool Enabled = true; static volatile float volume = 0.6f; static long until;
    static readonly Dictionary<string, float[]> bank = new(); static readonly System.Collections.Concurrent.BlockingCollection<string> queue = new(16);
    static long Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    // the visuals listen to everything the PC plays: while a sound of ours is heard they must not take it for a beat or a voice
    public static bool Heard(long atMs) => atMs < Interlocked.Read(ref until);
    public static void Start()
    {
        try { var c = Cfg.Load(); Enabled = c["sounds"]?.GetValue<bool>() ?? true; volume = (float)Math.Clamp(c["sound_volume"]?.GetValue<double>() ?? 0.6, 0, 1); } catch { }
        new Thread(Work) { IsBackground = true, Name = "sounds" }.Start();
    }
    public static void Play(string name) { if (Enabled) queue.TryAdd(name); }
    static float[] Load(string name)
    {
        if (bank.TryGetValue(name, out var s)) return s;
        using var r = new WaveFileReader(typeof(Sfx).Assembly.GetManifestResourceStream("sounds." + name + ".wav")!); var p = r.ToSampleProvider(); s = new float[r.SampleCount * 2]; p.Read(s, 0, s.Length); return bank[name] = s;
    }
    sealed class Clip : ISampleProvider
    {
        readonly float[] d; readonly float v; int at; public Clip(float[] data, float vol) { d = data; v = vol; }
        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(44100, 2);
        public int Read(float[] b, int o, int n) { n = Math.Min(n, d.Length - at); for (int i = 0; i < n; i++) b[o + i] = d[at + i] * v; at += n; return n; }
    }
    static void Work()
    {
        WaveOutEvent? dev = null; MixingSampleProvider? mix = null;
        // the first click must sound at once: everything is read and tried once in advance, without a sound
        try { foreach (var r in typeof(Sfx).Assembly.GetManifestResourceNames()) if (r.StartsWith("sounds.")) Load(r[7..^4]); if (Enabled) { using var t = new WaveOutEvent { DesiredLatency = 80, NumberOfBuffers = 3 }; t.Init(new Clip(new float[8820], 0)); t.Play(); Thread.Sleep(120); } } catch { }
        while (true)
        {
            if (!queue.TryTake(out var name, dev == null ? -1 : 4000)) { if (Now() < Interlocked.Read(ref until)) continue; dev!.Dispose(); dev = null; continue; }
            try
            {
                var s = Load(name);
                if (dev == null || dev.PlaybackState != PlaybackState.Playing) { dev?.Dispose(); mix = new MixingSampleProvider(WaveFormat.CreateIeeeFloatWaveFormat(44100, 2)) { ReadFully = true }; dev = new WaveOutEvent { DesiredLatency = 80, NumberOfBuffers = 3 }; dev.Init(mix); dev.Play(); }
                Interlocked.Exchange(ref until, Math.Max(Interlocked.Read(ref until), Now() + s.Length / 88 + 200)); mix!.AddMixerInput((ISampleProvider)new Clip(s, volume));
            }
            catch (Exception e) { Program.Log("sound: " + e.Message); try { dev?.Dispose(); } catch { } dev = null; }   // no output device, or it was unplugged
        }
    }
}
