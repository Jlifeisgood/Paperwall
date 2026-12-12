using Godot;
using System;
using System.Runtime.InteropServices;

// Puts the window under the desktop icons.
//  - Windows 11 24H2+: the window becomes a child of Progman, right below SHELLDLL_DefView.
//  - Windows 10 / Windows 11 before 24H2 (classic method, UNTESTED on real machines): child of the WorkerW that sits behind the icons.
// The window covers the primary monitor only; positions are computed relative to the virtual desktop.
public partial class Main
{
    delegate bool EnumWindowsProc(IntPtr h, IntPtr l);
    [DllImport("user32")] static extern bool EnumWindows(EnumWindowsProc cb, IntPtr l);

    void EmbedUnderIcons(bool layered)
    {
        int prim = DisplayServer.GetPrimaryScreen();
        var mpos = DisplayServer.ScreenGetPosition(prim); var msize = DisplayServer.ScreenGetSize(prim);
        DisplayServer.WindowSetSize(msize);
        hwnd = (IntPtr)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle);
        var prog = FindWindow("Progman", null);
        SendMessageTimeout(prog, 0x052C, IntPtr.Zero, IntPtr.Zero, 0, 1000, out _);
        var dv = FindWindowEx(prog, IntPtr.Zero, "SHELLDLL_DefView", null);
        bool modern = dv != IntPtr.Zero; IntPtr parent = prog, after = IntPtr.Zero;
        if (modern) after = dv;
        else
        {
            IntPtr ww = IntPtr.Zero;
            EnumWindows((h, _) => { if (FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) ww = FindWindowEx(IntPtr.Zero, h, "WorkerW", null); return true; }, IntPtr.Zero);
            if (ww != IntPtr.Zero) parent = ww;
        }
        long st = (long)GetWL(hwnd, -16);
        st = (st & ~0x80000000L & ~0x00C00000L) | 0x40000000L | 0x10000000L | 0x04000000L;
        SetWL(hwnd, -16, (IntPtr)st);
        SetParent(hwnd, parent);
        bool useLayered = layered && modern;
        long ex = (long)GetWL(hwnd, -20);
        ex |= 0x80 | 0x8000000 | (useLayered ? 0x80000 : 0);
        SetWL(hwnd, -20, (IntPtr)ex);
        if (useLayered) SetLayeredWindowAttributes(hwnd, 0, 255, 2);
        ShowWindow(hwnd, 9);   // the process starts minimized (no flash on screen); restore it now that it is a child window
        GetWindowRect(parent, out var pr);
        SetWindowPos(hwnd, after, mpos.X - pr.L, mpos.Y - pr.T, msize.X, msize.Y, 0x0010 | 0x0040 | 0x0020);
        GD.Print($"embedded hwnd={hwnd:X} parent={parent:X} mode={(modern ? "progman" : "workerw")} monitor={mpos}+{msize}");
    }
}

