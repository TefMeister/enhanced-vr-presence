// Play.cs -- Enhanced VR Presence (2026-12-06): WITH FLY OFF, W A S D AND THE MOUSE PLAY ETHAN LIKE THE FLAT GAME. Tefa: "when
// moving Ethan, moving mouse left and right doesn't rotate him, it moves him forward and bacward, can that be chanded so when
// fly is off, i can just move Ethan, like playing the flat game? ... if i need to move and look around it would be very useful
// if i can just use WASD keys and mouse normally".
//
// On only while FLY is off AND a window of the game (its own, or the simulator's preview) is the one in front: click into the
// game to play, Alt+Tab (anything that takes the game out of the front) to get the mouse back.
//   W A S D   the robot's LEFT STICK (puppet.py's puppet_cmd.json "lstick"): Ethan walks as with a controller.
//   the mouse turns the SIMULATOR'S HEAD (yaw: left / right, pitch: up / down), the way a player turns in the room: the body
//             follows the head (bodyturn) and the robot's hands follow it too (puppet.py "follow"). The pointer stays where
//             it is meanwhile.
// Those keys and mouse moves are kept from the game and the simulator (both would move Ethan or the head their own way);
// every other key and the buttons pass as before. Windows' low-level hooks, on the window's own thread.
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Collections.Generic;

class Play : IDisposable {
    public const double DEG_PER_PIXEL = 0.15, PITCH_MAX = 70.0;

    delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct MSLL { public POINT Pt; public uint MouseData, Flags, Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] struct KBLL { public uint Vk, Scan, Flags, Time; public IntPtr Extra; }
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    const int WH_KEYBOARD_LL = 13, WH_MOUSE_LL = 14, WM_MOUSEMOVE = 0x200, WM_KEYDOWN = 0x100, WM_KEYUP = 0x101, WM_SYSKEYDOWN = 0x104, WM_SYSKEYUP = 0x105;
    const uint LLMHF_INJECTED = 1;

    IntPtr kHook = IntPtr.Zero, mHook = IntPtr.Zero;
    readonly HookProc kProc, mProc;
    readonly HashSet<uint> held = new HashSet<uint>();
    uint gamePid; DateTime pidAt = DateTime.MinValue;
    public double TurnYaw, TurnPitch;          // degrees asked by the mouse since the last Tick took them
    public Action<int, bool> HotKey;           // F or a number key pressed with the game in front (the key, Ctrl held): Hotkeys.cs
    // 2026-12-06 (Tefa: "pressing F again doesn't untick it"): the keys hook is on all the time the window is open, so F and
    // the numbers reach the app from the game in FLY too; W A S D and the mouse turning only while Playing (FLY off).
    public bool On { get { return mHook != IntPtr.Zero; } }      // playing
    public Play() { kProc = OnKey; mProc = OnMouse; }
    public void Start() {
        if (kHook == IntPtr.Zero) kHook = SetWindowsHookEx(WH_KEYBOARD_LL, kProc, GetModuleHandle(null), 0);
        if (mHook == IntPtr.Zero) mHook = SetWindowsHookEx(WH_MOUSE_LL, mProc, GetModuleHandle(null), 0);
    }
    public void Stop() {   // playing off; the keys hook stays for F and the numbers
        if (kHook == IntPtr.Zero) kHook = SetWindowsHookEx(WH_KEYBOARD_LL, kProc, GetModuleHandle(null), 0);
        if (mHook != IntPtr.Zero) { UnhookWindowsHookEx(mHook); mHook = IntPtr.Zero; }
        held.Clear(); TurnYaw = TurnPitch = 0;
    }
    public void Close() {
        Stop();
        if (kHook != IntPtr.Zero) { UnhookWindowsHookEx(kHook); kHook = IntPtr.Zero; }
    }
    public void Dispose() { Close(); }

    // the game (or the simulator's preview, the same program) is the window in front
    public bool GameInFront() {
        if ((DateTime.UtcNow - pidAt).TotalSeconds > 5) {
            pidAt = DateTime.UtcNow; gamePid = 0;
            foreach (var g in Process.GetProcessesByName("re8")) { gamePid = (uint)g.Id; break; }
        }
        if (gamePid == 0) return false;
        uint pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid);
        return pid == gamePid;
    }

    // the left stick from W A S D (x right, y ahead); 0, 0 when the game is not in front
    public double[] Stick() {
        if (!On || !GameInFront()) { held.Clear(); return new[] { 0.0, 0.0 }; }
        double x = (held.Contains(0x44) ? 1 : 0) - (held.Contains(0x41) ? 1 : 0), y = (held.Contains(0x57) ? 1 : 0) - (held.Contains(0x53) ? 1 : 0);
        if (x != 0 && y != 0) { x *= 0.7071; y *= 0.7071; }
        return new[] { x, y };
    }

    IntPtr OnKey(int code, IntPtr wParam, IntPtr lParam) {
        if (code >= 0) {
            var k = (KBLL)Marshal.PtrToStructure(lParam, typeof(KBLL));
            bool wasd = k.Vk == 0x57 || k.Vk == 0x41 || k.Vk == 0x53 || k.Vk == 0x44;
            int msg = wParam.ToInt32();
            if (wasd && On && GameInFront()) {
                if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN) held.Add(k.Vk);
                else if (msg == WM_KEYUP || msg == WM_SYSKEYUP) held.Remove(k.Vk);
                return (IntPtr)1;
            }
            if (wasd && (msg == WM_KEYUP || msg == WM_SYSKEYUP)) held.Remove(k.Vk);
            if ((k.Vk == 0x51 || k.Vk == 0x45) && GameInFront()) return (IntPtr)1;   // Q / E: the app's sliders (read by the window itself)
            bool hot = k.Vk == 0x46 || (k.Vk >= 0x30 && k.Vk <= 0x39);   // F, 0..9: the app's, never the game's
            if (hot && GameInFront()) {
                if ((msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN) && HotKey != null) HotKey((int)k.Vk, (GetAsyncKeyState(0x11) & 0x8000) != 0);
                return (IntPtr)1;
            }
        }
        return CallNextHookEx(kHook, code, wParam, lParam);
    }

    IntPtr OnMouse(int code, IntPtr wParam, IntPtr lParam) {
        if (code >= 0 && wParam.ToInt32() == WM_MOUSEMOVE) {
            var m = (MSLL)Marshal.PtrToStructure(lParam, typeof(MSLL));
            if ((m.Flags & LLMHF_INJECTED) == 0 && GameInFront()) {
                POINT now;
                if (GetCursorPos(out now)) {   // the pointer stays put: the move asked is where it would have gone
                    TurnYaw -= (m.Pt.X - now.X) * DEG_PER_PIXEL;     // right = a turn to the right (the head's yaw is positive to the left)
                    TurnPitch -= (m.Pt.Y - now.Y) * DEG_PER_PIXEL;   // up = look up
                }
                return (IntPtr)1;
            }
        }
        return CallNextHookEx(mHook, code, wParam, lParam);
    }
}

// the robot's left stick, written into puppet.py's command file (the rest of it kept)
static class RobotStick {
    static string Cmd { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "github-backups", "visceral-re8-vr", "dev-archive", "rebuild2", "tools", "sim", "puppet_cmd.json"); } }
    public static bool There { get { return File.Exists(Cmd); } }
    public static void Left(double x, double y) {
        try {
            var d = Json.Obj(Json.Parse(File.ReadAllText(Cmd))) ?? new Dictionary<string, object>();
            d["lstick"] = new List<object> { Math.Round(x, 3), Math.Round(y, 3) };
            string tmp = Cmd + ".evp-new";
            File.WriteAllText(tmp, Json.Write(d));
            File.Copy(tmp, Cmd, true); File.Delete(tmp);
        } catch (Exception) { }
    }
}
