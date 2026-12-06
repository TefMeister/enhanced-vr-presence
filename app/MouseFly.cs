// MouseFly.cs -- Enhanced VR Presence: the mouse flies the camera ON THE GAME'S OWN PICTURE.
//
// Tefa, 2026-12-06 (the first try at the monitor): "i could really use the right mouse button to mouse-look, scroll
// wheel to zoom in and out".
//
// While FLY is on and the pointer is over a window of the game (its own window or the simulator's preview: both belong
// to re8.exe): hold the RIGHT button and move = look; the wheel = nearer / further. Those right clicks and wheel turns
// are kept from the game (it would aim or switch weapons with them); mouse moves and the left button pass untouched.
// With FLY off nothing is listened to at all (the hook is taken out).
//
// THE GAME MUST NOT BE THE WINDOW IN FRONT WHILE FLYING (Tefa, 2026-12-06: "when a game is in focus, mouse buttons also
// still reach the game not just the app"): a game in front reads the mouse raw, past this listener, and aims, turns and
// switches weapons with it. So LEFT clicks on the game's picture are kept from it too (a click is what brings a window
// to the front; later a left click picks a part), and OverGame tells the window, which takes the front back.
//
// The listener is Windows' low-level mouse hook; it runs on the window's own thread and does next to nothing there.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;

class MouseFly : IDisposable {
    public Action<int, int> Look;          // pixels moved with the right button held
    public Action<int> Wheel;              // notches: positive = away from the user = nearer
    public Action Touched;                 // a button or the wheel was used on the game's picture (the window takes the front)
    public Action<IntPtr, int, int> Clicked;   // step 2d: a left click on the game's picture: its top window and the screen point (Pick.cs)

    delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct MSLL { public POINT Pt; public uint MouseData, Flags, Time; public IntPtr Extra; }
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);
    const int WH_MOUSE_LL = 14, WM_MOUSEMOVE = 0x200, WM_LBUTTONDOWN = 0x201, WM_LBUTTONUP = 0x202, WM_RBUTTONDOWN = 0x204, WM_RBUTTONUP = 0x205, WM_MOUSEWHEEL = 0x20A;
    const uint GA_ROOT = 2;

    IntPtr hook = IntPtr.Zero;
    readonly HookProc proc;                // kept, so the delegate is never collected while Windows holds it
    bool looking, leftHeld;
    POINT last;
    uint gamePid;
    DateTime pidAt = DateTime.MinValue;

    public MouseFly() { proc = OnMouse; }
    public bool On { get { return hook != IntPtr.Zero; } }
    public void Start() { if (hook == IntPtr.Zero) hook = SetWindowsHookEx(WH_MOUSE_LL, proc, GetModuleHandle(null), 0); }
    public void Stop() { if (hook != IntPtr.Zero) { UnhookWindowsHookEx(hook); hook = IntPtr.Zero; } looking = false; leftHeld = false; }
    public void Dispose() { Stop(); }

    // is this window one of the game's (its own window or the simulator's preview)?
    public bool IsGame(IntPtr window) {
        if (window == IntPtr.Zero || gamePid == 0) return false;
        uint pid; GetWindowThreadProcessId(window, out pid);
        return pid == gamePid;
    }
    bool OverGame(POINT p) {
        if ((DateTime.UtcNow - pidAt).TotalSeconds > 5) {
            pidAt = DateTime.UtcNow; gamePid = 0;
            foreach (var g in Process.GetProcessesByName("re8")) { gamePid = (uint)g.Id; break; }
        }
        if (gamePid == 0) return false;
        IntPtr w = WindowFromPoint(p);
        if (w == IntPtr.Zero) return false;
        IntPtr root = GetAncestor(w, GA_ROOT);
        uint pid; GetWindowThreadProcessId(root != IntPtr.Zero ? root : w, out pid);
        return pid == gamePid;
    }

    IntPtr OnMouse(int code, IntPtr wParam, IntPtr lParam) {
        if (code >= 0) {
            int msg = wParam.ToInt32();
            if (msg == WM_MOUSEMOVE) {
                if (looking) {
                    var m = (MSLL)Marshal.PtrToStructure(lParam, typeof(MSLL));
                    int dx = m.Pt.X - last.X, dy = m.Pt.Y - last.Y;
                    last = m.Pt;
                    if ((dx != 0 || dy != 0) && Look != null) Look(dx, dy);
                }
            } else if (msg == WM_RBUTTONDOWN) {
                var m = (MSLL)Marshal.PtrToStructure(lParam, typeof(MSLL));
                if (OverGame(m.Pt)) { looking = true; last = m.Pt; if (Touched != null) Touched(); return (IntPtr)1; }
            } else if (msg == WM_RBUTTONUP) {
                if (looking) { looking = false; return (IntPtr)1; }
            } else if (msg == WM_LBUTTONDOWN) {
                var m = (MSLL)Marshal.PtrToStructure(lParam, typeof(MSLL));
                if (OverGame(m.Pt)) {
                    leftHeld = true;
                    if (Touched != null) Touched();
                    if (Clicked != null) { IntPtr w = WindowFromPoint(m.Pt), root = GetAncestor(w, GA_ROOT); Clicked(root != IntPtr.Zero ? root : w, m.Pt.X, m.Pt.Y); }
                    return (IntPtr)1;
                }
            } else if (msg == WM_LBUTTONUP) {
                if (leftHeld) { leftHeld = false; return (IntPtr)1; }
            } else if (msg == WM_MOUSEWHEEL) {
                var m = (MSLL)Marshal.PtrToStructure(lParam, typeof(MSLL));
                if (looking || OverGame(m.Pt)) {
                    int notches = (short)(m.MouseData >> 16) / 120;
                    if (notches != 0 && Wheel != null) Wheel(notches);
                    return (IntPtr)1;
                }
            }
        }
        return CallNextHookEx(hook, code, wParam, lParam);
    }
}
