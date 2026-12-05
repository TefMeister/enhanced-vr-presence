// Shell.cs -- Enhanced VR Presence, step 2a (2026-12-06): the window's three bands and the tab row.
//
// Tefa, 2026-12-06 (his first try at the monitor): "the app does need all the window view apps baked into it ... there
// is a little bit less than half the screen of room to make it wider, make enhanced vr presence buttons smaller and
// placed more tightly, and then have all the apps selectable by a tab - all tabs going from left to right right under
// the enhanced vr presence app in a row". Plan: visceral-re8-vr modding-notes/2026-12-06b-...-step-2-plan.md, D2.
//
//   1. top band, always: the status line and the fly camera as one strip (the drag pad is gone: the mouse works on the
//      game's own picture since 2026-12-06)
//   2. the tab row, one row, left to right
//   3. the middle: the open tab (only this part changes)
//   4. bottom band, always: the timeline (the move, FIRST / LAST, the steps, the slider, LET GO)
// Wider, never taller (the family rule). "Game left, app right" also sets the width to the room right of the game.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

partial class MainWindow {
    const int CW = 1480, CH = 430;                       // the client area as designed (Tefa's screen: 3440 wide, the game 1936)
    const int TOP_H = 70, TABS_Y = 74, TAB_H = 30, MID_Y = 108, TIMELINE_Y = 312;
    static readonly string[] TABS = { "Moves", "Grip zones", "Hand poses", "Holsters", "Timings", "Collision" };
    static readonly string[] TAB_LATER = {
        null,
        "Step 2c: the Grip Zones app's rows and sliders, on the same zones.json. Pick a zone and the puppet hand goes onto it, its sphere lit in the game.",
        "Step 2e: the Hand Poser's spots and fingers, on the same pose files.",
        "Step 4: the Holster Zones app's holsters, on the same files.",
        "Step 4: Animation & Timing's clips and timings, on the same files.",
        "Step 3: Player Collision: the shapes, the well, which shapes touch on which frame.",
    };
    readonly List<SkinButton> tabButtons = new List<SkinButton>();
    readonly List<SkinPanel> tabPages = new List<SkinPanel>();
    int tabNow;

    static Font Small() { return new Font("Segoe UI", 9f); }
    static Font Tiny() { return new Font("Segoe UI", 8.5f); }

    void Build() {
        var root = new SkinPanel { Dock = DockStyle.Fill };
        Controls.Add(root);

        // ---- 1. the top band: the status, then the fly strip ----
        status = Label("", 12, 6, CW - 24, 22, Look.Dim, root);
        status.Font = Small(); status.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        flyBox = new SkinCheckBox { Text = "FLY", Location = new Point(12, 36), Size = new Size(70, 28), ForeColor = Look.Ink, BackColor = Color.Transparent };
        flyBox.Font = new Font(Font, FontStyle.Bold);
        flyBox.CheckedChanged += (s, e) => SetFly(flyBox.Checked);
        root.Controls.Add(flyBox);
        lookGun = Button("Look at the gun", 86, 34, 126, 30, () => LookAt(true), root);
        lookHand = Button("Look at the left hand", 218, 34, 156, 30, () => LookAt(false), root);
        orbitLeft = Button("◀ round", 380, 34, 86, 30, () => cam.Orbit(-30), root);
        orbitRight = Button("round ▶", 472, 34, 86, 30, () => cam.Orbit(30), root);
        homeButton = Button("Back into the head", 564, 34, 140, 30, () => cam.GoHome(), root);
        foreach (var b in new[] { lookGun, lookHand, orbitLeft, orbitRight, homeButton }) b.Font = Small();
        flyHelp = Label("On the game: right button held = look, wheel = nearer / further.\nW A S D Q E fly (this window in front), Shift faster, Ctrl finest.",
                        714, 32, CW - 714 - 190, 36, Look.Dim, root);
        flyHelp.Font = Tiny(); flyHelp.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        arrangeButton = Button("Game left, app right", CW - 12 - 166, 34, 166, 30, Arrange, root);
        arrangeButton.Font = Small(); arrangeButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;

        // ---- 2. the tab row, and 3. the middle ----
        var middle = new SkinPanel { Location = new Point(12, MID_Y), Size = new Size(CW - 24, TIMELINE_Y - MID_Y - 6) };
        middle.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        root.Controls.Add(middle);
        for (int i = 0; i < TABS.Length; i++) {
            int n = i;
            var b = Button(TABS[i], 12 + i * 128, TABS_Y, 122, TAB_H, () => ShowTab(n), root);
            b.Font = Small();
            tabButtons.Add(b);
            var page = new SkinPanel { Dock = DockStyle.Fill, Visible = false, Tint = Look.BoxTint };
            middle.Controls.Add(page);
            tabPages.Add(page);
            if (TAB_LATER[i] != null) {
                Label(TABS[i].ToUpperInvariant(), 14, 10, 400, 24, Look.Ink, page).Font = new Font(Font, FontStyle.Bold);
                Label("Not built yet. " + TAB_LATER[i], 14, 44, 900, 44, Look.Dim, page).Font = Small();
            }
        }
        BuildMovesTab(tabPages[0]);

        // ---- 4. the bottom band: the timeline ----
        var timeline = new SkinPanel { Location = new Point(12, TIMELINE_Y), Size = new Size(CW - 24, CH - TIMELINE_Y - 8), Tint = Look.BoxTint };
        timeline.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        root.Controls.Add(timeline);
        moveButton = Button("Magazine insert", 10, 8, 160, 34, StartMove, timeline);
        letGoButton = Button("LET GO", 176, 8, 96, 34, LetGo, timeline);
        firstButton = Button("FIRST", 290, 8, 76, 34, () => SetStep(0), timeline);
        backButton = Button("◀ step back", 372, 8, 112, 34, () => SetStep(link.Step - 1), timeline);
        onButton = Button("step on ▶", 490, 8, 112, 34, () => SetStep(link.Step + 1), timeline);
        lastButton = Button("LAST", 608, 8, 76, 34, () => SetStep(Link.STEPS), timeline);
        foreach (var b in new[] { moveButton, letGoButton, firstButton, backButton, onButton, lastButton }) b.Font = Small();
        frameLabel = Label("frame 0 / 60", 696, 14, 120, 24, Look.Ink, timeline);
        frameLabel.Font = Small();
        Label("Mouse wheel or the arrow keys on the slider move one frame.", 826, 15, 500, 22, Look.Dim, timeline).Font = Tiny();
        slider = new FancySlider { Location = new Point(10, 52), Size = new Size(CW - 24 - 20, 44), Minimum = 0, Maximum = Link.STEPS, SmallChange = 1, LargeChange = 5 };
        slider.LeftText = "AT THE MOUTH"; slider.RightText = "SEATED";
        slider.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        slider.ValueChanged += (s, e) => { if (slider.Value != link.Step) SetStep(slider.Value); };
        timeline.Controls.Add(slider);

        ShowTab(0);
        Refresh2();
    }

    void ShowTab(int n) {
        tabNow = n;
        for (int i = 0; i < tabPages.Count; i++) {
            tabPages[i].Visible = i == n;
            tabButtons[i].BackColor = i == n ? Look.Lit : Look.ButtonBack;
            tabButtons[i].ForeColor = TAB_LATER[i] == null ? Look.Ink : Look.Dim;
        }
    }
}
