// TabHolsters.cs -- Enhanced VR Presence, RE8-113 step V4 (2026-12-11): the Holsters tab. Tefa, 2026-12-11: "can you now
// build the other tabs into the app and i'll be testing them on Sunday".
//
// One row per holster spot the mod has. Visceral RE8's rebuild 2 has brought ONE back so far, the ammo pouch at the left hip
// (reload.h, RE8-105: the spare magazine comes from it); the gun holsters come back with their own step, one at a time as
// Tefa reaches them in play, and each then gets its row here. The pouch's numbers are reload.txt's last four ("well pull
// right up forward size", cm; the first two are the reload's and are kept as they are): measured from the HEAD, turned
// with the head's left / right only. The mod reads the file twice a second (b222; an install no longer writes over it).
// Opening the row lights the pouch's yellow sphere (zones_open.json "pouch", the same route as the Grip zones rows).
using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

partial class MainWindow {
    static readonly string[] POUCH_NAMES = { "left / right", "down / up", "back / front", "size" };
    static readonly string[] POUCH_LEFTS = { "LEFT", "DOWN", "BACK", "SMALLER" }, POUCH_RIGHTS = { "RIGHT", "UP", "FRONT", "BIGGER" };
    static readonly double[] POUCH_MIN = { -60, -120, -60, 5 }, POUCH_MAX = { 60, 0, 60, 40 };
    static readonly double[] RELOAD_DEFAULT = { 7, 8, -20, -62, 2, 15 };    // reload.h's own numbers (data/reload.txt as shipped)
    readonly FancySlider[] pouchSliders = new FancySlider[4];
    readonly SkinLabel[] pouchValues = new SkinLabel[4];
    readonly SkinCheckBox[] pouchTicks = new SkinCheckBox[4];
    SkinButton pouchHead;
    SkinPanel pouchTuner;
    SkinLabel pouchInfo;
    bool pouchOpen, pouchSyncing;
    string pouchShown;
    int pouchOpenWritten = -1000;

    void BuildHolstersTab(SkinPanel page) {
        page.Controls.Clear();
        pouchHead = Small("", 10, 6, 1100, () => PouchPick(!pouchOpen), page, "The AMMO POUCH at the left hip: where the left hand takes a spare magazine. Open it: its yellow sphere lights in the game and its tuners drop down here. Click again to close it.");
        pouchHead.TextAlign = ContentAlignment.MiddleLeft;
        pouchHead.Height = 30;
        pouchHead.Font = Term.Bold(10f);
        pouchTuner = new SkinPanel { Location = new Point(30, 40), Size = new Size(1300, 4 * 46 + 34), Tint = Term.BoxTint, Visible = false };
        page.Controls.Add(pouchTuner);
        for (int i = 0; i < 4; i++) {
            int row = i, y = 6 + i * 46;
            pouchTicks[i] = new SkinCheckBox { Location = new Point(8, y + 10), Size = new Size(22, 22), BackColor = Color.Transparent, Tag = "pouch:" + i };
            pouchTuner.Controls.Add(pouchTicks[i]);
            Say(pouchTicks[i], "TICK: Q / E move the pouch " + POUCH_NAMES[i] + " by 1 cm (Shift: 5 cm; held: over and over). In the headset: the right stick.");
            Label(POUCH_NAMES[i], 34, y + 9, 124, 22, Term.Ink, pouchTuner).Font = Term.Bold(10f);
            Small("−", 160, y + 4, 40, () => PouchStep(row, -1), pouchTuner, "1 cm (Shift: 5 cm).");
            var s = new FancySlider { Location = new Point(206, y), Size = new Size(720, 44), Minimum = (int)POUCH_MIN[i], Maximum = (int)POUCH_MAX[i], SmallChange = 1, LargeChange = 5, Signed = i != 1 && i != 3 };
            s.LeftText = POUCH_LEFTS[i]; s.RightText = POUCH_RIGHTS[i];
            s.ValueChanged += (o, e) => { if (!pouchSyncing) PouchWrite(); };
            pouchTuner.Controls.Add(s);
            pouchSliders[i] = s;
            Say(s, "Drag: the pouch " + POUCH_NAMES[i] + (i == 3 ? " (its radius: the hand takes a spare inside it)" : ", in cm from your head (turned with the head's left / right only)") + ". The mouse wheel or the arrow keys on it: 1 cm.");
            Small("+", 932, y + 4, 40, () => PouchStep(row, +1), pouchTuner, "1 cm (Shift: 5 cm).");
            pouchValues[i] = Label("", 980, y + 9, 200, 22, Term.Ink, pouchTuner);
            pouchValues[i].Font = Term.F(10f);
        }
        pouchInfo = Label("", 8, 6 + 4 * 46 + 4, 1280, 20, Term.Dim, pouchTuner);
        pouchInfo.Font = Term.F(9.5f);
        Small("RESET", 1190, 6 + 4 * 46, 90, PouchReset, pouchTuner, "RESET: the pouch back to the mod's own place and size (right -20, up -62, front 2, size 15 cm).");
        PouchLayout();
    }

    void PouchLayout() {
        pouchTuner.Visible = pouchOpen;
        SetPageHeight(TAB_HOLSTERS, pouchOpen ? pouchTuner.Bottom + 8 : 44);
    }
    void PouchPick(bool open) {
        pouchOpen = open;
        if (link.DataDir != null) { Zones.WriteOpen(link.DataDir, open ? "pouch" : ""); pouchOpenWritten = ticks; }
        PouchLayout();
        pouchShown = null;
        Refresh2();
    }
    string ReloadPath { get { return link.DataDir == null || link.Kind != GameKind.Village ? null : Path.Combine(link.DataDir, "reload.txt"); } }
    double[] ReloadRead() {
        var v = (double[])RELOAD_DEFAULT.Clone();
        try {
            string p = ReloadPath;
            if (p == null || !File.Exists(p)) return v;
            var parts = File.ReadAllText(p).Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < 6 && i < parts.Length; i++) { double d; if (double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out d)) v[i] = d; }
        } catch (Exception) { }
        return v;
    }
    void ReloadWrite(double[] v) {
        string p = ReloadPath;
        if (p == null) return;
        var ci = CultureInfo.InvariantCulture;
        var t = new string[6];
        for (int i = 0; i < 6; i++) t[i] = Math.Round(v[i], 1).ToString("0.#", ci);
        try { string tmp = p + ".evp-new"; File.WriteAllText(tmp, string.Join(" ", t) + "\n"); if (File.Exists(p)) File.Replace(tmp, p, null); else File.Move(tmp, p); }
        catch (Exception) { Notice("reload.txt could not be written"); return; }
        Changed();
        pouchShown = null;
    }
    void PouchWrite() {
        var v = ReloadRead();
        for (int i = 0; i < 4; i++) v[2 + i] = pouchSliders[i].Value;
        ReloadWrite(v);
    }
    void PouchStep(int row, int sign) { PouchStepBy(row, sign * (Down(Keys.ShiftKey) ? 5 : 1)); }
    void PouchStepBy(int row, double cm) {
        var s = pouchSliders[row];
        s.Value = Math.Max(s.Minimum, Math.Min(s.Maximum, s.Value + (int)Math.Round(cm)));   // ValueChanged writes
    }
    void PouchReset() {
        var v = ReloadRead();
        for (int i = 2; i < 6; i++) v[i] = RELOAD_DEFAULT[i];
        ReloadWrite(v);
        RefreshHolsters();
    }

    // five times a second (Refresh2)
    void RefreshHolsters() {
        if (pouchHead == null) return;
        string head = (pouchOpen ? "▼   " : "▶   ") + "ammo pouch, left hip   ·   the spare magazine's place";
        if (pouchHead.Text != head) pouchHead.Text = head;
        pouchHead.BackColor = pouchOpen ? Term.Lit : Term.ButtonBack;
        if (pouchOpen && link.DataDir != null && ticks - pouchOpenWritten > 60) { Zones.WriteOpen(link.DataDir, "pouch"); pouchOpenWritten = ticks; }
        string p = ReloadPath;
        string sig = (p == null ? "none" : p + "|" + (File.Exists(p) ? File.GetLastWriteTimeUtc(p).Ticks : 0)) + "|" + pouchOpen;
        if (!pouchOpen || sig == pouchShown) return;
        pouchShown = sig;
        if (p == null) { pouchInfo.Text = "The pouch is Village's (Visceral RE8): start it to tune here."; return; }
        var v = ReloadRead();
        bool dragging = false;
        foreach (var s in pouchSliders) if (s.Capture) dragging = true;
        pouchSyncing = true;
        for (int i = 0; i < 4; i++) {
            double x = Math.Max(POUCH_MIN[i], Math.Min(POUCH_MAX[i], v[2 + i]));
            if (!dragging) pouchSliders[i].Value = (int)Math.Round(x);
            pouchValues[i].Text = i == 3 ? "size " + x.ToString("0") + " cm" : (x >= 0 ? POUCH_RIGHTS[i].ToLowerInvariant() : POUCH_LEFTS[i].ToLowerInvariant()) + " " + Math.Abs(x).ToString("0") + " cm";
        }
        pouchSyncing = false;
        pouchInfo.Text = "reload.txt in the mod's folder (its first two numbers, the reload's own, are kept). The game takes each change within half a second (Visceral RE8 b222 or newer).";
    }
}
