using Godot;
using System;
using System.Runtime.InteropServices;
using System.Text;

// Mouse pointer position in primary-screen coordinates and whether it is over the bare desktop (not over a window).
public static class Pointer
{
    [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; }
    [DllImport("user32")] static extern bool GetCursorPos(out PT p);
    [DllImport("user32")] static extern IntPtr WindowFromPoint(PT p);
    [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr h, uint f);
    [DllImport("user32")] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    public static Vector2 Pos; public static bool OnDesktop, Fake;   // Fake: demo mode / screenshots
    static PT last; static double checkAt, originAt; static Vector2I origin; static readonly StringBuilder sb = new(64);
    public static void Update()
    {
        if (Fake) return; double now = Time.GetTicksMsec();
        if (!GetCursorPos(out var p)) { OnDesktop = false; return; }
        if (p.X == last.X && p.Y == last.Y && now < checkAt) return; last = p; checkAt = now + 250;   // a still pointer: a window may still open under it
        if (now >= originAt) { originAt = now + 5000; origin = DisplayServer.ScreenGetPosition(DisplayServer.GetPrimaryScreen()); }
        Pos = new Vector2(p.X - origin.X, p.Y - origin.Y);
        var h = WindowFromPoint(p); var root = h == IntPtr.Zero ? IntPtr.Zero : GetAncestor(h, 2);
        sb.Clear(); GetClassName(root == IntPtr.Zero ? h : root, sb, 64);
        OnDesktop = sb.ToString() is "Progman" or "WorkerW";
    }
}

