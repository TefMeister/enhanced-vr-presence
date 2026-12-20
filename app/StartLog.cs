// StartLog.cs -- Enhanced VR Presence (2026-12-20, F-483 / RE8-193): THE START-UP DIARY.
//
// Tefa, 2026-12-18 (RE8-182's mouse-layout test): the app "was glitching like crazy at first" and the buttons took a while
// to work, then settled. Not seen again: on 2026-12-20 a start on the simulator answered within 0.1 s from 1.2 s on (the
// first second: building the window, then the switch from "no game" to "in play"). So the next time it happens there is
// something to read: evp_start.log beside the exe (the start before is kept as evp_start.prev.log), the first WATCH_S
// seconds of a run, at most MAX_LINES lines:
//   - when the window was built and shown, the game folder, the face (VR / desktop) and every switch of it;
//   - when the mod's state first said "in play" (and every change of that);
//   - every moment the window could not run its 60-a-second tick for more than BUSY_MS (it was frozen that long), and
//     every refresh of the panels that took longer than SLOW_MS.
// Nothing here changes what the window does.
using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

static class StartLog {
    const double WATCH_S = 180.0;      // the first three minutes of a run
    const double BUSY_MS = 250.0;      // the window's tick late by more than this: a freeze the eye sees
    const double SLOW_MS = 60.0;       // one refresh of the panels longer than this
    const int MAX_LINES = 300;

    static readonly Stopwatch clock = Stopwatch.StartNew();
    static string path;
    static int lines;
    static double lastTick = -1.0;
    static int busyCount;
    static double busyWorstMs;

    public static double Seconds { get { return clock.Elapsed.TotalSeconds; } }

    public static void Begin(string[] args) {
        try {
            string dir = Path.GetDirectoryName(Application.ExecutablePath);
            path = Path.Combine(dir, "evp_start.log");
            string prev = Path.Combine(dir, "evp_start.prev.log");
            if (File.Exists(path)) { if (File.Exists(prev)) File.Delete(prev); File.Move(path, prev); }
        } catch (Exception) { }
        Say("start " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + (args.Length > 0 ? " (" + string.Join(" ", args) + ")" : ""));
    }

    public static void Say(string what) {
        if (path == null || lines >= MAX_LINES) return;
        lines++;
        try { File.AppendAllText(path, string.Format("{0,8:0.000} s  {1}\r\n", Seconds, what)); } catch (Exception) { }
        if (lines == MAX_LINES) try { File.AppendAllText(path, "(the diary is full: no more lines this run)\r\n"); } catch (Exception) { }
    }

    // called at the top of every tick: a tick that comes late means the window was busy (frozen) in between
    public static void Tick(Func<string> where) {
        double now = Seconds;
        if (now > WATCH_S) {
            if (busyCount >= 0) { Say("the first " + WATCH_S.ToString("0") + " s over: " + busyCount + " freeze(s), the worst " + busyWorstMs.ToString("0") + " ms"); busyCount = -1; }
            return;
        }
        if (lastTick >= 0) {
            double gap = (now - lastTick) * 1000.0;
            if (gap > BUSY_MS) {
                busyCount++;
                busyWorstMs = Math.Max(busyWorstMs, gap);
                Say("the window was frozen " + gap.ToString("0") + " ms (no tick); " + where());
            }
        }
        lastTick = now;
    }

    public static void Slow(string what, double ms) {
        if (ms > SLOW_MS && Seconds <= WATCH_S) Say(what + " took " + ms.ToString("0") + " ms");
    }
}
