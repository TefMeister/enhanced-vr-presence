// TabBody.cs -- Enhanced VR Presence, RE8-113 step V7 = Body Poser (RE8-112), 2026-12-11. Tefa, 2026-12-08: "what about arms
// and hands separately? to complement different weapon sizes ... the whole arm from wrist to shoulders to be tunable"; "can
// bone be made wider and just bigger or smaller in all dimentions?"; 2026-12-09: built as this tab, not its own app.
//
// The file is the design's body.json in the mod's data folder: {"joints": {"L_UpperArm": {"length": 10, "width": -5,
// "size": 0}, ...}}, each number a change in percent, -50 .. 50, 0 = as the game made it. One body for every weapon and
// scene. The game side is Visceral RE8's bodyposer.cpp (b223 and up; it reads the file four times a second):
//   LENGTH   the bone longer or shorter; the game's own arm solve works with it, so the hand stays on the controller
//   WIDTH    thicker or thinner across the bone (the limb's twist joints), nothing below changes
//   SIZE     both together; a hand's size is the whole hand with its fingers, the weapon keeps its own size
// BOTH SIDES (on by default): each change goes to the left and the right part together; off: the side picked.
// Wide, not tall: two columns of rows. The parts are a fixed list (the mod knows these and no others yet).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

partial class MainWindow {
    class BodyRow { public string Part, Key, Name, Left, Right; }
    static readonly BodyRow[] BODY_ROWS = {
        new BodyRow { Part = "Shoulder", Key = "length", Name = "shoulder", Left = "NARROWER", Right = "WIDER" },
        new BodyRow { Part = "UpperArm", Key = "length", Name = "upper arm length", Left = "SHORTER", Right = "LONGER" },
        new BodyRow { Part = "UpperArm", Key = "width", Name = "upper arm width", Left = "THINNER", Right = "THICKER" },
        new BodyRow { Part = "UpperArm", Key = "size", Name = "upper arm size", Left = "SMALLER", Right = "BIGGER" },
        new BodyRow { Part = "Forearm", Key = "length", Name = "forearm length", Left = "SHORTER", Right = "LONGER" },
        new BodyRow { Part = "Forearm", Key = "width", Name = "forearm width", Left = "THINNER", Right = "THICKER" },
        new BodyRow { Part = "Forearm", Key = "size", Name = "forearm size", Left = "SMALLER", Right = "BIGGER" },
        new BodyRow { Part = "Hand", Key = "size", Name = "hand size", Left = "SMALLER", Right = "BIGGER" },
        new BodyRow { Part = "Thigh", Key = "width", Name = "thigh width", Left = "THINNER", Right = "THICKER" },
        new BodyRow { Part = "Shin", Key = "width", Name = "shin width", Left = "THINNER", Right = "THICKER" },
    };
    const int BODY_ROW_H = 46, BODY_COL_W = 720, BODY_SLIDER_W = 300, BODY_PCT = 50, BODY_PER_COL = 5;
    readonly FancySlider[] bodySliders = new FancySlider[BODY_ROWS.Length];
    readonly SkinLabel[] bodyValues = new SkinLabel[BODY_ROWS.Length];
    readonly SkinCheckBox[] bodyTicks = new SkinCheckBox[BODY_ROWS.Length];
    SkinPanel bodyPanel;
    SkinCheckBox bodyBoth;
    SkinButton bodyLeft, bodyRight, bodyUndo, bodyRedo;
    SkinLabel bodyInfo;
    bool bodyRightSide, bodySyncing;
    string bodyShown;
    int bodyChangedAt = -1000;
    readonly List<string> bodyUndoList = new List<string>(), bodyRedoList = new List<string>();

    void BuildBodyTab(SkinPanel page) {
        page.Controls.Clear();
        bodyBoth = new SkinCheckBox { Text = Term.Title("BOTH SIDES"), Location = new Point(10, 8), Size = new Size(150, 24), ForeColor = Term.Ink, BackColor = Color.Transparent, Font = Term.Bold(10f), Checked = true };
        bodyBoth.CheckedChanged += (s, e) => { bodyShown = null; BodyButtons(); RefreshBody(); };
        page.Controls.Add(bodyBoth);
        Say(bodyBoth, "Ticked: each change goes to the left AND the right part together (the sliders show the left side's numbers).\nUnticked: only the side picked beside it.");
        bodyLeft = Small("LEFT", 166, 6, 80, () => { bodyRightSide = false; bodyShown = null; BodyButtons(); RefreshBody(); }, page, "With BOTH SIDES off: the sliders set the LEFT side's parts.");
        bodyRight = Small("RIGHT", 250, 6, 80, () => { bodyRightSide = true; bodyShown = null; BodyButtons(); RefreshBody(); }, page, "With BOTH SIDES off: the sliders set the RIGHT side's parts.");
        bodyUndo = IconOn(page, "↶", 346, 6, () => BodyUndoStep(true), "UNDO: the body one step back (a drag, a run of Q / E is one step).");
        bodyRedo = IconOn(page, "↷", 386, 6, () => BodyUndoStep(false), "REDO: the step UNDO took back, put back.");
        Small("RESET THE BODY", 432, 6, 150, BodyResetAll, page, "RESET THE BODY: every part back to the game's own (all numbers 0). UNDO takes it back.");
        int rows = (BODY_ROWS.Length + 1) / 2;
        bodyPanel = new SkinPanel { Location = new Point(10, 40), Size = new Size(2 * BODY_COL_W + 10, BODY_PER_COL * BODY_ROW_H + 34), Tint = Term.BoxTint };
        page.Controls.Add(bodyPanel);
        for (int i = 0; i < BODY_ROWS.Length; i++) {
            int row = i, x0 = (i / BODY_PER_COL) * BODY_COL_W, y = 6 + (i % BODY_PER_COL) * BODY_ROW_H;
            var r = BODY_ROWS[i];
            bodyTicks[i] = new SkinCheckBox { Location = new Point(x0 + 8, y + 10), Size = new Size(22, 22), BackColor = Color.Transparent, Tag = "body:" + i };
            bodyPanel.Controls.Add(bodyTicks[i]);
            Say(bodyTicks[i], "TICK: Q / E step the " + r.Name + " by 1 % (Shift: 5 %; held: over and over). In the headset: the right stick.");
            Label(r.Name, x0 + 34, y + 9, 170, 22, Term.Ink, bodyPanel).Font = Term.Bold(10f);
            Small("−", x0 + 206, y + 4, 36, () => BodyStep(row, -1), bodyPanel, "1 % (Shift: 5 %).");
            var s = new FancySlider { Location = new Point(x0 + 246, y), Size = new Size(BODY_SLIDER_W, 44), Minimum = -BODY_PCT, Maximum = BODY_PCT, SmallChange = 1, LargeChange = 5, Signed = true };
            s.LeftText = r.Left; s.RightText = r.Right;
            s.ValueChanged += (o, e) => { if (!bodySyncing) BodySet(row, bodySliders[row].Value); };
            bodyPanel.Controls.Add(s);
            bodySliders[i] = s;
            Say(s, "Drag: the " + r.Name + ", in percent of the game's own (-50 to +50). The mouse wheel or the arrow keys on it: 1 %." +
                   (r.Key == "length" ? "\nThe hand stays on the controller whatever the length; an arm too short to reach is stretched as before." : ""));
            Small("+", x0 + 246 + BODY_SLIDER_W + 4, y + 4, 36, () => BodyStep(row, +1), bodyPanel, "1 % (Shift: 5 %).");
            bodyValues[i] = Label("", x0 + 246 + BODY_SLIDER_W + 46, y + 9, 70, 22, Term.Ink, bodyPanel);
            bodyValues[i].Font = Term.F(10f);
            var reset = Small("⟲", x0 + 246 + BODY_SLIDER_W + 118, y + 4, 36, () => BodySet(row, 0), bodyPanel, "RESET (this row only): back to the game's own. UNDO takes it back.");
            reset.Font = new Font("Segoe UI Symbol", 12f, FontStyle.Bold);
        }
        bodyInfo = Label("", 8, 6 + BODY_PER_COL * BODY_ROW_H + 4, 1400, 20, Term.Dim, bodyPanel);
        bodyInfo.Font = Term.F(9.5f);
        Say(bodyInfo, "Whose numbers the sliders set, and when the game takes them.");
        SetPageHeight(TAB_BODY, bodyPanel.Bottom + 8);
        BodyButtons();
    }
    void BodyButtons() {
        if (bodyLeft == null) return;
        bool both = bodyBoth.Checked;
        bodyLeft.Enabled = bodyRight.Enabled = !both;
        bodyLeft.BackColor = !both && !bodyRightSide ? Term.Lit : Term.ButtonBack;
        bodyRight.BackColor = !both && bodyRightSide ? Term.Lit : Term.ButtonBack;
    }

    // 2026-12-28 (docs/PORTING.md step 15, DRK-039): no longer Village's alone. A game whose part lists "body" in its tabs reads
    // the same body.json in its own data folder (The Darkness, port b118: widths and the hand's size; port b122: lengths and shoulders).
    bool BodyAnswered { get { return link.Kind == GameKind.Village || (state.Tabs != null && state.Tabs.Contains("body")); } }
    string BodyPath { get { return link.DataDir == null || !BodyAnswered ? null : Path.Combine(link.DataDir, "body.json"); } }
    Dictionary<string, object> BodyLoad() {
        try {
            string p = BodyPath;
            if (p != null && File.Exists(p)) { var d = Json.Obj(Json.Parse(File.ReadAllText(p))); if (d != null) return d; }
        } catch (Exception) { }
        return new Dictionary<string, object>();
    }
    bool BodySave(Dictionary<string, object> all) {
        string p = BodyPath;
        if (p == null) return false;
        try { string tmp = p + ".evp-new"; File.WriteAllText(tmp, Json.Write(all)); if (File.Exists(p)) File.Replace(tmp, p, null); else File.Move(tmp, p); return true; }
        catch (Exception) { Notice("body.json could not be written"); return false; }
    }
    string BodyShownSide { get { return bodyBoth.Checked || !bodyRightSide ? "L_" : "R_"; } }
    static double BodyNum(Dictionary<string, object> all, string joint, string key) {
        var j = Sub(Sub(all, "joints", false), joint, false);
        object v;
        return j != null && j.TryGetValue(key, out v) ? Json.Num(v, 0) : 0;
    }
    void BodyRemember(Dictionary<string, object> all) {
        if (ticks - bodyChangedAt > 20) {
            bodyUndoList.Add(Json.Write(all));
            if (bodyUndoList.Count > 200) bodyUndoList.RemoveAt(0);
            bodyRedoList.Clear();
        }
        bodyChangedAt = ticks;
    }
    void BodySet(int row, double pct) {
        if (BodyPath == null) return;
        var r = BODY_ROWS[row];
        pct = Math.Max(-BODY_PCT, Math.Min(BODY_PCT, Math.Round(pct)));
        var all = BodyLoad();
        if (Math.Abs(BodyNum(all, BodyShownSide + r.Part, r.Key) - pct) < 1e-6 && (!bodyBoth.Checked || Math.Abs(BodyNum(all, "R_" + r.Part, r.Key) - pct) < 1e-6)) return;
        BodyRemember(all);
        var joints = Sub(all, "joints", true);
        foreach (string side in bodyBoth.Checked ? new[] { "L_", "R_" } : new[] { BodyShownSide })
            Sub(joints, side + r.Part, true)[r.Key] = pct;
        if (!BodySave(all)) return;
        Changed();
        bodyShown = null;
        RefreshBody();
    }
    void BodyStep(int row, int sign) { BodyStepBy(row, sign * (Down(Keys.ShiftKey) ? 5 : 1)); }
    void BodyStepBy(int row, double pct) {
        var r = BODY_ROWS[row];
        BodySet(row, BodyNum(BodyLoad(), BodyShownSide + r.Part, r.Key) + pct);
    }
    void BodyUndoStep(bool undo) {
        var from = undo ? bodyUndoList : bodyRedoList;
        var to = undo ? bodyRedoList : bodyUndoList;
        if (from.Count == 0 || BodyPath == null) return;
        to.Add(Json.Write(BodyLoad()));
        var back = Json.Obj(Json.Parse(from[from.Count - 1])) ?? new Dictionary<string, object>();
        from.RemoveAt(from.Count - 1);
        BodySave(back);
        bodyChangedAt = -1000;
        Changed();
        bodyShown = null;
        RefreshBody();
    }
    void BodyResetAll() {
        if (BodyPath == null) return;
        var all = BodyLoad();
        bodyChangedAt = -1000;
        BodyRemember(all);
        all["joints"] = new Dictionary<string, object>();
        BodySave(all);
        Changed();
        bodyShown = null;
        RefreshBody();
    }

    // five times a second (Refresh2)
    void RefreshBody() {
        if (bodyInfo == null) return;
        string p = BodyPath;
        bodyUndo.Enabled = bodyUndoList.Count > 0; bodyRedo.Enabled = bodyRedoList.Count > 0;
        string sig = (p == null ? "none" : p + "|" + (File.Exists(p) ? File.GetLastWriteTimeUtc(p).Ticks : 0)) + "|" + BodyShownSide + bodyBoth.Checked;
        if (sig == bodyShown) return;
        bodyShown = sig;
        if (p == null) { bodyInfo.Text = "The body needs a game whose part answers this tab (Village, The Darkness): start it to tune here."; return; }
        var all = BodyLoad();
        bool dragging = false;
        foreach (var s in bodySliders) if (s.Capture) dragging = true;
        bodySyncing = true;
        for (int i = 0; i < BODY_ROWS.Length; i++) {
            double v = BodyNum(all, BodyShownSide + BODY_ROWS[i].Part, BODY_ROWS[i].Key);
            if (!dragging) bodySliders[i].Value = (int)Math.Round(Math.Max(-BODY_PCT, Math.Min(BODY_PCT, v)));
            bodyValues[i].Text = (v > 0 ? "+" : "") + v.ToString("0") + " %";
        }
        bodySyncing = false;
        bodyInfo.Text = "Setting " + (bodyBoth.Checked ? "both sides" : bodyRightSide ? "the right side" : "the left side") +
                        (link.Kind == GameKind.Village ? ". One body for every weapon. The game takes each change within a quarter of a second (Visceral RE8 b223 or newer); lengths stand in play, not in cutscenes."
                                                       : ". One body for every weapon. " + link.GameName + " takes each change at once: WIDTH and the HAND'S SIZE from port b118, LENGTH and SHOULDER from port b122 (a limb's SIZE counts across and along).");
    }
}
