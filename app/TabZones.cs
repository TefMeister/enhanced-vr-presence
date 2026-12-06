// TabZones.cs -- Enhanced VR Presence, step 2c (2026-12-06): the Grip zones tab (plan 2026-12-06b, D1, D3, D6). Tefa,
// 2026-12-06: "the app does need all the window view apps baked into it"; then "i can finally start hand tuning things to a
// fine detail. please ... build the rest of the app".
//
// One button per zone the gun in hand has (the mod lists them, b209). Picking one: the held left hand goes onto it (the
// dock takes it where the part has a kept hold, so the hand sits as it would in play), its sphere lights in the game, and the
// four tune rows move it: right / left, up / down, forward / back, size, 1 mm a click (Shift 5 mm). Every click goes into
// zones.json at once (the same file the Grip Zones app and the mod use, Zones.cs), for THIS gun; RESET drops this gun's
// numbers for the zone. LET GO OF IT: the hand is the controller's again.
using System;
using System.Drawing;
using System.Windows.Forms;

partial class MainWindow {
    static readonly string[] ZONE_ROWS = { "mag", "mag-hc", "well", "part", "slide-left", "grip" };
    readonly SkinButton[] zoneButtons = new SkinButton[ZONE_ROWS.Length];
    readonly SkinLabel[] zoneValues = new SkinLabel[4];
    readonly SkinButton[] zoneSteps = new SkinButton[8];
    SkinButton zoneLetGo, zoneReset;
    SkinLabel zoneInfo;
    string zonePicked = "";              // the row picked here ("" = none): the selection's zone (D3)
    int zoneOpenWritten = -1000;

    void BuildZonesTab(SkinPanel page) {
        page.Controls.Clear();
        for (int i = 0; i < ZONE_ROWS.Length; i++) {
            string row = ZONE_ROWS[i];
            zoneButtons[i] = Small(Zones.Label(row), 10 + i * 128, 6, 122, () => PickZone(row), page,
                "Put the held left hand on the " + Zones.Label(row).ToUpperInvariant() + " zone and light its sphere in the game; the rows below then move that zone.");
        }
        zoneLetGo = Small("LET GO OF IT", 10 + ZONE_ROWS.Length * 128 + 12, 6, 130, () => PickZone(""), page, "LET GO OF IT: the left hand is the controller's again and the sphere goes out. The numbers stay as tuned.");
        string[] names = { "right", "up", "forward", "size" };
        string[] minus = { "◀ left", "▼ down", "back", "smaller" }, plus = { "right ▶", "up ▲", "front", "bigger" };
        string[] helps = { "the zone 1 mm to the LEFT / RIGHT of the gun, as you see it (Shift: 5 mm)", "the zone 1 mm DOWN / UP (Shift: 5 mm)",
                           "the zone 1 mm BACK toward you / to the FRONT toward the muzzle (Shift: 5 mm)", "the zone's size 1 mm smaller / bigger (Shift: 5 mm); the hand takes hold inside it" };
        for (int a = 0; a < 4; a++) {
            int axis = a, x = 10 + a * 300;
            zoneSteps[a * 2] = Small(minus[a], x, 40, 82, () => ZoneStep(axis, -1), page, "Move " + helps[a] + ".");
            zoneValues[a] = Label("", x + 86, 45, 120, 20, Term.Ink, page);
            zoneValues[a].Font = Term.F(9.5f);
            zoneValues[a].TextAlign = ContentAlignment.TopCenter;
            Say(zoneValues[a], "The zone's " + names[a] + (a == 3 ? " (its radius), in mm." : ", in mm from where the mod puts it by itself."));
            zoneSteps[a * 2 + 1] = Small(plus[a], x + 210, 40, 82, () => ZoneStep(axis, +1), page, "Move " + helps[a] + ".");
        }
        zoneReset = Small("RESET", 10 + 4 * 300, 40, 80, ZoneReset, page, "RESET: this gun's numbers for the picked zone go; the numbers for all guns (or the mod's own) apply again.");
        zoneInfo = Label("", 10, 76, 1400, 20, Term.Dim, page);
        zoneInfo.Font = Term.F(9.5f);
        Say(zoneInfo, "What the hand is doing on the picked zone, and whose numbers the buttons change.");
    }

    // pick a zone (or "" = none): the hand onto it, its sphere lit, its numbers shown (D3: the selection)
    void PickZone(string row) {
        zonePicked = row;
        if (row == "") {
            if (link.Zone != "") { link.Zone = ""; link.Puppet = false; link.Lg = false; link.Say(); }
        } else {
            if (link.Move != "") { link.Command("letgo"); link.Move = ""; letGoAt = -1; }   // the magazine back in first
            link.Puppet = true; link.Lg = true; link.Zone = row;
            link.Say();
            Select("zone", row);
        }
        if (link.DataDir != null) { Zones.WriteOpen(link.DataDir, row); zoneOpenWritten = ticks; }
        Refresh2();
    }

    string ZoneGroup { get { return state.Gun > 0 ? state.Gun.ToString() : "default"; } }
    double ZoneLiveR { get { var z = state.Zones.Find(q => q.Id == zonePicked); return z == null ? 0 : z.R; } }

    void ZoneStep(int which, int sign) {
        if (zonePicked == "" || link.DataDir == null) return;
        var all = Zones.Load(link.DataDir);
        Zones.Step(all, ZoneGroup, zonePicked, which, sign * (Down(Keys.ShiftKey) ? 5.0 : 1.0), ZoneLiveR);
        if (!Zones.Save(link.DataDir, all)) Notice("zones.json could not be written (held by another program?)");
        zoneShown = null;
        Refresh2();
    }
    void ZoneReset() {
        if (zonePicked == "" || link.DataDir == null) return;
        var all = Zones.Load(link.DataDir);
        Zones.Forget(all, ZoneGroup, zonePicked);
        Zones.Save(link.DataDir, all);
        zoneShown = null;
        Refresh2();
    }

    // five times a second (Refresh2): which zones this gun has, the picked one's numbers, the open row kept fresh
    string zoneShown;
    void RefreshZones() {
        if (zoneInfo == null) return;
        for (int i = 0; i < ZONE_ROWS.Length; i++) {
            var z = state.Zones.Find(q => q.Id == ZONE_ROWS[i]);
            var b = zoneButtons[i];
            b.Visible = z != null || !state.Alive;
            b.Enabled = state.Alive && z != null && z.Fitted;
            b.BackColor = zonePicked == ZONE_ROWS[i] ? Term.Lit : Term.ButtonBack;
        }
        bool on = zonePicked != "" && state.Alive;
        zoneLetGo.Enabled = zonePicked != "";
        foreach (var s in zoneSteps) s.Enabled = on;
        zoneReset.Enabled = on;
        if (zonePicked != "" && link.DataDir != null && ticks - zoneOpenWritten > 60) { Zones.WriteOpen(link.DataDir, zonePicked); zoneOpenWritten = ticks; }
        string sig = zonePicked + "|" + state.Gun + "|" + state.Zone + "|" + state.Dock + "|" + ZoneLiveR.ToString("0.000") + "|" + (link.DataDir == null ? 0 : System.IO.File.GetLastWriteTimeUtc(System.IO.Path.Combine(link.DataDir, "zones.json")).Ticks);
        if (sig == zoneShown) return;
        zoneShown = sig;
        if (zonePicked == "" || link.DataDir == null) {
            foreach (var v in zoneValues) v.Text = "";
            zoneInfo.Text = !state.Alive ? "Start the game with a gun in hand: its zones show here." : "Pick a zone: the held left hand goes onto it and its sphere lights up.";
            return;
        }
        var all = Zones.Load(link.DataDir);
        var p = Zones.PlaceMm(all, ZoneGroup, zonePicked);
        zoneValues[0].Text = (p[0] >= 0 ? "right " : "left ") + Math.Abs(p[0]).ToString("0") + " mm";
        zoneValues[1].Text = (p[1] >= 0 ? "up " : "down ") + Math.Abs(p[1]).ToString("0") + " mm";
        zoneValues[2].Text = (p[2] >= 0 ? "front " : "back ") + Math.Abs(p[2]).ToString("0") + " mm";
        zoneValues[3].Text = "size " + Zones.SizeMm(all, ZoneGroup, zonePicked, ZoneLiveR).ToString("0") + " mm";
        string gun = state.Gun == 3046 ? "the LEMI" : state.Gun > 0 ? "gun " + state.Gun : "all guns";
        string hand = state.Zone != zonePicked ? "the hand is on its way" : state.Dock != 0 ? "the hand holds it as in play (its kept hold)" : "the hand at its middle (no kept hold for this part yet)";
        zoneInfo.Text = Zones.Label(zonePicked).ToUpperInvariant() + ": " + hand + ".   The buttons set " + gun + "'s own numbers; RESET goes back to the numbers for all guns.";
    }
}
