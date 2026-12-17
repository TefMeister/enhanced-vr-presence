// HandBand.cs -- Enhanced VR Presence, RE8-154 (2026-12-16): THE HAND BAND. Six sliders that are always there, on every
// tab, and always move exactly ONE named thing. Design: visceral-re8-vr modding-notes/2026-12-16b-hand-tuning-grown-design.md.
//
// Tefa, 2026-12-14: "there is a lot of room to expand the app further down to add the hand tuning ... to the top part of
// the app, so that they are always available through every tab, but they really do need sliders on their own"; "i want
// to tackle each obstacle as it arises, ans i really need those sliders".
//
// Step A (this file as first built): the band works on the keys there are today: a part's move (the hand's place and
// turn on the slide, pump or bolt) and the magazine's move (the magazine's place). The twelve small buttons that did
// this (six nudges, six turns, grey off a key) are gone. A slider moved on a frame that is no key makes it a key first
// (the kick panel's rule, RE8-161). WHAT the sliders move is decided in ONE place, Target(), and said in the band's
// line; the design's later steps (a hold with no move, the magazine in the hand, the spare, the hand across a zone)
// each add one case there and nothing else.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

partial class MainWindow {
    // the band sits in the timeline panel, under the moves row (HOLD, KEY HERE ...)
    const int HAND_Y = MOVES_Y + 32, HAND_LINE_H = 24, HAND_ROW_H = 46, HAND_H = HAND_LINE_H + 2 * HAND_ROW_H;
    const int HAND_CELL_W = 486, HAND_SLIDER_W = 196;
    const int HAND_MM = 150, HAND_DEG = 180;               // each way
    const int HAND_BURST_TICKS = 30;                       // changes closer together than half a second are ONE undo step
    static readonly string[] HAND_NAMES = { "left / right", "down / up", "back / front", "tilt", "turn", "roll" };
    static readonly string[] HAND_HELP = {
        "LEFT / RIGHT, 1 mm a step (Shift: 5).", "DOWN / UP, 1 mm a step (Shift: 5).", "BACK (toward you) / FRONT (toward the muzzle), 1 mm a step (Shift: 5).",
        "TILT, 1 degree a step (Shift: 5): about the gun's left-right line (the fingers dip toward the barrel, or lift).",
        "TURN, 1 degree a step (Shift: 5): about the gun's up-down line.", "ROLL, 1 degree a step (Shift: 5): about the barrel's line." };

    enum HandTarget { None, PartKey, MagKey, HoldKey }
    readonly FancySlider[] handSliders = new FancySlider[6];
    readonly SkinCheckBox[] handTicks = new SkinCheckBox[6];
    readonly SkinLabel[] handValues = new SkinLabel[6];
    readonly SkinButton[] handUndo = new SkinButton[6], handRedo = new SkinButton[6], handReset = new SkinButton[6];
    readonly List<double>[] handUndoList = new List<double>[6], handRedoList = new List<double>[6];
    readonly int[] handChangedAt = new int[6];
    SkinLabel handLine;
    bool handSyncing;
    string handHistKey = "", handShown;

    void BuildHandBand(SkinPanel page) {
        handLine = Label("", 10, HAND_Y + 2, CW - 40, 20, Term.Ink, page);
        handLine.Font = Term.Bold(9.5f);
        handLine.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        Say(handLine, "WHAT THE SIX SLIDERS BELOW MOVE RIGHT NOW, and its six numbers as the file has them. They always move one thing only; this line names it.");
        for (int i = 0; i < 6; i++) {
            int n = i, x0 = 8 + (i % 3) * HAND_CELL_W, y = HAND_Y + HAND_LINE_H + (i / 3) * HAND_ROW_H;
            handUndoList[i] = new List<double>(); handRedoList[i] = new List<double>(); handChangedAt[i] = -1000;
            handTicks[i] = new SkinCheckBox { Location = new Point(x0, y + 11), Size = new Size(22, 22), BackColor = Color.Transparent, Tag = "hand:" + i };
            page.Controls.Add(handTicks[i]);
            Say(handTicks[i], "TICK: Q steps " + HAND_NAMES[i] + " down, E up (held: over and over), with this window or the game in front, on every tab. Shift: five at a time.");
            Label(HAND_NAMES[i], x0 + 26, y + 12, 96, 20, Term.Ink, page).Font = Term.Bold(9.5f);
            int range = i < 3 ? HAND_MM : HAND_DEG;
            var s = new FancySlider { Location = new Point(x0 + 122, y), Size = new Size(HAND_SLIDER_W, 44), Minimum = -range, Maximum = range, SmallChange = 1, LargeChange = 5, Signed = true };
            if (i < 3) s.EndsFrom(HAND_NAMES[i]);
            s.ValueChanged += (o, e) => { if (!handSyncing) HandSet(n, handSliders[n].Value); };
            page.Controls.Add(s);
            handSliders[i] = s;
            Say(s, HAND_HELP[i] + "\nIt moves the ONE thing the line above names. On a move, on a frame that is no key: moving it makes that frame a key first, at what is drawn there, so nothing jumps.");
            handValues[i] = Label("", x0 + 122 + HAND_SLIDER_W + 4, y + 12, 58, 20, Term.Ink, page);
            handValues[i].Font = Term.F(9.5f);
            int bx = x0 + 122 + HAND_SLIDER_W + 62;
            handUndo[i] = HandIcon("↶", bx, y + 8, () => HandUndoStep(n, true), page, "UNDO (this slider only): one step back. A drag or a run of Q / E is one step.");
            handRedo[i] = HandIcon("↷", bx + 32, y + 8, () => HandUndoStep(n, false), page, "REDO (this slider only): the step UNDO took back, put back.");
            handReset[i] = HandIcon("⟲", bx + 64, y + 8, () => HandSet(n, 0), page, "RESET (this slider only): back to 0 = as it was before any tuning here.");
        }
    }
    SkinButton HandIcon(string symbol, int x, int y, Action click, Control page, string help) {
        var b = Small(symbol, x, y, 30, click, page, help);
        b.Font = new Font("Segoe UI Symbol", 11f, FontStyle.Bold);
        return b;
    }

    // ---- the ONE place that decides what the sliders move (the design's fixed order; step A has two of its cases) ----
    HandTarget HandTargetNow {
        get {
            if (!state.Alive || !link.Puppet) return HandTarget.None;
            if (link.Move != "") return PartMoveOn ? HandTarget.PartKey : HandTarget.MagKey;
            return link.Zone != "" && link.TrackMove == HOLD_PREFIX + link.Zone && link.TrackGun == state.Gun.ToString() ? HandTarget.HoldKey : HandTarget.None;
        }
    }
    static bool HandHas(HandTarget t, int which) { return t == HandTarget.PartKey || t == HandTarget.HoldKey || (t == HandTarget.MagKey && which < 3); }
    // step B (the same day): THE HAND'S HOLD on a part with no move (the magazine zone, a plain front grip): the move
    // "hold-<row>" in tracks.json, its frame 0 (the mod's partmove.cpp adds it to the docked hand). Started by HAND ON.
    const string HOLD_PREFIX = "hold-";
    // the rows the mod keeps a hold key for (partmove.cpp hold_of()); "well" is where a magazine goes in, no part the hand
    // holds, so a hold-well key would be written and never read
    static readonly string[] HOLD_ROWS = { "part", "slide-left", "grip", "mag", "mag-hc" };
    void HoldKeyStart() {
        if (link.Kind != GameKind.Village || state.Gun <= 0 || link.Zone == "" || PartMoveOfRow(link.Zone) != null) return;
        if (Array.IndexOf(HOLD_ROWS, link.Zone) < 0) return;   // the band then says "nothing to move yet"
        link.TrackGun = state.Gun.ToString(); link.TrackMove = HOLD_PREFIX + link.Zone;
        if (!link.EnsureMove(link.TrackGun, link.TrackMove)) { link.UseMagTrack(); Notice("the hold key could not be written into tracks.json"); }
        ReadKeys();
    }
    int HandFrame { get { return HandTargetNow == HandTarget.HoldKey ? 0 : link.Step; } }
    // the app's "right" is the gun's own x going down (RIGHT_IS): the file's number and the slider's differ in sign there
    static double HandSign(int which) { return which == 0 ? RIGHT_IS : 1; }
    // the frame's six numbers in the sliders' units (mm, degrees), from the keys as last read from the file
    double[] HandNow() {
        if (keysNow == null || HandTargetNow == HandTarget.None) return null;
        double[] p = Link.At(keysNow, HandFrame), r = Link.RotAt(keysNow, HandFrame);
        return new[] { p[0] * 1000 * RIGHT_IS, p[1] * 1000, p[2] * 1000, r[0], r[1], r[2] };
    }
    string HandFrameKey { get { return link.TrackGun + "|" + link.TrackMove + "|" + HandFrame; } }

    // one slider set to a value (mm or degrees): by a drag, Q / E, RESET, UNDO
    void HandSet(int which, double value, bool history = true) {
        var t = HandTargetNow;
        var now = HandNow();
        if (now == null || !HandHas(t, which)) return;
        value = Math.Max(-(which < 3 ? HAND_MM : HAND_DEG), Math.Min(which < 3 ? HAND_MM : HAND_DEG, Math.Round(value)));
        if (Math.Abs(value - Math.Round(now[which])) < 0.5) return;
        if (history) HandRemember(which, now[which]);
        double file = which < 3 ? value / 1000.0 * HandSign(which) : value;
        if (link.SetKeyValue(HandFrame, which, file) == null) { Notice("the key could not be written into tracks.json"); return; }
        ReadKeys();
        Changed();
        handShown = null;
        Refresh2();
    }
    void HandStep(int which, double by) { var now = HandNow(); if (now != null) HandSet(which, Math.Round(now[which]) + by); }

    // undo / redo per slider, for the frame it was made on (another frame, move or gun: a fresh history)
    void HandHistFor() {
        if (handHistKey == HandFrameKey) return;
        handHistKey = HandFrameKey;
        for (int i = 0; i < 6; i++) { handUndoList[i].Clear(); handRedoList[i].Clear(); handChangedAt[i] = -1000; }
    }
    void HandRemember(int which, double was) {
        HandHistFor();
        if (ticks - handChangedAt[which] > HAND_BURST_TICKS) {
            handUndoList[which].Add(was);
            if (handUndoList[which].Count > 200) handUndoList[which].RemoveAt(0);
        }
        handRedoList[which].Clear();
        handChangedAt[which] = ticks;
    }
    void HandUndoStep(int which, bool undo) {
        HandHistFor();
        var from = undo ? handUndoList[which] : handRedoList[which];
        var to = undo ? handRedoList[which] : handUndoList[which];
        var now = HandNow();
        if (from.Count == 0 || now == null) return;
        double v = from[from.Count - 1];
        from.RemoveAt(from.Count - 1);
        to.Add(now[which]);
        handChangedAt[which] = -1000;
        HandSet(which, v, false);
    }

    // Q / E on the ticked sliders (MainWindow.NudgeTick): true = something was ticked
    bool HandNudge(int sign) {
        bool any = false;
        for (int i = 0; i < 6; i++)
            if (handTicks[i] != null && handTicks[i].Checked) { any = true; HandStep(i, sign * (Down(Keys.ShiftKey) ? 5.0 : 1.0)); }
        return any;
    }

    void RefreshHand() {
        if (handLine == null) return;
        HandHistFor();
        var t = HandTargetNow;
        var now = HandNow();
        string frame = link.Step == 0 ? "THE FIRST FRAME" : link.Step == Link.STEPS ? "THE LAST FRAME" : "FRAME " + link.Step + (OnKey ? " (a key)" : " (no key yet: a slider makes it one)");
        string line;
        if (now == null || t == HandTarget.None)
            line = "THE SIX SLIDERS: nothing to move yet. Open a Grip zones row and press HAND ON (the hand's place on that part), or press Magazine insert (the magazine's way in).";
        else {
            string nums = "left/right " + now[0].ToString("0") + "   down/up " + now[1].ToString("0") + "   back/front " + now[2].ToString("0") + " mm";
            if (t == HandTarget.HoldKey)
                line = "THE SLIDERS MOVE: THE HAND'S HOLD ON " + Zones.Label(link.Zone).ToUpperInvariant() + "   ·   " + nums + " from its kept hold   ·   tilt " + now[3].ToString("0") + "   turn " + now[4].ToString("0") + "   roll " + now[5].ToString("0") + "°";
            else if (t == HandTarget.PartKey)
                line = "THE SLIDERS MOVE: THE HAND ON THE PART, " + frame + "   ·   " + nums + " from its hold   ·   tilt " + now[3].ToString("0") + "   turn " + now[4].ToString("0") + "   roll " + now[5].ToString("0") + "°   ·   " + keysNow.Count + " keys";
            else
                line = "THE SLIDERS MOVE: THE MAGAZINE ON ITS WAY IN, " + frame + "   ·   " + nums + " from its seat   ·   " + keysNow.Count + " keys" +
                       (finishNow > 0 ? "   ·   finished by the game from frame " + finishNow : "");
        }
        string shown = line + "|" + t;
        for (int i = 0; i < 6; i++) shown += "|" + handUndoList[i].Count + "/" + handRedoList[i].Count;
        if (shown == handShown) return;
        handShown = shown;
        handLine.Text = line;
        handLine.ForeColor = t == HandTarget.None ? Term.Dim : Term.Ink;
        handSyncing = true;
        for (int i = 0; i < 6; i++) {
            bool on = now != null && HandHas(t, i);
            handSliders[i].Enabled = handTicks[i].Enabled = handReset[i].Enabled = on;
            handUndo[i].Enabled = on && handUndoList[i].Count > 0;
            handRedo[i].Enabled = on && handRedoList[i].Count > 0;
            handSliders[i].Value = on ? (int)Math.Round(now[i]) : 0;
            string v = on ? now[i].ToString("0") + (i < 3 ? " mm" : "°") : "";
            if (handValues[i].Text != v) handValues[i].Text = v;
        }
        handSyncing = false;
    }
}
