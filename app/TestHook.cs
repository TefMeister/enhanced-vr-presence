// TestHook.cs -- Enhanced VR Presence, 2026-12-26 (the every-control test, docs/TEST-LIST.md): a way for a test script to read
// every control's state and to press or set one EXACTLY, with no real mouse or keyboard and no window brought forward.
//
// Only with the start switch  --testhook <folder>  (a normal start never looks at any of this). Then the window looks at
// <folder>\ask.txt a few times a second; one request a line, done in order, the file deleted, the answer in <folder>\done.txt
// (the request count, so a script can wait for it) and, for "dump", <folder>\controls.json.
//
//   dump                 controls.json: every control of the window, depth first: id (its number in THIS dump), uid (a number
//                        of its own for as long as the control lives; "u<uid>" may stand wherever an id is asked), kind, text, tag,
//                        shown (visible with all its parents), enabled, x y w h (in the window), lit (the lit colour), and for a
//                        slider lo / hi / value / left / right, for a tick box checked, and its HELP & INFO words
//   click <id>           the button pressed as a click presses it (nothing happens when it is grey or hidden, as for a person)
//   set <id> <value>     the slider put there as a short drag puts it (the same events: undo steps, writes)
//   check <id> 0|1       the tick box
//   text <id> <words>    a text box's words
//   key <vk> [ctrl]      the window's own hot key (F = 70, F1..F5 = 112..116, 1..0 = 49..57, 48)
//   tab <n>              that tab opened
//   cmd <text>           a command sent to the game's part as the app sends one (the test's "rounds:<n>", "gun:<item id>")
//   size <w> <h>         the window's client size (the narrow-window test)
// An id is only good for the dump it came from: rows are built from what the game lists. A script dumps, acts, dumps again.
// A test on a stand-in game folder touches nothing real when it also names the two files that live outside the game folder,
// by environment values: EVP_SIM_DIR (the simulator's head command folder, Link.SimDir) and PUPPET_CMD (the robot's command
// file, the value puppet.py itself reads; Input.cs RobotStick).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

static class TestHook {
    public static string Folder;                    // null = off
    public static bool On { get { return Folder != null; } }
    static int done;
    // a number of its own for every control, for as long as it lives: the same in every dump, wherever the control moves
    class Uid { public int N; }
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, Uid> uids = new System.Runtime.CompilerServices.ConditionalWeakTable<Control, Uid>();
    static int nextUid;
    static int UidOf(Control c) { return uids.GetValue(c, k => new Uid { N = ++nextUid }).N; }

    public static void Begin(string folder) {
        Folder = Path.GetFullPath(folder);
        Directory.CreateDirectory(Folder);
        try { File.Delete(Path.Combine(Folder, "ask.txt")); File.Delete(Path.Combine(Folder, "done.txt")); } catch (IOException) { }
    }

    // every control under root, depth first, in the order the dump numbers them
    static void Walk(Control c, List<Control> into) {
        foreach (Control k in c.Controls) { into.Add(k); Walk(k, into); }
    }
    static bool Shown(Control c) {
        for (var p = c; p != null; p = p.Parent) { if (p is Form) return true; if (!p.Visible) return false; }
        return true;
    }
    static string Esc(string s) {
        var b = new StringBuilder();
        foreach (char ch in s ?? "") {
            if (ch == '"' || ch == '\\') b.Append('\\').Append(ch);
            else if (ch == '\n') b.Append("\\n");
            else if (ch == '\r') { }
            else if (ch < ' ') b.Append(' ');
            else b.Append(ch);
        }
        return b.ToString();
    }

    public static void Tick(Form form, Func<Control, string> helpOf, Action<int, bool> hotKey, Action<int> showTab, Action<string> command) {
        if (!On) return;
        string ask = Path.Combine(Folder, "ask.txt");
        string[] lines;
        try {
            if (!File.Exists(ask)) return;
            lines = File.ReadAllLines(ask);
            File.Delete(ask);
        } catch (IOException) { return; } catch (UnauthorizedAccessException) { return; }
        var said = new StringBuilder();
        foreach (string raw in lines) {
            string line = raw.Trim();
            if (line == "") continue;
            string[] p = line.Split(new[] { ' ' }, 3);
            string result = "ok";
            try {
                var all = new List<Control>();
                Walk(form, all);
                // "u<number>" = the control with that lasting number; a bare number = its place in the last dump
                Func<int> id = () => {
                    if (!p[1].StartsWith("u")) return int.Parse(p[1]);
                    int want = int.Parse(p[1].Substring(1));
                    int at = all.FindIndex(c => UidOf(c) == want);
                    if (at < 0) throw new InvalidOperationException("that control is gone");
                    return at;
                };
                switch (p[0]) {
                    case "dump": Dump(form, all, helpOf); break;
                    case "click": {
                        var b = all[id()] as Button;
                        if (b == null) result = "not a button";
                        else if (!b.Enabled || !Shown(b)) result = "grey or hidden: no click";
                        else b.PerformClick();
                        break;
                    }
                    case "set": {
                        var s = all[id()] as FancySlider;
                        if (s == null) result = "not a slider";
                        else if (!s.Enabled || !Shown(s)) result = "grey or hidden: not set";
                        else s.SetByUser(int.Parse(p[2]));
                        break;
                    }
                    case "check": {
                        var c = all[id()] as CheckBox;
                        if (c == null) result = "not a tick box";
                        else if (!c.Enabled) result = "grey: not ticked";
                        else c.Checked = p[2].Trim() == "1";
                        break;
                    }
                    case "text": {
                        var t = all[id()] as TextBox;
                        if (t == null) result = "not a text box"; else t.Text = p.Length > 2 ? p[2] : "";
                        break;
                    }
                    case "key": hotKey(int.Parse(p[1]), p.Length > 2 && p[2].Trim() == "ctrl"); break;
                    case "cmd": command(line.Substring(4).Trim()); break;
                    case "tab": showTab(int.Parse(p[1])); break;
                    case "size": form.ClientSize = new Size(int.Parse(p[1]), int.Parse(p[2])); break;
                    default: result = "unknown request"; break;
                }
            } catch (Exception ex) { result = "failed: " + ex.GetType().Name + " " + ex.Message; }
            done++;
            said.Append(done).Append(' ').Append(line).Append(" -> ").Append(result).Append("\n");
        }
        try { File.AppendAllText(Path.Combine(Folder, "done.txt"), said.ToString()); } catch (IOException) { }
    }

    static void Dump(Form form, List<Control> all, Func<Control, string> helpOf) {
        var b = new StringBuilder("[\n");
        var origin = form.PointToScreen(Point.Empty);
        for (int i = 0; i < all.Count; i++) {
            var c = all[i];
            string kind = c is FancySlider ? "slider" : c is CheckBox ? "tick" : c is Button ? "button" : c is TextBox ? "textbox" : c is Label ? "label" : c is Panel ? "panel" : c.GetType().Name;
            Point at;
            try { at = c.PointToScreen(Point.Empty); } catch (Exception) { at = origin; }
            b.Append("{\"id\": ").Append(i).Append(", \"uid\": ").Append(UidOf(c)).Append(", \"kind\": \"").Append(kind).Append("\", \"text\": \"").Append(Esc(c.Text)).Append("\", \"tag\": \"").Append(Esc(c.Tag as string))
             .Append("\", \"shown\": ").Append(Shown(c) ? "true" : "false").Append(", \"enabled\": ").Append(c.Enabled ? "true" : "false")
             .Append(", \"x\": ").Append(at.X - origin.X).Append(", \"y\": ").Append(at.Y - origin.Y).Append(", \"w\": ").Append(c.Width).Append(", \"h\": ").Append(c.Height)
             .Append(", \"lit\": ").Append(c is Button && c.BackColor.ToArgb() == Term.Lit.ToArgb() ? "true" : "false")
             .Append(", \"parent\": ").Append(all.IndexOf(c.Parent));
            var s = c as FancySlider;
            if (s != null) b.Append(", \"lo\": ").Append(s.Minimum).Append(", \"hi\": ").Append(s.Maximum).Append(", \"value\": ").Append(s.Value)
                            .Append(", \"left\": \"").Append(Esc(s.LeftText)).Append("\", \"right\": \"").Append(Esc(s.RightText)).Append("\"");
            var k = c as CheckBox;
            if (k != null) b.Append(", \"checked\": ").Append(k.Checked ? "true" : "false");
            string help = helpOf(c);
            if (help != null) b.Append(", \"help\": \"").Append(Esc(help)).Append("\"");
            b.Append(i + 1 < all.Count ? "},\n" : "}\n");
        }
        b.Append("]\n");
        string path = Path.Combine(Folder, "controls.json"), tmp = path + ".new";
        File.WriteAllText(tmp, b.ToString(), new UTF8Encoding(false));
        if (File.Exists(path)) File.Delete(path);
        File.Move(tmp, path);
    }
}
