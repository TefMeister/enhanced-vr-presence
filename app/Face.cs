// Face.cs -- Enhanced VR Presence, RE8-113 step V1 (2026-12-09): ONE app for the desktop and the headset. Tefa, 2026-12-09:
// "combine all the features into one VR app as well, so it's the same on the desktop and VR, just VR has all the window view
// controls and buttons that have already been set across all the apps separately"; "12 yes 13 retire 14 yes 15 public".
// Design: visceral-re8-vr modding-notes/2026-12-09-spheres-found-fire-proved-hand-poses-and-one-app-designs.md, section 5.
//
// TWO FACES, the same tabs, the same files, the same numbers:
//   DESKTOP  as before: mouse and keys, the fly strip, the timeline with the app's own left hand (the puppet).
//   VR       the window seen through Window View in the headset, worked with the controller buttons every poser-family app
//            already shares (the kit: Nudge.cs, NudgeNav.cs, SliderUndo.cs, copied in by hand-poser-vr/tools/sync_kit.py):
//            LT section · LS move · A press / tick · RS tune (±1, ±5) · B untick · X undo · Y redo · a grip stops all.
//            The fly strip and the move timeline are hidden (in the headset the hands are the player's own), and opening a
//            grip zone only lights its sphere and drops its tuners down: the app never takes the player's hand.
// WHICH FACE: the FACE button cycles AUTO -> VR -> DESKTOP. AUTO is VR once Window View's CONTROL mode has been switched on
// (the left stick clicked in) and for as long as Window View stays, the desktop otherwise. The kit's controller code runs only on the VR face, so the
// desktop face looks and behaves exactly as before.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

partial class MainWindow {
    enum FaceMode { Auto, VR, Desktop }
    FaceMode faceMode = FaceMode.Auto;
    readonly global::Nudge pad = new global::Nudge();   // global::: MainWindow has a method of that name (the key tuning)
    SkinButton faceButton;
    SkinLabel padHelp;
    SkinPanel timelinePanel;
    readonly List<Control> flyStrip = new List<Control>();   // hidden on the VR face
    bool vrFace;                                             // the face shown now
    int faceShownTicks = -1000;
    const int FACE_LOOK_TICKS = 30;                          // AUTO looks for Window View about twice a second
    // 2026-12-20 (RE8-191): from the timeline as it stands (wrapped rows above it push it down); as built: TIMELINE_Y / PAGE_Y
    int PageY { get { return timelinePanel == null ? (vrFace ? TIMELINE_Y : PAGE_Y) : vrFace ? timelinePanel.Top : timelinePanel.Bottom + (PAGE_Y - TIMELINE_Y - TIMELINE_H); } }

    // called once from Build(), after the tabs and the timeline exist
    void BuildFace(SkinPanel timeline) {
        timelinePanel = timeline;
        flyStrip.AddRange(new Control[] { handBox, rightHandBox });   // 2026-12-18: FLY AROUND hidden for good
        flyStrip.AddRange(padRow);   // 2026-12-18: the controller buttons
        flyStrip.AddRange(camRow);   // 2026-12-17 (RE8-166): the camera row (no fly camera in the headset)
        Divider(root, 266 + TABS.Length * TAB_STEP - 4 + GROUP_GAP / 2 - 1, TABS_Y);   // RE8-189: the tabs apart from FACE
        faceButton = Small("FACE: AUTO", 266 + TABS.Length * TAB_STEP - 4 + GROUP_GAP, TABS_Y, 170, NextFace, root,
            "FACE: how this window is worked.\nAUTO: the VR face while Window View is running, the desktop face otherwise.\nVR: the controller buttons (" + global::Nudge.HELP + "); the fly strip and the move timeline are hidden and a zone opened here only lights its sphere: your own hand stays yours.\nDESKTOP: the mouse and the keys, the fly camera and the app's own left hand, as before.\nEach click: the next one.");
        padHelp = Label("", 10, FLY_Y + 5, 660, 20, Term.Dim, root);
        padHelp.Font = Term.F(9.5f);
        padHelp.Visible = false;
        Say(padHelp, "The controller buttons in Window View (the same in every poser-family app). Click the left stick in to give Window View the buttons.");
        // the kit's scheme (as Grip Zones has it): sections are the parts LT picks; every slider's tick box carries its key
        pad.Navigate = true;
        pad.UndoContext = () => tabNow + "|" + ZoneGroup + "|" + zonePicked;
        pad.Section(zoneTuner, "zones");
        for (int a = 0; a < zoneTicks.Length; a++) zoneTicks[a].Tag = "zone:" + a;
        if (fireTick != null) { fireTick.Tag = "fire"; pad.Section(firePanel, "fire"); }
        if (posePanel != null) pad.Section(posePanel, "poses");
        if (aimPanel != null) pad.Section(aimPanel, "weapon");
        if (wallPanel != null) pad.Section(wallPanel, "wall");
        if (kickPanel != null) pad.Section(kickPanel, "kick");              // 2026-12-11 (RE8-133): "kick:<row>"
        if (bodyPanel != null) pad.Section(bodyPanel, "body");              // 2026-12-11 (V7): "body:<row>"
        if (pouchTuner != null) pad.Section(pouchTuner, "pouch");          // 2026-12-11 (V4): "pouch:<row>"              // 2026-12-11: "wall:<row>"             // 2026-12-11 (V3): "weapon:<row>"          // 2026-12-11 (V2): each slider's tick carries "pose:<n>"
        frameTick.Tag = "frame";
        pad.Section(timeline, "timeline");
        ApplyFace(false);
    }

    void NextFace() {
        faceMode = faceMode == FaceMode.Auto ? FaceMode.VR : faceMode == FaceMode.VR ? FaceMode.Desktop : FaceMode.Auto;
        FaceTick(true);
    }

    // once a tick: which face, and on the VR face the controller buttons
    void FaceTick(bool now = false) {
        if (now || ticks - faceShownTicks >= FACE_LOOK_TICKS) {
            faceShownTicks = ticks;
            bool want = faceMode == FaceMode.VR || (faceMode == FaceMode.Auto && WindowViewInControl());
            string label = "FACE: " + (faceMode == FaceMode.Auto ? "AUTO (" + (want ? "VR" : "desktop") + ")" : faceMode == FaceMode.VR ? "VR" : "DESKTOP");
            if (faceButton != null && faceButton.Text != label) faceButton.Text = label;
            if (want != vrFace) ApplyFace(want);
        }
        if (vrFace) PadTick();
    }

    // AUTO's signal (2026-12-09, found on the first run): Window View's shared block alone is NOT the headset: its layer loads
    // into the game on the OpenXR Simulator too. Its CONTROL mode (the left stick clicked in, the windows taking the buttons)
    // is: once seen on, the VR face stays for as long as the block is there, so stepping out of control mode for a moment does
    // not flip the window about.
    bool wvControlSeen;
    const int WV_HEADER = 644, WV_CTRL_MODE = 536;
    bool WindowViewInControl() {
        try {
            using (var m = System.IO.MemoryMappedFiles.MemoryMappedFile.OpenExisting(@"Local\FlatToVR_WindowView_v2", System.IO.MemoryMappedFiles.MemoryMappedFileRights.Read))
            using (var v = m.CreateViewAccessor(0, WV_HEADER, System.IO.MemoryMappedFiles.MemoryMappedFileAccess.Read)) {
                if (v.ReadInt32(WV_CTRL_MODE) != 0) wvControlSeen = true;
                return wvControlSeen;
            }
        } catch (Exception) { wvControlSeen = false; return false; }
    }

    void ApplyFace(bool vr) {
        StartLog.Say("face: " + (vr ? "VR (Window View's controls)" : "desktop"));   // F-483
        vrFace = vr;
        foreach (var c in flyStrip) c.Visible = !vr;
        if (padHelp != null) { padHelp.Visible = vr; padHelp.Width = Math.Max(300, themeButton.Left - 16 - padHelp.Left); }
        if (timelinePanel != null) timelinePanel.Visible = !vr;
        if (middle != null) middle.Top = PageY;
        if (vr) {
            if (cam.Flying) SetFly(false);                                     // no fly camera in the headset
            if (link.Puppet || link.Move != "") { if (link.Move != "") LetGo(); link.Puppet = false; link.Lg = false; link.Zone = ""; link.Say(); }
        }
        FitHeight();
        Refresh2();
    }

    // the kit's controller buttons, as Grip Zones uses them (ZonesUi.NudgeTick): a step on the ticked sliders of the
    // highlighted part, else on the slider the left stick selected
    void PadTick() {
        var ticked = new HashSet<string>();
        for (int a = 0; a < zoneTicks.Length; a++) if (zoneTicks[a] != null && zoneTicks[a].Checked && zoneTicks[a].Visible) ticked.Add("zone:" + a);
        if (fireTick != null && fireTick.Checked) ticked.Add("fire");
        if (tabNow == TAB_HOLSTERS && pouchOpen) for (int i = 0; i < pouchTicks.Length; i++) if (pouchTicks[i] != null && pouchTicks[i].Checked) ticked.Add("pouch:" + i);
        if (tabNow == TAB_TIMINGS) for (int i = 0; i < kickTicks.Length; i++) if (kickTicks[i] != null && kickTicks[i].Checked) ticked.Add("kick:" + i);
        if (tabNow == TAB_BODY) for (int i = 0; i < bodyTicks.Length; i++) if (bodyTicks[i] != null && bodyTicks[i].Checked) ticked.Add("body:" + i);
        if (tabNow == TAB_COLLISION) for (int i = 0; i < wallTicks.Length; i++) if (wallTicks[i] != null && wallTicks[i].Checked) ticked.Add("wall:" + i);
        if (tabNow == TAB_WEAPON) for (int i = 0; i < aimTicks.Length; i++) if (aimTicks[i] != null && aimTicks[i].Checked) ticked.Add("weapon:" + i);
        if (tabNow == TAB_POSES) for (int i = 0; i < poseTicks.Length; i++) if (poseTicks[i] != null && poseTicks[i].Checked) ticked.Add("pose:" + i);
        bool started;
        double step = pad.Poll(ticked.Count > 0 || pad.PickedKey != null, out started);
        string help = (pad.Linked ? "" : global::Nudge.HELP_OFF) + global::Nudge.HELP;
        if (padHelp.Text != help) { padHelp.Text = help; padHelp.ForeColor = pad.Linked ? Term.Good : Term.Dim; }
        if (step == 0) return;
        var use = pad.Filter(ticked);
        if (started) pad.BeginUndo(use);
        foreach (var key in use) {
            if (key.StartsWith("zone:")) ZoneStepMm(int.Parse(key.Substring(5)), step);
            else if (key == "fire") FireStep((int)step);
            else if (key.StartsWith("pose:")) PoseStep(int.Parse(key.Substring(5)), step);
            else if (key.StartsWith("pouch:")) PouchStepBy(int.Parse(key.Substring(6)), Math.Sign(step) * (Math.Abs(step) >= 5 ? 5 : 1));
            else if (key.StartsWith("kick:")) { int r = int.Parse(key.Substring(5)); KickStepBy(r, Math.Sign(step) * (r == 2 ? 1.0 : 0.1) * (Math.Abs(step) >= 5 ? 5 : 1)); }
            else if (key.StartsWith("body:")) BodyStepBy(int.Parse(key.Substring(5)), Math.Sign(step) * (Math.Abs(step) >= 5 ? 5 : 1));
            else if (key.StartsWith("wall:")) WallStepBy(int.Parse(key.Substring(5)), Math.Sign(step) * (Math.Abs(step) >= 5 ? 2.5 : 0.5));
            else if (key.StartsWith("weapon:")) { int r = int.Parse(key.Substring(7)); AimStepBy(r, Math.Sign(step) * AIM_ROWS[r].Step * (Math.Abs(step) >= 5 ? 5 : 1)); }
            else if (key == "frame" && link.Puppet && link.Move != "") SetStep(link.Step + (int)step);
        }
    }
}
