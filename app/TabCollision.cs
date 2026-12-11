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
        SetPageHeight(TAB_COLLISION, wallPanel.Bottom + 8);
    }

    // the rows, built again when the game's list of collide.* values changes
    void WallBuildRows() {
        var vars = bridge.Vars.FindAll(v => v.Writable && v.Name.StartsWith(COLLIDE_GROUP) && (v.IsSwitch || v.HasRange));
        string sig = bridge.Pid + "|";
        foreach (var v in vars) sig += v.Name + (v.IsSwitch ? "s" : "r") + ",";
        if (sig == wallBuilt) return;
        wallBuilt = sig;
        wallPanel.Controls.Clear();
        wallSliders.Clear(); wallValues.Clear(); wallSliderVars.Clear(); wallSwitchVars.Clear(); wallSwitches.Clear();
        var ticks = new List<SkinCheckBox>();
        int x = 8, y = 8;
        foreach (var v in vars.FindAll(q => q.IsSwitch)) {
            string name = v.Name;
            if (x + WALL_SWITCH_W > wallPanel.Width) { x = 8; y += 30; }
            var box = new SkinCheckBox { Text = v.Title.ToUpperInvariant(), Location = new Point(x, y), Size = new Size(WALL_SWITCH_W - 10, 24), ForeColor = Term.Ink, BackColor = Color.Transparent, Font = Term.Bold(10f) };
            box.CheckedChanged += (s, e) => { if (!wallSyncing) WallSet(name, box.Checked ? "1" : "0"); };
            wallPanel.Controls.Add(box);
            Say(box, v.Plain);
            wallSwitches.Add(box); wallSwitchVars.Add(name);
            x += WALL_SWITCH_W;
        }
        int top = wallSwitches.Count > 0 ? y + 34 : 8;
        var ranged = vars.FindAll(q => q.HasRange);
        int per = (ranged.Count + 1) / 2;
        for (int i = 0; i < ranged.Count; i++) {
            var v = ranged[i];
            int row = i, x0 = (i / Math.Max(1, per)) * WALL_COL_W, y0 = top + (i % Math.Max(1, per)) * WALL_ROW_H;
            var tick = new SkinCheckBox { Location = new Point(x0 + 8, y0 + 10), Size = new Size(22, 22), BackColor = Color.Transparent, Tag = "wall:" + i };
            wallPanel.Controls.Add(tick);
            Say(tick, "TICK: Q / E step " + v.Title + " by 0.5 cm (Shift: 2.5 cm; held: over and over). In the headset: the right stick.");
            ticks.Add(tick);
            Label(v.Title, x0 + 34, y0 + 9, 170, 22, Term.Ink, wallPanel).Font = Term.Bold(10f);
            Small("−", x0 + 206, y0 + 4, 36, () => WallStep(row, -1), wallPanel, "0.5 cm (Shift: 2.5 cm).");
            var s = new FancySlider { Location = new Point(x0 + 246, y0), Size = new Size(300, 44), Minimum = (int)Math.Round(v.Lo * 100 * WALL_UNITS_PER_CM), Maximum = (int)Math.Round(v.Hi * 100 * WALL_UNITS_PER_CM), SmallChange = 5, LargeChange = 25, Signed = v.Lo < 0 };
            s.LeftText = (v.Lo * 100).ToString("0.#", CultureInfo.InvariantCulture) + " cm"; s.RightText = (v.Hi * 100).ToString("0.#", CultureInfo.InvariantCulture) + " cm";
            s.ValueChanged += (o, e) => { if (!wallSyncing) WallSendSlider(row); };
            wallPanel.Controls.Add(s);
            Say(s, "Drag: " + v.Plain + " The mouse wheel or the arrow keys on it: 0.5 cm.");
            Small("+", x0 + 550, y0 + 4, 36, () => WallStep(row, +1), wallPanel, "0.5 cm (Shift: 2.5 cm).");
            var val = Label("", x0 + 592, y0 + 9, 100, 22, Term.Ink, wallPanel);
            val.Font = Term.F(10f);
            wallSliders.Add(s); wallValues.Add(val); wallSliderVars.Add(v.Name);
        }
        wallTicks = ticks.ToArray();
        wallPanel.Height = top + Math.Max(1, per) * WALL_ROW_H + 4;
        wallPanel.Visible = vars.Count > 0;
        SetPageHeight(TAB_COLLISION, (vars.Count > 0 ? wallPanel.Bottom : wallInfo.Bottom) + 8);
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
        double cm = wallSliders[row].Value / (double)WALL_UNITS_PER_CM;
        WallSet(wallSliderVars[row], Math.Round(cm / 100.0, 4).ToString(CultureInfo.InvariantCulture));
        wallValues[row].Text = cm.ToString("0.0", CultureInfo.InvariantCulture) + " cm";
    }
    void WallStep(int row, int sign) { WallStepBy(row, sign * (Down(Keys.ShiftKey) ? WALL_BIG_STEP_CM : WALL_STEP_CM)); }
    void WallStepBy(int row, double cm) {
        if (row >= wallSliders.Count) return;
        var s = wallSliders[row];
        s.Value = Math.Max(s.Minimum, Math.Min(s.Maximum, s.Value + (int)Math.Round(cm * WALL_UNITS_PER_CM)));   // ValueChanged sends it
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
            wallSliders[i].Value = Math.Max(wallSliders[i].Minimum, Math.Min(wallSliders[i].Maximum, (int)Math.Round(m * 100 * WALL_UNITS_PER_CM)));
            wallValues[i].Text = (m * 100).ToString("0.0", CultureInfo.InvariantCulture) + " cm";
        }
        wallSyncing = false;
    }
}
