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
    public static void Update(Vector2I origin)
    {
        if (Fake) return;
        if (!GetCursorPos(out var p)) { OnDesktop = false; return; }
        Pos = new Vector2(p.X - origin.X, p.Y - origin.Y);
        var h = WindowFromPoint(p); var root = h == IntPtr.Zero ? IntPtr.Zero : GetAncestor(h, 2);
        var sb = new StringBuilder(64); GetClassName(root == IntPtr.Zero ? h : root, sb, 64);
        OnDesktop = sb.ToString() is "Progman" or "WorkerW";
    }
}

