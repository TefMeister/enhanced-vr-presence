// TabZones.cs -- Enhanced VR Presence, step 2c (2026-12-06): the Grip zones tab (plan 2026-12-06b, D1, D3, D6). Tefa,
// 2026-12-06: "the app does need all the window view apps baked into it"; "i can finally start hand tuning things to a fine
// detail"; then (the same day, on the first version's one row of buttons): "the others - grip zones and Hand poser and so
// on, to extend out downwards ... there is all that free space where the drop down additional sliders and tuners can fit".
//
// A list, as the Grip Zones app has it: one row per zone the gun in hand has (the mod lists them, b209), each with an arrow.
// Opening a row picks the zone: the held left hand goes onto it (the dock takes it where the part has a kept hold, so the
// hand sits as it would in play), its sphere's row opens in the game, and under the row its tuners drop down: right / left,
// up / down, forward / back and size, each a slider with - and + (1 mm a click, Shift 5 mm) and its value; RESET and LET
// GO OF IT. Every change goes into zones.json at once (the same file the Grip Zones app and the mod use, Zones.cs), for THIS
// gun. Opening another row closes the open one; clicking the open row's arrow closes it and the hand is let go.
using System;
using System.Drawing;
using System.Windows.Forms;

partial class MainWindow {
    static readonly string[] ZONE_ROWS = { "mag", "mag-hc", "well", "part", "slide-left", "grip" };
    const int ZONE_HEAD_H = 30, ZONE_ROW_GAP = 4, TUNE_ROW_H = 46, SLIDER_W = 720;
    const int PLACE_MM = 200, SIZE_MIN_MM = 10, SIZE_MAX_MM = 300;
    // 2027-01-01 (Tefa: "every imaginable zone in the game"): the six rows above are Village's and the games' written into this
    // app; a game that announced itself (Games.cs) has the rows ITS state file lists, whatever they are called, up to this many
    const int ZONE_ROWS_MAX = 16;
    readonly SkinButton[] zoneHeads = new SkinButton[ZONE_ROWS_MAX];
    string[] zoneRowsNow = ZONE_ROWS;
    string RowAt(int i) { return i < zoneRowsNow.Length ? zoneRowsNow[i] : null; }
    void ZoneRowsRead() {
        if (link.Kind != GameKind.Shared) { zoneRowsNow = ZONE_ROWS; return; }
        var ids = new System.Collections.Generic.List<string>();
        foreach (var z in state.Zones) if (ids.Count < ZONE_ROWS_MAX && !ids.Contains(z.Id)) ids.Add(z.Id);
        zoneRowsNow = ids.ToArray();
    }
    SkinPanel zoneTuner;
    // 2026-12-18 (RE8-180): a fifth row, the zone's LENGTH (a stretched zone), and ALONG (which of the gun's axes it stretches on)
    // 2027-01-01: three more, the HELD HAND'S TURN on the row (Zones.TurnDeg), under the node row; only a game on the shared half reads
    // them, so only there are they shown (the panel is that much shorter on the others)
    const int ZONE_TUNE_ROWS = 8, ZONE_PLACE_ROWS = 5, ZONE_TUNER_H = ZONE_PLACE_ROWS * TUNE_ROW_H + 48 + 34;
    bool ZoneTurnRows { get { return link.Kind == GameKind.Shared; } }
    readonly SkinLabel[] zoneNames = new SkinLabel[ZONE_TUNE_ROWS];
    readonly FancySlider[] zoneSliders = new FancySlider[ZONE_TUNE_ROWS];
    readonly SkinLabel[] zoneValues = new SkinLabel[ZONE_TUNE_ROWS];
    readonly SkinCheckBox[] zoneTicks = new SkinCheckBox[ZONE_TUNE_ROWS];   // ticked: Q / E step it (MainWindow.NudgeTick)
    readonly SkinButton[] zoneSteps = new SkinButton[2 * ZONE_TUNE_ROWS];
    readonly SkinButton[] zoneRowReset = new SkinButton[ZONE_TUNE_ROWS];
    SkinButton zoneLetGo, zoneHandOn, zoneHandFree, zoneAlong, zoneColour, zoneSphereOn, zoneSphereOff;
    readonly SkinButton[] zoneRowUndo = new SkinButton[ZONE_TUNE_ROWS], zoneRowRedo = new SkinButton[ZONE_TUNE_ROWS];
    // UNDO / REDO per gun, zone and ROW: each step is that row's own number before it (mm). A burst on ONE row (a drag, a run
    // of Q / E or of the buttons) is one step; a new step starts after UNDO_GAP_TICKS of quiet on that row.
    const int UNDO_GAP_TICKS = 20;      // a third of a second: a drag or a held Q / E is one step, separate clicks are steps of their own
    class RowStep { public string Key; public double Mm; public bool Undo; }
    readonly System.Collections.Generic.List<RowStep> zoneRowHist = new System.Collections.Generic.List<RowStep>();
    readonly System.Collections.Generic.Dictionary<string, int> zoneRowChangedAt = new System.Collections.Generic.Dictionary<string, int>();
    string RowKey(int which) { return ZoneGroup + "|" + zonePicked + "|" + which; }
    double RowMm(System.Collections.Generic.Dictionary<string, object> all, int which) {
        return which >= Zones.TURN_FIRST ? Zones.TurnDeg(all, ZoneGroup, zonePicked)[which - Zones.TURN_FIRST] : which == 3 ? Zones.SizeMm(all, ZoneGroup, zonePicked, ZoneLiveR) : which == 4 ? Zones.LenMm(all, ZoneGroup, zonePicked) : Zones.PlaceMm(all, ZoneGroup, zonePicked)[which];
    }
    void ZoneRemember(System.Collections.Generic.Dictionary<string, object> all, int which) {
        string key = RowKey(which);
        int at;
        if (!zoneRowChangedAt.TryGetValue(key, out at) || ticks - at > UNDO_GAP_TICKS) {
            zoneRowHist.Add(new RowStep { Key = key, Mm = RowMm(all, which), Undo = true });
            zoneRowHist.RemoveAll(h => h.Key == key && !h.Undo);          // a new change: what REDO had for this row goes
            if (zoneRowHist.Count > 400) zoneRowHist.RemoveAt(0);
        }
        zoneRowChangedAt[key] = ticks;
    }
    void ZoneRowUndo(int which, bool undo) {
        if (zonePicked == "" || link.DataDir == null) return;
        string key = RowKey(which);
        int i = zoneRowHist.FindLastIndex(h => h.Key == key && h.Undo == undo);
        if (i < 0) return;
        var all = Zones.Load(link.DataDir);
        zoneRowHist.Add(new RowStep { Key = key, Mm = RowMm(all, which), Undo = !undo });   // what it is now, for the way back
        double to = zoneRowHist[i].Mm;
        zoneRowHist.RemoveAt(i);
        Zones.Step(all, ZoneGroup, zonePicked, which, to - RowMm(all, which), ZoneLiveR);
        Zones.Save(link.DataDir, all);
        zoneRowChangedAt.Remove(key);
        Changed();
        zoneShown = null;
        Refresh2();
    }
    // a small square button with a symbol (Segoe UI Symbol has the arrows; the terminal font does not)
    SkinButton IconButton(string symbol, int x, int y, Action click, string help) {
        var btn = Small(symbol, x, y, 36, click, zoneTuner, help);
        btn.Font = new Font("Segoe UI Symbol", 12f, FontStyle.Bold);
        return btn;
    }
    void ZoneResetOne(int which) {
        if (zonePicked == "" || link.DataDir == null) return;
        var all = Zones.Load(link.DataDir);
        zoneRowChangedAt.Remove(RowKey(which)); ZoneRemember(all, which); zoneRowChangedAt.Remove(RowKey(which));   // a reset is a step of its own
        Zones.ForgetOne(all, ZoneGroup, zonePicked, which);
        Zones.Save(link.DataDir, all);
        Changed();
        zoneShown = null;
        Refresh2();
    }
    SkinLabel zoneInfo, zoneNone;
    SkinPanel zonePage;
    string zonePicked = "";              // the row open here ("" = none): the selection's zone (D3)
    int zoneOpenWritten = -1000;
    // 2026-12-21 (Tefa: "to be able to turn the sphere off when i need to ... a Sphere visible and a Sphere hidden buttons"): the open
    // row's sphere hidden in the game while the row, its tuners and the hand stay as they are. The game draws the open row's
    // sphere only from zones_open.json's key (leftgrip.cpp sphere_wanted), so hidden = that file says no row. Stays until
    // SPHERE VISIBLE, on every row. SHOW THEM / SHOW THE SHAPES still show every sphere.
    bool zoneSphereHidden;
    string OpenKeyForGame(string row) { return zoneSphereHidden ? "" : row; }
    bool zoneSyncing;
    string zoneLayout = "";

    void BuildZonesTab(SkinPanel page) {
        zonePage = page;
        page.Controls.Clear();
        for (int i = 0; i < ZONE_ROWS_MAX; i++) {
            int at = i;
            var h = Small("", 10, 6, 1100, () => { string row = RowAt(at); if (row != null) PickZone(zonePicked == row ? "" : row); }, page,
                "A zone of the gun in hand. Open it: its sphere lights in the game and its tuners drop down here; HAND ON puts the left hand on it, HAND FREE lets go. Click again to close it.\n\nA NUMBER KEY FOR IT: with it open, press Ctrl + a number (1 ... 0); the row then shows [number], and that number opens it from here or from the game. Each gun has its own numbers.");
            h.TextAlign = ContentAlignment.MiddleLeft;
            h.Height = ZONE_HEAD_H;
            h.Font = Term.Bold(10f);
            zoneHeads[i] = h;
        }
        zoneNone = Label("", 10, 10, 1100, 22, Term.Dim, page);
        zoneNone.Font = Term.F(9.5f);

        // the tuners of the open row: one panel moved under it
        zoneTuner = new SkinPanel { Location = new Point(10, 40), Size = new Size(1300, ZONE_TUNER_H), Tint = Term.BoxTint };
        page.Controls.Add(zoneTuner);
        string[] names = { "left / right", "down / up", "back / front", "size", "length", "hand: tip", "hand: swing", "hand: roll" };
        string[] lefts = { "LEFT", "DOWN", "BACK", "SMALLER", "A BALL", "TIP BACK", "SWING LEFT", "ROLL LEFT" }, rights = { "RIGHT", "UP", "FRONT", "BIGGER", "LONGER", "TIP FORWARD", "SWING RIGHT", "ROLL RIGHT" };
        string[] helps = { "the zone LEFT / RIGHT of the gun, as you see it", "the zone DOWN / UP", "the zone BACK toward you / to the FRONT toward the muzzle",
                           "the zone's size (its radius): the hand takes hold inside it",
                           "the zone's LENGTH: 0 is a ball; longer stretches it into a tube with round ends (the way ALONG below says), the size its thickness. The hand takes hold anywhere along it",
                           "the HELD HAND tipped back / forward on this zone (turned about the gun's left-right line), in degrees",
                           "the HELD HAND swung left / right on this zone (turned about the gun's up-down line), in degrees",
                           "the HELD HAND rolled left / right on this zone (turned about the barrel), in degrees" };
        for (int a = 0; a < ZONE_TUNE_ROWS; a++) {
            bool turn = a >= Zones.TURN_FIRST;
            string unit = turn ? "1 degree (Shift: 5)" : "1 mm (Shift: 5 mm)";
            // the turn's rows lie under the buttons and the node row
            int axis = a, y = turn ? ZONE_TUNER_H - 2 + (a - Zones.TURN_FIRST) * TUNE_ROW_H : 6 + a * TUNE_ROW_H;
            zoneTicks[a] = new SkinCheckBox { Location = new Point(8, y + 10), Size = new Size(22, 22), BackColor = Color.Transparent };
            zoneTuner.Controls.Add(zoneTicks[a]);
            Say(zoneTicks[a], "TICK: Q moves " + helps[a] + " one way, E the other (" + (turn ? "1 degree a step, Shift 5" : "1 mm a step, Shift 5 mm") + "; held: over and over, no pause). Tick several to move them together.");
            var name = Label(names[a], 34, y + 9, 124, 22, Term.Ink, zoneTuner);
            name.Font = Term.Bold(10f);
            zoneNames[a] = name;
            zoneSteps[a * 2] = Small("−", 160, y + 4, 40, () => ZoneStep(axis, -1), zoneTuner, unit + ": " + helps[a] + ".");
            var s = new FancySlider { Location = new Point(206, y), Size = new Size(SLIDER_W, 44), SmallChange = 1, LargeChange = 10, Signed = a < 3 || turn };
            if (turn) { s.Minimum = -Zones.TURN_MAX_DEG; s.Maximum = Zones.TURN_MAX_DEG; } else if (a < 3) { s.Minimum = -PLACE_MM; s.Maximum = PLACE_MM; } else if (a == 3) { s.Minimum = SIZE_MIN_MM; s.Maximum = SIZE_MAX_MM; } else { s.Minimum = 0; s.Maximum = (int)Zones.LEN_MAX_MM; }
            s.LeftText = lefts[a]; s.RightText = rights[a];
            s.ValueChanged += (o, e) => { if (!zoneSyncing) ZoneSet(axis, zoneSliders[axis].Value); };
            zoneTuner.Controls.Add(s);
            zoneSliders[a] = s;
            Say(s, turn ? "Drag: " + helps[a] + ". It is added to the turn the game's part has for this zone; 0 = the game's own. The mouse wheel or the arrow keys on it: 1 degree.\nPut the hand on first (HAND ON) and you see it turn."
                        : "Drag: " + helps[a] + ", in millimetres. The mouse wheel or the arrow keys on it: 1 mm.");
            zoneSteps[a * 2 + 1] = Small("+", 206 + SLIDER_W + 6, y + 4, 40, () => ZoneStep(axis, +1), zoneTuner, unit + ": " + helps[a] + ".");
            // 2026-12-06 (Tefa: "undo, redo and reset all be at the end of each slider as buttons with arrow icons"): this row's own
            zoneRowUndo[a] = IconButton("↶", 206 + SLIDER_W + 214, y + 4, () => ZoneRowUndo(axis, true), "UNDO (this row only): " + names[a] + " back one step. A drag, a run of Q / E or of the - / + buttons counts as one step.");
            zoneRowRedo[a] = IconButton("↷", 206 + SLIDER_W + 254, y + 4, () => ZoneRowUndo(axis, false), "REDO (this row only): the step UNDO took back, put back.");
            zoneRowReset[a] = IconButton("⟲", 206 + SLIDER_W + 294, y + 4, () => ZoneResetOne(axis), "RESET (this row only): " + names[a] + " back to the all-guns number (or the mod's own). The other rows stay as they are; UNDO takes it back.");
            zoneValues[a] = Label("", 206 + SLIDER_W + 54, y + 9, 160, 22, Term.Ink, zoneTuner);
            zoneValues[a].Font = Term.F(10f);
            Say(zoneValues[a], "The zone's " + names[a] + (turn ? ", in degrees over the game's own turn for this zone." : a == 3 ? " (its radius), in mm." : a == 4 ? ", in mm (0 = a ball)." : ", in mm from where the mod puts it by itself."));
        }
        int by = 6 + ZONE_PLACE_ROWS * TUNE_ROW_H + 2;
        zoneHandOn = Small("HAND ON", 160, by, 110, ZoneHandOn, zoneTuner, "HAND ON: the left hand goes onto this zone's part and stays there. The row stays open.\nOn a part that moves (the slide, a pump, a bolt): the big slider at the top then plays the part's pull frame by frame, the hand riding it; KEY HERE makes a frame a key, where the hand's place on the part (the buttons under the slider) and its fingers (the Hand poses tab) are tuned.");
        zoneHandFree = Small("HAND FREE", 274, by, 110, ZoneHandFree, zoneTuner, "HAND FREE: the left hand is the controller's again (or the robot's: move it with LEFT HAND at the top). The row and its sphere stay.");
        // 2026-12-17 (RE8-153, Approach.cs): the hand coming INTO the zone, frame by frame from its edge to its middle
        zoneApproach = Small("HAND APPROACH", 388, by, 140, ZoneApproach, zoneTuner, "HAND APPROACH: the left hand is held on the line from this zone's EDGE to its MIDDLE, not holding, and the big slider walks it in (\"AT THE EDGE\" ... \"IN THE MIDDLE\").\nThe six sliders of the hand band move the hand at the frame on the slider; the fingers are posed per key on the Hand poses tab. The first frame (the edge) stays at zero, so a real hand crossing the edge never jumps.\nThe hand comes in from where it was when you pressed this (LEFT HAND at the top places it), or from the gun's left if it was inside already.");
        zoneLetGo = Small("CLOSE", 532, by, 90, () => PickZone(""), zoneTuner, "CLOSE: the row closes, the hand is freed and the sphere goes out. The numbers stay as tuned.");
        // RE8-180 / RE8-181 (2026-12-18)
        zoneAlong = Small("ALONG THE BARREL", 626, by, 170, ZoneAlong, zoneTuner, "ALONG: which way a stretched zone (LENGTH above 0) lies on the gun: along the barrel, up / down, or left / right. Click: the next way.");
        zoneColour = Small("COLOUR", 800, by, 84, () => GroupColour(Colours.GroupOfRow(zonePicked)), zoneTuner, "COLOUR: Windows' colour picker for this zone's group (every gun's zones of that group take it: slides / bolts / pumps, magazines, front grips, the well). All groups: the Collision tab.");
        zoneSphereOn = Small("SPHERE VISIBLE", 888, by, 140, () => ZoneSphere(false), zoneTuner, "SPHERE VISIBLE: the open zone's sphere shows in the game again.");
        zoneSphereOff = Small("SPHERE HIDDEN", 1032, by, 140, () => ZoneSphere(true), zoneTuner, "SPHERE HIDDEN: the open zone's sphere goes out in the game, so it is not in the way while posing. The row, its tuners and the hand stay as they are; it stays hidden on every row until SPHERE VISIBLE. (SHOW THEM / SHOW THE SHAPES still show every sphere.)");
        zoneInfo = Label("", 1176, by + 5, 118, 20, Term.Dim, zoneTuner);
        zoneInfo.Font = Term.F(9.5f);
        Say(zoneInfo, "What the hand is doing on the open zone, and whose numbers the tuners change.");
        BuildNodeRow(by + 34);   // 2027-01-01 (ZoneNodes.cs): the shape's nodes
        BuildZonePicture(page);  // 2027-01-01 (ZonePicture.cs): and their picture, beside the tuners
        LayoutZones();
    }

    // the rows top to bottom, the tuners under the open one; the page's height follows, and the window with it (Shell.cs FitHeight)
    void LayoutZones() {
        if (zonePage == null) return;
        // 2027-01-01 (step D): a game that says only later that it takes shapes (Village's plugin, once its state is read) gets the
        // picture's room then: wider, never taller (a no-op once it is wide enough or was widened)
        if (ZonePicOn && zonePicked != "") ZonePicWiden(true);
        // 2026-12-26 (EVP-T-034): the row heads follow a narrow window (they stayed 1100 wide and ran past its edge)
        int headW = Math.Max(300, Math.Min(1100, zonePage.ClientSize.Width - 20));
        ZoneRowsRead();
        bool picOn = ZonePicOn && zonePicked != "", picBeside = ZonePicBeside;
        var sig = new System.Text.StringBuilder(zonePicked + "|" + state.Alive + "|" + headW + "|" + link.Kind + "|" + picOn + picBeside + "|");
        foreach (var z in state.Zones) sig.Append(z.Id).Append(z.Fitted ? "+" : "-");
        if (sig.ToString() == zoneLayout) return;
        zoneLayout = sig.ToString();
        bool turns = ZoneTurnRows;
        zoneTuner.Height = ZONE_TUNER_H + (turns ? (ZONE_TUNE_ROWS - Zones.TURN_FIRST) * TUNE_ROW_H + 2 : 0);
        for (int a = Zones.TURN_FIRST; a < ZONE_TUNE_ROWS; a++) {
            zoneTicks[a].Visible = zoneNames[a].Visible = zoneSliders[a].Visible = zoneValues[a].Visible = zoneSteps[a * 2].Visible = zoneSteps[a * 2 + 1].Visible = zoneRowUndo[a].Visible = zoneRowRedo[a].Visible = zoneRowReset[a].Visible = turns;
            if (!turns) zoneTicks[a].Checked = false;
        }
        int y = 6;
        bool any = false;
        for (int i = 0; i < ZONE_ROWS_MAX; i++) {
            string rowAt = RowAt(i);
            var z = rowAt == null ? null : state.Zones.Find(q => q.Id == rowAt);
            var h = zoneHeads[i];
            h.Visible = z != null;
            if (z == null) continue;
            any = true;
            h.Location = new Point(10, y);
            if (h.Width != headW) h.Width = headW;
            h.Enabled = z.Fitted;
            y += ZONE_HEAD_H + ZONE_ROW_GAP;
            if (zonePicked == rowAt) {
                zoneTuner.Location = new Point(30, y);
                // the picture: beside the tuners and as tall as they are; only a window with no room for that has it under them
                if (picOn && picBeside) zonePic.Bounds = new Rectangle(zoneTuner.Right + ZONE_PIC_GAP, y, ZonePicture.W, zoneTuner.Height);
                y += zoneTuner.Height + ZONE_ROW_GAP;
                if (picOn && !picBeside) { zonePic.Bounds = new Rectangle(30, y, Math.Max(200, Math.Min(ZonePicture.W, zonePage.ClientSize.Width - 40)), ZonePicture.UNDER_H); y += ZonePicture.UNDER_H + ZONE_ROW_GAP; }
            }
        }
        zoneTuner.Visible = zonePicked != "" && any;
        zonePic.Visible = picOn && any;
        if (!picOn) ZonePicWiden(false);
        zoneNone.Visible = !any;
        zoneNone.Text = !state.Alive ? "Start the game with a gun in hand: its zones show here." : state.Gun == 0 ? "No gun in hand: take one out and its zones show here." : "This weapon has no grip zones.";   // 2026-12-26: an empty hand read \"This gun has no grip zones\"
        if (!any) y = 40;
        SetPageHeight(TAB_ZONES, y + 6);
        zoneShown = null;
    }

    // open a zone (or "" = none): the hand onto it, its sphere lit, its tuners under it (D3: the selection)
    void PickZone(string row) {
        if (row != zonePicked) { zoneNode = zoneNodeBefore = -1; zoneAnim = false; }   // 2027-01-01: another row: the sliders are the zone's again
        zonePicked = row;
        if (row != "") TargetPicked("zone"); else if (mouseTarget == "zone") mouseTarget = "";   // RE8-182: the open zone is what the mouse moves
        if (row == "") {
            if (link.Zone != "") { link.Zone = ""; link.Puppet = false; link.Lg = false; EndPartMove(); link.Say(); }
        } else if (vrFace) {
            // 2026-12-09 (RE8-113 V1): in the headset the hand is the player's own: the zone's sphere and tuners only
            Select("zone", row);
        } else {
            // RE8-139, 2026-12-13 (Tefa: "a button that puts the hand on the zone and one button that frees the hand, without closing the
            // Grip zone drop down ... right now the left hand jumps on to the grip zone without me being able to move it"):
            // opening a row lights its sphere only; HAND ON / HAND FREE below. A hand already put on stays on, on the new row.
            if (link.Zone != "" && ApproachOn && ApproachRow(row)) ApproachStart(row);   // RE8-153: an approach moves to the new row
            else if (link.Zone != "") { link.Zone = row; EndPartMove(); StartPartMove(PartMoveOfRow(row)); link.Say(); }
            Select("zone", row);
        }
        if (link.DataDir != null) { Zones.WriteOpen(link.DataDir, OpenKeyForGame(row)); zoneOpenWritten = ticks; sphereOwner = "zone"; }
        ZonePicWiden(row != "");   // 2027-01-01: room for the shape's picture beside the tuners
        LayoutZones();
        Refresh2();
    }

    void ZoneSphere(bool hide) {
        zoneSphereHidden = hide;
        if (zonePicked != "" && sphereOwner == "zone" && link.DataDir != null) { Zones.WriteOpen(link.DataDir, OpenKeyForGame(zonePicked)); zoneOpenWritten = ticks; }
        Notice(hide ? "The open zone's sphere is hidden in the game (the row and the hand stay)" : "The open zone's sphere shows in the game again");
        Refresh2();
    }

    void ZoneHandOn() {
        if (zonePicked == "" || vrFace) return;
        RobotBack();
        if (link.Move == MAG_MOVE) { link.Command("letgo"); link.Move = ""; letGoAt = -1; }   // the magazine back in first
        link.Puppet = true; link.Lg = true; link.Zone = zonePicked;
        if (!PartMoveOn || link.Move != (PartMoveOfRow(zonePicked) ?? new PartMoveSeen { Move = "" }).Move) { EndPartMove(); StartPartMove(PartMoveOfRow(zonePicked)); }   // RE8-140
        HoldKeyStart();   // 2026-12-16 (RE8-154 step B): a row whose part does not move: its hold key for the hand band
        link.Say();
        Refresh2();
    }
    void ZoneHandFree() {
        if (link.Zone == "") return;
        link.Zone = ""; link.Puppet = false; link.Lg = false;
        EndPartMove();
        if (!link.MagTrack) { link.UseMagTrack(); ReadKeys(); }
        link.Say();
        Refresh2();
    }

    string ZoneGroup { get { return state.Gun > 0 ? state.Gun.ToString() : "default"; } }
    double ZoneLiveR { get { var z = state.Zones.Find(q => q.Id == zonePicked); return z == null ? 0 : z.R; } }

    void ZoneStep(int which, int sign) { ZoneStepMm(which, sign * (Down(Keys.ShiftKey) ? 5.0 : 1.0)); }
    // 2026-12-09 (RE8-113 V1, Face.cs): the controller's right stick steps ±1 / ±5 mm the same way
    void ZoneStepMm(int which, double mm) {
        if (zonePicked == "" || link.DataDir == null) return;
        if (which >= Zones.TURN_FIRST && !ZoneTurnRows) return;
        if (which < Zones.TURN_FIRST && NodeStepMm(which, mm)) return;   // 2027-01-01: a node is picked: the step is that node's (the hand's turn stays the row's)
        var all = Zones.Load(link.DataDir);
        ZoneRemember(all, which);
        Zones.Step(all, ZoneGroup, zonePicked, which, mm, ZoneLiveR);
        if (!Zones.Save(link.DataDir, all)) Notice("zones.json could not be written (held by another program?)");
        Changed();
        zoneShown = null;
        Refresh2();
    }
    void ZoneAlong() {
        if (zonePicked == "" || link.DataDir == null) return;
        var all = Zones.Load(link.DataDir);
        string a = Zones.Axis(all, ZoneGroup, zonePicked);
        Zones.SetAxis(all, ZoneGroup, zonePicked, a == "z" ? "y" : a == "y" ? "x" : "z");
        Zones.Save(link.DataDir, all);
        Changed();
        zoneShown = null;
        Refresh2();
    }
    // a slider dragged: that number set outright
    void ZoneSet(int which, int mm) {
        if (zonePicked == "" || link.DataDir == null) return;
        var all = Zones.Load(link.DataDir);
        double[] node; int nodeCount, nodeLinks;
        if (which < Zones.TURN_FIRST && NodeNow(all, out node, out nodeCount, out nodeLinks)) { if (which <= 3 && Math.Abs(node[which] - mm) >= 0.5) NodeStepMm(which, mm - node[which]); return; }   // 2027-01-01: the picked node's number set outright
        double now = RowMm(all, which);
        if (Math.Abs(now - mm) < 0.5) return;
        ZoneRemember(all, which);
        Zones.Step(all, ZoneGroup, zonePicked, which, mm - now, ZoneLiveR);
        Zones.Save(link.DataDir, all);
        Changed();
        zoneShown = null;
    }
    void ZoneReset() {
        if (zonePicked == "" || link.DataDir == null) return;
        var all = Zones.Load(link.DataDir);
        Zones.Forget(all, ZoneGroup, zonePicked);
        Zones.Save(link.DataDir, all);
        Changed();
        zoneShown = null;
        Refresh2();
    }

    // five times a second (Refresh2): the rows, the open zone's numbers, the open row kept fresh for the game
    string zoneShown;
    void RefreshZones() {
        if (zoneInfo == null) return;
        LayoutZones();
        for (int i = 0; i < ZONE_ROWS_MAX; i++) {
            string rowAt = RowAt(i);
            var z = rowAt == null ? null : state.Zones.Find(q => q.Id == rowAt);
            if (z == null) continue;
            bool open = zonePicked == rowAt;
            int key = state.Gun > 0 ? Hotkeys.NumberFor(state.Gun, rowAt) : 0;
            string t = (open ? "▼   " : "▶   ") + (key > 0 ? "[" + Hotkeys.KeyName(key) + "]  " : "") + Zones.Label(rowAt) + (z.Fitted ? "" : "   (not fitted)") + "   ·   size " + (z.R * 1000).ToString("0") + " mm" + (z.Nodes > 1 ? "   ·   " + z.Nodes + " nodes" : "") + (z.Anim ? "   ·   animation zone" : "");
            if (zoneHeads[i].Text != t) zoneHeads[i].Text = t;
            zoneHeads[i].BackColor = open ? Term.Lit : Term.ButtonBack;
        }
        if (zonePicked != "" && sphereOwner == "zone" && link.DataDir != null && ticks - zoneOpenWritten > 60) { Zones.WriteOpen(link.DataDir, OpenKeyForGame(zonePicked)); zoneOpenWritten = ticks; }
        if (zonePicked == "" || link.DataDir == null) return;
        bool dragging = false;
        foreach (var s in zoneSliders) if (s.Capture) dragging = true;
        var zoneSeenNow = state.Zones.Find(q => q.Id == zonePicked);   // 2027-01-01: what the game took of the shape is part of what is shown
        string sig = zonePicked + "|" + zoneNode + "|" + zoneAnim + "|" + (zoneSeenNow == null ? "" : zoneSeenNow.Nodes + "/" + zoneSeenNow.Anim + "/" + zoneSeenNow.OnPart + (zoneSeenNow.At == null ? "" : zoneSeenNow.At[0] + "," + zoneSeenNow.At[1] + "," + zoneSeenNow.At[2])) + "|" + (zonePic != null && zonePic.Visible) + "|" + vrFace + "|" + state.Gun + "|" + state.Zone + "|" + state.Dock + "|" + ZoneLiveR.ToString("0.000") + "|" + System.IO.File.GetLastWriteTimeUtc(System.IO.Path.Combine(link.DataDir, "zones.json")).Ticks;
        if (sig == zoneShown) return;
        zoneShown = sig;
        var all = Zones.Load(link.DataDir);
        var p = Zones.PlaceMm(all, ZoneGroup, zonePicked);
        double size = Zones.SizeMm(all, ZoneGroup, zonePicked, ZoneLiveR);
        // 2027-01-01 (ZoneNodes.cs): a node picked: the four sliders show and move THAT node
        double[] nodeMm; int nodeCount, nodeLinks;
        bool onNode = NodeNow(all, out nodeMm, out nodeCount, out nodeLinks);
        if (onNode) { p = new[] { nodeMm[0], nodeMm[1], nodeMm[2] }; size = nodeMm[3]; }
        RefreshNodeRow(nodeCount, nodeLinks);
        ZonePicShow(all);
        zoneSliders[4].Enabled = !onNode;
        zoneValues[0].Text = (p[0] >= 0 ? "right " : "left ") + Math.Abs(p[0]).ToString("0") + " mm";
        zoneValues[1].Text = (p[1] >= 0 ? "up " : "down ") + Math.Abs(p[1]).ToString("0") + " mm";
        zoneValues[2].Text = (p[2] >= 0 ? "front " : "back ") + Math.Abs(p[2]).ToString("0") + " mm";
        zoneValues[3].Text = "size " + size.ToString("0") + " mm";
        double length = Zones.LenMm(all, ZoneGroup, zonePicked);
        zoneValues[4].Text = length < 0.5 ? "a ball" : "length " + length.ToString("0") + " mm";
        var turnNow = Zones.TurnDeg(all, ZoneGroup, zonePicked);
        string[] turnMinus = { "back ", "left ", "left " }, turnPlus = { "forward ", "right ", "right " };
        for (int a = 0; a < 3; a++) zoneValues[Zones.TURN_FIRST + a].Text = Math.Abs(turnNow[a]) < 0.05 ? "the game's own" : (turnNow[a] >= 0 ? turnPlus[a] : turnMinus[a]) + Math.Abs(turnNow[a]).ToString("0") + "°";
        string along = Zones.AxisWords(Zones.Axis(all, ZoneGroup, zonePicked));
        if (zoneAlong.Text != along) zoneAlong.Text = along;
        if (!dragging) {
            zoneSyncing = true;
            for (int a = 0; a < 3; a++) zoneSliders[a].Value = (int)Math.Round(Math.Max(-PLACE_MM, Math.Min(PLACE_MM, p[a])));
            zoneSliders[3].Value = (int)Math.Round(Math.Max(SIZE_MIN_MM, Math.Min(SIZE_MAX_MM, size)));
            zoneSliders[4].Value = (int)Math.Round(Math.Max(0, Math.Min(Zones.LEN_MAX_MM, length)));
            for (int a = 0; a < 3; a++) zoneSliders[Zones.TURN_FIRST + a].Value = (int)Math.Round(turnNow[a]);
            zoneSyncing = false;
        }
        string gun = state.Gun > 0 ? The(GunWords) : "all guns";
        string hand = vrFace ? "your own hand: its sphere shows where it takes hold"   // 2026-12-09: no app hand on the VR face
                    : state.Zone != zonePicked ? "the hand is on its way" : state.Dock != 0 ? "the hand holds it as in play (its kept hold)" : "the hand at its middle (no kept hold for this part yet)";
        zoneInfo.Text = hand + ".   Setting " + gun + "'s own numbers (a row's reset: back to all guns').   Ctrl + a number: it opens this zone.";
    }
}
