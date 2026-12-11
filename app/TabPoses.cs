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
// SAVE TO: THIS GUN = "<gun> @ <spot>" (the right hand on the grip: "<gun>"); EVERY GUN = "any gun @ <spot>" (a gun with no
// pose of its own at that spot takes it). A pose that has no file yet starts from the fingers as the game draws them now
// (b222 writes them into the state file), so the first change never jumps the hand.
//
// The layout is wide, never tall (the family rule): five rows, one per finger, and the finger's three joints across, each
// with X Y Z sliders and a tick box (Q / E on the desktop, the right stick on the VR face).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

partial class MainWindow {
    static readonly string[] POSE_FINGERS = { "Index", "Middle", "Ring", "Pinky", "Thumb" };
    static readonly string[] POSE_JOINT_TAILS = { "IndexF1", "IndexF2", "IndexF3", "MiddleF1", "MiddleF2", "MiddleF3", "RingF1", "RingF2",
                                                  "RingF3", "PinkyF1", "PinkyF2", "PinkyF3", "Thumb1", "Thumb2", "Thumb3" };   // the mod's order
    const int POSE_JOINTS = 15, POSE_DEG = 180;
    const int POSE_HEAD_H = 72, POSE_ROW_H = 64, POSE_CELL_W = 452, POSE_AXIS_W = 150, POSE_SLIDER_W = 122;
    const int POSE_WRITE_TICKS = 3;          // a change is written at most this often (a twentieth of a second)
    const int POSE_UNDO_GAP_TICKS = 20;      // a burst on one slider is one undo step (as the zone rows)
    readonly FancySlider[] poseSliders = new FancySlider[POSE_JOINTS * 3];
    readonly SkinCheckBox[] poseTicks = new SkinCheckBox[POSE_JOINTS * 3];
    SkinPanel posePanel;
    SkinButton poseLeft, poseRight, poseThisGun, poseEveryGun, poseUndo, poseRedo, poseReset, poseLive;
    SkinLabel poseWhere, poseInfo;
    int poseHand;                            // 0 left, 1 right
    bool poseEvery;                          // SAVE TO: every gun
    double[] poseValues;                     // the 45 numbers shown (x y z per joint), null = nothing to pose
    string poseTarget = "";                  // the file the sliders write ("" = none: no gun, no spot)
    string poseLoadedFor = "";               // target|hand the values were loaded for
    bool poseDirty, poseSyncing;
    int poseWrittenAt = -1000, poseChangedAt = -1000;
    readonly List<double[]> poseUndoList = new List<double[]>(), poseRedoList = new List<double[]>();

    void BuildPosesTab(SkinPanel page) {
        page.Controls.Clear();
        handSpots = Label("", 10, 6, 1400, 22, Term.Ink, page);
        handSpots.Font = Term.F(10f);
        Say(handSpots, "Where each hand is on the gun now, and the pose file it took. A hand at a spot with no pose kept is the game's (or the resting fingers').");
        poseLeft = Small("LEFT HAND", 10, 34, 110, () => PoseHand(0), page, "Pose the LEFT hand where it is now (open a Grip zones row first: the held hand goes onto that part).");
        poseRight = Small("RIGHT HAND", 124, 34, 110, () => PoseHand(1), page, "Pose the RIGHT hand: on the grip (the gun's own pose), or with the trigger pulled.");
        poseThisGun = Small("SAVE TO: THIS GUN", 250, 34, 170, () => PoseEvery(false), page, "Changes go to this gun's pose for the spot (\"<gun> @ <spot>\").");
        poseEveryGun = Small("EVERY GUN", 424, 34, 110, () => PoseEvery(true), page, "Changes go to the pose for every gun at this spot (\"any gun @ <spot>\"): a gun with none of its own takes it.");
        poseUndo = IconOn(page, "↶", 548, 34, () => PoseUndoStep(true), "UNDO: the pose one step back (a drag, a run of Q / E is one step).");
        poseRedo = IconOn(page, "↷", 588, 34, () => PoseUndoStep(false), "REDO: the step UNDO took back, put back.");
        poseLive = Small("FROM THE GAME", 634, 34, 140, PoseFromGame, page, "FROM THE GAME: the sliders to the fingers as the game draws them right now (written to the file, UNDO takes it back).");
        poseReset = Small("REMOVE THIS POSE", 778, 34, 160, PoseRemove, page, "REMOVE THIS POSE: the file for this spot is taken away (kept in the folder's removed list); the hand goes back to the next pose along (every gun's, or none: the game's own fingers).");
        poseWhere = Label("", 950, 39, 480, 20, Term.Dim, page);
        poseWhere.Font = Term.F(9.5f);
        Say(poseWhere, "The file the sliders write to.");

        posePanel = new SkinPanel { Location = new Point(10, POSE_HEAD_H), Size = new Size(1440, 5 * POSE_ROW_H + 30), Tint = Term.BoxTint };
        page.Controls.Add(posePanel);
        for (int f = 0; f < 5; f++) {
            var fl = Label(POSE_FINGERS[f].ToUpperInvariant(), 8, 6 + f * POSE_ROW_H + 14, 70, 20, Term.Ink, posePanel);
            fl.Font = Term.Bold(10f);
            for (int k = 0; k < 3; k++) {
                int joint = f * 3 + k, x0 = 80 + k * POSE_CELL_W, y0 = 6 + f * POSE_ROW_H;
                var jl = Label((f < 4 ? "joint " : "joint ") + (k + 1) + (k == 0 ? " (knuckle)" : k == 2 ? " (tip)" : ""), x0, y0, 200, 16, Term.Dim, posePanel);
                jl.Font = Term.F(8.5f);
                for (int a = 0; a < 3; a++) {
                    int idx = joint * 3 + a, x = x0 + a * POSE_AXIS_W;
                    var t = new SkinCheckBox { Location = new Point(x, y0 + 24), Size = new Size(20, 20), BackColor = Color.Transparent, Tag = "pose:" + idx };
                    posePanel.Controls.Add(t);
                    poseTicks[idx] = t;
                    Say(t, "TICK: Q turns this one a degree one way, E the other (Shift: 5; held: over and over). Tick several to move them together (a whole finger's bend: tick its three Z boxes). In the headset: the right stick.");
                    var s = new FancySlider { Location = new Point(x + 22, y0 + 16), Size = new Size(POSE_SLIDER_W, 44), Minimum = -POSE_DEG, Maximum = POSE_DEG, SmallChange = 1, LargeChange = 5, Signed = true };
                    s.LeftText = "XYZ".Substring(a, 1);
                    s.ValueChanged += (o, e) => { if (!poseSyncing) PoseSet(idx, poseSliders[idx].Value); };
                    posePanel.Controls.Add(s);
                    poseSliders[idx] = s;
                    Say(s, POSE_FINGERS[f] + " joint " + (k + 1) + ", turn about its own " + "XYZ".Substring(a, 1) + " axis, in degrees (-180 to 180). The mouse wheel or the arrow keys on it: 1 degree.");
                }
            }
        }
        poseInfo = Label("", 8, 6 + 5 * POSE_ROW_H + 4, 1420, 20, Term.Dim, posePanel);
        poseInfo.Font = Term.F(9.5f);
        Say(poseInfo, "What the sliders are doing.");
        SetPageHeight(TAB_POSES, POSE_HEAD_H + posePanel.Height + 8);
        PoseButtons();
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

    // the file the sliders write: by the hand picked, where the mod says it is, and SAVE TO
    string PoseTargetNow() {
        if (!state.Alive || state.Gun == 0 || state.GunName == "") return "";
        string spot = poseHand == 0 ? state.LSpot : state.RSpot;
        if (poseHand == 0 && spot == "") return "";                          // the left hand is at no spot of the gun
        if (spot == "") return poseEvery ? "" : state.GunName;               // the right hand on the grip: the gun's own pose
        return (poseEvery ? "any gun" : state.GunName) + " @ " + spot;
    }

    void PoseHand(int hand) { poseHand = hand; poseLoadedFor = ""; PoseButtons(); RefreshPoses(); }
    void PoseEvery(bool every) { poseEvery = every; poseLoadedFor = ""; PoseButtons(); RefreshPoses(); }
    void PoseButtons() {
        if (poseLeft == null) return;
        poseLeft.BackColor = poseHand == 0 ? Term.Lit : Term.ButtonBack;
        poseRight.BackColor = poseHand == 1 ? Term.Lit : Term.ButtonBack;
        poseThisGun.BackColor = !poseEvery ? Term.Lit : Term.ButtonBack;
        poseEveryGun.BackColor = poseEvery ? Term.Lit : Term.ButtonBack;
    }

    // the numbers for a target: its own file, else the file the hand uses now, else the fingers as drawn
    double[] PoseLoad(string target, out string from) {
        from = "";
        var v = PoseRead(target);
        if (v != null) { from = "its own file"; return v; }
        string inUse = poseHand == 0 ? state.LPose : state.RPose;
        if (inUse != "" && inUse != target) { v = PoseRead(inUse); if (v != null) { from = "'" + inUse + "' (the pose the hand takes now)"; return v; } }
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

    void PoseRemember() {
        if (poseValues == null) return;
        if (ticks - poseChangedAt > POSE_UNDO_GAP_TICKS) {
            poseUndoList.Add((double[])poseValues.Clone());
            if (poseUndoList.Count > 200) poseUndoList.RemoveAt(0);
            poseRedoList.Clear();
        }
        poseChangedAt = ticks;
    }
    void PoseChanged() { poseDirty = true; PoseFlush(false); }
    void PoseFlush(bool now) {
        if (!poseDirty || poseTarget == "" || poseValues == null) return;
        if (!now && ticks - poseWrittenAt < POSE_WRITE_TICKS) return;
        if (!PoseWrite(poseTarget, poseValues)) { Notice("the pose file could not be written (held by another program?)"); return; }
        poseDirty = false;
        poseWrittenAt = ticks;
    }
    void PoseSet(int idx, int deg) {
        if (poseValues == null || poseTarget == "") return;
        if (Math.Abs(poseValues[idx] - deg) < 0.01) return;
        PoseRemember();
        poseValues[idx] = deg;
        PoseChanged();
    }
    // the right stick on the VR face, Q / E on the desktop: degrees on one slider
    void PoseStep(int idx, double deg) {
        if (poseValues == null || poseTarget == "") return;
        PoseRemember();
        double v = poseValues[idx] + deg;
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
        PoseChanged();
        PoseFlush(true);
        PoseShowValues();
    }
    void PoseFromGame() {
        var live = poseHand == 0 ? state.LJoints : state.RJoints;
        if (live == null || poseTarget == "") { Notice("FROM THE GAME: the hand must be at a spot with the game in play"); return; }
        poseChangedAt = -1000;
        PoseRemember();
        poseValues = (double[])live.Clone();
        PoseChanged();
        PoseFlush(true);
        PoseShowValues();
    }
    void PoseRemove() {
        string path = PosePath(poseTarget);
        if (path == null || !File.Exists(path)) { Notice("no file kept for '" + poseTarget + "'"); return; }
        try {
            string keep = Path.Combine(PoseGunsDir, "removed");
            Directory.CreateDirectory(keep);
            File.Move(path, Path.Combine(keep, Path.GetFileNameWithoutExtension(path) + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ".json"));
            Notice("'" + poseTarget + "' removed (kept in hand_poser\\guns\\removed)");
        } catch (Exception) { Notice("the pose file could not be moved"); }
        poseLoadedFor = "";
        RefreshPoses();
    }

    void PoseShowValues() {
        if (poseValues == null) return;
        bool dragging = false;
        foreach (var s in poseSliders) if (s != null && s.Capture) dragging = true;
        if (dragging) return;
        poseSyncing = true;
        for (int i = 0; i < poseSliders.Length; i++) {
            int v = (int)Math.Round(Math.Max(-POSE_DEG, Math.Min(POSE_DEG, poseValues[i])));
            if (poseSliders[i].Value != v) poseSliders[i].Value = v;
            string t = "XYZ".Substring(i % 3, 1) + " " + v;
            if (poseSliders[i].LeftText != t) { poseSliders[i].LeftText = t; poseSliders[i].Invalidate(); }
        }
        poseSyncing = false;
    }

    // five times a second (Refresh2): the spots line, the target, the values when the target changed
    void RefreshPoses() {
        if (handSpots == null) return;
        string hs = !state.Alive ? "" : "left hand: " + (state.LSpot == "" ? "at no spot" : "at '" + state.LSpot + "'") + (state.LPose == "" ? ", no pose kept" : ", takes '" + state.LPose + "'") +
                    "     right hand: " + (state.RSpot == "" ? "on the grip" : "'" + state.RSpot + "'") + (state.RPose == "" ? ", no pose kept" : ", takes '" + state.RPose + "'");
        if (handSpots.Text != hs) handSpots.Text = hs;
        if (poseLeft == null) return;
        PoseFlush(false);
        string target = PoseTargetNow();
        string key = target + "|" + poseHand;
        if (key != poseLoadedFor) {
            PoseFlush(true);                                   // what was tuned for the old spot is written there first
            poseLoadedFor = key;
            poseTarget = target;
            poseUndoList.Clear(); poseRedoList.Clear();
            string from = "";
            poseValues = target == "" ? null : PoseLoad(target, out from);
            poseInfo.Text = target == "" ? (poseHand == 0 ? "The left hand is at no spot of the gun: open a Grip zones row (or take a magazine) and come back." :
                                                           "The right hand on the grip has one pose per gun: choose SAVE TO: THIS GUN.")
                          : poseValues == null ? "The fingers could not be read yet (in play, with Visceral RE8 b222 or The Darkness port b084, or newer)." :
                            "Posing '" + target + "', started from " + from + ".   The game shows each change within a fifth of a second.";
            PoseShowValues();
        }
        bool on = poseTarget != "" && poseValues != null;
        foreach (var s in poseSliders) if (s != null && s.Enabled != on) s.Enabled = on;
        string w = poseTarget == "" ? "" : "file: hand_poser\\guns\\" + PoseSafe(poseTarget) + ".json" + (File.Exists(PosePath(poseTarget) ?? "") ? "" : "  (made at the first change)");
        if (poseWhere.Text != w) poseWhere.Text = w;
        poseUndo.Enabled = poseUndoList.Count > 0; poseRedo.Enabled = poseRedoList.Count > 0;
    }
}
