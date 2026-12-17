// TabGame.cs -- Enhanced VR Presence, 2026-12-11 (DRK-039, the port to The Darkness, step 1; docs/PORTING.md): THE GAME TAB.
// Tefa: "port the app over to the darkness ... so that if possible, we can turn EVP into a universal OpenXR app one day, that
// knows what it needs to find in game to work."
//
// The first thing found: a game part that carries the MCP Game Bridge (mcp-game-bridge-cubed, core/bridge.h) already tells
// any program, with no file of ours, every number it lets be tuned, each with a plain sentence of what it is. The bridge is a
// named pipe, \\.\pipe\mcp-game-bridge-<the game's process id>, one request a line ("<id> list", "<id> set <name> <value>"),
// answers "<id> + <text>" then "<id> . ok". So this tab needs nothing written for a game: it lists the game's own values in
// groups (the word before the first dot: holster, body, dock, shot ...), shows each with its sentence, and steps the ones
// the game lets be set. The Darkness's port has about 390; Village's mod has its tuning files' numbers (b225, gamevalues.cpp).
//
// The bridge's values last only as long as the game runs, so what is changed here is KEPT per game
// (%APPDATA%\EnhancedVRPresence\<game>\game-values.json) and put back by itself the next time that game is met.
// The pipe takes one program at a time: this tab opens it for one question and closes it again, on a thread of its own,
// so the bridge's other user (a Claude session's tools) and this window do not lock each other out for long.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Windows.Forms;

class GameVar {
    public string Name, Type, Value, Help;
    public bool Writable;
    public string Group { get { int d = Name.IndexOf('.'); return d > 0 ? Name.Substring(0, d) : "(other)"; } }
    // 2026-12-11 (docs/PORTING.md step 10): A VALUE THAT DESCRIBES ITSELF. Tags in square brackets in the game's own sentence:
    //   [kept]            the game keeps it itself: the app does not keep it a second time
    //   [switch]          0 or 1
    //   [m <lo>..<hi>]    a length in metres with its ends
    public bool Kept { get { return Help.IndexOf("[kept]", StringComparison.Ordinal) >= 0; } }
    public bool IsSwitch { get { return Help.IndexOf("[switch]", StringComparison.Ordinal) >= 0; } }
    public bool HasRange { get { double a, b; return Range(out a, out b); } }
    public double Lo { get { double a, b; Range(out a, out b); return a; } }
    public double Hi { get { double a, b; Range(out a, out b); return b; } }
    // 2026-12-17 (RE8-164 stage 2): "[deg <lo>..<hi>]" a turn in degrees with its ends, beside the metres' tag
    public bool IsDegrees { get { return Help.IndexOf("[deg ", StringComparison.Ordinal) >= 0; } }
    bool Range(out double lo, out double hi) {
        lo = hi = 0;
        string tag = IsDegrees ? "[deg " : "[m ";
        int at = Help.IndexOf(tag, StringComparison.Ordinal), end = at < 0 ? -1 : Help.IndexOf(']', at), dots = at < 0 ? -1 : Help.IndexOf("..", at, StringComparison.Ordinal);
        if (at < 0 || end < 0 || dots < 0 || dots > end) return false;
        var ci = CultureInfo.InvariantCulture;
        int from = at + tag.Length;
        return double.TryParse(Help.Substring(from, dots - from), NumberStyles.Float, ci, out lo) && double.TryParse(Help.Substring(dots + 2, end - dots - 2), NumberStyles.Float, ci, out hi) && hi > lo;
    }
    // the sentence without its tags, and its start up to the first colon (a control's name)
    public string Plain { get {
        string t = Help;
        for (int at = t.IndexOf('['); at >= 0; at = t.IndexOf('[', at)) { int end = t.IndexOf(']', at); if (end < 0) break; t = t.Remove(at, end - at + 1); }
        return t.Trim();
    } }
    public string Title { get { string t = Plain; int c = t.IndexOf(':'); t = c > 0 ? t.Substring(0, c).Trim() : Name; return t.StartsWith("the ") ? t.Substring(4) : t; } }
}

// the pipe, off the window's thread: List() and Set() queue; the answers come back through Post
class GameBridge {
    public Action<Action> Post;
    public List<GameVar> Vars = new List<GameVar>();     // the last list (window thread only)
    public string Note = "not asked yet";
    public int Pid;
    readonly object gate = new object();
    readonly List<KeyValuePair<string, string>> sets = new List<KeyValuePair<string, string>>();
    bool wantList, busy;
    int seq;

    public static int FindGame() {
        foreach (string name in Link.PROCESSES)
            foreach (var p in Process.GetProcessesByName(name)) { int id = p.Id; p.Dispose(); return id; }
        return 0;
    }
    public void Set(string name, string value) { lock (gate) sets.Add(new KeyValuePair<string, string>(name, value)); Kick(); }
    public void List() { lock (gate) wantList = true; Kick(); }
    void Kick() {
        lock (gate) { if (busy) return; busy = true; }
        ThreadPool.QueueUserWorkItem(_ => Work());
    }
    void Work() {
        while (true) {
            List<KeyValuePair<string, string>> todo; bool list;
            lock (gate) {
                if (sets.Count == 0 && !wantList) { busy = false; return; }
                todo = new List<KeyValuePair<string, string>>(sets); sets.Clear(); list = wantList; wantList = false;
            }
            int pid = FindGame();
            List<GameVar> got = null; string note;
            if (pid == 0) note = "no game is running";
            else {
                try {
                    using (var pipe = new NamedPipeClientStream(".", "mcp-game-bridge-" + pid, PipeDirection.InOut)) {
                        pipe.Connect(400);
                        var rd = new StreamReader(pipe, new UTF8Encoding(false));
                        foreach (var s in todo) Ask(pipe, rd, "set " + s.Key + " " + s.Value);
                        if (list || todo.Count > 0) {
                            got = new List<GameVar>();
                            foreach (string line in Ask(pipe, rd, "list")) { var v = Parse(line); if (v != null) got.Add(v); }
                        }
                        note = got != null ? got.Count + " values" : "ok";
                    }
                } catch (TimeoutException) { note = "the game's bridge is busy (another program holds it) or the game has none"; }
                catch (Exception e) { note = "the bridge could not be read: " + e.Message; }
            }
            var post = Post;
            if (post != null) post(() => { Pid = pid; Note = note; if (got != null) Vars = got; });
        }
    }
    List<string> Ask(Stream pipe, StreamReader rd, string command) {
        string id = (++seq).ToString();
        byte[] b = new UTF8Encoding(false).GetBytes(id + " " + command + "\n");
        pipe.Write(b, 0, b.Length); pipe.Flush();
        var lines = new List<string>();
        string line;
        while ((line = rd.ReadLine()) != null) {
            if (line.StartsWith(id + " . ")) break;
            if (line.StartsWith(id + " + ")) lines.Add(line.Substring(id.Length + 3));
        }
        return lines;
    }
    // "var <name> <type> rw|ro <value...> | <help>"
    static GameVar Parse(string line) {
        if (!line.StartsWith("var ")) return null;
        string[] p = line.Split(new[] { ' ' }, 5);
        if (p.Length < 5) return null;
        int bar = p[4].IndexOf(" | ");
        return new GameVar { Name = p[1], Type = p[2], Writable = p[3] == "rw", Value = bar >= 0 ? p[4].Substring(0, bar) : p[4], Help = bar >= 0 ? p[4].Substring(bar + 3) : "" };
    }
}

partial class MainWindow {
    const int GAME_ROW_H = 26, GAME_COL_W = 730, GAME_ROWS_MAX = 60;
    static readonly double[] GAME_STEPS = { 0.001, 0.01, 0.1, 1, 10 };
    readonly GameBridge bridge = new GameBridge();
    SkinPanel gamePage, gameGroups, gameRows;
    SkinLabel gameNote;
    SkinButton gameStepButton;
    string gameGroup = "", gameBuilt = "";
    int gameStep = 2, gameAskedAt = -1000, gameAppliedPid;
    readonly List<SkinLabel> gameValueLabels = new List<SkinLabel>();
    readonly List<string> gameRowNames = new List<string>();
    Dictionary<string, object> gameKept;

    void BuildGameTab(SkinPanel page) {
        gamePage = page;
        page.Controls.Clear();
        bridge.Post = a => { try { BeginInvoke(a); } catch (Exception) { } };
        gameNote = Label("", 10, 8, 900, 20, Term.Ink, page);
        gameNote.Font = Term.F(9.5f);
        Say(gameNote, "Whether the running game has the MCP Game Bridge, and how many values it offers.");
        gameStepButton = Small("STEP: 0.1", 920, 4, 110, () => { gameStep = (gameStep + 1) % GAME_STEPS.Length; gameStepButton.Text = "STEP: " + GAME_STEPS[gameStep].ToString(CultureInfo.InvariantCulture); }, page,
            "STEP: how much one click of - or + changes a value with a decimal point (0.001, 0.01, 0.1, 1, 10; each click here: the next). Whole numbers always step by 1 (Shift: 10).");
        Small("FORGET KEPT VALUES", 1036, 4, 180, GameForget, page, "FORGET KEPT VALUES: the values changed here are no longer put back when this game starts (what the game has now stays until it closes).");
        gameGroups = new SkinPanel { Location = new Point(10, 36), Size = new Size(2 * GAME_COL_W, 30) };
        page.Controls.Add(gameGroups);
        gameRows = new SkinPanel { Location = new Point(10, 70), Size = new Size(2 * GAME_COL_W, 30), Tint = Term.BoxTint };
        page.Controls.Add(gameRows);
        SetPageHeight(TAB_GAME, 110);
    }

    string GameKeptPath { get {
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EnhancedVRPresence", link.GameName);
        return Path.Combine(dir, "game-values.json");
    } }
    Dictionary<string, object> GameKept() {
        if (gameKept != null) return gameKept;
        try { if (File.Exists(GameKeptPath)) gameKept = Json.Obj(Json.Parse(File.ReadAllText(GameKeptPath))); } catch (Exception) { }
        return gameKept ?? (gameKept = new Dictionary<string, object>());
    }
    void GameKeep(string name, string value) {
        GameKept()[name] = value;
        try { Directory.CreateDirectory(Path.GetDirectoryName(GameKeptPath)); File.WriteAllText(GameKeptPath, Json.Write(gameKept)); } catch (Exception) { }
    }
    void GameForget() {
        gameKept = new Dictionary<string, object>();
        try { if (File.Exists(GameKeptPath)) File.Delete(GameKeptPath); } catch (Exception) { }
        Notice("the kept game values are forgotten");
    }

    void GameStepVar(string name, int sign) {
        var v = bridge.Vars.Find(x => x.Name == name);
        if (v == null || !v.Writable) return;
        var ci = CultureInfo.InvariantCulture;
        string to;
        if (v.Type == "bool") to = v.Value == "1" || v.Value == "true" ? "0" : "1";
        // 2026-12-17 (the check-up): a "[switch]" stored as a float went 0 -> 0.1 on one click of +, which the game reads as off.
        // A switch is 0 or 1 whatever its type: + turns it on, - turns it off.
        else if (v.IsSwitch) to = sign > 0 ? "1" : "0";
        else if (v.Type.StartsWith("f")) {
            double d; if (!double.TryParse(v.Value, NumberStyles.Float, ci, out d)) return;
            d = Math.Round(d + sign * GAME_STEPS[gameStep] * (Down(Keys.ShiftKey) ? 10 : 1), 4);
            if (v.HasRange) d = Math.Max(v.Lo, Math.Min(v.Hi, d));   // "[m lo..hi]": stays inside its ends
            to = d.ToString(ci);
        } else {
            long n; if (!long.TryParse(v.Value, NumberStyles.Integer, ci, out n)) return;
            to = (n + sign * (Down(Keys.ShiftKey) ? 10 : 1)).ToString(ci);
        }
        v.Value = to;                                   // shown at once; the list that follows the set says what the game took
        bridge.Set(name, to);
        if (!v.Kept) GameKeep(name, to);   // "[kept]": the game keeps it itself
        GameShowValues();
    }

    void GameBuildGroups() {
        var groups = new List<string>();
        foreach (var v in bridge.Vars) if (!groups.Contains(v.Group)) groups.Add(v.Group);
        groups.Sort(StringComparer.OrdinalIgnoreCase);
        string sig = string.Join(",", groups.ToArray()) + "|" + gameGroup;
        if (sig == gameBuilt) return;
        gameBuilt = sig;
        if (gameGroup == "" || !groups.Contains(gameGroup)) gameGroup = groups.Count > 0 ? groups[0] : "";
        gameGroups.Controls.Clear();
        int x = 0, y = 0;
        foreach (string g in groups) {
            string name = g;
            int w = 22 + g.Length * 9;
            if (x + w > gameGroups.Width) { x = 0; y += ROW_H + 4; }
            var b = Small(g, x, y, w, () => { gameGroup = name; gameBuilt = ""; GameBuildGroups(); }, gameGroups, "The game's values whose names start with \"" + g + ".\"");
            b.BackColor = g == gameGroup ? Term.Lit : Term.ButtonBack;
            x += w + 4;
        }
        gameGroups.Height = y + ROW_H + 2;
        // the rows of the picked group, in two columns: name, value, - +, the game's own sentence
        gameRows.Controls.Clear();
        gameValueLabels.Clear(); gameRowNames.Clear();
        var rows = bridge.Vars.FindAll(v => v.Group == gameGroup);
        rows.Sort((a, b2) => a.Writable != b2.Writable ? (a.Writable ? -1 : 1) : string.CompareOrdinal(a.Name, b2.Name));
        if (rows.Count > GAME_ROWS_MAX) rows = rows.GetRange(0, GAME_ROWS_MAX);
        int per = (rows.Count + 1) / 2;
        for (int i = 0; i < rows.Count; i++) {
            var v = rows[i];
            string name = v.Name;
            int x0 = (i / Math.Max(1, per)) * GAME_COL_W, y0 = 4 + (i % Math.Max(1, per)) * GAME_ROW_H;
            var n = Label(v.Name, x0 + 6, y0 + 3, 170, 20, v.Writable ? Term.Ink : Term.Dim, gameRows);
            n.Font = Term.Bold(9.5f);
            Say(n, v.Name + (v.Writable ? "" : " (the game only shows it)") + "\n" + v.Help);
            var val = Label(v.Value, x0 + 180, y0 + 3, 96, 20, v.Writable ? Term.Good : Term.Dim, gameRows);
            val.Font = Term.F(9.5f);
            gameValueLabels.Add(val); gameRowNames.Add(v.Name);
            if (v.Writable && v.Type != "str") {
                var minus = Small(v.Type == "bool" ? "flip" : "−", x0 + 280, y0, v.Type == "bool" ? 64 : 30, () => GameStepVar(name, -1), gameRows, v.Help);
                minus.Height = GAME_ROW_H - 4;
                if (v.Type != "bool") Small("+", x0 + 314, y0, 30, () => GameStepVar(name, +1), gameRows, v.Help).Height = GAME_ROW_H - 4;
            }
            var h = Label(v.Help, x0 + 352, y0 + 3, GAME_COL_W - 360, 20, Term.Dim, gameRows);
            h.Font = Term.F(8.5f);
            Say(h, v.Help);
        }
        gameRows.Top = gameGroups.Bottom + 4;
        gameRows.Height = 8 + Math.Max(1, per) * GAME_ROW_H;
        SetPageHeight(TAB_GAME, gameRows.Bottom + 8);
    }
    void GameShowValues() {
        for (int i = 0; i < gameRowNames.Count; i++) {
            var v = bridge.Vars.Find(x => x.Name == gameRowNames[i]);
            if (v != null && gameValueLabels[i].Text != v.Value) gameValueLabels[i].Text = v.Value;
        }
    }

    // five times a second (Refresh2): ask the bridge once a second while the tab is open; put the kept values back once per
    // game start, whichever tab is open
    void RefreshGame() {
        if (gameNote == null) return;
        bool open = tabNow == TAB_GAME, wanted = open || tabNow == TAB_HOLSTERS || tabNow == TAB_COLLISION;   // those tabs' rows are bridge values too
        if (ticks - gameAskedAt >= (wanted ? 60 : 300)) { gameAskedAt = ticks; if (wanted || gameAppliedPid != bridge.Pid || bridge.Pid == 0) bridge.List(); }
        if (bridge.Pid != 0 && bridge.Pid != gameAppliedPid && bridge.Vars.Count > 0) {
            gameAppliedPid = bridge.Pid;
            gameKept = null;
            int n = 0;
            foreach (var kv in GameKept()) {
                var v = bridge.Vars.Find(x => x.Name == kv.Key);
                if (v != null && v.Writable && v.Value != (kv.Value as string)) { bridge.Set(kv.Key, kv.Value as string); n++; }
            }
            if (n > 0) Notice(n + " kept game value(s) put back into " + link.GameName);
        }
        if (!open) return;
        string note = bridge.Pid == 0 ? "No game with the MCP Game Bridge answers: " + bridge.Note + ". (The Darkness's port has it; Visceral RE8 from b225.)"
                    : link.GameName + ": " + bridge.Note + " from the game's own bridge. Changed values are kept and put back at its next start.";
        if (gameNote.Text != note) gameNote.Text = note;
        GameBuildGroups();
        GameShowValues();
    }
}
