// Input.cs -- Enhanced VR Presence (2026-12-06): THE KEYS AND THE MOUSE, watched on a thread of their own. It replaces MouseFly.cs
// and Play.cs (same jobs) after Tefa: "when HELP & INFO box is showing, then F stops working. also the cursor becomes laggy",
// and "what needs to be removed is the choosing parts with left click ... left click to just move the camera flat in the
// direction of the mouse, right mouse to rotate".
//
// Why a thread of its own: Windows' low-level hooks run on the thread that set them, and EVERY mouse move in Windows waits for
// them. On the window's thread, whatever the window was busy with (drawing the help box) made the pointer lag. Here nothing
// else runs. What the hooks find is handed to the window (Post, its BeginInvoke) or kept for it to read (Held, TakeTurn).
//
// FLY on, the pointer over a picture of the game (its own window or the simulator's preview), since 2026-12-18 (RE8-182,
// Tefa: "middle mouse button held is turning the camera, mouse wheel is zoom camera - then LMB moves the zone around
// horizontally and depth ... right mouse button moves the zone up down left right without changing depth"):
//   MIDDLE button held + move = turn the camera (Look);  LEFT button held + move = across and in depth, level (Pan);  RIGHT
//   button held + move = up / down and left / right (Slide);  the wheel = nearer / further.  LEFT and RIGHT move the lit
//   button's thing, or the camera when none (MouseTarget.cs). Those buttons and the wheel are kept from the game.
//   (Before: the right button turned, the middle slid.)
// FLY off, the game in front ("playing"): W A S D = the robot's left stick; mouse moves = the simulator's head turns (the
//   pointer stays put); both kept from the game and the simulator.
// Always, with this app (its window or its help box) or the game in front: F (FLY on / off), 1..0 (the gun's zones; Ctrl +
//   a number sets one) and Q / E (the ticked sliders) are the app's, never the game's.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

class Input : IDisposable {
    public const double TURN_DEG_PER_PIXEL = 0.15, PITCH_MAX = 70.0;

    // what the window sets
    public volatile bool Flying, Playing;
    public volatile bool Behind;                          // 2027-01-01 (RE8-371): STAY BEHIND: the camera's keys are read here while the game is in front
    public Action<Action> Post;                           // runs an action on the window's thread (BeginInvoke)
    public Action<int, int> Look, Pan, Slide;             // pixels moved with the middle / left / right button held (FLY, RE8-182)
    public Action<int> Wheel;                             // notches: positive = away from the user = nearer (FLY)
    public Action Touched;                                // a button or the wheel used on the game's picture: the window takes the front
    public Action<int, bool> HotKey;                      // F or a number key (the key, Ctrl held)
    public Action Release;                                // Esc while playing: the window takes the front (the mouse is free)

    delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct MSLL { public POINT Pt; public uint MouseData, Flags, Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] struct KBLL { public uint Vk, Scan, Flags, Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr Hwnd; public uint Message; public IntPtr W, L; public uint Time; public POINT Pt; }
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr hwnd, uint min, uint max);
    [DllImport("user32.dll")] static extern bool PostThreadMessage(uint thread, uint msg, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);
    const int WH_KEYBOARD_LL = 13, WH_MOUSE_LL = 14;
    const int WM_MOUSEMOVE = 0x200, WM_LBUTTONDOWN = 0x201, WM_LBUTTONUP = 0x202, WM_RBUTTONDOWN = 0x204, WM_RBUTTONUP = 0x205, WM_MOUSEWHEEL = 0x20A;
    const int WM_MBUTTONDOWN = 0x207, WM_MBUTTONUP = 0x208;
    const int WM_KEYDOWN = 0x100, WM_KEYUP = 0x101, WM_SYSKEYDOWN = 0x104, WM_SYSKEYUP = 0x105;
    const uint WM_QUIT = 0x12, GA_ROOT = 2, LLMHF_INJECTED = 1;

    HookProc kProc, mProc;                                // kept, so the delegates are never collected while Windows holds them
    IntPtr kHook, mHook;
    Thread thread; uint threadId;
    readonly object gate = new object();
    readonly HashSet<uint> held = new HashSet<uint>();    // keys held that the hooks keep from others (W A S D, Q, E)
    double turnYaw, turnPitch;
    bool looking, panning, leftHeld, sliding;
    POINT last;
    uint gamePid; DateTime pidAt = DateTime.MinValue;
    readonly uint myPid = (uint)Process.GetCurrentProcess().Id;

    public void Start() {
        if (thread != null) return;
        var ready = new ManualResetEvent(false);
        thread = new Thread(() => {
            threadId = GetCurrentThreadId();
            kProc = OnKey; mProc = OnMouse;
            kHook = SetWindowsHookEx(WH_KEYBOARD_LL, kProc, GetModuleHandle(null), 0);
            mHook = SetWindowsHookEx(WH_MOUSE_LL, mProc, GetModuleHandle(null), 0);
            ready.Set();
            try {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EnhancedVRPresence");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "input.txt"), DateTime.Now.ToString("HH:mm:ss") + " keys hook " + (kHook != IntPtr.Zero ? "in place" : "REFUSED " + Marshal.GetLastWin32Error()) +
                                  ", mouse hook " + (mHook != IntPtr.Zero ? "in place" : "REFUSED") + "\n");
            } catch (Exception) { }
            MSG m;
            while (GetMessage(out m, IntPtr.Zero, 0, 0) > 0) { }
            UnhookWindowsHookEx(kHook); UnhookWindowsHookEx(mHook);
        }) { IsBackground = true, Name = "EVP input" };
        thread.Start();
        ready.WaitOne(2000);
    }
    public void Dispose() { if (thread != null) { PostThreadMessage(threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero); thread.Join(1000); thread = null; } }

    // ---- what the window reads -------------------------------------------------------------------------------------------
    public bool IsHeld(uint vk) { lock (gate) return held.Contains(vk); }
    // the left stick from W A S D (x right, y ahead); 0, 0 unless playing with the game in front
    public double[] Stick() {
        if (!Playing || !GameInFront()) { lock (gate) { held.Remove(0x57); held.Remove(0x41); held.Remove(0x53); held.Remove(0x44); } return new[] { 0.0, 0.0 }; }
        double x = (IsHeld(0x44) ? 1 : 0) - (IsHeld(0x41) ? 1 : 0), y = (IsHeld(0x57) ? 1 : 0) - (IsHeld(0x53) ? 1 : 0);
        if (x != 0 && y != 0) { x *= 0.7071; y *= 0.7071; }
        return new[] { x, y };
    }
    // the head turn the mouse asked for since the last read (degrees: yaw positive = left, pitch positive = up)
    public bool TakeTurn(out double yaw, out double pitch) {
        lock (gate) { yaw = turnYaw; pitch = turnPitch; turnYaw = turnPitch = 0; }
        return yaw != 0 || pitch != 0;
    }

    // ---- whose window is in front ---------------------------------------------------------------------------------------
    uint GamePid() {
        if ((DateTime.UtcNow - pidAt).TotalSeconds > 5) {
            pidAt = DateTime.UtcNow; gamePid = 0;
            foreach (string name in Link.PROCESSES) {
                foreach (var g in Process.GetProcessesByName(name)) { gamePid = (uint)g.Id; break; }
                if (gamePid != 0) break;
            }
        }
        return gamePid;
    }
    uint FrontPid() { uint pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid); return pid; }
    public bool GameInFront() { uint g = GamePid(); return g != 0 && FrontPid() == g; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder name, int max);
    // this app's window or its help box in front (not one of its dialogs: a save's name may have numbers in it)
    public bool OursInFront() {
        IntPtr f = GetForegroundWindow(); uint pid; GetWindowThreadProcessId(f, out pid);
        if (pid != myPid) return false;
        var c = new System.Text.StringBuilder(64); GetClassName(f, c, 64);
        return c.ToString() != "#32770";
    }
    public bool IsGame(IntPtr window) {
        uint g = GamePid(); if (window == IntPtr.Zero || g == 0) return false;
        uint pid; GetWindowThreadProcessId(window, out pid); return pid == g;
    }
    // 2026-12-11 (Tefa, over RustDesk: "i can't use the mouse to fly around - right click doesn't work to just rotate, WASD
    // works"): WASD is read by polling, the right-drag only through the mouse hook, so a hook that never sees the button
    // (input sent by a remote-desktop program, or a hook Windows took away for being slow) leaves the look dead. The second
    // way: the right button held over the game, read by polling, the pointer's moves since the last tick are the look.
    // Only while the hook has NOT taken the drag itself (a button the hook swallowed never shows as held here).
    POINT pollLast; bool pollOn;
    public bool PollLook(out int dx, out int dy) {
        dx = dy = 0;
        POINT p;
        if (looking || (GetAsyncKeyState(0x04) & 0x8000) == 0 || !GetCursorPos(out p)) { pollOn = false; return false; }   // RE8-182: the MIDDLE button turns
        if (!pollOn) {
            if (!OverGame(p)) return false;
            pollOn = true; pollLast = p; return false;
        }
        dx = p.X - pollLast.X; dy = p.Y - pollLast.Y; pollLast = p;
        return dx != 0 || dy != 0;
    }
    bool OverGame(POINT p) {
        IntPtr w = WindowFromPoint(p); if (w == IntPtr.Zero) return false;
        IntPtr root = GetAncestor(w, GA_ROOT);
        return IsGame(root != IntPtr.Zero ? root : w);
    }
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd, out RECT r);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hwnd, ref POINT p);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    // over the PICTURE of a game window (its client area), not its title bar or edges
    bool OverGamePicture(POINT p) {
        IntPtr w = WindowFromPoint(p); if (w == IntPtr.Zero) return false;
        IntPtr root = GetAncestor(w, GA_ROOT); if (root == IntPtr.Zero) root = w;
        if (!IsGame(root)) return false;
        RECT c; if (!GetClientRect(root, out c)) return false;
        var tl = new POINT(); ClientToScreen(root, ref tl);
        return p.X >= tl.X && p.Y >= tl.Y && p.X < tl.X + c.R && p.Y < tl.Y + c.B;
    }
    void Send(Action a) { var p = Post; if (p != null && a != null) p(a); }

    // ---- the hooks --------------------------------------------------------------------------------------------------------
    IntPtr OnKey(int code, IntPtr wParam, IntPtr lParam) {
        if (code >= 0) {
            var k = (KBLL)Marshal.PtrToStructure(lParam, typeof(KBLL));
            int msg = wParam.ToInt32();
            bool down = msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN, up = msg == WM_KEYUP || msg == WM_SYSKEYUP;
            uint vk = k.Vk;
            bool hot = vk == 0x46 || (vk >= 0x30 && vk <= 0x39) || (vk >= 0x70 && vk <= 0x74), qe = vk == 0x51 || vk == 0x45;
            bool wasd = vk == 0x57 || vk == 0x41 || vk == 0x53 || vk == 0x44;
            if (up) lock (gate) held.Remove(vk);
            bool game = GameInFront(), ours = !game && OursInFront();
            if ((hot || qe) && (game || ours)) {
                if (down && hot) { bool ctrl = (GetAsyncKeyState(0x11) & 0x8000) != 0; var h = HotKey; Send(() => { if (h != null) h((int)vk, ctrl); }); }
                if (down && qe) lock (gate) held.Add(vk);
                return (IntPtr)1;
            }
            // Esc while playing: the mouse back (Tefa 2026-12-06: "mouse on the windows top bar, i need to be able to move the
            // window"): the app takes the front, so the pointer is free again; Esc never reaches the game
            if (vk == 0x1B && Playing && game) {
                if (down) { var t = Release; Send(() => { if (t != null) t(); }); }
                return (IntPtr)1;
            }
            if (wasd && Playing && game) {
                if (down) lock (gate) held.Add(vk);
                return (IntPtr)1;
            }
            // 2027-01-01 (RE8-371, STAY BEHIND): the camera flies and the game is in front: W A S D, Z and X are the camera's
            // (the window reads them from here, IsHeld) and never reach the game
            if ((wasd || vk == 0x5A || vk == 0x58) && Flying && Behind && game) {
                if (down) lock (gate) held.Add(vk);
                return (IntPtr)1;
            }
        }
        return CallNextHookEx(kHook, code, wParam, lParam);
    }

    IntPtr OnMouse(int code, IntPtr wParam, IntPtr lParam) {
        if (code >= 0) {
            int msg = wParam.ToInt32();
            var m = (MSLL)Marshal.PtrToStructure(lParam, typeof(MSLL));
            if (msg == WM_MOUSEMOVE) {
                if (looking || panning || sliding) {
                    int dx = m.Pt.X - last.X, dy = m.Pt.Y - last.Y;
                    last = m.Pt;
                    if (dx != 0 || dy != 0) { var f = looking ? Look : sliding ? Slide : Pan; Send(() => { if (f != null) f(dx, dy); }); }
                } else if (Playing && !Flying && (m.Flags & LLMHF_INJECTED) == 0 && GameInFront() && OverGamePicture(m.Pt) &&
                           (GetAsyncKeyState(0x01) & 0x8000) == 0 && (GetAsyncKeyState(0x02) & 0x8000) == 0) {
                    // (only over the game's picture and with no button held: its title bar and edges stay the window's own,
                    // so the game's window can be dragged; Tefa 2026-12-06: "mouse on the windows top bar ... for game")
                    POINT now;
                    if (GetCursorPos(out now)) lock (gate) {   // the pointer stays put: the move asked is where it would have gone
                        turnYaw -= (m.Pt.X - now.X) * TURN_DEG_PER_PIXEL;
                        turnPitch -= (m.Pt.Y - now.Y) * TURN_DEG_PER_PIXEL;
                    }
                    return (IntPtr)1;
                }
            } else if (Flying && (msg == WM_RBUTTONDOWN || msg == WM_LBUTTONDOWN || msg == WM_MBUTTONDOWN)) {
                if (OverGame(m.Pt)) {
                    if (msg == WM_MBUTTONDOWN) looking = true; else if (msg == WM_RBUTTONDOWN) sliding = true; else { panning = true; leftHeld = true; }   // RE8-182
                    last = m.Pt;
                    Send(Touched);
                    return (IntPtr)1;
                }
            } else if (msg == WM_MBUTTONUP && looking) { looking = false; return (IntPtr)1; }
            else if (msg == WM_LBUTTONUP && leftHeld) { leftHeld = false; panning = false; return (IntPtr)1; }
            else if (msg == WM_RBUTTONUP && sliding) { sliding = false; return (IntPtr)1; }
            else if (msg == WM_MOUSEWHEEL && Flying && (looking || panning || sliding || OverGame(m.Pt))) {
                int notches = (short)(m.MouseData >> 16) / 120;
                if (notches != 0) { var w = Wheel; Send(() => { if (w != null) w(notches); }); }
                return (IntPtr)1;
            }
            if (!Flying) { looking = panning = leftHeld = sliding = false; }
        }
        return CallNextHookEx(mHook, code, wParam, lParam);
    }
}

// the robot's left stick, written into puppet.py's command file (the rest of it kept)
static class RobotStick {
    // The Darkness (2026-12-06): its one-click start keeps the robot's command file in the game's test folder (PUPPET_CMD)
    static string Cmd { get {
        if (Link.Current == GameKind.Darkness && Link.CurrentFolder != null) return Path.Combine(Link.CurrentFolder, "puppet_cmd.json");
        // 2026-12-26: the PUPPET_CMD environment value, the one puppet.py itself reads: a test (or another start script) names the file
        string named = Environment.GetEnvironmentVariable("PUPPET_CMD");
        if (!string.IsNullOrEmpty(named)) return named;
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "github-backups", "visceral-re8-vr", "dev-archive", "rebuild2", "tools", "sim", "puppet_cmd.json");
    } }
    public static bool There { get { return File.Exists(Cmd); } }
    // 2026-12-09 (RE8-110, FIRE): the robot's right trigger, 0..1 (the app pulls it for one shot and lets it go)
    public static void Trigger(double v) { Put("rt", Math.Round(v, 3)); }
    // 2026-12-13 (Tefa: "buttons for LG HELD, LT HELD ... B pressed, LT PRESSED, RT PRESSED, RT HELD, RG HELD"): any of the
    // robot's buttons / triggers, 0..1 (puppet.py's keys: lg rg lt rt a b x y)
    public static void Button(string key, double v) { Put(key, Math.Round(v, 3)); }
    public static double Read(string key) {
        try { var d = Json.Obj(Json.Parse(File.ReadAllText(Cmd))); return d != null && d.ContainsKey(key) ? Json.Num(d[key], 0) : 0; } catch (Exception) { return 0; }
    }
    static void Put(string key, object value) {
        try {
            var d = Json.Obj(Json.Parse(File.ReadAllText(Cmd))) ?? new Dictionary<string, object>();
            d[key] = value;
            string tmp = Cmd + ".evp-new";
            File.WriteAllText(tmp, Json.Write(d));
            File.Copy(tmp, Cmd, true); File.Delete(tmp);
        } catch (Exception) { }
    }
    // RE8-137 / RE8-142 (2026-12-13): the robot's hand ("left" or "right") moved by (metres right, up, back; degrees yaw, pitch), against the head as
    // puppet.py takes it ("left": right, height, forward with minus = in front, yaw, pitch); the rest of the file kept
    public static void HandBy(string hand, double right, double up, double back, double yaw, double pitch) {
        try {
            var d = Json.Obj(Json.Parse(File.ReadAllText(Cmd))) ?? new Dictionary<string, object>();
            var l = d.ContainsKey(hand) ? Json.Arr(d[hand]) : null;
            double[] v = hand == "right" ? new double[] { 0.20, 1.40, -0.40, 0, 0 } : new double[] { -0.20, 1.20, -0.30, 0, 0 };
            if (l != null) for (int i = 0; i < 5 && i < l.Count; i++) v[i] = Json.Num(l[i], v[i]);
            v[0] += right; v[1] += up; v[2] += back; v[3] += yaw; v[4] = Math.Max(-89, Math.Min(89, v[4] + pitch));
            d[hand] = new List<object> { Math.Round(v[0], 4), Math.Round(v[1], 4), Math.Round(v[2], 4), Math.Round(v[3], 2), Math.Round(v[4], 2) };
            string tmp = Cmd + ".evp-new";
            File.WriteAllText(tmp, Json.Write(d));
            File.Copy(tmp, Cmd, true); File.Delete(tmp);
        } catch (Exception) { }
    }
    // RE8-143 (2026-12-13, AMMO): the robot's hand where it is now, and put somewhere (right, height, forward-minus, yaw, pitch)
    // RE8-145 (2026-12-14): the robot's hands started again after GAME MENUS: puppet.py run, minimised, on the same command file
    // F-822 (2027-01-01): a test names a stand-in (EVP_ROBOT_STANDIN = a file): the robot's hands are then NEVER started, a line
    // in that file says what would have been. The app-alone sweep pressed its way to a real puppet.py that fought a game's own robot.
    static bool StandIn(string what) {
        string named = Environment.GetEnvironmentVariable("EVP_ROBOT_STANDIN");
        if (string.IsNullOrEmpty(named)) return false;
        try { File.AppendAllText(named, what + "\n"); } catch (Exception) { }
        return true;
    }
    public static void Start() {
        if (StandIn("run")) { Put("stop", 0); return; }
        try {
            string sim = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "github-backups", "visceral-re8-vr", "dev-archive", "rebuild2", "tools", "sim");
            Put("stop", 0);
            var psi = new System.Diagnostics.ProcessStartInfo("python", "\"" + Path.Combine(sim, "puppet.py") + "\" run") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = sim };
            psi.EnvironmentVariables["PUPPET_CMD"] = Cmd;
            // The Darkness: its start points the robot at the test copy's evp.json as well (dk_evp_start.bat)
            if (Link.Current == GameKind.Darkness && Link.CurrentFolder != null)
                psi.EnvironmentVariables["PUPPET_EVP"] = Path.Combine(Link.CurrentFolder, "reframework", "data", "grip_zones", "evp.json");
            System.Diagnostics.Process.Start(psi);
        } catch (Exception) { }
    }
    // 2026-12-16 (Tefa: "a button into EVP that tells the openxr sim to put the hands up correctly"): is a puppet.py run alive?
    public static bool Running() {
        try {
            using (var q = new System.Management.ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE Name LIKE 'python%'"))
                foreach (System.Management.ManagementObject p in q.Get()) {
                    string c = p["CommandLine"] as string;
                    if (c != null && c.Contains("puppet.py") && c.Contains(" run")) return true;
                }
        } catch (Exception) { return true; }   // cannot tell: do not start a second keeper
        return false;
    }
    // HANDS UP: THE gun hold (puppet.py hold <game>, the one place its numbers live), the robot's hands started if they are not running
    public static void HoldGun(bool darkness) {
        if (StandIn("hold " + (darkness ? "the-darkness" : "village"))) { Put("stop", 0); return; }
        try {
            string sim = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "github-backups", "visceral-re8-vr", "dev-archive", "rebuild2", "tools", "sim");
            Put("stop", 0);
            var psi = new System.Diagnostics.ProcessStartInfo("python", "\"" + Path.Combine(sim, "puppet.py") + "\" hold " + (darkness ? "the-darkness" : "village")) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = sim };
            psi.EnvironmentVariables["PUPPET_CMD"] = Cmd;
            using (var p = System.Diagnostics.Process.Start(psi)) p.WaitForExit(5000);
            if (!Running()) Start();
        } catch (Exception) { }
    }
    public static double[] HandNow(string hand) {
        double[] v = hand == "right" ? new double[] { 0.20, 1.40, -0.40, 0, 0 } : new double[] { -0.20, 1.20, -0.30, 0, 0 };
        try {
            var d = Json.Obj(Json.Parse(File.ReadAllText(Cmd)));
            var l = d != null && d.ContainsKey(hand) ? Json.Arr(d[hand]) : null;
            if (l != null) for (int i = 0; i < 5 && i < l.Count; i++) v[i] = Json.Num(l[i], v[i]);
        } catch (Exception) { }
        return v;
    }
    public static void SetHand(string hand, double[] v) {
        Put(hand, new List<object> { Math.Round(v[0], 4), Math.Round(v[1], 4), Math.Round(v[2], 4), Math.Round(v[3], 2), Math.Round(v[4], 2) });
    }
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
