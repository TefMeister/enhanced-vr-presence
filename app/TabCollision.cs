// TabCollision.cs -- Enhanced VR Presence: the Collision tab. First built 2026-12-11 (RE8-113) on Village's wall.txt; REBUILT
// the same day on the MCP Game Bridge (DRK-039, docs/PORTING.md step 10), so one tab serves every game.
//
// THE CONVENTION (a value that describes itself): a game part registers what its hands bump into as bridge values named
// collide.<what>, and says in each value's own sentence what kind of control it is, in square-bracket tags at the end:
//     [switch]            0 or 1: a tick box
//     [m 0.01..0.12]      a length in METRES with its lowest and highest: a slider in cm
//     [kept]              the game keeps the value itself (Village's wall.txt); without it the app keeps it per game
// The control's name is the sentence up to its first colon. This tab knows nothing else about a game: it lists the
// collide.* values the bridge offers (TabGame.cs's GameBridge and GameVar), switches first, then the sliders in two
// columns (wide, not tall), and sends each change as a bridge "set". Village (Visceral RE8 b226): the hand wall's on / show
// and three sizes. The Darkness (port b086): the body, hands and gun switches, the hand, head and chest sizes.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

partial class MainWindow {
    const string COLLIDE_GROUP = "collide.";
    const int WALL_COL_W = 700, WALL_ROW_H = 46, WALL_SWITCH_W = 320, WALL_QUIET_TICKS = 90, WALL_UNITS_PER_CM = 10;   // sliders count in millimetres
    const double WALL_STEP_CM = 0.5, WALL_BIG_STEP_CM = 2.5;
    readonly List<FancySlider> wallSliders = new List<FancySlider>();
    readonly List<SkinLabel> wallValues = new List<SkinLabel>();
    readonly List<string> wallSliderVars = new List<string>(), wallSwitchVars = new List<string>();
    readonly List<bool> wallSliderDeg = new List<bool>();   // 2026-12-17 (RE8-164 stage 2): the row is degrees, not metres
    // 2026-12-17 (RE8-164 stage 2): a FINE row (a length whose whole range is under WALL_FINE_M: the finger shapes' radii
    // and airs) is shown in mm and steps 1 mm (Shift 5); the rest stay in cm, 0.5 a step
    readonly List<bool> wallSliderFine = new List<bool>();
    // 2026-12-26 (EVP-T-322, F-684 "gun air"): a VERY fine row (its whole range 1 cm or less: the gun's air, 0 .. 10 mm, whose own
    // number is 0.5 mm) counts in TENTHS of a millimetre, so the slider can show and keep the game's own number; a touch used
    // to make it 0 or 1
    const double WALL_VERY_FINE_M = 0.0101;
    readonly List<bool> wallSliderTenth = new List<bool>();
    double WallPerRow(int row) { return WallPer(wallSliderDeg[row]) * (wallSliderTenth[row] ? 10 : 1); }
    string WallShowRow(int row, double v) { return wallSliderTenth[row] ? (v * 1000).ToString("0.0", CultureInfo.InvariantCulture) + " mm" : WallShow(wallSliderDeg[row], v, wallSliderFine[row]); }
    const double WALL_FINE_M = 0.065;
    const int WALL_UNITS_PER_DEG = 1;
    // the slider's units per value: metres -> tenths of a cm (as before), degrees -> whole degrees
    static double WallPer(bool deg) { return deg ? WALL_UNITS_PER_DEG : 100.0 * WALL_UNITS_PER_CM; }
    static string WallShow(bool deg, double v, bool fine = false) {
        if (deg) return v.ToString("0", CultureInfo.InvariantCulture) + " deg";
        return fine ? (v * 1000).ToString("0", CultureInfo.InvariantCulture) + " mm" : (v * 100).ToString("0.0", CultureInfo.InvariantCulture) + " cm";
    }
    readonly List<SkinCheckBox> wallSwitches = new List<SkinCheckBox>();
    SkinCheckBox[] wallTicks = new SkinCheckBox[0];      // one per slider: Q / E and the right stick step the ticked ones (Face.cs "wall:<row>")
    SkinPanel wallPanel;
    SkinLabel wallInfo;
    bool wallSyncing;
    string wallBuilt = "";
    int wallChangedAt = -1000;

    void BuildCollisionTab(SkinPanel page) {
        page.Controls.Clear();
        wallInfo = Label("", 10, 8, 1380, 20, Term.Dim, page);
        wallInfo.Font = Term.F(9.5f);
        Say(wallInfo, "Whether the running game offers its collision shapes through the MCP Game Bridge.");
        wallPanel = new SkinPanel { Location = new Point(10, 32), Size = new Size(2 * WALL_COL_W, 40), Tint = Term.BoxTint };
        page.Controls.Add(wallPanel);
        BuildHandZonesPanel(page);   // 2026-12-18 (RE8-179 / RE8-181): the zone spheres added on the hands, the group colours
        BuildGunShapesPanel(page, hzPanel.Bottom + 8);   // 2026-12-19 (RE8-198): the gun's own collision shapes
        SetPageHeight(TAB_COLLISION, gsPanel.Bottom + 8);
    }

    // the rows, built again when the game's list of collide.* values changes
    void WallBuildRows() {
        var vars = bridge.Vars.FindAll(v => v.Writable && v.Name.StartsWith(COLLIDE_GROUP) && (v.IsSwitch || v.HasRange));
        string sig = bridge.Pid + "|";
        foreach (var v in vars) sig += v.Name + (v.IsSwitch ? "s" : "r") + ",";
        if (sig == wallBuilt) return;
        wallBuilt = sig;
        wallPanel.Controls.Clear();
        wallSliders.Clear(); wallValues.Clear(); wallSliderVars.Clear(); wallSwitchVars.Clear(); wallSwitches.Clear(); wallSliderDeg.Clear(); wallSliderFine.Clear(); wallSliderTenth.Clear();
        var ticks = new List<SkinCheckBox>();
        int x = 8, y = 8;
        foreach (var v in vars.FindAll(q => q.IsSwitch)) {
            string name = v.Name;
            if (x + WALL_SWITCH_W > wallPanel.Width) { x = 8; y += 30; }
            var box = new SkinCheckBox { Text = Term.Title(v.Title), Location = new Point(x, y), Size = new Size(WALL_SWITCH_W - 10, 24), ForeColor = Term.Ink, BackColor = Color.Transparent, Font = Term.Bold(10f) };
            box.CheckedChanged += (s, e) => { if (!wallSyncing) WallSet(name, box.Checked ? "1" : "0"); };
            wallPanel.Controls.Add(box);
            Say(box, v.Plain);
            if (name == "collide.show") ShowPair(box, wallPanel, x, y - 2, "the hands' collision shapes (the hand wall)");
            wallSwitches.Add(box); wallSwitchVars.Add(name);
            x += WALL_SWITCH_W;
        }
        int top = wallSwitches.Count > 0 ? y + 34 : 8;
        var ranged = vars.FindAll(q => q.HasRange);
        int cols = ranged.Count > 8 ? 3 : 2, per = (ranged.Count + cols - 1) / cols;
        int colW = 2 * WALL_COL_W / cols, labelW = cols == 3 ? 120 : 170, sliderW = cols == 3 ? 140 : 300;   // three: the value fits inside the column (196 cut it off at the window edge)
        for (int i = 0; i < ranged.Count; i++) {
            var v = ranged[i];
            int row = i, x0 = (i / Math.Max(1, per)) * colW, y0 = top + (i % Math.Max(1, per)) * WALL_ROW_H;
            var tick = new SkinCheckBox { Location = new Point(x0 + 8, y0 + 10), Size = new Size(22, 22), BackColor = Color.Transparent, Tag = "wall:" + i };
            wallPanel.Controls.Add(tick);
            Say(tick, "TICK: Q / E step " + v.Title + " by 0.5 cm (Shift: 2.5 cm; held: over and over). In the headset: the right stick.");
            ticks.Add(tick);
            bool deg = v.IsDegrees, fine = !deg && v.Hi - v.Lo <= WALL_FINE_M, tenth = !deg && v.Hi - v.Lo <= WALL_VERY_FINE_M;
            string stepWords = deg ? "1 degree (Shift: 5)." : tenth ? "0.5 mm (Shift: 2.5 mm)." : fine ? "1 mm (Shift: 5 mm)." : "0.5 cm (Shift: 2.5 cm).";
            int lx = x0 + 34, mx = lx + labelW + 2, sx = mx + 40, px = sx + sliderW + 4, vx = px + 42;
            Label(v.Title, lx, y0 + 9, labelW, 22, Term.Ink, wallPanel).Font = Term.Bold(cols == 3 ? 9f : 10f);
            Small("−", mx, y0 + 4, 36, () => WallStep(row, -1), wallPanel, stepWords);
            double unitsPer = WallPer(deg) * (tenth ? 10 : 1);
            var s = new FancySlider { Location = new Point(sx, y0), Size = new Size(sliderW, 44), Minimum = (int)Math.Round(v.Lo * unitsPer), Maximum = (int)Math.Round(v.Hi * unitsPer), SmallChange = tenth ? 5 : deg || fine ? 1 : 5, LargeChange = tenth ? 25 : deg || fine ? 5 : 25, Signed = v.Lo < 0 };
            s.LeftText = tenth ? (v.Lo * 1000).ToString("0.0", CultureInfo.InvariantCulture) + " mm" : WallShow(deg, v.Lo, fine); s.RightText = tenth ? (v.Hi * 1000).ToString("0.0", CultureInfo.InvariantCulture) + " mm" : WallShow(deg, v.Hi, fine);
            s.ValueChanged += (o, e) => { if (!wallSyncing) WallSendSlider(row); };
            wallPanel.Controls.Add(s);
            Say(s, "Drag: " + v.Plain + " The mouse wheel or the arrow keys on it: " + stepWords);
            Small("+", px, y0 + 4, 36, () => WallStep(row, +1), wallPanel, stepWords);
            var val = Label("", vx, y0 + 9, cols == 3 ? 76 : 100, 22, Term.Ink, wallPanel);
            val.Font = Term.F(10f);
            wallSliders.Add(s); wallValues.Add(val); wallSliderVars.Add(v.Name); wallSliderDeg.Add(deg); wallSliderFine.Add(fine); wallSliderTenth.Add(tenth);
        }
        wallTicks = ticks.ToArray();
        wallPanel.Height = top + Math.Max(1, per) * WALL_ROW_H + 4;
        wallPanel.Visible = vars.Count > 0;
        wallChangedAt = -1000;
    }

    void WallSet(string name, string to) {
        var v = bridge.Vars.Find(x => x.Name == name);
        if (v == null || v.Value == to) return;
        v.Value = to;
        bridge.Set(name, to);
        if (!v.Kept) GameKeep(name, to);
        wallChangedAt = ticks;
        Changed();
    }
    void WallSendSlider(int row) {
        if (row >= wallSliders.Count) return;
        bool deg = wallSliderDeg[row];
        double v = wallSliders[row].Value / WallPerRow(row);
        WallSet(wallSliderVars[row], Math.Round(v, 5).ToString(CultureInfo.InvariantCulture));
        wallValues[row].Text = WallShowRow(row, v);
    }
    void WallStep(int row, int sign) { WallStepBy(row, sign * (Down(Keys.ShiftKey) ? WALL_BIG_STEP_CM : WALL_STEP_CM)); }
    void WallStepBy(int row, double cm) {
        if (row >= wallSliders.Count) return;
        var s = wallSliders[row];
        int units = wallSliderTenth[row] ? (int)Math.Round(cm * 10) : wallSliderDeg[row] || wallSliderFine[row] ? (int)Math.Round(cm * 2) : (int)Math.Round(cm * WALL_UNITS_PER_CM);   // a degrees or fine row: 1 a step (0.5 * 2), Shift 5
        s.Value = Math.Max(s.Minimum, Math.Min(s.Maximum, s.Value + units));   // ValueChanged sends it
    }

    // five times a second (Refresh2). The bridge's list is asked for by RefreshGame while this tab is open.
    void RefreshCollision() {
        if (wallInfo == null || tabNow != TAB_COLLISION) return;
        WallBuildRows();
        int n = wallSwitches.Count + wallSliders.Count;
        string info = bridge.Pid == 0 ? "No game with the MCP Game Bridge answers (" + bridge.Note + "). The shapes come from the game's own part: Visceral RE8 b226, The Darkness port b086, or newer."
                    : n == 0 ? link.GameName + "'s part offers no collision shapes through its bridge yet (collide.* values; " + bridge.Note + ")."
                    : link.GameName + ": " + n + " collision settings from the game's own bridge. The game takes each change within half a second.";
        if (wallInfo.Text != info) wallInfo.Text = info;
        RefreshHandZones((wallPanel.Visible ? wallPanel.Bottom : wallInfo.Bottom) + 8);
        RefreshGunShapes(hzPanel.Bottom + 8);
        SetPageHeight(TAB_COLLISION, gsPanel.Bottom + 8);
        bool dragging = false;
        foreach (var s in wallSliders) if (s.Capture) dragging = true;
        if (dragging || ticks - wallChangedAt <= WALL_QUIET_TICKS) return;
        wallSyncing = true;
        for (int i = 0; i < wallSwitches.Count; i++) {
            var v = bridge.Vars.Find(x => x.Name == wallSwitchVars[i]);
            if (v != null) wallSwitches[i].Checked = v.Value != "0" && v.Value != "false" && v.Value != "";
        }
        for (int i = 0; i < wallSliders.Count; i++) {
            var v = bridge.Vars.Find(x => x.Name == wallSliderVars[i]);
            double m;
            if (v == null || !double.TryParse(v.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out m)) continue;
            wallSliders[i].Value = Math.Max(wallSliders[i].Minimum, Math.Min(wallSliders[i].Maximum, (int)Math.Round(m * WallPerRow(i))));
            wallValues[i].Text = WallShowRow(i, m);
        }
        wallSyncing = false;
    }
}
