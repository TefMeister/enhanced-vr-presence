// TabHolsters.cs -- Enhanced VR Presence: the Holsters tab. First built 2026-12-11 (RE8-113 step V4) on Village's reload.txt;
// REBUILT the same day on the MCP Game Bridge (DRK-039, docs/PORTING.md step 6), so one tab serves every game:
//
// A game part that carries the bridge registers each body spot as plain values, in METRES from the head (turned with the
// head's left / right only):
//     holster.<spot>_right   holster.<spot>_up   holster.<spot>_fwd   and, when the spot has its own reach, holster.<spot>_size
// A spot with no _size of its own shares the game's one reach, holster.enter. This tab finds the spots in the bridge's list
// (TabGame.cs's GameBridge), shows one button per spot (its name is the start of the game's own sentence, up to the colon)
// and, under the open one, four sliders in cm. The Darkness's port has four spots (right hip, right shoulder, left
// shoulder, left hip); Village's mod has one so far (the ammo pouch; Visceral RE8 b225 or newer).
//
// Who keeps a changed value: a game whose sentence ends "[kept]" keeps it itself (Village writes its own reload.txt); any
// other value lives only while the game runs, so it is kept here per game and put back at that game's next start (the Game
// tab's route, GameKeep). Opening a spot also names it in zones_open.json, which lights its sphere where the game draws
// one (Village's pouch does; The Darkness draws none yet).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

class HolsterSpot { public string Key, Name; public string[] Vars = new string[4]; public bool OwnSize; }

partial class MainWindow {
    static readonly string[] POUCH_AXES = { "right", "up", "fwd", "size" };
    static readonly string[] POUCH_NAMES = { "left / right", "down / up", "back / front", "reach" };
    static readonly string[] POUCH_LEFTS = { "LEFT", "DOWN", "BACK", "SMALLER" }, POUCH_RIGHTS = { "RIGHT", "UP", "FRONT", "BIGGER" };
    static readonly double[] POUCH_MIN = { -60, -120, -60, 5 }, POUCH_MAX = { 60, 40, 60, 40 };   // cm
    const string HOLSTER_GROUP = "holster.", HOLSTER_SHARED_REACH = "holster.enter", KEPT_BY_GAME = "[kept]";
    const int HOLSTER_HEAD_W = 330, HOLSTER_QUIET_TICKS = 90;   // after a change here, the game's list is not shown over the sliders this long
    readonly FancySlider[] pouchSliders = new FancySlider[4];
    readonly SkinLabel[] pouchValues = new SkinLabel[4];
    readonly SkinCheckBox[] pouchTicks = new SkinCheckBox[4];
    readonly List<HolsterSpot> holsterSpots = new List<HolsterSpot>();
    readonly List<SkinButton> holsterHeads = new List<SkinButton>();
    readonly Dictionary<string, string> holsterAsFound = new Dictionary<string, string>();
    SkinPanel holsterPage, holsterHeadRow, pouchTuner;
    SkinLabel pouchInfo, holsterNote;
    bool pouchOpen, pouchSyncing;
    string holsterOpenKey = "", holsterBuilt = "";
    int pouchOpenWritten = -1000, holsterChangedAt = -1000, holsterFoundPid;
    // F-441, 2026-12-14 (Tefa, the Holsters tab: "the balls keep alternating between those, blue see through one shows up for a few
    // frames, yellow is present for a few seconds"): the Grip zones tab and this one both kept naming their open row in
    // zones_open.json once a second. Now the one opened last owns the sphere.
    string sphereOwner = "";
    // RE8-156 per row: UNDO / REDO (Tefa, the same day: "REDO and UNDO buttons next to the RESET round arrow buttons")
    readonly List<double>[] holsterUndo = { new List<double>(), new List<double>(), new List<double>(), new List<double>() };
    readonly List<double>[] holsterRedo = { new List<double>(), new List<double>(), new List<double>(), new List<double>() };
    readonly int[] holsterRowChangedAt = { -1000, -1000, -1000, -1000 };
    string holsterHistKey = "";

    void BuildHolstersTab(SkinPanel page) {
        holsterPage = page;
        page.Controls.Clear();
        holsterNote = Label("", 10, 8, 1180, 20, Term.Dim, page);
        // RESET ALL (was AS IT WAS) at the top right, as on the Weapon tab (Tefa 2026-12-14: "AS IT WAS button needs to be renamed to RESET ALL")
        Small("RESET ALL", 10 + 1300 - 110, 4, 110, PouchReset, page, "RESET ALL: every slider of the open spot back to the place and reach the game had when this window first met it this run. UNDO takes each row back.");
        holsterNote.Font = Term.F(9.5f);
        holsterHeadRow = new SkinPanel { Location = new Point(10, 32), Size = new Size(4 * (HOLSTER_HEAD_W + 6), 34) };
        page.Controls.Add(holsterHeadRow);
        pouchTuner = new SkinPanel { Location = new Point(10, 70), Size = new Size(1300, 4 * 46 + 34), Tint = Term.BoxTint, Visible = false };
        page.Controls.Add(pouchTuner);
        for (int i = 0; i < 4; i++) {
            int row = i, y = 6 + i * 46;
            pouchTicks[i] = new SkinCheckBox { Location = new Point(8, y + 10), Size = new Size(22, 22), BackColor = Color.Transparent, Tag = "pouch:" + i };
            pouchTuner.Controls.Add(pouchTicks[i]);
            Say(pouchTicks[i], "TICK: Q / E move the open spot " + POUCH_NAMES[i] + " by 1 cm (Shift: 5 cm; held: over and over). In the headset: the right stick.");
            Label(POUCH_NAMES[i], 34, y + 9, 124, 22, Term.Ink, pouchTuner).Font = Term.Bold(10f);
            Small("−", 160, y + 4, 40, () => PouchStep(row, -1), pouchTuner, "1 cm (Shift: 5 cm).");
            var s = new FancySlider { Location = new Point(206, y), Size = new Size(720, 44), Minimum = (int)POUCH_MIN[i], Maximum = (int)POUCH_MAX[i], SmallChange = 1, LargeChange = 5, Signed = i != 3 };
            s.LeftText = POUCH_LEFTS[i]; s.RightText = POUCH_RIGHTS[i];
            s.ValueChanged += (o, e) => { if (!pouchSyncing) HolsterSet(row, s.Value); };
            pouchTuner.Controls.Add(s);
            pouchSliders[i] = s;
            Say(s, "Drag: the open spot " + POUCH_NAMES[i] + (i == 3 ? " (the hand counts as in the spot this near its middle)" : ", in cm from your head (turned with the head's left / right only)") + ". The mouse wheel or the arrow keys on it: 1 cm.");
            Small("+", 932, y + 4, 40, () => PouchStep(row, +1), pouchTuner, "1 cm (Shift: 5 cm).");
            pouchValues[i] = Label("", 980, y + 9, 180, 22, Term.Ink, pouchTuner);
            pouchValues[i].Font = Term.F(10f);
            IconOn(pouchTuner, "↶", 1170, y + 4, () => HolsterUndoStep(row, true), "UNDO (this row only): one step back (a drag, a run of Q / E is one step).");
            IconOn(pouchTuner, "↷", 1210, y + 4, () => HolsterUndoStep(row, false), "REDO (this row only): the step UNDO took back, put back.");
            var reset = Small("⟲", 1250, y + 4, 36, () => HolsterRowReset(row), pouchTuner, "RESET (this row only): back to where the game had it when this window first met it this run. UNDO takes it back.");
            reset.Font = new Font("Segoe UI Symbol", 12f, FontStyle.Bold);
        }
        pouchInfo = Label("", 8, 6 + 4 * 46 + 4, 1280, 20, Term.Dim, pouchTuner);
        pouchInfo.Font = Term.F(9.5f);
        PouchLayout();
    }

    void PouchLayout() {
        pouchTuner.Top = holsterHeadRow.Bottom + 4;
        pouchTuner.Visible = pouchOpen;
        SetPageHeight(TAB_HOLSTERS, pouchOpen ? pouchTuner.Bottom + 8 : holsterHeadRow.Bottom + 8);
    }

    // the spots the game's bridge offers: every "holster.<spot>_right" that can be set, with its _up and _fwd
    void HolsterFindSpots() {
        var found = new List<HolsterSpot>();
        foreach (var v in bridge.Vars) {
            if (!v.Writable || !v.Name.StartsWith(HOLSTER_GROUP) || !v.Name.EndsWith("_" + POUCH_AXES[0])) continue;
            var s = new HolsterSpot { Key = v.Name.Substring(HOLSTER_GROUP.Length, v.Name.Length - HOLSTER_GROUP.Length - POUCH_AXES[0].Length - 1) };
            bool whole = true;
            for (int a = 0; a < 4; a++) {
                string name = HOLSTER_GROUP + s.Key + "_" + POUCH_AXES[a];
                var x = bridge.Vars.Find(q => q.Name == name && q.Writable);
                if (x != null) { s.Vars[a] = name; if (a == 3) s.OwnSize = true; }
                else if (a == 3) { var shared = bridge.Vars.Find(q => q.Name == HOLSTER_SHARED_REACH && q.Writable); s.Vars[a] = shared != null ? shared.Name : null; }
                else whole = false;
            }
            if (!whole) continue;
            int colon = v.Help.IndexOf(':');
            s.Name = colon > 0 ? v.Help.Substring(0, colon).Trim() : s.Key;
            if (s.Name.StartsWith("the ")) s.Name = s.Name.Substring(4);
            found.Add(s);
        }
        string sig = bridge.Pid + "|";
        foreach (var s in found) sig += s.Key + ",";
        if (sig == holsterBuilt) return;
        holsterBuilt = sig;
        holsterSpots.Clear(); holsterSpots.AddRange(found);
        holsterHeadRow.Controls.Clear(); holsterHeads.Clear();
        int x0 = 0, y0 = 0;
        foreach (var s in holsterSpots) {
            string key = s.Key;
            if (x0 + HOLSTER_HEAD_W > holsterHeadRow.Width) { x0 = 0; y0 += 34; }
            var b = Small("", x0, y0, HOLSTER_HEAD_W, () => HolsterPick(holsterOpenKey == key && pouchOpen ? "" : key), holsterHeadRow,
                "The " + s.Name + ". Open it: its tuners drop down here (and its sphere lights in the game, where the game draws one). Click again to close it.");
            b.TextAlign = ContentAlignment.MiddleLeft; b.Height = 30; b.Font = Term.Bold(10f);
            holsterHeads.Add(b);
            x0 += HOLSTER_HEAD_W + 6;
        }
        holsterHeadRow.Height = y0 + 34;
        if (pouchOpen && HolsterOpen() == null) { pouchOpen = false; holsterOpenKey = ""; }
        PouchLayout();
    }
    HolsterSpot HolsterOpen() { return pouchOpen ? holsterSpots.Find(s => s.Key == holsterOpenKey) : null; }

    void HolsterPick(string key) {
        holsterOpenKey = key; pouchOpen = key != "";
        if (link.DataDir != null) { Zones.WriteOpen(link.DataDir, key); pouchOpenWritten = ticks; sphereOwner = "holster"; }
        holsterChangedAt = -1000;
        PouchLayout();
        Refresh2();
    }

    static bool HolsterMetres(GameVar v, out double cm) {
        double m; cm = 0;
        if (v == null || !double.TryParse(v.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out m)) return false;
        cm = m * 100.0; return true;
    }
    // one slider's number (cm) to the game (metres); kept here unless the game keeps it itself
    void HolsterSet(int row, double cm) { HolsterSet(row, cm, true); }
    void HolsterSet(int row, double cm, bool remember) {
        var spot = HolsterOpen();
        if (spot == null || spot.Vars[row] == null) return;
        var v = bridge.Vars.Find(x => x.Name == spot.Vars[row]);
        if (v == null) return;
        string to = Math.Round(cm / 100.0, 4).ToString(CultureInfo.InvariantCulture);
        if (v.Value == to) return;
        if (holsterHistKey != spot.Key) { holsterHistKey = spot.Key; foreach (var l in holsterUndo) l.Clear(); foreach (var l in holsterRedo) l.Clear(); }
        double was;
        if (remember && HolsterMetres(v, out was)) {
            if (ticks - holsterRowChangedAt[row] > 20) {
                holsterUndo[row].Add(was);
                if (holsterUndo[row].Count > 200) holsterUndo[row].RemoveAt(0);
                holsterRedo[row].Clear();
            }
            holsterRowChangedAt[row] = ticks;
        }
        v.Value = to;
        bridge.Set(v.Name, to);
        if (v.Help.IndexOf(KEPT_BY_GAME, StringComparison.Ordinal) < 0) GameKeep(v.Name, to);
        holsterChangedAt = ticks;
        Changed();
        HolsterShowTexts();
    }
    void PouchStep(int row, int sign) { PouchStepBy(row, sign * (Down(Keys.ShiftKey) ? 5 : 1)); }
    void PouchStepBy(int row, double cm) {
        var s = pouchSliders[row];
        if (!s.Enabled) return;
        s.Value = Math.Max(s.Minimum, Math.Min(s.Maximum, s.Value + (int)Math.Round(cm)));   // ValueChanged sends it
    }
    // a value put in from here (UNDO, REDO, RESET): the slider shown at once, then sent
    void HolsterPut(int row, double cm, bool remember) {
        pouchSyncing = true;
        pouchSliders[row].Value = (int)Math.Round(Math.Max(POUCH_MIN[row], Math.Min(POUCH_MAX[row], cm)));
        pouchSyncing = false;
        HolsterSet(row, cm, remember);
    }
    void HolsterUndoStep(int row, bool undo) {
        var spot = HolsterOpen();
        if (spot == null || spot.Vars[row] == null || holsterHistKey != spot.Key) return;
        var from = undo ? holsterUndo[row] : holsterRedo[row];
        var to = undo ? holsterRedo[row] : holsterUndo[row];
        if (from.Count == 0) return;
        double now;
        if (!HolsterMetres(bridge.Vars.Find(x => x.Name == spot.Vars[row]), out now)) return;
        to.Add(now);
        double v = from[from.Count - 1];
        from.RemoveAt(from.Count - 1);
        holsterRowChangedAt[row] = -1000;
        HolsterPut(row, v, false);
    }
    void HolsterRowReset(int row) {
        var spot = HolsterOpen();
        string was; double m;
        if (spot == null || spot.Vars[row] == null || !holsterAsFound.TryGetValue(spot.Vars[row], out was)) return;
        if (!double.TryParse(was, NumberStyles.Float, CultureInfo.InvariantCulture, out m)) return;
        holsterRowChangedAt[row] = -1000;
        HolsterPut(row, m * 100.0, true);
    }
    void PouchReset() {
        var spot = HolsterOpen();
        if (spot == null) return;
        for (int a = 0; a < 4; a++) {
            string was;
            if (spot.Vars[a] == null || !holsterAsFound.TryGetValue(spot.Vars[a], out was)) continue;
            double m;
            if (double.TryParse(was, NumberStyles.Float, CultureInfo.InvariantCulture, out m)) { holsterRowChangedAt[a] = -1000; HolsterPut(a, m * 100.0, true); }
        }
        holsterChangedAt = -1000;
    }
    void HolsterShowTexts() {
        var spot = HolsterOpen();
        if (spot == null) return;
        for (int i = 0; i < 4; i++) {
            double x;
            var v = spot.Vars[i] == null ? null : bridge.Vars.Find(q => q.Name == spot.Vars[i]);
            if (!HolsterMetres(v, out x)) { pouchValues[i].Text = "the game offers none"; continue; }
            pouchValues[i].Text = i == 3 ? "reach " + x.ToString("0.#") + " cm" + (spot.OwnSize ? "" : "  (all spots share it)")
                                         : (x >= 0 ? POUCH_RIGHTS[i].ToLowerInvariant() : POUCH_LEFTS[i].ToLowerInvariant()) + " " + Math.Abs(x).ToString("0.#") + " cm";
        }
    }

    // five times a second (Refresh2). The bridge's list is asked for by RefreshGame while this tab is open.
    void RefreshHolsters() {
        // 2026-12-26 (EVP-T-252): Village keeps every spot at or below the head (the mod clamps UP to 0): the slider ends there too,
        // so it cannot be dragged to a height the game throws away a second later
        if (pouchSliders[1] != null) { int upMax = link.Kind == GameKind.Village ? 0 : (int)POUCH_MAX[1]; if (pouchSliders[1].Maximum != upMax) { pouchSyncing = true; pouchSliders[1].Maximum = upMax; pouchSyncing = false; } }
        if (holsterNote == null) return;
        if (bridge.Pid != 0 && bridge.Pid != holsterFoundPid && bridge.Vars.Count > 0) {   // a game just met: what it has now, for AS IT WAS
            holsterFoundPid = bridge.Pid;
            holsterAsFound.Clear();
            foreach (var v in bridge.Vars) if (v.Name.StartsWith(HOLSTER_GROUP)) holsterAsFound[v.Name] = v.Value;
        }
        if (tabNow != TAB_HOLSTERS) return;
        HolsterFindSpots();
        string note = bridge.Pid == 0 ? "No game with the MCP Game Bridge answers (" + bridge.Note + "). The spots come from the game's own part: The Darkness's port, Visceral RE8 b225 or newer."
                    : holsterSpots.Count == 0 ? link.GameName + "'s part offers no body spots through its bridge yet (" + bridge.Note + ")."
                    : link.GameName + ": " + holsterSpots.Count + (holsterSpots.Count == 1 ? " body spot" : " body spots") + " from the game's own bridge. Open one to move it; places are measured from your head.";
        if (holsterNote.Text != note) holsterNote.Text = note;
        for (int i = 0; i < holsterHeads.Count && i < holsterSpots.Count; i++) {
            bool open = pouchOpen && holsterSpots[i].Key == holsterOpenKey;
            string head = (open ? "▼   " : "▶   ") + holsterSpots[i].Name;
            if (holsterHeads[i].Text != head) holsterHeads[i].Text = head;
            holsterHeads[i].BackColor = open ? Term.Lit : Term.ButtonBack;
        }
        var spot = HolsterOpen();
        if (spot == null) return;
        if (sphereOwner == "holster" && link.DataDir != null && ticks - pouchOpenWritten > 60) { Zones.WriteOpen(link.DataDir, spot.Key); pouchOpenWritten = ticks; }
        bool dragging = false;
        foreach (var s in pouchSliders) if (s.Capture) dragging = true;
        if (!dragging && ticks - holsterChangedAt > HOLSTER_QUIET_TICKS) {
            pouchSyncing = true;
            for (int i = 0; i < 4; i++) {
                double x;
                var v = spot.Vars[i] == null ? null : bridge.Vars.Find(q => q.Name == spot.Vars[i]);
                bool has = HolsterMetres(v, out x);
                pouchSliders[i].Enabled = has;
                if (has) pouchSliders[i].Value = (int)Math.Round(Math.Max(POUCH_MIN[i], Math.Min(POUCH_MAX[i], x)));
            }
            pouchSyncing = false;
        }
        HolsterShowTexts();
        var first = bridge.Vars.Find(q => q.Name == spot.Vars[0]);
        string info = first != null && first.Help.IndexOf(KEPT_BY_GAME, StringComparison.Ordinal) >= 0
            ? "The game keeps these itself (its own tuning file) and takes each change within half a second."
            : "The game takes each change at once. They are kept here and put back when " + link.GameName + " next starts.";
        if (pouchInfo.Text != info) pouchInfo.Text = info;
    }
}
