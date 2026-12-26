// TabPoses.cs -- Enhanced VR Presence, RE8-113 step V2 (2026-12-11): the Hand poses tab. Tefa, 2026-12-11: "can you now
// build the other tabs into the app and i'll be testing them on Sunday". Design: visceral-re8-vr modding-notes 2026-12-09,
// sections 3 and 5 (and his "10 we'll do it all from scratch": the files start empty, every pose is made fresh).
//
// What it is: Hand Poser's sliders for the hand AT A SPOT. The mod (Visceral RE8 b222, handpose.cpp) says where each hand
// is ("magazine", "ready at slide", "trigger pulled", the right hand on the grip) and which pose file it took; it re-reads a
// file in use five times a second. So this tab tunes by writing that file: Hand Poser's own per-gun files, format
// unchanged, <game>\reframework\data\hand_poser\guns\<name>.json = {"joints": {"L_IndexF1": [x, y, z], ...}} (degrees, the
// joint's local Euler angles). Only the picked hand's 15 finger joints are written; whatever else the file holds (the
// other hand's joints, other keys) is kept.
//
// Every gun is posed on its own: "<gun> @ <spot>" (the right hand on the grip: "<gun>"). EVERY GUN, FROM THE GAME and REMOVE
// THIS POSE were taken out 2026-12-13 on Tefa's word (the mod still reads an "any gun @ <spot>" file if one is there). A pose that has no file yet starts from the fingers as the game draws them now
// (b222 writes them into the state file), so the first change never jumps the hand.
//
// The layout is wide, never tall (the family rule): five rows, one per finger, and the finger's three joints across, each
// with X Y Z sliders and a tick box (Q / E on the desktop, the right stick on the VR face).
//
// 2026-12-17 (RE8-150): the spot list is a column at the left (TabSpots.cs). The window could not grow wider (it already fills
// the room beside the game: CW 1480 of 1504), so the sliders were made narrower (122 -> 100 px) to make room for it.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

partial class MainWindow {
    static readonly string[] POSE_FINGERS = { "Index", "Middle", "Ring", "Pinky", "Thumb" };
    static readonly string[] POSE_JOINT_TAILS = { "IndexF1", "IndexF2", "IndexF3", "MiddleF1", "MiddleF2", "MiddleF3", "RingF1", "RingF2",
                                                  "RingF3", "PinkyF1", "PinkyF2", "PinkyF3", "Thumb1", "Thumb2", "Thumb3" };   // the mod's order
    // 2026-12-13 (Tefa's design, "DESIGN 1.png": "it is much easier to understand Rotate, Separate and Curl than think in terms
    // of X, Y and Z"): the joints are KNUCKLE / MIDDLE / TIP across, each with ROTATE (the joint's X: it twists), SEPARATE (Y:
    // it swings sideways) and CURL (Z: it bends) [verified-numerically 2026-11-08, modding-notes slider-directions-measured].
    static readonly string[] POSE_JOINT_WORDS = { "KNUCKLE", "MIDDLE", "TIP" };
    static readonly string[] POSE_AXIS_WORDS = { "ROTATE", "SEPARATE", "CURL" };
    // Shown = stored x this, so a slider to the right means the same on both hands (Tefa 2026-11-08: "right must always be up,
    // outwards, rotate right"): the hands are mirror images, the right hand's X and Z go the other way round (same note).
    static double PoseSign(int hand, int axis) { return hand == 1 && axis != 1 ? -1.0 : 1.0; }
    const int POSE_JOINTS = 15, POSE_DEG = 180;
    const int POSE_HEAD_H = 72, POSE_TITLES_H = 44, POSE_ROW_H = 48, POSE_CELL_W = 377, POSE_AXIS_W = 125, POSE_SLIDER_W = 100;
    const int POSE_PANEL_X = 10 + SPOT_COL_W + 6, POSE_PANEL_W = 1440 - SPOT_COL_W - 6;   // right of the spot list (TabSpots.cs)
    const int POSE_WRITE_TICKS = 3;          // a change is written at most this often (a twentieth of a second)
    const int POSE_UNDO_GAP_TICKS = 20;      // a burst on one slider is one undo step (as the zone rows)
    readonly FancySlider[] poseSliders = new FancySlider[POSE_JOINTS * 3];
    readonly SkinCheckBox[] poseTicks = new SkinCheckBox[POSE_JOINTS * 3];
    SkinPanel posePanel;
    readonly List<SkinLabel> poseJointHeads = new List<SkinLabel>(), poseAxisHeads = new List<SkinLabel>(), poseFingerLabels = new List<SkinLabel>(), poseLineLabels = new List<SkinLabel>();
    SkinButton poseLeft, poseRight, poseUndo, poseRedo, poseMilestone, poseComplete;
    SkinLabel poseInfo;
    int poseHand;                            // 0 left, 1 right
    double[] poseValues;                     // the 45 numbers as STORED (x y z per joint), null = nothing to pose
    string poseTarget = "";                  // the file the sliders write ("" = none: no gun, no spot)
    string poseLoadedFor = "";               // target|hand the values were loaded for
    bool poseDirty, poseSyncing;
    int poseWrittenAt = -1000, poseChangedAt = -1000;
    // UNDO / REDO reach back only over the LAST slider touched (Tefa 2026-12-13: "work on the last slider tuned and don't extend
    // beyond the last touched slider"): touching another slider (or another set of ticked ones) starts the lists afresh.
    string poseUndoOwner = "";
    readonly List<double[]> poseUndoList = new List<double[]>(), poseRedoList = new List<double[]>();

    void BuildPosesTab(SkinPanel page) {
        page.Controls.Clear();
        handSpots = Label("", 10, 6, 1400, 22, Term.Ink, page);
        handSpots.Font = Term.Bold(10f);
        Say(handSpots, "Where each hand is on the gun now. Every gun is posed on its own.");
        poseLeft = Small("LEFT HAND", 10, 34, 120, () => PoseHand(0), page, "Pose the LEFT hand where it is now (open a Grip zones row first: the held hand goes onto that part).");
        poseRight = Small("RIGHT HAND", 134, 34, 120, () => PoseHand(1), page, "Pose the RIGHT hand: on the grip, or with the trigger pulled.");
        poseUndo = IconOn(page, "↶", 270, 34, () => PoseUndoStep(true), "UNDO: the last slider touched, one step back (a drag, a run of Q / E is one step). It never reaches back past that slider.");
        poseRedo = IconOn(page, "↷", 310, 34, () => PoseUndoStep(false), "REDO: the step UNDO took back, put back.");
        // (2026-12-18: the controller buttons moved to the always-on top part, Shell.cs PAD_Y)
        // 2026-12-20 (PoseDiary.cs): Tefa marks what is good, so Claude learns from it
        poseMilestone = Small("SAVE MILESTONE", 366, 34, 150, PoseSaveMilestone, page, "SAVE MILESTONE: keep this pose as it is now as a GOOD one (milestones folder, with the gun's moves and zones beside it). Claude reads these to learn what you like.");
        poseComplete = Small("SAVE COMPLETE", 520, 34, 150, PoseSaveComplete, page, "SAVE COMPLETE: keep EVERY pose of the gun in hand, with its moves, zones, shapes and holds, as a FINISHED gun (complete folder). Claude starts the next gun of the same kind from these.");
        BuildFollowButton(page, 1070, 34);

        posePanel = new SkinPanel { Location = new Point(POSE_PANEL_X, POSE_HEAD_H), Size = new Size(POSE_PANEL_W, POSE_TITLES_H + 5 * POSE_ROW_H + 30), Tint = Term.BoxTint };
        page.Controls.Add(posePanel);
        BuildSpotColumn(page, POSE_HEAD_H, posePanel.Height);
        for (int k = 0; k < 3; k++) {
            int x0 = 80 + k * POSE_CELL_W;
            var jt = Label(POSE_JOINT_WORDS[k], x0, 4, 3 * POSE_AXIS_W - 10, 18, Term.Ink, posePanel);
            jt.Font = Term.Bold(10f); jt.TextAlign = ContentAlignment.MiddleCenter;
            poseJointHeads.Add(jt);
            for (int a = 0; a < 3; a++) {
                var at = Label(POSE_AXIS_WORDS[a], x0 + a * POSE_AXIS_W + 22, 24, POSE_SLIDER_W, 16, Term.Dim, posePanel);
                at.Font = Term.F(9f); at.TextAlign = ContentAlignment.MiddleCenter;
                poseAxisHeads.Add(at);
            }
        }
        for (int f = 0; f < 5; f++) {
            int y0 = POSE_TITLES_H + f * POSE_ROW_H;
            var fl = Label(POSE_FINGERS[f].ToUpperInvariant(), 8, y0 + 14, 70, 20, Term.Ink, posePanel);
            fl.Font = Term.Bold(10f);
            poseFingerLabels.Add(fl);
            for (int k = 0; k < 3; k++) {   // RE8-191: the joint's name on its own line when the window is narrow (hidden as built)
                var ll = Label(POSE_FINGERS[f] + " " + POSE_JOINT_WORDS[k].ToLowerInvariant(), 8, y0, 200, 16, Term.Dim, posePanel);
                ll.Font = Term.F(8.5f); ll.Visible = false;
                poseLineLabels.Add(ll);
            }
            for (int k = 0; k < 3; k++) {
                int joint = f * 3 + k, x0 = 80 + k * POSE_CELL_W;
                for (int a = 0; a < 3; a++) {
                    int idx = joint * 3 + a, x = x0 + a * POSE_AXIS_W;
                    var t = new SkinCheckBox { Location = new Point(x, y0 + 12), Size = new Size(20, 20), BackColor = Color.Transparent, Tag = "pose:" + idx };
                    posePanel.Controls.Add(t);
                    poseTicks[idx] = t;
                    Say(t, "TICK: Q turns this one a degree one way, E the other (Shift: 5; held: over and over). Tick several to move them together (a whole finger's curl: tick its three CURL boxes). In the headset: the right stick.");
                    var s = new FancySlider { Location = new Point(x + 22, y0 + 4), Size = new Size(POSE_SLIDER_W, 44), Minimum = -POSE_DEG, Maximum = POSE_DEG, SmallChange = 1, LargeChange = 5, Signed = true };
                    s.LeftText = "0";
                    s.ValueChanged += (o, e) => { if (!poseSyncing) PoseSet(idx, poseSliders[idx].Value); };
                    posePanel.Controls.Add(s);
                    poseSliders[idx] = s;
                    Say(s, POSE_FINGERS[f] + ", " + POSE_JOINT_WORDS[k].ToLowerInvariant() + ": " + POSE_AXIS_WORDS[a].ToLowerInvariant() + ", in degrees (-180 to 180). The mouse wheel or the arrow keys on it: 1 degree.");
                }
            }
        }
        poseInfo = Label("", 8, POSE_TITLES_H + 5 * POSE_ROW_H + 4, POSE_PANEL_W - 20, 20, Term.Dim, posePanel);
        poseInfo.Font = Term.F(9.5f);
        Say(poseInfo, "Why the sliders are off, when they are.");
        SetPageHeight(TAB_POSES, POSE_HEAD_H + posePanel.Height + 8);
        PoseButtons();
        ownWrap[posePanel] = PoseGridNarrow;   // RE8-191 (Reflow.cs)
    }

    // 2026-12-20 (RE8-191): the finger table narrow: one line per joint (its name above it), ROTATE / SEPARATE / CURL across
    // under their titles, a finger's three joints together. -1 = as built (the places come back through Reflow's design).
    const int POSE_NARROW_LINE_H = 58, POSE_NARROW_FINGER_GAP = 10;
    int PoseGridNarrow(int width) {
        bool narrow = width >= 0 && width < POSE_PANEL_W;
        foreach (var l in poseLineLabels) l.Visible = narrow;
        foreach (var l in poseFingerLabels) l.Visible = !narrow;
        for (int i = 0; i < poseJointHeads.Count; i++) poseJointHeads[i].Visible = !narrow;
        for (int i = 0; i < poseAxisHeads.Count; i++) poseAxisHeads[i].Visible = !narrow || i < 3;
        if (!narrow) return 0;
        foreach (Control c in posePanel.Controls) Keep(c);
        int step = Math.Min(POSE_AXIS_W, Math.Max(60, (width - 16) / 3)), sw = step - 26, x0 = 8;
        for (int a = 0; a < 3; a++) poseAxisHeads[a].Bounds = new Rectangle(x0 + a * step + 22, 4, sw, 16);
        int y = 24;
        for (int f = 0; f < 5; f++) {
            for (int k = 0; k < 3; k++) {
                poseLineLabels[f * 3 + k].Bounds = new Rectangle(x0, y, Math.Max(60, width - 16), 16);
                for (int a = 0; a < 3; a++) {
                    int idx = (f * 3 + k) * 3 + a, x = x0 + a * step;
                    poseTicks[idx].Bounds = new Rectangle(x, y + 26, 20, 20);
                    poseSliders[idx].Bounds = new Rectangle(x + 22, y + 16, sw, 44);
                }
                y += POSE_NARROW_LINE_H;
            }
            y += POSE_NARROW_FINGER_GAP;
        }
        poseInfo.Bounds = new Rectangle(x0, y, Math.Max(60, width - 16), 20);
        return Math.Max(0, y + 26 - design[posePanel].B.Height);
    }

    SkinButton IconOn(Control parent, string symbol, int x, int y, Action click, string help) {
        var btn = Small(symbol, x, y, 36, click, parent, help);
        btn.Font = new Font("Segoe UI Symbol", 12f, FontStyle.Bold);
        return btn;
    }

    string PoseGunsDir { get { return link.DataDir == null ? null : Path.Combine(Path.GetDirectoryName(link.DataDir), "hand_poser", "guns"); } }
    static string PoseSafe(string s) { foreach (char c in "<>:\"/\\|?*") s = s.Replace(c, '_'); return s; }
    string PosePath(string name) { return PoseGunsDir == null || name == "" ? null : Path.Combine(PoseGunsDir, PoseSafe(name) + ".json"); }
    string PoseJointName(int joint) { return (poseHand == 0 ? "L_" : "R_") + POSE_JOINT_TAILS[joint]; }

    // the file the sliders write: by the hand picked and where the mod says it is; always THIS gun (Tefa 2026-12-13: "every gun
    // button needs to be removed, they are all so different that every gun just needs to be fine tuned individually")
    string PoseTargetNow() {
        if (!state.Alive) return "";
        // 2026-12-17 (RE8-150): a spot SHOWN from the list is the one tuned, wherever the hand is; with no gun out, each hand's
        // "empty hand" ("no gun @ empty hand")
        if (link.ShowHand == HandLetter && link.ShowSpot != "") return SpotList.PoseName(state.GunName, SpotGunOut, poseHand, link.ShowSpot);
        if (!SpotGunOut) return SpotList.PoseName("", false, poseHand, poseHand == 0 ? state.LSpot : state.RSpot);
        string spot = poseHand == 0 ? state.LSpot : state.RSpot;
        if (poseHand == 0 && spot == "") return "";                          // the left hand is at no spot of the gun
        if (spot == "") return state.GunName;                                // the right hand on the grip: the gun's own pose
        // 2026-12-14 (RE8-140): on a move the pose is the KEY's the slider stands on: frame 0 = the spot's own file, a key
        // at frame N = "<gun> @ <spot> @ N"; between keys the mod blends, and there is nothing to write
        if (poseHand == 0 && PoseKeyed) return OnKey ? PoseKeyName(link.Step) : "";
        return state.GunName + " @ " + spot;
    }

    string GunIdNow { get { return state.Gun == 0 ? "" : "ri" + state.Gun + "_Inventory"; } }
    void PoseSaveMilestone() {
        if (poseTarget == "" || poseValues == null) { Notice("nothing to keep: the hand is at no spot with a pose"); return; }
        PoseFlush(true);
        if (!File.Exists(PosePath(poseTarget))) PoseWrite(poseTarget, poseValues);   // a pose never touched has no file yet
        string kept = PoseDiary.Milestone(link.DataDir, PosePath(poseTarget), state.GunName, state.Gun.ToString(), GunIdNow, poseHand == 0 ? "left" : "right", poseHand == 0 ? state.LSpot : state.RSpot);
        Notice(kept == null ? "the milestone could not be kept" : "MILESTONE kept: " + Path.GetFileName(kept));
    }
    void PoseSaveComplete() {
        if (!state.Alive || state.Gun == 0) { Notice("no gun in hand: take the gun out first"); return; }
        PoseFlush(true);
        string kept = PoseDiary.Complete(link.DataDir, state.GunName, state.Gun.ToString(), GunIdNow);
        Notice(kept == null ? "the complete gun could not be kept" : "COMPLETE kept: " + Path.GetFileName(kept));
    }

    void PoseHand(int hand) { poseHand = hand; poseLoadedFor = ""; PoseButtons(); RefreshPoses(); }
    void PoseButtons() {
        if (poseLeft == null) return;
        poseLeft.BackColor = poseHand == 0 ? Term.Lit : Term.ButtonBack;
        poseRight.BackColor = poseHand == 1 ? Term.Lit : Term.ButtonBack;
    }

    // the numbers for a target: its own file, else the file the hand uses now, else the fingers as drawn
    double[] PoseLoad(string target, out string from) {
        from = "";
        var v = PoseRead(target);
        if (v != null) { from = "its own file"; return v; }
        string inUse = poseHand == 0 ? state.LPose : state.RPose;
        // (a key of a move with no file yet starts from the fingers as drawn there, the blend: never from another key's file)
        if (!(poseHand == 0 && PoseKeyed && !Showing) && inUse != "" && inUse != target) { v = PoseRead(inUse); if (v != null) { from = "'" + inUse + "' (the pose the hand takes now)"; return v; } }
        var live = poseHand == 0 ? state.LJoints : state.RJoints;
        if (live != null) { from = "the fingers as the game draws them"; return (double[])live.Clone(); }
        return null;
    }
    double[] PoseRead(string name) {
        string path = PosePath(name);
        if (path == null || !File.Exists(path)) return null;
        try {
            var d = Json.Obj(Json.Parse(File.ReadAllText(path)));
            var joints = d == null ? null : Json.Obj(d.ContainsKey("joints") ? d["joints"] : null);
            if (joints == null) return null;
            var live = poseHand == 0 ? state.LJoints : state.RJoints;
            var v = live != null ? (double[])live.Clone() : new double[POSE_JOINTS * 3];
            int found = 0;
            for (int j = 0; j < POSE_JOINTS; j++) {
                object a;
                if (!joints.TryGetValue(PoseJointName(j), out a)) continue;
                var arr = Json.Arr(a);
                if (arr == null || arr.Count < 3) continue;
                for (int k = 0; k < 3; k++) v[j * 3 + k] = Json.Num(arr[k], 0);
                found++;
            }
            return found > 0 ? v : null;
        } catch (Exception) { return null; }
    }
    bool PoseWrite(string name, double[] v) {
        string path = PosePath(name);
        if (path == null || v == null) return false;
        try {
            Directory.CreateDirectory(PoseGunsDir);
            Dictionary<string, object> d = null;
            if (File.Exists(path)) d = Json.Obj(Json.Parse(File.ReadAllText(path)));
            if (d == null) d = new Dictionary<string, object>();
            var joints = Json.Obj(d.ContainsKey("joints") ? d["joints"] : null) ?? new Dictionary<string, object>();
            for (int j = 0; j < POSE_JOINTS; j++)
                joints[PoseJointName(j)] = new List<object> { Math.Round(v[j * 3], 2), Math.Round(v[j * 3 + 1], 2), Math.Round(v[j * 3 + 2], 2) };
            d["joints"] = joints;
            string tmp = path + ".evp-new";
            File.WriteAllText(tmp, Json.Write(d));
            if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
            return true;
        } catch (Exception) { return false; }
    }

    void PoseRemember(string owner) {
        if (poseValues == null) return;
        if (owner != poseUndoOwner) { poseUndoOwner = owner; poseUndoList.Clear(); poseRedoList.Clear(); poseChangedAt = -1000; }
        if (ticks - poseChangedAt > POSE_UNDO_GAP_TICKS) {
            poseUndoList.Add((double[])poseValues.Clone());
            if (poseUndoList.Count > 200) poseUndoList.RemoveAt(0);
            poseRedoList.Clear();
        }
        poseChangedAt = ticks;
    }
    string PoseTickedOwner() {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < poseTicks.Length; i++) if (poseTicks[i] != null && poseTicks[i].Checked) sb.Append(i).Append(',');
        return sb.ToString();
    }
    bool poseHadFile;   // the pose on the sliders was loaded from its own file (not a blend or the drawn fingers)
    void PoseChanged() { poseDirty = true; PoseFlush(false); }
    void PoseFlush(bool now) {
        if (!poseDirty || poseTarget == "" || poseValues == null) return;
        if (!now && ticks - poseWrittenAt < POSE_WRITE_TICKS) return;
        if (!PoseWrite(poseTarget, poseValues)) { Notice("the pose file could not be written (held by another program?)"); return; }
        poseDirty = false;
        poseWrittenAt = ticks;
    }
    // a slider moved by hand: deg is as SHOWN
    void PoseSet(int idx, int deg) {
        if (poseValues == null || poseTarget == "") return;
        double v = deg * PoseSign(poseHand, idx % 3);
        if (Math.Abs(poseValues[idx] - v) < 0.01) return;
        PoseRemember(idx + ",");
        poseValues[idx] = v;
        PoseChanged();
        PoseShowValue(idx);
    }
    // the right stick on the VR face, Q / E on the desktop: degrees on one slider, as SHOWN
    void PoseStep(int idx, double deg) {
        if (poseValues == null || poseTarget == "") return;
        PoseRemember(PoseTickedOwner());
        double v = poseValues[idx] + deg * PoseSign(poseHand, idx % 3);
        while (v > 180) v -= 360;
        while (v < -180) v += 360;
        poseValues[idx] = v;
        PoseChanged();
        PoseShowValues();
    }
    void PoseUndoStep(bool undo) {
        var from = undo ? poseUndoList : poseRedoList;
        var to = undo ? poseRedoList : poseUndoList;
        if (from.Count == 0 || poseValues == null || poseTarget == "") return;
        to.Add((double[])poseValues.Clone());
        poseValues = from[from.Count - 1];
        from.RemoveAt(from.Count - 1);
        poseChangedAt = -1000;
        // 2026-12-17 (the EVP check-up): a pose with no file of its own (a key frame's blend) that is undone all the way back
        // used to be written as a file holding the blend, which pins that frame: later keys either side stop blending
        // through it. Undone to where it was loaded from, the file is put away in "removed" (kept), as REMOVE KEY does.
        if (undo && poseUndoList.Count == 0 && !poseHadFile) {
            string path = PosePath(poseTarget);
            if (path != null && File.Exists(path)) {
                try {
                    string dir = Path.Combine(PoseGunsDir, "removed");
                    Directory.CreateDirectory(dir);
                    File.Move(path, Path.Combine(dir, Path.GetFileNameWithoutExtension(path) + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ".json"));
                } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            poseDirty = false;
            PoseShowValues();
            return;
        }
        PoseChanged();
        PoseFlush(true);
        PoseShowValues();
    }

    int PoseShown(int i) { return (int)Math.Round(Math.Max(-POSE_DEG, Math.Min(POSE_DEG, poseValues[i] * PoseSign(poseHand, i % 3)))); }
    void PoseShowValue(int i) {   // the number on a slider being dragged
        string t = PoseShown(i).ToString();
        if (poseSliders[i].LeftText != t) { poseSliders[i].LeftText = t; poseSliders[i].Invalidate(); }
    }
    void PoseShowValues() {
        if (poseValues == null) return;
        bool dragging = false;
        foreach (var s in poseSliders) if (s != null && s.Capture) dragging = true;
        if (dragging) return;
        poseSyncing = true;
        for (int i = 0; i < poseSliders.Length; i++) {
            int v = PoseShown(i);
            if (poseSliders[i].Value != v) poseSliders[i].Value = v;
            PoseShowValue(i);
        }
        poseSyncing = false;
    }

    // five times a second (Refresh2): the spots line, the target, the values when the target changed
    void RefreshPoses() {
        if (handSpots == null) return;
        string hs = !state.Alive ? "" : "LEFT HAND AT: " + (state.LSpot == "" ? "NO SPOT" : state.LSpot.ToUpperInvariant()) +
                    "          RIGHT HAND AT: " + (state.RSpot == "" ? "THE GRIP" : state.RSpot.ToUpperInvariant()) +
                    (Showing ? "          SHOWING ON THE " + (link.ShowHand == "l" ? "LEFT" : "RIGHT") + " HAND: " + SpotList.Short(link.ShowSpot).ToUpperInvariant() : "");
        if (handSpots.Text != hs) handSpots.Text = hs;
        if (poseLeft == null) return;
        RefreshSpots();
        PoseFlush(false);
        string target = PoseTargetNow();
        string key = target + "|" + poseHand;
        if (key != poseLoadedFor) {
            PoseFlush(true);                                   // what was tuned for the old spot is written there first
            poseLoadedFor = key;
            poseTarget = target;
            poseUndoList.Clear(); poseRedoList.Clear(); poseUndoOwner = "";
            string from = "";
            poseValues = target == "" ? null : PoseLoad(target, out from);
            poseHadFile = from == "its own file";
            // 2026-12-13 (Tefa: the file line, "takes ...", "started from ..." are "of no use to me"): only why the sliders are off
            poseInfo.Text = target == "" && poseHand == 0 && PoseKeyed ? "The slider is between two keys: the fingers blend from one key's pose to the next here. KEY HERE (under the slider) makes this frame a key to pose."
                          : target == "" ? (poseHand == 0 ? "The left hand is at no spot of the gun: click a spot on the left, open a Grip zones row, or take a magazine." : "No gun in hand.")
                          : poseValues == null ? "The fingers could not be read yet (in play, with the mod running)." : "";
            PoseShowValues();
        }
        bool on = poseTarget != "" && poseValues != null;
        foreach (var s in poseSliders) if (s != null && s.Enabled != on) s.Enabled = on;
        poseUndo.Enabled = poseUndoList.Count > 0; poseRedo.Enabled = poseRedoList.Count > 0;
        poseMilestone.Enabled = on; poseComplete.Enabled = state.Alive && state.Gun != 0;
    }

    // ---- the robot's controller buttons (2026-12-13, Tefa: "buttons for LG HELD, LT HELD in hand poses, so i can move the hand
    // with mouse and when in activation zone, press LG to simulate holding left grip on the controller. same with B pressed, LT
    // PRESSED, RT PRESSED, RT HELD, RG HELD") [RE8-141]. HELD = stays pressed until clicked again (lit); PRESS = one short press.
    // They write puppet.py's command file, so they work while the robot's hands run (the EVP test start).
    static readonly string[] PAD_HELD = { "lg", "lt", "rg", "rt" };
    static readonly string[] PAD_PRESS = { "b", "lt", "rt" };
    const int PAD_PRESS_TICKS = 15;          // a press lasts a quarter of a second
    // 2026-12-26 (EVP-T-044, F-690): Village's mod reads B let go before 0.25 s as a TAP (the magazine drops) and longer as a HOLD
    // (the weapon cards open, since b308): the quarter-second B PRESS was a hold. B is pressed for a tenth of a second.
    const int PAD_TAP_TICKS = 7;
    readonly SkinButton[] padHeldButtons = new SkinButton[4];
    readonly bool[] padHeld = new bool[4];
    readonly Dictionary<string, int> padReleaseAt = new Dictionary<string, int>();
    readonly List<Control> padRow = new List<Control>();   // hidden in the VR face with the fly strip (your own controller there)
    int BuildPadButtons(Control page, int x, int y) {   // returns where the row ends
        for (int i = 0; i < PAD_HELD.Length; i++) {
            int n = i;
            padHeldButtons[i] = Small(PAD_HELD[i].ToUpperInvariant() + " HELD", x, y, 92, () => PadHold(n), page,
                PAD_HELD[i].ToUpperInvariant() + " HELD: the robot holds its " + PadName(PAD_HELD[i]) + " down until you click again (lit while held).");
            padRow.Add(padHeldButtons[i]);
            x += 96;
        }
        x += GROUP_GAP - 4; padRow.Add(Divider(page, x - GROUP_GAP / 2 - 1, y));   // RE8-189: HELD apart from PRESS
        foreach (var key in PAD_PRESS) {
            string k = key;
            padRow.Add(Small(k.ToUpperInvariant() + " PRESS", x, y, 92, () => PadPress(k), page, k.ToUpperInvariant() + " PRESS: the robot presses its " + PadName(k) + (k == "b" ? " once, a short tap (a tenth of a second: the game takes a longer B as a hold)." : " once (a quarter of a second).")));
            x += 96;
        }
        return x - 4;
    }
    static string PadName(string k) {
        switch (k) { case "lg": return "left grip"; case "rg": return "right grip"; case "lt": return "left trigger"; case "rt": return "right trigger"; case "b": return "B button"; default: return k; }
    }
    bool PadHeldNow(string key) { int i = Array.IndexOf(PAD_HELD, key); return i >= 0 && padHeld[i]; }
    void PadHold(int i) {
        if (!RobotStick.There) { Notice("the robot's hands are not running (start with the Village EVP test icon)"); return; }
        RobotBack();
        padHeld[i] = !padHeld[i];
        RobotStick.Button(PAD_HELD[i], padHeld[i] ? 1 : 0);
        RobotPadRefresh();
    }
    void PadPress(string key) {
        if (!RobotStick.There) { Notice("the robot's hands are not running (start with the Village EVP test icon)"); return; }
        RobotBack();
        RobotStick.Button(key, 1);
        padReleaseAt[key] = ticks + (key == "b" ? PAD_TAP_TICKS : PAD_PRESS_TICKS);
    }
    void RobotPadTick() {
        if (padReleaseAt.Count == 0) return;
        foreach (var key in new List<string>(padReleaseAt.Keys))
            if (ticks >= padReleaseAt[key]) { padReleaseAt.Remove(key); RobotStick.Button(key, PadHeldNow(key) ? 1 : 0); }
    }
    void RobotPadRefresh() { for (int i = 0; i < padHeldButtons.Length; i++) Lit(padHeldButtons[i], padHeld[i]); }
}
