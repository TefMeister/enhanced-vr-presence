// TabWeapon.cs -- Enhanced VR Presence, RE8-113 step V3 (2026-12-11): the Weapon tab, Weapon Poser's seven sliders. Tefa,
// 2026-12-11: "can you now build the other tabs into the app and i'll be testing them on Sunday".
//
// The numbers and the file are Weapon Poser's, unchanged: zones.json "aim" per weapon ("3046"), over "default" (ALL WEAPONS):
// pitch / yaw / roll in degrees, x / y / z in cm (z forward), size in percent (0 = the size the game made it). As in Weapon
// Poser and the old script, a weapon with an "aim" of its own uses it whole, else the default's whole; so the first change for
// a weapon copies the default's numbers in first, and nothing jumps. The game side is Visceral RE8's visceral_re8_aim.lua
// (b222 and up), which reads the file four times a second.
// Weapon Poser's sides (2026-11-08, Tefa: "left end = down / left / turn left"): + yaw turns the gun LEFT and + roll rolls
// it LEFT, so those two sliders show their number turned round.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

partial class MainWindow {
    class AimRow { public string Key, Name, Left, Right, Unit; public double Min, Max, Step; public bool Flip; }
    static readonly AimRow[] AIM_ROWS = {
        new AimRow { Key = "pitch", Name = "aim", Left = "DOWN", Right = "UP", Unit = "°", Min = -45, Max = 45, Step = 1 },
        new AimRow { Key = "yaw", Name = "aim", Left = "LEFT", Right = "RIGHT", Unit = "°", Min = -45, Max = 45, Step = 1, Flip = true },
        new AimRow { Key = "roll", Name = "roll", Left = "LEFT", Right = "RIGHT", Unit = "°", Min = -45, Max = 45, Step = 1, Flip = true },
        new AimRow { Key = "z", Name = "move", Left = "BACK", Right = "FORWARD", Unit = "cm", Min = -10, Max = 10, Step = 0.5 },
        new AimRow { Key = "y", Name = "move", Left = "DOWN", Right = "UP", Unit = "cm", Min = -10, Max = 10, Step = 0.5 },
        new AimRow { Key = "x", Name = "move", Left = "LEFT", Right = "RIGHT", Unit = "cm", Min = -10, Max = 10, Step = 0.5 },
        new AimRow { Key = "size", Name = "size", Left = "SMALLER", Right = "BIGGER", Unit = "%", Min = -50, Max = 50, Step = 1 },
    };
    const int AIM_ROW_H = 46, AIM_SLIDER_W = 720, AIM_SCALE = 10;   // the sliders count tenths (0.1 degree, 1 mm, 0.1 %)
    readonly FancySlider[] aimSliders = new FancySlider[7];
    readonly SkinLabel[] aimValues = new SkinLabel[7];
    readonly SkinCheckBox[] aimTicks = new SkinCheckBox[7];
    SkinPanel aimPanel;
    SkinCheckBox aimAll;
    SkinLabel aimInfo;
    SkinButton aimUndo, aimRedo;
    bool aimSyncing;
    string aimShown;
    int aimChangedAt = -1000;
    readonly List<Dictionary<string, object>> aimUndoList = new List<Dictionary<string, object>>(), aimRedoList = new List<Dictionary<string, object>>();

    void BuildWeaponTab(SkinPanel page) {
        page.Controls.Clear();
        aimAll = new SkinCheckBox { Text = "ALL WEAPONS (the numbers every weapon without its own starts from)", Location = new Point(10, 8), Size = new Size(560, 24), ForeColor = Term.Ink, BackColor = Color.Transparent, Font = Term.Bold(10f) };
        aimAll.CheckedChanged += (s, e) => { aimShown = null; aimUndoList.Clear(); aimRedoList.Clear(); RefreshWeapon(); };
        page.Controls.Add(aimAll);
        Say(aimAll, "Ticked: the sliders set the numbers for ALL weapons (\"default\"); a weapon with numbers of its own keeps them.\nUnticked: the weapon in hand only.");
        aimUndo = IconOn(page, "↶", 580, 6, () => AimUndoStep(true), "UNDO: the weapon's numbers one step back (a drag, a run of Q / E is one step).");
        aimRedo = IconOn(page, "↷", 620, 6, () => AimUndoStep(false), "REDO: the step UNDO took back, put back.");
        Small("RESET ALL", 666, 6, 110, AimResetAll, page, "RESET ALL: this weapon's numbers taken away (it goes back to ALL WEAPONS' numbers; with ALL WEAPONS ticked: every number to 0). UNDO takes it back.");
        aimPanel = new SkinPanel { Location = new Point(10, 40), Size = new Size(1300, 7 * AIM_ROW_H + 34), Tint = Term.BoxTint };
        page.Controls.Add(aimPanel);
        for (int i = 0; i < AIM_ROWS.Length; i++) {
            int row = i, y = 6 + i * AIM_ROW_H;
            var r = AIM_ROWS[i];
            aimTicks[i] = new SkinCheckBox { Location = new Point(8, y + 10), Size = new Size(22, 22), BackColor = Color.Transparent, Tag = "weapon:" + i };
            aimPanel.Controls.Add(aimTicks[i]);
            Say(aimTicks[i], "TICK: Q / E step this one (" + r.Step + " " + r.Unit + ", Shift: five times that; held: over and over). In the headset: the right stick.");
            var name = Label(r.Name + " " + r.Left.ToLowerInvariant() + " / " + r.Right.ToLowerInvariant(), 34, y + 9, 190, 22, Term.Ink, aimPanel);
            name.Font = Term.Bold(10f);
            Small("−", 226, y + 4, 40, () => AimStep(row, -1), aimPanel, r.Step + " " + r.Unit + " (Shift: five times that).");
            var s = new FancySlider { Location = new Point(272, y), Size = new Size(AIM_SLIDER_W, 44), Minimum = (int)(r.Min * AIM_SCALE), Maximum = (int)(r.Max * AIM_SCALE), SmallChange = (int)(r.Step * AIM_SCALE), LargeChange = (int)(r.Step * AIM_SCALE * 5), Signed = true };
            s.LeftText = r.Left; s.RightText = r.Right;
            s.ValueChanged += (o, e) => { if (!aimSyncing) AimSet(row, aimSliders[row].Value / (double)AIM_SCALE * (AIM_ROWS[row].Flip ? -1 : 1)); };
            aimPanel.Controls.Add(s);
            aimSliders[i] = s;
            Say(s, "Drag: the weapon's " + r.Name + ", " + r.Left.ToLowerInvariant() + " / " + r.Right.ToLowerInvariant() + ". The mouse wheel or the arrow keys on it: one step.");
            Small("+", 272 + AIM_SLIDER_W + 6, y + 4, 40, () => AimStep(row, +1), aimPanel, r.Step + " " + r.Unit + " (Shift: five times that).");
            aimValues[i] = Label("", 272 + AIM_SLIDER_W + 54, y + 9, 170, 22, Term.Ink, aimPanel);
            aimValues[i].Font = Term.F(10f);
            var reset = Small("⟲", 272 + AIM_SLIDER_W + 230, y + 4, 36, () => AimSetRaw(row, 0), aimPanel, "RESET (this row only): back to 0. UNDO takes it back.");
            reset.Font = new Font("Segoe UI Symbol", 12f, FontStyle.Bold);
        }
        aimInfo = Label("", 8, 6 + 7 * AIM_ROW_H + 4, 1280, 20, Term.Dim, aimPanel);
        aimInfo.Font = Term.F(9.5f);
        Say(aimInfo, "Whose numbers the sliders set, and what the game does with them.");
        SetPageHeight(TAB_WEAPON, aimPanel.Bottom + 8);
    }

    string AimGroup { get { return aimAll != null && aimAll.Checked || state.Gun <= 0 ? "default" : state.Gun.ToString(); } }
    static Dictionary<string, object> Sub(Dictionary<string, object> d, string key, bool make) {
        object v;
        var o = d != null && d.TryGetValue(key, out v) ? Json.Obj(v) : null;
        if (o == null && make && d != null) { o = new Dictionary<string, object>(); d[key] = o; }
        return o;
    }
    // the aim the game uses for a group: its own whole, else the default's whole (visceral_re8_aim.lua aim_for)
    static Dictionary<string, object> AimOf(Dictionary<string, object> all, string group) {
        var own = Sub(Sub(all, group, false), "aim", false);
        return own ?? Sub(Sub(all, "default", false), "aim", false) ?? new Dictionary<string, object>();
    }
    static double AimNum(Dictionary<string, object> aim, string key) { object v; return aim.TryGetValue(key, out v) ? Json.Num(v, 0) : 0; }

    void AimRemember(Dictionary<string, object> all) {
        if (ticks - aimChangedAt > 20) {
            aimUndoList.Add(new Dictionary<string, object>(AimOf(all, AimGroup)));
            if (aimUndoList.Count > 200) aimUndoList.RemoveAt(0);
            aimRedoList.Clear();
        }
        aimChangedAt = ticks;
    }
    // the group's own aim, made from what it uses now the first time (so nothing jumps)
    Dictionary<string, object> AimOwn(Dictionary<string, object> all) {
        var g = Sub(all, AimGroup, true);
        var own = Sub(g, "aim", false);
        if (own == null) { own = new Dictionary<string, object>(AimOf(all, AimGroup)); g["aim"] = own; }
        return own;
    }
    void AimSetRaw(int row, double value) {
        if (link.DataDir == null) return;
        var r = AIM_ROWS[row];
        value = Math.Max(r.Min, Math.Min(r.Max, value));
        var all = Zones.Load(link.DataDir);
        if (Math.Abs(AimNum(AimOf(all, AimGroup), r.Key) - value) < 1e-6) return;
        AimRemember(all);
        AimOwn(all)[r.Key] = Math.Round(value, 2);
        if (!Zones.Save(link.DataDir, all)) Notice("zones.json could not be written (held by another program?)");
        Changed();
        aimShown = null;
        RefreshWeapon();
    }
    void AimSet(int row, double value) { AimSetRaw(row, value); }
    void AimStep(int row, int sign) { AimStepBy(row, sign * AIM_ROWS[row].Step * (Down(Keys.ShiftKey) ? 5 : 1)); }
    // the right stick (Face.cs) and Q / E: a step in the row's own units, in the direction the slider shows
    void AimStepBy(int row, double amount) {
        if (link.DataDir == null) return;
        var r = AIM_ROWS[row];
        double now = AimNum(AimOf(Zones.Load(link.DataDir), AimGroup), r.Key);
        AimSetRaw(row, now + (r.Flip ? -amount : amount));
    }
    void AimUndoStep(bool undo) {
        var from = undo ? aimUndoList : aimRedoList;
        var to = undo ? aimRedoList : aimUndoList;
        if (from.Count == 0 || link.DataDir == null) return;
        var all = Zones.Load(link.DataDir);
        to.Add(new Dictionary<string, object>(AimOf(all, AimGroup)));
        Sub(all, AimGroup, true)["aim"] = from[from.Count - 1];
        from.RemoveAt(from.Count - 1);
        Zones.Save(link.DataDir, all);
        aimChangedAt = -1000;
        Changed();
        aimShown = null;
        RefreshWeapon();
    }
    void AimResetAll() {
        if (link.DataDir == null) return;
        var all = Zones.Load(link.DataDir);
        aimChangedAt = -1000;
        AimRemember(all);
        var g = Sub(all, AimGroup, false);
        if (g != null) { if (AimGroup == "default") g["aim"] = new Dictionary<string, object>(); else g.Remove("aim"); }
        Zones.Save(link.DataDir, all);
        Changed();
        aimShown = null;
        RefreshWeapon();
    }

    // five times a second (Refresh2)
    void RefreshWeapon() {
        if (aimInfo == null || link.DataDir == null) return;
        string path = System.IO.Path.Combine(link.DataDir, "zones.json");
        string sig = AimGroup + "|" + (System.IO.File.Exists(path) ? System.IO.File.GetLastWriteTimeUtc(path).Ticks : 0);
        aimUndo.Enabled = aimUndoList.Count > 0; aimRedo.Enabled = aimRedoList.Count > 0;
        if (sig == aimShown) return;
        aimShown = sig;
        var all = Zones.Load(link.DataDir);
        var aim = AimOf(all, AimGroup);
        bool dragging = false;
        foreach (var s in aimSliders) if (s != null && s.Capture) dragging = true;
        aimSyncing = true;
        for (int i = 0; i < AIM_ROWS.Length; i++) {
            var r = AIM_ROWS[i];
            double v = AimNum(aim, r.Key), shown = r.Flip ? -v : v;
            if (!dragging) aimSliders[i].Value = (int)Math.Round(Math.Max(r.Min, Math.Min(r.Max, shown)) * AIM_SCALE);
            string side = shown == 0 ? "" : shown < 0 ? r.Left.ToLowerInvariant() + " " : r.Right.ToLowerInvariant() + " ";
            aimValues[i].Text = side + Math.Abs(shown).ToString(r.Step < 1 ? "0.0" : "0") + " " + r.Unit;
        }
        aimSyncing = false;
        bool own = Sub(Sub(all, AimGroup, false), "aim", false) != null;
        string who = AimGroup == "default" ? "ALL WEAPONS' numbers (a weapon with its own keeps them)" :
                     (state.Gun == 3046 ? "the LEMI's" : "weapon " + state.Gun + "'s") + " own numbers" + (own ? "" : " (none yet: it uses ALL WEAPONS'; the first change makes its own)");
        aimInfo.Text = "Setting " + who + ".   The game takes each change within a quarter of a second (Visceral RE8 b222 or newer; The Darkness port b084 or newer).";
    }
}
