// TabCollision.cs -- Enhanced VR Presence, RE8-113, the Collision tab (2026-12-11): the hand wall's own settings. Tefa,
// 2026-12-11: "can you now build the other tabs into the app and i'll be testing them on Sunday".
//
// The game side is Visceral RE8's hand wall (wall.h, RE8-104, step 1: a hand stops at the other hand and the other forearm).
// Its settings are wall.txt in the mod's data folder, one line "on hand_cm arm_cm palm_cm show", read again twice a second
// (b222; an install no longer writes over it): ON = the wall pushes (off: it only measures), the hand ball's and the forearm
// balls' radius, how far the palm's middle sits from the wrist, SHOW = the shapes drawn as grey spheres where the hands end
// up. Nothing else here: the shapes for the body, the gun and the magazine come with the wall's later steps.
using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

partial class MainWindow {
    static readonly string[] WALL_NAMES = { "hand ball", "forearm balls", "palm from the wrist" };
    static readonly string[] WALL_HELP = { "the radius of the ball round each hand", "the radius of the balls along each forearm", "how far the hand ball's middle sits from the wrist, toward the fingers" };
    static readonly double[] WALL_MIN = { 1, 1, 0 }, WALL_MAX = { 12, 12, 15 }, WALL_DEFAULT = { 4.5, 4.0, 7.0 };
    readonly FancySlider[] wallSliders = new FancySlider[3];
    readonly SkinLabel[] wallValues = new SkinLabel[3];
    readonly SkinCheckBox[] wallTicks = new SkinCheckBox[3];
    SkinPanel wallPanel;
    SkinCheckBox wallOn, wallShow;
    SkinLabel wallInfo;
    bool wallSyncing;
    string wallShown;

    void BuildCollisionTab(SkinPanel page) {
        page.Controls.Clear();
        wallPanel = new SkinPanel { Location = new Point(10, 6), Size = new Size(1300, 40 + 3 * 46 + 30), Tint = Term.BoxTint };
        page.Controls.Add(wallPanel);
        wallOn = new SkinCheckBox { Text = "THE HAND WALL PUSHES", Location = new Point(8, 8), Size = new Size(260, 24), ForeColor = Term.Ink, BackColor = Color.Transparent, Font = Term.Bold(10f) };
        wallOn.CheckedChanged += (s, e) => { if (!wallSyncing) WallWrite(); };
        wallPanel.Controls.Add(wallOn);
        Say(wallOn, "Ticked: a hand stops at the other hand and at the other forearm.\nUnticked: the wall only measures (and records), nothing is pushed.");
        wallShow = new SkinCheckBox { Text = "SHOW THE SHAPES (grey spheres)", Location = new Point(280, 8), Size = new Size(330, 24), ForeColor = Term.Ink, BackColor = Color.Transparent, Font = Term.Bold(10f) };
        wallShow.CheckedChanged += (s, e) => { if (!wallSyncing) WallWrite(); };
        wallPanel.Controls.Add(wallShow);
        Say(wallShow, "Ticked: the wall's shapes are drawn as grey spheres where the hands end up (solid: they hide the hands while shown).");
        for (int i = 0; i < 3; i++) {
            int row = i, y = 40 + i * 46;
            wallTicks[i] = new SkinCheckBox { Location = new Point(8, y + 10), Size = new Size(22, 22), BackColor = Color.Transparent, Tag = "wall:" + i };
            wallPanel.Controls.Add(wallTicks[i]);
            Say(wallTicks[i], "TICK: Q / E step " + WALL_HELP[i] + " by 0.5 cm (Shift: 2.5 cm; held: over and over). In the headset: the right stick.");
            Label(WALL_NAMES[i], 34, y + 9, 190, 22, Term.Ink, wallPanel).Font = Term.Bold(10f);
            Small("−", 226, y + 4, 40, () => WallStep(row, -1), wallPanel, "0.5 cm (Shift: 2.5 cm).");
            var s = new FancySlider { Location = new Point(272, y), Size = new Size(720, 44), Minimum = (int)(WALL_MIN[i] * 10), Maximum = (int)(WALL_MAX[i] * 10), SmallChange = 5, LargeChange = 25 };
            s.LeftText = WALL_MIN[i] + " cm"; s.RightText = WALL_MAX[i] + " cm";
            s.ValueChanged += (o, e) => { if (!wallSyncing) WallWrite(); };
            wallPanel.Controls.Add(s);
            wallSliders[i] = s;
            Say(s, "Drag: " + WALL_HELP[i] + ". The mouse wheel or the arrow keys on it: 0.5 cm.");
            Small("+", 998, y + 4, 40, () => WallStep(row, +1), wallPanel, "0.5 cm (Shift: 2.5 cm).");
            wallValues[i] = Label("", 1046, y + 9, 160, 22, Term.Ink, wallPanel);
            wallValues[i].Font = Term.F(10f);
        }
        wallInfo = Label("", 8, 40 + 3 * 46 + 4, 1280, 20, Term.Dim, wallPanel);
        wallInfo.Font = Term.F(9.5f);
        Say(wallInfo, "Where the numbers go and when the game takes them.");
        SetPageHeight(TAB_COLLISION, wallPanel.Bottom + 8);
    }

    string WallPath { get { return link.DataDir == null || link.Kind != GameKind.Village ? null : Path.Combine(link.DataDir, "wall.txt"); } }
    // "on hand_cm arm_cm palm_cm show"; a missing or short file reads as the mod's own numbers
    double[] WallRead() {
        var v = new[] { 1, WALL_DEFAULT[0], WALL_DEFAULT[1], WALL_DEFAULT[2], 0 };
        try {
            string p = WallPath;
            if (p == null || !File.Exists(p)) return v;
            var parts = File.ReadAllText(p).Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < 5 && i < parts.Length; i++) { double d; if (double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out d)) v[i] = d; }
        } catch (Exception) { }
        return v;
    }
    void WallWrite() {
        string p = WallPath;
        if (p == null) return;
        var ci = CultureInfo.InvariantCulture;
        string line = (wallOn.Checked ? "1" : "0") + " " + (wallSliders[0].Value / 10.0).ToString("0.0", ci) + " " + (wallSliders[1].Value / 10.0).ToString("0.0", ci) + " " +
                      (wallSliders[2].Value / 10.0).ToString("0.0", ci) + " " + (wallShow.Checked ? "1" : "0") + "\n";
        try { string tmp = p + ".evp-new"; File.WriteAllText(tmp, line); if (File.Exists(p)) File.Replace(tmp, p, null); else File.Move(tmp, p); }
        catch (Exception) { Notice("wall.txt could not be written"); return; }
        Changed();
        wallShown = null;
    }
    void WallStep(int row, int sign) { WallStepBy(row, sign * (Down(Keys.ShiftKey) ? 2.5 : 0.5)); }
    void WallStepBy(int row, double cm) {
        var s = wallSliders[row];
        s.Value = Math.Max(s.Minimum, Math.Min(s.Maximum, s.Value + (int)Math.Round(cm * 10)));   // ValueChanged writes
    }

    // five times a second (Refresh2)
    void RefreshCollision() {
        if (wallInfo == null) return;
        string p = WallPath;
        string sig = p == null ? "none" : p + "|" + (File.Exists(p) ? File.GetLastWriteTimeUtc(p).Ticks : 0);
        if (sig == wallShown) return;
        wallShown = sig;
        if (p == null) { wallInfo.Text = "The hand wall is Village's (Visceral RE8): start it to tune here."; return; }
        var v = WallRead();
        bool dragging = false;
        foreach (var s in wallSliders) if (s.Capture) dragging = true;
        wallSyncing = true;
        wallOn.Checked = v[0] != 0; wallShow.Checked = v[4] != 0;
        for (int i = 0; i < 3; i++) {
            if (!dragging) wallSliders[i].Value = (int)Math.Round(Math.Max(WALL_MIN[i], Math.Min(WALL_MAX[i], v[i + 1])) * 10);
            wallValues[i].Text = v[i + 1].ToString("0.0", CultureInfo.InvariantCulture) + " cm";
        }
        wallSyncing = false;
        wallInfo.Text = "wall.txt in the mod's folder; the game takes each change within half a second (Visceral RE8 b222 or newer).";
    }
}
