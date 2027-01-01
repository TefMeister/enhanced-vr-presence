// Shell.cs -- Enhanced VR Presence, step 2a (2026-12-06): the window's bands and the tab row.
//
// Tefa, 2026-12-06 (his first try at the monitor): "the app does need all the window view apps baked into it ... there
// is a little bit less than half the screen of room to make it wider, make enhanced vr presence buttons smaller and
// placed more tightly, and then have all the apps selectable by a tab - all tabs going from left to right right under
// the enhanced vr presence app in a row". Then, on the first wide version: "it can be compacted even more, there are
// un-used spaces after the MOVES and (weapon name) tabs can go after that". Plan: visceral-re8-vr modding-notes/2026-12-06b, D2.
//
//   1. the status line
//   2. the fly strip, with HELP & INFO and "Game left, app right" at its right end
//   3. the open tab's name and the gun in hand, then the tab row on the same line
//   4. the middle: the open tab (only this part changes)
//   5. the timeline, always (the move, FIRST / LAST, the steps, LET GO, the slider)
// Wider, never taller (the family rule). "Game left, app right" also sets the width to the room right of the game.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

partial class MainWindow {
    const int CW = 1480, CH = 392;                       // the client area as designed (Tefa's screen: 3440 wide, the game 1936)
    // 2026-12-06 (Tefa: "i want the EVP controls to always be visible and the others - grip zones and Hand poser and so on, to
    // extend out downwards ... as low as the screen allowes"): the status, the fly strip, the tab row and the timeline stay on
    // top; the open tab's page hangs below them, as tall as it needs, and the window's height follows it (FitHeight), never
    // past the bottom of the screen. Smaller than its content, the window scrolls like any other ("or introduce sliders at
    // the bottom and right hand side, like normal windows do").
    // 2026-12-17 (RE8-166): the camera row of its own under the top row (CamRow.cs); the tabs and everything under them 32 lower
    const int FLY_Y = 28, PAD_Y = 62, CAM_Y = 96, TABS_Y = 128, ROW_H = 28, TIMELINE_Y = 160, TIMELINE_H = MOVES_Y + 32 + HAND_H + 6, PAGE_Y = TIMELINE_Y + TIMELINE_H + 6;
    const int PAGE_SHORT = 44, PAGE_MOVES = 102;
    // 2026-12-11 (RE8-113, Tefa: "can you now build the other tabs into the app"): the tabs of the one-app plan, in its
    // order; each tab's number has a name, so a tab added in the middle moves nothing by hand
    // (2026-12-11, RE8-132: the Moves tab is gone: its controls are in the timeline band, above every tab)
    const int TAB_ZONES = 0, TAB_POSES = 1, TAB_WEAPON = 2, TAB_HOLSTERS = 3, TAB_TIMINGS = 4, TAB_FREEZE = 5, TAB_BODY = 6, TAB_COLLISION = 7, TAB_GAME = 8;
    const int TAB_W = 100, TAB_STEP = 104;
    static readonly string[] TABS = { "Grip zones", "Hand poses", "Weapon", "Holsters", "Timings", "Freeze", "Body", "Collision", "Game", "Spheres" };
    static readonly string[] TAB_LATER = { null, null, null, null, null, null, null, null, null, null };
    static readonly string[] TAB_HELP = {
        "GRIP ZONES: where the left hand takes hold of the gun. Pick a zone: the held hand goes onto it and its sphere lights; move and size it to the millimetre.",
        "HAND POSES: the fingers of the hand at a spot of the gun (the magazine, the slide, the grip, the trigger pulled), X Y Z per joint, written into Hand Poser's per-gun files: for this gun, or for every gun.",
        "WEAPON: the weapon in the right hand: aim it down / up, left / right, roll it, move it in the hand, and its size; for this weapon or for all weapons (Weapon Poser's numbers).",
        "HOLSTERS: where the holster spots sit on the body, each with its yellow sphere: the ammo pouch at the left hip now; each gun holster gets its row when it comes back.",
        "TIMINGS: FIRE: the next shot held on its first frame, then stepped frame by frame on its own slider (the slide, the hands riding the gun). PLAY SLOW: the next shot plays with the whole game slowed (5 to 100 %), so the muzzle flash is seen too. The recoil kick comes next.",
        "FREEZE: hold the left, the right or both controllers still (Hand Freeze), so a hand can be posed without it drifting.",
        "BODY: the body's own sizes (Body Poser): each arm part longer or shorter, thicker or thinner, bigger or smaller; the hands' size; the legs' thickness. One body for every weapon; the hands stay on the controllers.",
        "COLLISION: the shapes the hands bump into (the hand wall): on / off, their sizes, shown as spheres.",
        "GAME: every value the running game's own part offers through the MCP Game Bridge, in groups, each with the game's own sentence; step the ones it lets be set. Works with any game that carries the bridge (The Darkness's port does).",
        "SPHERES: collision spheres one at a time: pick a category (a finger, the hand, the forearm, the gun), create a sphere in it, name it, and tune that one sphere: its place, size, length, angle, and its nodes (small spheres joined to it that shape its surface). Each category has its own colour; the picked sphere is white.",
    };
    static readonly string[] TAB_KEYS = { "zones", "poses", "weapon", "holsters", "timings", "freeze", "body", "collision", "game", "spheres" };
    SkinLabel tabNotYet;
    // a game part that lists its tabs answers only those; one that lists none (Village's) answers all
    bool TabAnswered(int n) { return !state.Alive || state.Tabs == null || state.Tabs.Contains(TAB_KEYS[n]) || TAB_KEYS[n] == "game" || (TAB_KEYS[n] == "spheres" && state.Tabs.Contains("collision")); }
    void TabCover() {
        if (middle == null) return;
        bool ok = TabAnswered(tabNow);
        if (tabNotYet == null) {
            tabNotYet = Label("", 20, 0, 1300, 22, Term.Warn, root);
            tabNotYet.Font = Term.F(10f);
        }
        tabNotYet.Top = middle.Top + 10;
        string t = link.GameName + "'s part does not answer the " + TABS[tabNow] + " tab yet (its port is under way: docs/PORTING.md). The Game tab reaches its own values meanwhile.";
        if (!ok && tabNotYet.Text != t) tabNotYet.Text = t;
        if (tabNotYet.Visible == ok) tabNotYet.Visible = !ok;
        if (middle.Visible != ok) middle.Visible = ok;
        for (int i = 0; i < tabButtons.Count; i++) tabButtons[i].ForeColor = TabAnswered(i) || i == tabNow ? Term.Ink : Term.Dim;
    }
    readonly List<SkinButton> tabButtons = new List<SkinButton>();
    readonly List<SkinPanel> tabPages = new List<SkinPanel>();
    readonly List<int> pageHeights = new List<int>();      // each tab's page height as it last said (SetPageHeight)
    SkinPanel root, middle;
    SkinButton themeButton;
    void NextTheme() {
        var from = Term.Now; var to = from.Next();
        Term.Use(to); Term.Kit();
        Theme.Recolour(this, from, to);
        if (helpTip != null) { helpTip.Close(); helpTip = null; }
        themeButton.Text = "THEME";   // 2026-12-14: the name in its help only (room on the top row for GAME MENUS)
        to.Keep();
        zoneShown = null; tuneShown = null;
        Refresh2();
    }
    SkinLabel tabTitle;
    int tabNow;

    void Build() {
        Terminal();
        root = new SkinPanel { Dock = DockStyle.Fill, AutoScroll = true };
        Controls.Add(root);
        root.AutoScrollMinSize = new Size(CW, CH);

        // ---- 1. the status ----
        status = Label("", 10, 5, CW - 20 - 106, 20, Term.Dim, root);   // 2026-12-16: HANDS UP sits right of it
        status.Font = Term.F(9.5f); status.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        Say(status, "What the game says now: the gun in hand, where the magazine is, whether the left hand is held by a move, whether the camera flies.");

        // ---- 2. the fly strip ----
        // 2026-12-13 (Tefa: "please make these actual buttons not just small tick marks for FLY AROUND, LEFT HAND and RIGHT
        // HAND"): three lit buttons, one at a time. LEFT / RIGHT HAND (RE8-137, RE8-142): the mouse moves the robot's hand.
        flyBox = Small("FLY AROUND", 10, FLY_Y, 92, FlyAround, root, "FLY AROUND (key F, from this window or the game): the camera leaves Ethan's head and flies on its own; Ethan and the hands stay where they are.\n\nOn the game's picture (the same everywhere in this app): MIDDLE button held + move = turn the camera; the wheel = nearer / further; LEFT button held + move = across and in depth (level); RIGHT button held + move = up / down and left / right. LEFT and RIGHT move the LIT thing: the hand (LEFT / RIGHT HAND), the open zone (Grip zones tab), the picked zone sphere (Collision tab); with FLY AROUND lit, the camera. Shift faster, Ctrl finer.\nKeys (this window in front): W A S D move, Z lower, X higher; Shift faster, Ctrl finest.\nLEFT HAND / RIGHT HAND leave the camera where it is; only MOVE AROUND (or F) brings it back to Ethan.\n\nMOVE AROUND = PLAYING: click into the game, then W A S D walk Ethan and the mouse turns him and looks up and down. Esc (or Alt+Tab) gives the mouse back.");
        // 2026-12-18 (Tefa: "Working this way, FLY AROUND is not needed anymore. if possible then assign F1, F2 and so on to these
        // buttons"): FLY AROUND is hidden (kept for the code that lights it); with nothing lit the mouse flies the camera, and
        // MOVE AROUND clicked while lit flies it again. F1 .. F5 press the five buttons (HotKey, MainWindow.cs).
        flyBox.Visible = false;
        string handHelp = " ; the camera stays where it is, and keeps flying. To try how near a zone the hand must come.\n\nOn the game's picture: LEFT button held + move = the hand left / right and ahead / back (level); RIGHT button held + move = left / right and up / down; Alt + MIDDLE button held + move = turn the hand. The MIDDLE button alone still turns the camera, the wheel zooms, W A S D Z X fly. Shift faster, Ctrl finer.\nClick again to give the LEFT and RIGHT buttons back to the camera.";
        handBox = Small("F1 LEFT HAND", 10, FLY_Y, TopW("F1 LEFT HAND", 110), () => SetHandMode(handMode == 1 ? 0 : 1), root, "LEFT HAND (F1): the mouse moves the robot's LEFT hand" + handHelp);
        rightHandBox = Small("F2 RIGHT HAND", handBox.Right + 4, FLY_Y, TopW("F2 RIGHT HAND", 118), () => SetHandMode(handMode == 2 ? 0 : 2), root, "RIGHT HAND (F2): the mouse moves the robot's RIGHT hand, and the gun in it" + handHelp);
        // 2026-12-13 (Tefa: "a 4th button that says MOVE AROUND, and that is the only one that puts the camera back on Ethan's
        // shoulders"; "a button on the top row that puts ammo in ethan's hand" [RE8-143])
        // 2026-12-18 (Tefa: "F3 twice needs to be on the button as MOVE/FLY"; then "F3 has to be fly first, then press again to move")
        moveAroundBox = Small("F3 FLY/MOVE", rightHandBox.Right + 4, FLY_Y, TopW("F3 FLY/MOVE", 126), MoveAround, root, "FLY/MOVE (F3). First press = FLY: the camera leaves Ethan's head and the mouse flies it (MIDDLE button turns, the wheel zooms, LEFT / RIGHT buttons move it, W A S D Z X fly); a lit hand or GAME MENUS lets go.\nPressed again = MOVE: the camera goes back into Ethan's head and the mouse is the game's again: click into the game, then W A S D walk and the mouse turns him. Esc (or Alt+Tab) gives the mouse back.");
        // 2026-12-14 (Tefa: "a 5th tab along the top called GAME MENUS, that's when the robot lets go of every hold and i can just
        // freely navigate menus") [RE8-145]: the robot's hands stop (the game listens to the keyboard again), every button let go
        gameMenusBox = Small("F4 GAME MENUS", moveAroundBox.Right + 4, FLY_Y, TopW("F4 GAME MENUS", 118), GameMenus, root, "GAME MENUS (F4): the robot lets go of everything and its hands stop, the camera stays where it is (MOVE AROUND brings it back to Ethan) and the keys and mouse are the game's own: drive the game's menus freely. Any of the other buttons (or AMMO, HAND ON, a HELD / PRESS button) brings the robot's hands back.");
        handsUpButton = Button("HANDS UP", CW - 10 - 100, 2, 100, FLY_Y - 4, HandsUp, root);
        handsUpButton.Font = Term.F(9f); handsUpButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        Say(handsUpButton, "HANDS UP: the robot's hands back in the gun hold (the gun low and close in front of you, the left hand by your side), every button let go; started again if GAME MENUS stopped them. The camera stays where it is.");
        ammoButton = Small("F5 AMMO", gameMenusBox.Right + 4, FLY_Y, TopW("F5 AMMO", 74), AmmoTrip, root, "AMMO (F5): the robot's left hand goes to the ammo pouch, takes a magazine or shells (LG HELD goes on), and comes back in front of you. LG HELD off (Hand poses tab) lets go of it.");
        // 2026-12-17 (RE8-166): Look: gun / Look: hand / the two round buttons / To head moved to the camera row (CamRow.cs)
        // 2026-12-18 (Tefa, of LG HELD ... RT PRESS: "this has to be part of the top part of the app that is always on"): the
        // robot's controller buttons, a row of their own under the top row (they were on the Hand poses tab)
        BuildPadButtons(root, 10, PAD_Y);
        BuildCamRow(root, CAM_Y);
        helpButton = Small("HELP && INFO", CW - 10 - 150 - 6 - 116, FLY_Y, 116, ToggleHelp, root, "HELP & INFO: while on, whatever is under the pointer says what it does, here, left of the pointer. Click again for off.\n\nTHE KEYS (with this window or the game in front):\nF = FLY on / off.\n1 2 3 ... 0 = open that zone of the gun in hand (each gun has its own).\n   To set one: open a zone (Grip zones tab), press Ctrl + the number. Its row then shows [number].\nQ = minus, E = plus on every slider whose box is ticked (held: over and over, no pause).\n   To use: tick the box left of a slider (the frame slider, a zone's sliders); tick several to move them together.\nFLY on: W A S D, Z lower, X higher; mouse: right button turn, left button ahead / back and left / right, middle button slide left / right and up / down, wheel nearer / further.\nFLY off: click into the game to play: W A S D walk, the mouse turns; Esc (or Alt+Tab) gives the mouse back.\n\nSAVES: SAVE SETUP keeps the gun in hand only; each gun also saves itself a moment after every change.");
        helpButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        // 2026-12-06, Tefa: "a save button next to HELP & INFO, so i can actually save this setup as a file that the app recognizes"
        var saveButton = Small("SAVE SETUP", helpButton.Left - 6 - 110, FLY_Y, 110, SaveSetup, root, "SAVE SETUP: the GUN IN HAND's tuning only (its moves and key frames, its grip zones, the hand's holds on it) into one file in that gun's own folder, a name of your choice.\nEvery gun also keeps an automatic save of its own, written a moment after each change here. Other guns are never in a gun's save.");
        saveButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        var loadButton = Small("LOAD SETUP", saveButton.Left - 6 - 110, FLY_Y, 110, () => LoadSetup(null), root, "LOAD SETUP: put one gun's save back; ONLY that gun changes, every other gun's tuning stays as it is. The game takes it within a second.\nWhat that gun had is kept first in its folder's before-load. Also: a double click on a save, or dropping it on this window.");
        loadButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        // 2026-12-06 (Tefa: "different colour themes for the app ... and a button for it next to load setup")
        themeButton = Small("THEME", loadButton.Left - 6 - 70, FLY_Y, 70, NextTheme, root, "THEME: the window's colours (now: " + Term.Now.Name + "). Each click: the next theme (Terminal green, Fallout amber, Nord, Dracula, Gruvbox, Catppuccin, Village), kept for next time.\nAll are well-known dark palettes made to be easy on the eyes; pick by feel.");
        themeButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        // 2027-01-01 (RE8-371, Games.cs; Tefa: "choose the game from the list or it recognizes the game that is running, and works in
        // the background with using hotkeys if needed")
        gameButton = Small("GAME: none", themeButton.Left - 6 - 190, FLY_Y, 190, PickGame, root, "GAME: the game this window works with. Click: every game found, the running ones marked; pick one, or 'Follow the running game' to let the window take whichever runs (its old habit).\n\nA game built on the shared game half announces itself and shows here with nothing written into this app for it.");
        gameButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        behindButton = Small("Stay Behind", gameButton.Left - 6 - 104, FLY_Y, 104, ToggleBehind, root, "STAY BEHIND: lit = this window never takes the front from the game (for a headset, and for a game that pauses or goes quiet when it loses the front).\n\nWith the game in front everything still answers by key: F flies the camera, W A S D Z X move it, 1..0 open the gun's zones (Ctrl + a number sets one), Q / E step the ticked sliders, F1..F5 press the top row.\n\nWhat it costs: a flat game in front reads the mouse itself while the camera flies. Unlit, the window takes the front while flying, as before.");
        behindButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        // 2026-12-18 (Tefa: "please rename this to Sort Layout - which then places the game window to the left and this to the right")
        arrangeButton = Small("Sort Layout", CW - 10 - 150, FLY_Y, 150, Arrange, root, "SORT LAYOUT: the game's window to the left edge, this window right of it and as wide as the room there, the simulator's preview under it. Nothing is brought to the front.");
        arrangeButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;

        // ---- 3. the tab's name and the gun, then the tab row ----
        tabTitle = Label("", 10, TABS_Y + 4, 250, 22, Term.Ink, root);
        tabTitle.Font = Term.Bold(11f);
        Say(tabTitle, "The open tab, and the gun in hand (read from the game).");
        middle = new SkinPanel { Location = new Point(10, PAGE_Y), Size = new Size(CW - 20, PAGE_MOVES) };
        middle.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        root.Controls.Add(middle);
        for (int i = 0; i < TABS.Length; i++) {
            int n = i;
            var b = Small(TABS[i], 266 + i * TAB_STEP, TABS_Y, TAB_W, () => ShowTab(n), root, TAB_HELP[i]);
            tabButtons.Add(b);
            var page = new SkinPanel { Dock = DockStyle.Fill, Visible = false, Tint = Term.BoxTint };
            middle.Controls.Add(page);
            tabPages.Add(page);
            pageHeights.Add(TAB_LATER[i] != null ? PAGE_SHORT : PAGE_MOVES);
            if (TAB_LATER[i] != null) Label("Not built yet. " + TAB_LATER[i], 10, 10, 1200, 22, Term.Dim, page).Font = Term.F(9.5f);
        }
        BuildZonesTab(tabPages[TAB_ZONES]);
        BuildPosesTab(tabPages[TAB_POSES]);      // 2026-12-11: the Hand poses tab (RE8-113 V2, TabPoses.cs)
        BuildWeaponTab(tabPages[TAB_WEAPON]);    // 2026-12-11: the Weapon tab (RE8-113 V3, TabWeapon.cs)
        BuildFireTab(tabPages[TAB_TIMINGS]);     // 2026-12-09: FIRE (RE8-110 step a, TabFire.cs)
        BuildHolstersTab(tabPages[TAB_HOLSTERS]);   // 2026-12-11: the holster spots (RE8-113 V4, TabHolsters.cs)
        BuildFreezeTab(tabPages[TAB_FREEZE]);    // 2026-12-11: Hand Freeze's buttons (RE8-113 V6, TabFreeze.cs)
        BuildBodyTab(tabPages[TAB_BODY]);        // 2026-12-11: Body Poser (RE8-112 = RE8-113 V7, TabBody.cs)
        BuildCollisionTab(tabPages[TAB_COLLISION]);
        BuildSpheresTab(tabPages[TAB_SPHERES]);   // 2026-12-22 (RE8-219, TabSpheres.cs): named collision spheres, one at a time
        BuildGameTab(tabPages[TAB_GAME]);        // 2026-12-11 (DRK-039): the game's own values through its bridge (TabGame.cs)   // 2026-12-11: the hand wall's settings (TabCollision.cs)

        // ---- 5. the timeline ----
        var timeline = new SkinPanel { Location = new Point(10, TIMELINE_Y), Size = new Size(CW - 20, TIMELINE_H), Tint = Term.BoxTint };
        timeline.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        root.Controls.Add(timeline);
        moveButton = Small("Magazine insert", 8, 6, 150, StartMove, timeline, "MAGAZINE INSERT: the magazine leaves the gun into the left hand and the hand is put on the move's FIRST frame (the magazine at the mouth of the well). Then step through it.");
        letGoButton = Small("LET GO", 162, 6, 84, LetGo, timeline, "LET GO: the magazine is seated with its own rounds and the left hand is the controller's again.");
        firstButton = Small("FIRST", 262, 6, 70, () => SetStep(0), timeline, "FIRST: the move's first frame (the magazine at the mouth of the well). It is always a key; tune it with the buttons under the slider.");
        backButton = Small("◀ step back", 336, 6, 104, () => SetStep(link.Step - 1), timeline, "One frame back.");
        onButton = Small("step on ▶", 444, 6, 104, () => SetStep(link.Step + 1), timeline, "One frame on.");
        lastButton = Small("LAST", 552, 6, 70, () => SetStep(Link.STEPS), timeline, "LAST: the move's last frame (the magazine seated). It is always a key; tune it with the buttons under the slider.");
        frameLabel = Label("frame 0 / 60", 634, 11, 180, 20, Term.Ink, timeline);
        frameLabel.Font = Term.F(10f);
        Say(frameLabel, "The frame the move stands on, of 60 even steps, and whether it is a key frame.");
        prevKeyButton = Small("◀ key", 818, 6, 70, () => JumpKey(-1), timeline, "To the key frame before this frame.");
        nextKeyButton = Small("key ▶", 892, 6, 70, () => JumpKey(+1), timeline, "To the key frame after this frame.");
        frameTick = new SkinCheckBox { Location = new Point(8, 56), Size = new Size(22, 22), BackColor = Color.Transparent };
        timeline.Controls.Add(frameTick);
        Say(frameTick, "TICK: Q steps the frame back, E on (held: over and over, no pause), with this window or the game in front.");
        marks = new KeyMarks { Location = new Point(32, 36), Size = new Size(CW - 20 - 40, 9), Steps = Link.STEPS };
        marks.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        marks.Picked += at => { SetStep(at); Select("key", at.ToString()); };
        timeline.Controls.Add(marks);
        Say(marks, "THE KEY FRAMES: a mark per key, over its place on the slider. Click one to go to it; amber = the key the slider stands on.\nThe move runs straight from key to key.");
        slider = new FancySlider { Location = new Point(32, 44), Size = new Size(CW - 20 - 40, 44), Minimum = 0, Maximum = Link.STEPS, SmallChange = 1, LargeChange = 5 };
        slider.LeftText = "AT THE MOUTH"; slider.RightText = "SEATED";
        slider.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        slider.ValueChanged += (s, e) => { if (slider.Value != link.Step) SetStep(slider.Value); };
        timeline.Controls.Add(slider);
        Say(slider, "THE SLIDER: drag through the move. The mouse wheel or the arrow keys on it move one frame.");

        BuildMovesTab(timeline);              // 2026-12-11 (RE8-132): HOLD, the keys, the finish flag, the six nudges: always there
        BuildFace(timeline);                  // 2026-12-09: the VR face and the controller buttons (RE8-113 V1, Face.cs)
        ShowTab(TAB_ZONES);
        Refresh2();
    }

    // the whole window in the terminal look
    void Terminal() {
        Term.Kit();
        BackColor = Term.Back; ForeColor = Term.Ink;
        Font = Term.F(10f);
    }

    // 2026-12-18 (RE8-189, Tefa: "each group of buttons clearly apart: a box round it or bigger gaps"): a wider gap between
    // groups, a thin upright line in the middle of it (the theme's edge colour)
    const int GROUP_GAP = 26;
    Panel Divider(Control parent, int x, int y) {
        var d = new Panel { Location = new Point(x, y + 4), Size = new Size(2, ROW_H - 8), BackColor = Term.Edge };
        parent.Controls.Add(d);
        return d;
    }
    // a button as wide as its words need (the font's own width), never narrower than it was
    static int TopW(string text, int least) { return Math.Max(least, TextRenderer.MeasureText(Term.Title(text), Term.F(9.5f)).Width + 16); }
    SkinButton Small(string text, int x, int y, int w, Action click, Control parent, string help) {
        var b = Button(text, x, y, w, ROW_H, click, parent);
        b.Font = Term.F(9.5f);
        Say(b, help);
        return b;
    }

    void ShowTab(int n) {
        tabNow = n;
        for (int i = 0; i < tabPages.Count; i++) {
            tabPages[i].Visible = i == n;
            tabButtons[i].BackColor = i == n ? Term.Lit : Term.ButtonBack;
            tabButtons[i].ForeColor = TAB_LATER[i] == null || i == n ? Term.Ink : Term.Dim;
        }
        Title();
        TabCover();
        FitHeight();
    }

    // a tab says how tall its page is now (a row opened or closed); the window follows when that tab is open
    void SetPageHeight(int tab, int h) {
        if (tab < 0 || tab >= pageHeights.Count || pageHeights[tab] == h) return;
        pageHeights[tab] = h;
        if (tab == tabNow) FitHeight();
    }

    // the page as tall as the open tab needs; the window as tall as that, but never past the bottom of the screen (then it
    // scrolls); the width is left as it is (Tefa sets it, or "Game left, app right")
    void FitHeight() {
        if (middle == null || pageHeights.Count == 0) return;
        int h = PageNeed(pageHeights[tabNow]);          // 2026-12-20 (RE8-191): wrapped rows make a page taller (Reflow.cs)
        middle.Height = h;
        int need = PageY + h + 8;
        root.AutoScrollMinSize = new Size(Narrow ? wrapWidth : CW, need);
        var area = Screen.FromControl(this).WorkingArea;
        int chrome = Height - ClientSize.Height;
        int room = Math.Max(CH, area.Bottom - Top - chrome);
        int ch = Math.Min(need, room);
        if (ClientSize.Height != ch) ClientSize = new Size(ClientSize.Width, ch);
    }

    // 2026-12-26 (EVP-T-009): the gun in hand by its name (the game sends it; else the setup name, else its number)
    string GunWords { get { return !string.IsNullOrEmpty(state.GunName) ? state.GunName : state.Gun > 0 ? Setup.GunName(state.Gun) : "gun " + state.Gun; } }
    // "the LEMI", and never "the the pistol" (a name that brings its own "the": Silent Hill 2's)
    static string The(string name) { return name.StartsWith("the ", StringComparison.OrdinalIgnoreCase) ? name : "the " + name; }
    void Title() {
        if (tabTitle == null) return;
        string gun = !state.Alive ? "no game" : state.Gun == 0 ? "no gun" : GunWords.ToUpperInvariant();
        string t = TABS[tabNow].ToUpperInvariant() + "  ·  " + gun;
        if (tabTitle.Text != t) tabTitle.Text = t;
    }
}
