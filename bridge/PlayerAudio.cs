using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using NAudio.CoreAudioApi;

// Sound of the player only (Windows "process loopback", 10 2004+): notifications, calls and games are never captured.
// Delivers 16 kHz mono blocks with the UTC time of their first sample.
class PlayerAudio : IDisposable
{
    public const int Hz = 16000;
    [StructLayout(LayoutKind.Sequential)] struct Params { public int type, pid, mode; }                 // type 1 = process loopback, mode 0 = the process and its children
    [StructLayout(LayoutKind.Sequential)] struct PropBlob { public ushort vt, r1, r2, r3; public int size; public IntPtr data; }
    [StructLayout(LayoutKind.Sequential, Pack = 2)] struct Fmt { public short tag, ch; public int hz, bps; public short align, bits, cb; }
    [ComImport, Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IHandler { void ActivateCompleted(IOp op); }
    [ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IOp { void GetActivateResult(out int hr, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IClient
    {
        [PreserveSig] int Initialize(int share, uint flags, long dur, long period, ref Fmt f, IntPtr session);
        [PreserveSig] int GetBufferSize(out uint n); [PreserveSig] int GetStreamLatency(out long l); [PreserveSig] int GetCurrentPadding(out uint p);
        [PreserveSig] int IsFormatSupported(int share, IntPtr f, out IntPtr close); [PreserveSig] int GetMixFormat(out IntPtr f); [PreserveSig] int GetDevicePeriod(out long a, out long b);
        [PreserveSig] int Start(); [PreserveSig] int Stop(); [PreserveSig] int Reset(); [PreserveSig] int SetEventHandle(IntPtr h);
        [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    }
    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICapture { [PreserveSig] int GetBuffer(out IntPtr data, out uint frames, out uint flags, out ulong dev, out ulong qpc); [PreserveSig] int ReleaseBuffer(uint n); [PreserveSig] int GetNextPacketSize(out uint n); }
    [DllImport("mmdevapi", ExactSpelling = true, PreserveSig = false)] static extern void ActivateAudioInterfaceAsync([MarshalAs(UnmanagedType.LPWStr)] string path, ref Guid iid, ref PropBlob p, IHandler h, out IOp op);
    class Handler : IHandler { public readonly ManualResetEventSlim Done = new(); public void ActivateCompleted(IOp op) => Done.Set(); }

    public readonly int Pid; readonly Action<float[], long> sink; volatile bool stop; readonly Thread th; public string Error = "";
    public PlayerAudio(int pid, Action<float[], long> onBlock) { Pid = pid; sink = onBlock; th = new Thread(Run) { IsBackground = true, Name = "player audio" }; th.SetApartmentState(ApartmentState.MTA); th.Start(); }
    public bool Alive => th.IsAlive;
    public void Dispose() { stop = true; }

    void Run()
    {
        IntPtr mem = IntPtr.Zero; IClient? c = null;
        try
        {
            var a = new Params { type = 1, pid = Pid, mode = 0 }; mem = Marshal.AllocHGlobal(Marshal.SizeOf<Params>()); Marshal.StructureToPtr(a, mem, false);
            var pv = new PropBlob { vt = 65, size = Marshal.SizeOf<Params>(), data = mem }; var iid = typeof(IClient).GUID; var h = new Handler();
            ActivateAudioInterfaceAsync("VAD\\Process_Loopback", ref iid, ref pv, h, out var op); if (!h.Done.Wait(5000)) throw new Exception("no answer from Windows audio");
            op.GetActivateResult(out int hr, out var o); Marshal.ThrowExceptionForHR(hr); c = (IClient)o;
            var f = new Fmt { tag = 1, ch = 2, hz = 48000, bits = 16, align = 4, bps = 192000 };
            Marshal.ThrowExceptionForHR(c.Initialize(0, 0x00020000 | 0x00040000, 2_000_000, 0, ref f, IntPtr.Zero));   // loopback + event
            var ic = typeof(ICapture).GUID; Marshal.ThrowExceptionForHR(c.GetService(ref ic, out var co)); var cap = (ICapture)co; using var ev = new AutoResetEvent(false); Marshal.ThrowExceptionForHR(c.SetEventHandle(ev.SafeWaitHandle.DangerousGetHandle())); Marshal.ThrowExceptionForHR(c.Start());
            while (!stop)
            {
                ev.WaitOne(200);   // the real buffer is much shorter than requested: polling every 40 ms lost a quarter of the sound
                while (!stop && cap.GetNextPacketSize(out uint n) == 0 && n > 0)
                {
                    Marshal.ThrowExceptionForHR(cap.GetBuffer(out var data, out uint fr, out uint flags, out _, out ulong qpc)); var s = new short[fr * 2]; var b = new float[fr];
                    if ((flags & 2) == 0) { Marshal.Copy(data, s, 0, (int)fr * 2); for (int i = 0; i < fr; i++) b[i] = (s[i * 2] + s[i * 2 + 1]) / 65536f; }
                    cap.ReleaseBuffer(fr);
                    double ago = Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency - qpc / 10000.0; if (qpc == 0 || ago < -50 || ago > 3000) ago = fr / 48.0;
                    var d = Down(b); if (d.Length > 0) sink(d, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - (long)ago);
                }
            }
            c.Stop();
        }
        catch (Exception e) { Error = e.Message; }
        finally { if (mem != IntPtr.Zero) Marshal.FreeHGlobal(mem); if (c != null) try { Marshal.FinalReleaseComObject(c); } catch { } }
    }

    // 48 -> 16 kHz: low-pass at 7 kHz (47 taps), then every third sample
    static readonly float[] Fir = MakeFir(); readonly float[] hist = new float[Fir.Length]; int hp, phase;
    static float[] MakeFir() { int n = 47; var h = new float[n]; double sum = 0; for (int i = 0; i < n; i++) { double x = i - (n - 1) / 2.0, k = 2 * 7000.0 / 48000, v = (x == 0 ? k : Math.Sin(Math.PI * k * x) / (Math.PI * x)) * (0.54 - 0.46 * Math.Cos(2 * Math.PI * i / (n - 1))); h[i] = (float)v; sum += v; } for (int i = 0; i < n; i++) h[i] /= (float)sum; return h; }
    float[] Down(float[] x)
    {
        var o = new List<float>(x.Length / 3 + 1);
        foreach (var v in x) { hist[hp] = v; hp = (hp + 1) % hist.Length; if (++phase < 3) continue; phase = 0; float s = 0; for (int i = 0, j = hp; i < Fir.Length; i++) { s += Fir[i] * hist[j]; if (++j == hist.Length) j = 0; } o.Add(s); }
        return o.ToArray();
    }

    // ---- which process is the player: among the programs making sound now, the one whose identity matches the media session
    [DllImport("ntdll")] static extern int NtQueryInformationProcess(IntPtr h, int cls, IntPtr[] info, int len, out int ret);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr h, ref int len, StringBuilder id);
    [DllImport("shell32")] static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IStore s);
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IStore { void GetCount(out int n); void GetAt(int i, out Key k); [PreserveSig] int GetValue(ref Key k, IntPtr pv); }
    [StructLayout(LayoutKind.Sequential, Pack = 4)] struct Key { public Guid f; public int id; }
    static int Parent(Process p) { var i = new IntPtr[6]; return NtQueryInformationProcess(p.Handle, 0, i, IntPtr.Size * 6, out _) == 0 ? (int)i[5] : 0; }
    static string N(string s) => new(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
    static string WindowId(IntPtr h)
    {
        try { var iid = typeof(IStore).GUID; if (SHGetPropertyStoreForWindow(h, ref iid, out var s) != 0) return ""; var k = new Key { f = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), id = 5 }; var pv = Marshal.AllocHGlobal(24); try { for (int i = 0; i < 24; i += 8) Marshal.WriteInt64(pv, i, 0); if (s.GetValue(ref k, pv) != 0 || Marshal.ReadInt16(pv) != 31) return ""; var p = Marshal.ReadIntPtr(pv, 8); var r = Marshal.PtrToStringUni(p) ?? ""; Marshal.FreeCoTaskMem(p); return r; } finally { Marshal.FreeHGlobal(pv); } } catch { return ""; }
    }
    // the topmost process with the same exe (browsers and Electron players play sound from a child process)
    static int Root(int pid)
    {
        int top = pid; try { var p = Process.GetProcessById(pid); while (true) { var q = Process.GetProcessById(Parent(p)); if (q.ProcessName != p.ProcessName || q.StartTime > p.StartTime) break; p = q; top = p.Id; } } catch { }   // the parent of the topmost one has usually ended
        return top;
    }
    // the exe behind an application id, as the Start menu knows it (Yandex Music: id "ru.yandex.desktop.music", exe with a Russian name)
    static readonly Dictionary<string, string> exes = new();
    static string ExeOf(string app)
    {
        lock (exes)
        {
            if (exes.TryGetValue(app, out var e)) return e; e = "";
            try { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!; dynamic it = sh.NameSpace("shell:AppsFolder").ParseName(app); if (it != null) e = (string?)it.ExtendedProperty("System.Link.TargetParsingPath") ?? ""; } catch { }
            return exes[app] = e;
        }
    }
    static bool Matches(int root, string app)
    {
        try
        {
            using var p = Process.GetProcessById(root); string a = N(app), n = N(p.ProcessName); if (n.Length > 2 && (a.Contains(n) || n.Contains(a.Replace("exe", "")) && a.Length > 5)) return true;
            string exe = ExeOf(app); if (exe != "" && string.Equals(exe, p.MainModule?.FileName, StringComparison.OrdinalIgnoreCase)) return true;
            var sb = new StringBuilder(256); int len = 256; if (GetApplicationUserModelId(p.Handle, ref len, sb) == 0 && N(sb.ToString()) == a) return true;
            bool hit = false; Native.EnumWindows((h, _) => { Native.GetWindowThreadProcessId(h, out uint w); if (w == root && N(WindowId(h)) == a) { hit = true; return false; } return true; }, IntPtr.Zero); return hit;
        }
        catch { return false; }
    }
    public static int FindPlayer(string app, StringBuilder? trace = null)
    {
        using var en = new MMDeviceEnumerator(); int found = 0;
        foreach (var d in en.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active)) using (d)
        {
            var ss = d.AudioSessionManager.Sessions;
            for (int i = 0; i < ss.Count; i++)
            {
                var x = ss[i]; int pid = (int)x.GetProcessID; if (pid == 0) continue; int root = Root(pid); bool m = Matches(root, app);
                trace?.AppendLine($"  pid {pid} root {root} {(Try(() => Process.GetProcessById(root).ProcessName))} state {x.State} match {m}");
                if (m && (found == 0 || x.State == NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateActive)) found = root;
            }
        }
        return found;
    }
    static string Try(Func<string> f) { try { return f(); } catch (Exception e) { return e.GetType().Name; } }
}
