using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;

// Small guards: child programs that cannot outlive the bridge, a check of folders we start programs from, names of processes.
static class Safe
{
    // --- children live in a job that Windows closes together with the bridge, whatever way it ends
    [StructLayout(LayoutKind.Sequential)] struct Basic { public long a, b; public uint flags; public UIntPtr min, max; public uint active; public UIntPtr affinity; public uint prio, sched; }
    [StructLayout(LayoutKind.Sequential)] struct Io { public ulong a, b, c, d, e, f; }
    [StructLayout(LayoutKind.Sequential)] struct Ext { public Basic basic; public Io io; public UIntPtr pm, jm, pp, pj; }
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr sec, string? name);
    [DllImport("kernel32")] static extern bool SetInformationJobObject(IntPtr job, int cls, ref Ext info, int len);
    [DllImport("kernel32")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
    static readonly IntPtr job = MakeJob();
    static IntPtr MakeJob() { var j = CreateJobObject(IntPtr.Zero, null); var i = new Ext(); i.basic.flags = 0x2000; if (j != IntPtr.Zero && !SetInformationJobObject(j, 9, ref i, Marshal.SizeOf<Ext>())) Program.Log("job: not set"); return j; }   // KILL_ON_JOB_CLOSE
    public static void Tie(Process p) { try { if (!AssignProcessToJobObject(job, p.Handle)) Program.Log("job: process not added"); } catch (Exception e) { Program.Log("job: " + e.Message); } }

    // --- a program may be started only from a local folder where other accounts of this PC cannot replace files
    public static string? WhyNot(string dir)
    {
        try
        {
            dir = Path.GetFullPath(dir); if (dir.StartsWith(@"\\")) return "a network path"; if (new DriveInfo(Path.GetPathRoot(dir)!).DriveType == DriveType.Network) return "a network drive";
            foreach (var f in Directory.EnumerateFiles(dir).Prepend(dir))
            {
                FileSystemSecurity s = f == dir ? new DirectoryInfo(f).GetAccessControl(AccessControlSections.Access) : new FileInfo(f).GetAccessControl(AccessControlSections.Access);
                foreach (FileSystemAccessRule r in s.GetAccessRules(true, true, typeof(SecurityIdentifier)))
                {
                    if (r.AccessControlType != AccessControlType.Allow || (r.PropagationFlags & PropagationFlags.InheritOnly) != 0) continue; var id = (SecurityIdentifier)r.IdentityReference;
                    bool wide = id.IsWellKnown(WellKnownSidType.WorldSid) || id.IsWellKnown(WellKnownSidType.AuthenticatedUserSid) || id.IsWellKnown(WellKnownSidType.BuiltinUsersSid) || id.IsWellKnown(WellKnownSidType.InteractiveSid);
                    const FileSystemRights W = FileSystemRights.WriteData | FileSystemRights.AppendData | FileSystemRights.Delete | FileSystemRights.DeleteSubdirectoriesAndFiles | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;
                    if (wide && (r.FileSystemRights & W) != 0) return $"other accounts may change {Path.GetFileName(f)}";
                }
            }
            return null;
        }
        catch (Exception e) { return e.Message; }
    }
    public static readonly string Sys = Environment.SystemDirectory, Win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

    // --- process names: the window checks ask for them many times a second
    static readonly Dictionary<uint, (string n, long t)> names = new();
    public static string Name(uint pid)
    {
        long now = Environment.TickCount64; lock (names)
        {
            if (names.TryGetValue(pid, out var e) && now - e.t < 5000) return e.n; if (names.Count > 300) names.Clear();
            string n = ""; try { using var p = Process.GetProcessById((int)pid); n = p.ProcessName; } catch { }
            names[pid] = (n, now); return n;
        }
    }
}
