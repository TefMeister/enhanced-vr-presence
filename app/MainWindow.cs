// MainWindow.cs -- Enhanced VR Presence: what the window DOES (the link, the fly camera, the buttons' work, the tick). How it
// looks: Shell.cs (the bands and the tabs, step 2a, 2026-12-06) and one Tab*.cs per tab.
// Step 1 (the proof, 2026-12-05) was a bare window: One move ("Magazine insert" for
// the LEMI) on a slider, puppet mode on and off, and the fly camera. Nothing in it moves by itself (the family rule:
// no animations in a helper window); it is made for the monitor, mouse and keyboard, no headset worn.
//
// Tefa, 2026-12-05: "button press puts the player hands on the very first frame of the animation - for example the very
// bottom of the mag insert where every next frame pushes it further into the chamber. and the slider ends with the
// animation's last frame and i can move through the animation frame by frame or by moving the slider".
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class MainWindow : Form {
    bool gameGiven;   // --game named the folder: never follow another running game
    const int TICK_MS = 16, READ_EVERY_TICKS = 12;   // the fly camera 60 times a second; the state five times (the "still here" file: Link.StartBeat)
    readonly Link link = new Link();
    readonly FlyCam cam = new FlyCam();
    readonly Timer timer = new Timer();
    GameState state = new GameState();
    int ticks;
    bool leaving;                       // FLY is going off: the camera flies home first, then the switch goes off

    SkinLabel status, frameLabel;
    SkinCheckBox puppetBox;
    SkinButton flyBox, handBox, rightHandBox, moveAroundBox, gameMenusBox, ammoButton;  // 2026-12-13: lit buttons (were tick boxes)
    int handMode;                            // the mouse moves the robot's hand: 0 none, 1 left (RE8-137), 2 right (RE8-142)
    SkinButton moveButton, firstButton, lastButton, backButton, onButton, letGoButton;
    SkinButton arrangeButton, handsUpButton;   // (Look: gun / hand, the round buttons, To head: the camera row, CamRow.cs)
    const double RIGHT_IS = -1;            // "right" on the buttons = the gun's own x going DOWN (Tefa, 2026-12-06: "plus has to go right, minus left")
    readonly SkinButton[] tuneButtons = new SkinButton[6];
    SkinLabel tuneLabel;
    SkinButton keyHereButton, removeKeyButton, prevKeyButton, nextKeyButton, finishButton, noFinishButton;
    int finishNow = -1;                    // the move's finish mark as tracks.json has it (read with the keys)
    KeyMarks marks;
    System.Collections.Generic.List<TrackKey> keysNow;   // the move's key frames as tracks.json has them (read five times a second and after every change here)
    readonly Input input = new Input();     // the keys and the mouse, on a thread of their own (Input.cs)
    double[] playHead;                      // the simulator's head as play mode last put it (x y z, yaw and pitch in degrees)
    int playTurnedAt = -1000;
    double[] playStick = { 0, 0 };
    FancySlider slider;

    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd, out RECT r);
    delegate bool EnumProc(IntPtr hwnd, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder name, int max);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    const uint SWP_NOSIZE = 1, SWP_NOZORDER = 4, SWP_NOACTIVATE = 0x10;

    // --quiet: the window opens without taking the keyboard from whatever is in front (the tests; a helper never steals focus)
    readonly bool quiet;
    protected override bool ShowWithoutActivation { get { return quiet; } }

    public MainWindow(string gameArg, bool quiet, string setupArg = null) {
        this.quiet = quiet;
        Text = "Enhanced Virtual Presence";
        ClientSize = new Size(CW, CH);
        StartPosition = FormStartPosition.Manual;
        var area = Screen.PrimaryScreen.WorkingArea;
        Location = new Point(area.Right - Width - 8, area.Top + 8);
        KeyPreview = true;
        Term.Use(Theme.Saved());            // the colour theme last picked (Themes.cs)
        Backdrop.Init(this, "", Term.Back);   // no picture behind the panels (the terminal look); the icon is the window's own
        try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
        gameGiven = Link.LooksLikeGame(gameArg);
        link.Use(gameGiven ? gameArg : Link.FindGame());
        Build();
        link.EnsureTracks();
        ReadKeys();
        link.Say();
        timer.Interval = TICK_MS;
        timer.Tick += (s, e) => Tick();
        timer.Start();
        link.StartBeat();
        input.Post = a => { try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); } catch (InvalidOperationException) { } };
        // RE8-182 (2026-12-18): one layout everywhere: MIDDLE turns, the wheel zooms, LEFT / RIGHT move the lit button's thing
        // or the camera (MouseTarget.cs)
        input.Look = MouseLook;
        input.Pan = MouseLeft;
        input.Slide = MouseRight;
        input.Wheel = MouseWheelZoom;
        input.Touched = TakeFrontIfMay;   // 2027-01-01 (RE8-371): not while STAY BEHIND is on
        LoadBehind();
        input.HotKey = HotKey;
        input.Release = () => { TakeFront(); Notice("the mouse is yours again: click into the game to play on"); };
        // (step 2d's left click picking a part is off: Tefa, 2026-12-06: "it's making things worse ... changes things when i
        // don't want them to". Pick.cs is kept, not wired.)
        input.Start();
        FormClosing += (s, e) => { FreezeClosing(); CloseDown(); };
        // setups: dropped on the window, given on the command line (a double click on one), or handed over by a second start
        AllowDrop = true;
        DragEnter += (s, e) => { if (DroppedSetup(e) != null) e.Effect = DragDropEffects.Copy; };
        DragDrop += (s, e) => { string f = DroppedSetup(e); if (f != null) LoadSetup(f); };
        Handoff.Take();                                   // a request left from before this copy started is old
        Setup.Register(Application.ExecutablePath);
        if (setupArg != null) Shown += (s, e) => LoadSetup(setupArg);
        StartLog.Say("window built; game folder " + (link.GameFolder != null ? link.GameName : "none found yet"));   // F-483
        Shown += (s, e) => { StartLog.Say("window shown"); ReflowIfNeeded(); };
        Resize += (s, e) => ReflowIfNeeded();   // 2026-12-20 (RE8-191): narrower than the design: the rows wrap (Reflow.cs)
    }

    // ---- step 2d: a left click on the game's own window picks the part under it (Pick.cs) ----------------------------------
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd, out RECT r);
    [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; }
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hwnd, ref PT p);
    void PickAt(IntPtr window, int sx, int sy) {
        var name = new System.Text.StringBuilder(64); GetClassName(window, name, 64);
        if (name.ToString() != "via") { Notice("PICK: click on the game's own window (the simulator's preview is not worked out)"); return; }
        RECT c; if (!GetClientRect(window, out c) || c.R <= 0 || c.B <= 0) return;
        var tl = new PT(); ClientToScreen(window, ref tl);
        double fx = (sx - tl.X) / (double)c.R, fy = (sy - tl.Y) / (double)c.B;
        double[] o, d;
        if (!Pick.Ray(state.CamW, fx, fy, out o, out d)) return;
        var t = Pick.Best(Pick.Things(state), o, d);
        if (t == null) { Notice("PICK: nothing there (a zone, the gun, a hand or the magazine)"); return; }
        if (t.Kind == "zone") { PickZone(t.Id); Notice("PICKED: the " + Zones.Label(t.Id) + " zone"); return; }
        Select(t.Kind, t.Id);
        Notice("PICKED: " + (t.Kind == "hand" ? "the " + t.Id + " hand" : t.Kind == "mag" ? "the magazine" : "the gun") + " (its tab comes with a later step)");
    }

    // ---- Q (-) and E (+): every TICKED slider of what is open (Tefa 2026-12-06: "Q and E are for Q(-) and E(+) for the sliders
    // that have tickmarks in the selected category - like with hand poser app in VR and RS left and RS right on the motion
    // controllers. holding them down repeate presses it without a pause in between. the frame slider for EVP also needs a
    // checbox for it"). With this window or the game in front; one step at once, then one every NUDGE_EVERY_TICKS while held.
    const int NUDGE_EVERY_TICKS = 3;          // about 20 steps a second
    int nudgeAt = -1000;
    bool nudgeTold;
    SkinCheckBox frameTick;
    void NudgeTick() {
        bool q = input.IsHeld(0x51), e = input.IsHeld(0x45);   // (the hook keeps Q / E from the others, so it keeps their state too)
        if (q == e || !(input.OursInFront() || input.GameInFront())) { nudgeAt = -1000; nudgeTold = false; return; }
        if (ticks - nudgeAt < NUDGE_EVERY_TICKS) return;
        nudgeAt = ticks;
        int sign = e ? 1 : -1;
        bool any = false;
        if (frameTick != null && frameTick.Checked && link.Puppet && link.Move != "") { SetStep(link.Step + sign); any = true; }
        if (zonePicked != "" && tabNow == TAB_ZONES)
            for (int a = 0; a < zoneTicks.Length; a++) if (zoneTicks[a] != null && zoneTicks[a].Checked) { ZoneStep(a, sign); any = true; }
        if (fireTick != null && fireTick.Checked && tabNow == TAB_TIMINGS && state.FireState == "held") { FireStep(sign); any = true; }
        if (tabNow == TAB_HOLSTERS && pouchOpen) for (int i = 0; i < pouchTicks.Length; i++) if (pouchTicks[i] != null && pouchTicks[i].Checked) { PouchStep(i, sign); any = true; }
        if (tabNow == TAB_TIMINGS) for (int i = 0; i < kickTicks.Length; i++) if (kickTicks[i] != null && kickTicks[i].Checked) { KickStepBy(i, sign * (i == 2 ? 1.0 : 0.1) * (Down(Keys.ShiftKey) ? 5 : 1)); any = true; }
        if (tabNow == TAB_BODY) for (int i = 0; i < bodyTicks.Length; i++) if (bodyTicks[i] != null && bodyTicks[i].Checked) { BodyStep(i, sign); any = true; }
        if (tabNow == TAB_COLLISION) for (int i = 0; i < wallTicks.Length; i++) if (wallTicks[i] != null && wallTicks[i].Checked) { WallStep(i, sign); any = true; }
        if (tabNow == TAB_WEAPON) for (int i = 0; i < aimTicks.Length; i++) if (aimTicks[i] != null && aimTicks[i].Checked) { AimStep(i, sign); any = true; }
        if (tabNow == TAB_POSES) for (int i = 0; i < poseTicks.Length; i++) if (poseTicks[i] != null && poseTicks[i].Checked) { PoseStep(i, sign * (Down(Keys.ShiftKey) ? 5.0 : 1.0)); any = true; }
        if (HandNudge(sign)) any = true;   // 2026-12-16: the hand band, on every tab
        if (!any && !nudgeTold) { nudgeTold = true; Notice("Q / E: tick the box beside a slider first (the frame slider, or a zone's sliders)"); }
    }

    // ---- FLY off: W A S D and the mouse play Ethan (Play.cs) -------------------------------------------------------------
    void PlayStick(double x, double y) {
        if (x == playStick[0] && y == playStick[1]) return;
        playStick = new[] { x, y };
        RobotStick.Left(x, y);
    }
    void PlayTick() {
        var s = input.Stick();
        PlayStick(s[0], s[1]);
        double tyaw, tpitch;
        if (!input.TakeTurn(out tyaw, out tpitch)) return;
        if (playHead == null || ticks - playTurnedAt > 30) playHead = Link.HeadNow();   // the head as it stands, after a pause
        if (playHead == null) return;
        playHead[3] += tyaw;
        playHead[4] = Math.Max(-Input.PITCH_MAX, Math.Min(Input.PITCH_MAX, playHead[4] + tpitch));
        Link.Head(playHead[0], playHead[1], playHead[2], playHead[3], playHead[4]);
        playTurnedAt = ticks;
    }

    // ---- setups (Setup.cs) ----------------------------------------------------------------------------------------------
    string notice; int noticeUntil;
    void Notice(string text) { notice = text; noticeUntil = ticks + 60 * 8; Refresh2(); }
    static string DroppedSetup(DragEventArgs e) {
        var files = e.Data.GetData(DataFormats.FileDrop) as string[];
        return files != null && files.Length == 1 && files[0].EndsWith(Setup.EXT, StringComparison.OrdinalIgnoreCase) ? files[0] : null;
    }
    // saves per gun (Setup.cs): SAVE SETUP keeps the gun in hand's tuning only, in its own folder; LOAD SETUP puts back only the
    // gun a file is for; every change made here is kept in that gun's automatic save a moment later
    void SaveSetup() {
        if (link.DataDir == null || !System.IO.Directory.Exists(link.DataDir)) { Notice("SAVE SETUP: the game's data folder was not found."); return; }
        if (!state.Alive || state.Gun <= 0) { Notice("SAVE SETUP: a gun in hand first: a save holds the tuning of the gun in hand only."); return; }
        int gun = state.Gun;
        string folder = Setup.GunFolder(gun);
        System.IO.Directory.CreateDirectory(folder);
        using (var d = new SaveFileDialog { InitialDirectory = folder, Filter = "Enhanced Virtual Presence setup (*.evpsetup)|*.evpsetup", Title = "Save the " + Setup.GunName(gun) + "'s tuning",
                                             FileName = Setup.GunName(gun) + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm"), DefaultExt = "evpsetup", AddExtension = true, OverwritePrompt = true }) {
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try { string holds = Setup.Save(link.DataDir, gun, d.FileName); Notice("SAVED, " + Setup.GunName(gun) + " only: " + System.IO.Path.GetFileNameWithoutExtension(d.FileName) + " (" + holds + ")"); }
            catch (Exception ex) { Notice("NOT SAVED: " + ex.Message); }
        }
    }
    void LoadSetup(string path) {
        if (link.DataDir == null || !System.IO.Directory.Exists(link.DataDir)) { Notice("LOAD SETUP: the game's data folder was not found."); return; }
        if (path == null) {
            string folder = state.Gun > 0 ? Setup.GunFolder(state.Gun) : Setup.Root;
            System.IO.Directory.CreateDirectory(folder);
            using (var d = new OpenFileDialog { InitialDirectory = folder, Filter = "Enhanced Virtual Presence setup (*.evpsetup)|*.evpsetup", Title = "Load a gun's tuning (only that gun changes)" }) {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                path = d.FileName;
            }
        }
        try {
            int gun = Setup.Load(link.DataDir, path);
            Notice(gun < 0 ? "NOT LOADED: that file is not a setup of this app."
                 : gun == 0 ? "LOADED (an older save for everything, loaded whole): " + System.IO.Path.GetFileNameWithoutExtension(path)
                 : "LOADED, " + Setup.GunName(gun) + " only: " + System.IO.Path.GetFileNameWithoutExtension(path) + " (what it had is kept in its before-load folder)");
            ReadKeys();
            zoneShown = null;
            // 2026-12-26 (EVP-T-017): the game takes the weapon in hand's numbers from aim_live.json first (the fast file),
            // and a load wrote zones.json only: the loaded aim never reached the game until a Weapon slider was touched
            if (state.Gun > 0) { AimLive(Zones.Load(link.DataDir)); aimShown = null; weaponSeenSig = null; }
            if (gun > 0) Setup.Autosave(link.DataDir, gun);
        } catch (Exception ex) { Notice("NOT LOADED: " + ex.Message); }
    }
    // a change made here: the gun in hand's automatic save a moment later (one write after a burst of clicks)
    const int AUTOSAVE_AFTER_TICKS = 90;      // about 1.5 s
    int autosaveAt = -1, autosaveGun;
    readonly System.Collections.Generic.HashSet<int> autosaveSeen = new System.Collections.Generic.HashSet<int>();
    void Changed() { if (state.Gun > 0) { autosaveAt = ticks + AUTOSAVE_AFTER_TICKS; autosaveGun = state.Gun; } }
    void AutosaveTick() {
        if (autosaveAt >= 0 && ticks >= autosaveAt) { autosaveAt = -1; Setup.Autosave(link.DataDir, autosaveGun); }
        // a gun seen for the first time this run gets its automatic save at once (what it has now is kept)
        if (state.Alive && state.Gun > 0 && link.DataDir != null && autosaveSeen.Add(state.Gun)) Setup.Autosave(link.DataDir, state.Gun);
    }

    SkinButton Button(string text, int x, int y, int w, int h, Action click, Control parent) {
        var b = new TermButton { Text = text, Location = new Point(x, y), Size = new Size(w, h), FlatStyle = FlatStyle.Flat, BackColor = Term.ButtonBack, ForeColor = Term.Ink };
        b.FlatAppearance.BorderColor = Term.Edge;
        b.Click += (s, e) => click();
        parent.Controls.Add(b);
        return b;
    }
    SkinLabel Label(string text, int x, int y, int w, int h, Color ink, Control parent) {
        var l = new SkinLabel { Text = text, Location = new Point(x, y), Size = new Size(w, h), ForeColor = ink };
        parent.Controls.Add(l);
        return l;
    }

    // Build() and the bands: Shell.cs; the Moves tab: TabMoves.cs

    // ---- what the buttons do --------------------------------------------------------------------------------------------
    void SetPuppet(bool on) {
        if (!on && link.Puppet && link.Move != "") { LetGo(); return; }
        if (!on && link.Zone != "") { PickZone(""); return; }
        link.Puppet = on;
        if (!on) { link.Lg = false; link.Move = ""; }
        link.Say();
        Refresh2();
    }
    void StartMove() {
        if (BandMove != null) { ZoneHandOn(); return; }   // RE8-140: the open row's part has a move: the band plays that one
        link.UseMagTrack(); ReadKeys();
        if (zonePicked != "") { zonePicked = ""; if (link.DataDir != null) Zones.WriteOpen(link.DataDir, ""); }
        link.Puppet = true; link.Lg = true; link.Move = "mag-insert"; link.Step = 0; link.Zone = "";
        link.Say();
        link.Command("take");
        Refresh2();
    }
    void LetGo() {
        if (PartMoveOn) { ZoneHandFree(); return; }
        if (link.Move != "") link.Command("letgo");
        // the mod seats the magazine on the command; the hand is given back on the next rewrite of the file
        letGoAt = ticks + 20;
        Refresh2();
    }
    int letGoAt = -1;
    const int MIN_W = 1100;
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
    // while flying the game must not be the window in front (it reads the mouse raw then): this window takes the front
    // 2026-12-06 (Tefa: F in the game ticked FLY, "but then i get to rotate ethan left and right without pressing anything"):
    // the game stayed in front and read the mouse itself, because Windows refuses a plain SetForegroundWindow from a program
    // that is not in front. Joining the front window's input for a moment is allowed.
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool attach);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr hwnd);
    void TakeFront() {
        IntPtr front = GetForegroundWindow();
        if (front == Handle) return;
        uint pid, theirs = GetWindowThreadProcessId(front, out pid), mine = GetCurrentThreadId();
        bool joined = theirs != 0 && theirs != mine && AttachThreadInput(mine, theirs, true);
        BringWindowToTop(Handle);
        SetForegroundWindow(Handle);
        if (joined) AttachThreadInput(mine, theirs, false);
    }
    void Zoom(int notches) { cam.Dolly(notches * (Down(Keys.ControlKey) ? FlyCam.WHEEL_FINE_M : FlyCam.WHEEL_M)); }
    // step 2b: the key the slider stands on, 1 mm (Shift: 5 mm) along one of the gun's axes; making and removing keys
    bool OnKey { get { return keysNow != null && keysNow.Exists(k => k.At == link.Step); } }
    void ReadKeys() { keysNow = link.Keys(); finishNow = link.Finish(); tuneShown = null; }
    void SetFinish(int step) {
        if (!link.SetFinish(step)) { Notice("the finish mark could not be written"); return; }
        ReadKeys();
        Changed();
        Notice(step > 0 ? "FINISH FROM frame " + step + ": past it the game pushes the magazine home by itself" : "REMOVE FLAG: the magazine goes in by itself at the well, as before");
        Refresh2();
    }
    void Nudge(int axis, double sign) {
        if (!OnKey) return;
        link.NudgeKey(link.Step, axis, sign * (Down(Keys.ShiftKey) ? 0.005 : 0.001));
        ReadKeys();
        Changed();
        Refresh2();
    }
    void KeyHere() { link.AddKey(link.Step); ReadKeys(); Changed(); Refresh2(); }
    void RemoveKey() { if (link.RemoveKey(link.Step)) PoseKeyGone(link.Step); ReadKeys(); Changed(); Refresh2(); }
    void JumpKey(int way) {
        if (keysNow == null) return;
        var to = way < 0 ? keysNow.FindLast(k => k.At < link.Step) : keysNow.Find(k => k.At > link.Step);
        if (to != null) SetStep(to.At);
    }
    string tuneShown;
    const int RETAKE_AFTER_READS = 3;      // about 0.6 s of "seated" while a move is on
    int lostReads, retakes;
    void SetStep(int step) {
        link.Step = Math.Max(0, Math.Min(Link.STEPS, step));
        link.Say();
        Refresh2();
    }
    // 2026-12-21 (Tefa: "i also need the collision sphere visible/hidden ones"): a show tick box shown as two buttons, VISIBLE and
    // HIDDEN, like the Grip zones' SPHERE VISIBLE / SPHERE HIDDEN. The box stays (hidden) as the one that holds the value and syncs.
    readonly System.Collections.Generic.List<SkinButton[]> showPairBtns = new System.Collections.Generic.List<SkinButton[]>();
    readonly System.Collections.Generic.List<SkinCheckBox> showPairBoxes = new System.Collections.Generic.List<SkinCheckBox>();
    void ShowPair(SkinCheckBox box, Control parent, int x, int y, string what) {
        box.Visible = false;
        var on = Small("SPHERES VISIBLE", x, y, 150, () => { box.Checked = true; LightShowPairs(); }, parent, "SPHERES VISIBLE: " + what + " show in the game.");
        var off = Small("SPHERES HIDDEN", x + 154, y, 150, () => { box.Checked = false; LightShowPairs(); }, parent, "SPHERES HIDDEN: " + what + " go out in the game; they still work, unseen. Picking one does not show them again.");
        showPairBtns.Add(new[] { on, off }); showPairBoxes.Add(box);
        LightShowPairs();
    }
    void LightShowPairs() {
        for (int i = showPairBoxes.Count - 1; i >= 0; i--) {
            if (showPairBoxes[i].IsDisposed) { showPairBoxes.RemoveAt(i); showPairBtns.RemoveAt(i); continue; }
            Lit(showPairBtns[i][0], showPairBoxes[i].Checked); Lit(showPairBtns[i][1], !showPairBoxes[i].Checked);
        }
    }
    static void Lit(SkinButton b, bool on) { var c = on ? Term.Lit : Term.ButtonBack; if (b != null && b.BackColor != c) b.BackColor = c; }

    // ---- RE8-137: the robot's left hand on the mouse (2026-12-13) ----
    const double HAND_M_PER_PIXEL = 0.001, HAND_M_PER_NOTCH = 0.01, HAND_DEG_PER_PIXEL = 0.3;
    double HandScale() { return Down(Keys.ShiftKey) ? 5.0 : Down(Keys.ControlKey) ? 0.2 : 1.0; }
    // 2026-12-13 (Tefa: "when i press LEFT HAND or RIGHT HAND ... the camera goes back to the player view and i need the camera
    // to stay put"): the hand modes leave the camera wherever it is; only MOVE AROUND brings it home
    void SetHandMode(int mode) {
        RobotBack();
        if (mode == handMode) return;
        handMode = mode;
        if (mode > 0 && !(cam.Flying && !leaving)) SetFly(true);   // RE8-182: flying stays on with the hand on the mouse
        Refresh2();
    }
    void FlyAround() { RobotBack(); handMode = 0; mouseTarget = ""; if (!(cam.Flying && !leaving)) SetFly(true); else Refresh2(); }
    // 2026-12-18 (Tefa: "F3 has to be fly first, then press again to move"): from anything else (a hand lit, GAME MENUS, MOVE)
    // the first press flies the camera with nothing lit; pressed while flying with nothing lit, the camera goes home to MOVE
    bool PlainFly { get { return cam.Flying && !leaving && handMode == 0 && !gameMenus; } }
    void MoveAround() {
        bool flyingNow = PlainFly;
        RobotBack(); handMode = 0; mouseTarget = "";
        if (flyingNow) { SetFly(false); return; }
        if (!(cam.Flying && !leaving)) SetFly(true); else Refresh2();
    }

    // ---- RE8-145 GAME MENUS (2026-12-14): the robot's hands stopped, the keys and mouse the game's own ----
    bool gameMenus;
    void GameMenus() {
        if (gameMenus) return;
        handMode = 0; ammoStep = -1;
        if (link.Zone != "" || link.Puppet) { if (link.Move != "") LetGo(); link.Zone = ""; link.Puppet = false; link.Lg = false; link.Say(); }
        for (int i = 0; i < padHeld.Length; i++) padHeld[i] = false;
        padReleaseAt.Clear();
        if (RobotStick.There) {
            foreach (var k in new[] { "lg", "rg", "lt", "rt", "a", "b", "x", "y" }) RobotStick.Button(k, 0);
            RobotStick.Left(0, 0);
            RobotStick.Button("stop", 1);       // puppet.py ends and hands the controllers back to the simulator (poses "pass")
        }
        gameMenus = true;
        // F-440 (Tefa 2026-12-14: "The GAME MENUS button must not reset the view, like MOVE AROUND does"): the camera stays
        // where it is; only its mouse and keys stand down (Tick, Refresh2) so the game's menus get them. MOVE AROUND brings it home.
        Refresh2();
    }
    // any robot work brings the hands back: puppet.py run again, as the EVP test start runs it
    void RobotBack() {
        if (!gameMenus) return;
        gameMenus = false;
        RobotStick.Start();
        Refresh2();
    }
    // 2026-12-16 (Tefa: "a button into EVP that tells the openxr sim to put the hands up correctly"): HANDS UP puts the robot's
    // hands back in THE gun hold (the gun low and close in front, the left hand by the side), every button let go, the mouse
    // given back from LEFT / RIGHT HAND; the hands started again when GAME MENUS (or anything) stopped them. The camera stays.
    void HandsUp() {
        if (!RobotStick.There) { Notice("HANDS UP: the robot's command file is not there (start the game with the EVP test icon)"); return; }
        handMode = 0; ammoStep = -1;
        foreach (var k in new[] { "lg", "rg", "lt", "rt", "a", "b", "x", "y" }) RobotStick.Button(k, 0);
        // 2026-12-26 (EVP-T-040, F-689): the buttons were let go but LG HELD ... RT HELD stayed lit, so the next click on one did the opposite
        for (int i = 0; i < padHeld.Length; i++) padHeld[i] = false;
        padReleaseAt.Clear();
        RobotPadRefresh();
        RobotStick.Left(0, 0);
        gameMenus = false;
        RobotStick.HoldGun(link.Kind == GameKind.Darkness);
        // 2026-12-16: the hands stayed down because VR Bench was off (the game never saw the robot's hands): say so
        if (!System.IO.File.Exists(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VRBench", "enabled")))
            Notice("HANDS UP: VR Bench is OFF, so the game cannot see the robot's hands: close the game, start it again with the EVP test icon");
        else Notice("HANDS UP: the robot holds the gun in front of you again");
    }
    string HandKey { get { return handMode == 2 ? "right" : "left"; } }
    // pixels: right, up, ahead (screen down = toward you for the left button, as FLY's ahead / back)
    // 2026-12-18 (Tefa: "it moves the hand from the perspective of body, not the camera. i really need it to be from the
    // perspective of where the camera is looking, not where the body is facing"): the hand's numbers are against the body
    // (the head as it was when flying began, puppet.py), so the drag is turned by how far the flying camera has turned since.
    void HandMove(int right, int up, int toward) {
        double k = HAND_M_PER_PIXEL * HandScale();
        double turn = cam.Flying ? cam.Yaw - cam.HomeYaw : 0;
        var v = CameraDragToBody(right * k, -toward * k, turn);
        RobotStick.HandBy(HandKey, v[0], up * k, v[1], 0, 0);
    }
    // metres along the camera's right and ahead (level), the camera turned `turnDeg` from the body (+ = left), into the
    // body's own right and BACK (puppet.py's x and z)
    public static double[] CameraDragToBody(double right, double ahead, double turnDeg) {
        double a = turnDeg * Math.PI / 180.0, c = Math.Cos(a), s = Math.Sin(a);
        return new[] { right * c - ahead * s, -right * s - ahead * c };
    }
    void HandWheel(int notches) { RobotStick.HandBy(HandKey, 0, 0, -notches * HAND_M_PER_NOTCH * HandScale(), 0, 0); }
    void HandTurn(int dx, int dy) { double k = HAND_DEG_PER_PIXEL * HandScale(); RobotStick.HandBy(HandKey, 0, 0, 0, -dx * k, -dy * k); }

    void SetFly(bool on) {
        // (RE8-182, 2026-12-18: flying no longer takes the mouse off the hand: both at once)
        if (on) {
            TakeFront();
            cam.Start(Link.HeadNow());
            leaving = false;
            link.Fly = true;
            link.Say();
        } else if (cam.Flying) {
            leaving = true;             // home first: with the switch off a head that is away would walk the body after it
            cam.GoHome();
        }
        Refresh2();
    }
    // the game's own window to the left edge, this window right of it, the simulator's preview under this window. Nothing
    // is resized and nothing is brought to the front.
    void Arrange() {
        var area = Screen.PrimaryScreen.WorkingArea;
        var pids = new System.Collections.Generic.HashSet<uint>();
        foreach (string name in Link.PROCESSES)
            foreach (var p in System.Diagnostics.Process.GetProcessesByName(name)) pids.Add((uint)p.Id);
        var game = IntPtr.Zero; var others = new System.Collections.Generic.List<IntPtr>();
        EnumWindows((h, l) => {
            uint pid; GetWindowThreadProcessId(h, out pid);
            if (!pids.Contains(pid) || !IsWindowVisible(h)) return true;
            var name = new System.Text.StringBuilder(64); GetClassName(h, name, 64);
            if (name.ToString() == "via") game = h; else others.Add(h);      // "via" is the RE Engine's own window class
            return true;
        }, IntPtr.Zero);
        int gameRight = area.Left;
        RECT r;
        if (game != IntPtr.Zero && GetWindowRect(game, out r)) {
            SetWindowPos(game, IntPtr.Zero, area.Left, area.Top, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
            gameRight = area.Left + (r.R - r.L);
        }
        int x = Math.Max(area.Left, Math.Min(gameRight, area.Right - Width));
        // the width is the room right of the game (Tefa, 2026-12-06: "a little bit less than half the screen of room to make it
        // wider"); never narrower than the bands need to stay readable, never taller
        int w = Math.Max(MIN_W, Math.Min(area.Right - x, ZonePicOn ? 1600 + ZonePicture.W + ZONE_PIC_GAP : 1600));   // 2027-01-01: room for the shape's picture beside a row's tuners
        x = Math.Max(area.Left, Math.Min(x, area.Right - w));
        SetBounds(x, area.Top, w, Height);
        FitHeight();                                   // the open tab's page, as tall as the screen allows below the top
        foreach (var h in others) SetWindowPos(h, IntPtr.Zero, x, area.Top + Height, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
    }

    // ---- the tick -------------------------------------------------------------------------------------------------------
    static bool Down(Keys k) { return (GetAsyncKeyState((int)k) & 0x8000) != 0; }
    bool loggedAlive;                                   // F-483: the start-up diary's last "in play"
    int goneReads;                                      // readings in a row without the game (F-693)
    void Tick() {
        StartLog.Tick(() => (state.Alive ? "in play" : "not in play") + ", " + (vrFace ? "VR face" : "desktop face"));   // F-483
        ticks++;
        RobotPadTick();
        AmmoTick();
        TargetTick();                                    // RE8-182: a drag on a zone or zone sphere, written
        if (cam.Flying) {
            // 2027-01-01 (RE8-371, STAY BEHIND): with the game in front the camera's keys come from the key watch (Input.cs)
            bool mine = GetForegroundWindow() == Handle && !slider.Focused, theirs = behind && input.GameInFront();
            if (!leaving && !gameMenus && (mine || theirs)) {
                Func<Keys, bool> key = k => mine ? Down(k) : input.IsHeld((uint)k);
                int f = (key(Keys.W) ? 1 : 0) - (key(Keys.S) ? 1 : 0), r = (key(Keys.D) ? 1 : 0) - (key(Keys.A) ? 1 : 0), u = (key(Keys.X) ? 1 : 0) - (key(Keys.Z) ? 1 : 0);   // 2026-12-06 (Tefa): Z lower, X higher; Q / E step the ticked sliders
                cam.Move(f, r, u, Down(Keys.ShiftKey), Down(Keys.ControlKey), TICK_MS / 1000.0);
            }
            int pdx, pdy;
            if (!leaving && !gameMenus && input.PollLook(out pdx, out pdy)) cam.Look(pdx, pdy);   // the right-drag without the hook (Input.PollLook)
            cam.Tick();
            if (!behind && !leaving && !gameMenus && ticks % 6 == 0 && input.IsGame(GetForegroundWindow())) TakeFront();
            if (leaving && cam.AtHome) { leaving = false; cam.Stop(); link.Fly = false; link.Say(); Refresh2(); }
        }
        if (letGoAt >= 0 && ticks >= letGoAt) {
            letGoAt = -1;
            link.Puppet = false; link.Lg = false; link.Move = ""; link.Cmd = ""; link.Zone = "";
            link.Say();
            Refresh2();
        }
        if (input.Playing) PlayTick();
        NudgeTick();
        FaceTick();                                      // 2026-12-09: the face and, on the VR face, the controller buttons
        FireTick();
        FreezeTick();
        HelpTick();
        if (ticks % 12 == 5) AutosaveTick();
        if (TestHook.On && ticks % 4 == 1) TestHook.Tick(this, c => { string w; return helpWords.TryGetValue(c, out w) ? w : null; }, HotKey, ShowTab, c => link.Command(c));   // 2026-12-26 (TestHook.cs)
        if (ticks % 60 == 11) ReflowWatch();             // RE8-191: a tab that filled itself while narrow is wrapped again
        if (ticks % 30 == 7) {                            // a second start of the app asked for something (Handoff.cs)
            string asked = Handoff.Take();
            if (asked != null) {
                if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                Activate();
                if (asked != Handoff.SHOW) LoadSetup(asked);
            }
        }
        if (ticks % READ_EVERY_TICKS == 0) {
            if (link.GameFolder == null) link.Use(Link.FindGame());
            else if (!state.Alive && ticks % (READ_EVERY_TICKS * 8) == 0 && !gameGiven) {   // another game started: follow it
                string running = Link.FindRunning();
                if (running != null && running != link.GameFolder) { link.Use(running); link.EnsureTracks(); Notice("Now with " + link.GameName); }
            }
            state = link.Read();
            Zones.GunNow = state.Gun;
            if (link.Kind == GameKind.Shared) { Zones.GameLabels.Clear(); foreach (var zs in state.Zones) Zones.GameLabels[zs.Id] = zs.Label; Zones.GameSpots.Clear(); foreach (var zs in state.Zones) Zones.GameSpots[zs.Id] = SharedSpot(zs); }   // 2027-01-01: its rows by its own words
            else if (link.Kind == GameKind.Darkness) { Zones.GameSpots.Clear(); foreach (var zs in state.Zones) Zones.GameSpots[zs.Id] = zs.Spot; }   // step E: only what the port says itself
            // 2026-12-26 (EVP-T-035, F-693): the game went away (closed, or back in its menus) with FLY still on: the app kept
            // saying "fly", so the next start of the game hung its holster spots and the pouch from the head it had while
            // loading, and they were dead until FLY was switched off and on. Three readings without the game: flying ends.
            goneReads = state.Alive ? 0 : goneReads + 1;
            if (goneReads == 3 && (link.Fly || cam.Flying || link.Puppet)) {
                handMode = 0; mouseTarget = "";
                link.Puppet = false; link.Lg = false; link.Move = ""; link.Zone = ""; link.Fire = false;
                if (cam.Flying && !leaving) SetFly(false);           // the camera flies home first, then the switch goes off (Tick)
                else if (!cam.Flying) link.Fly = false;
                link.Say();
                Notice("the game is gone: the fly camera and every hold are let go (they start again when you press them)");
            }
            ReadKeys();
            // the move says "in the hand" but the mod has the magazine seated (it took the app for gone and let go): take it again
            PartMoveWatch();
            bool lost = link.Puppet && link.Move == MAG_MOVE && letGoAt < 0 && state.Alive && state.Puppet && state.Mag % 10 == 0;
            lostReads = lost ? lostReads + 1 : 0;
            if (lostReads >= RETAKE_AFTER_READS) { lostReads = 0; retakes++; link.Command("take"); }
            if (cam.Flying && !cam.Mapped && !leaving && state.Fly) cam.Map(state.CamW, state.HmdRoom);
            if (state.Alive != loggedAlive) { loggedAlive = state.Alive; StartLog.Say(state.Alive ? "the mod says: in play" : "the mod says: not in play"); }
            var took = System.Diagnostics.Stopwatch.StartNew();
            Refresh2();
            StartLog.Slow("refreshing the panels", took.Elapsed.TotalMilliseconds);   // F-483
        }
    }

    static readonly string[] MAG = { "seated", "released, on the hand", "in the left hand", "falling", "out of the gun", "going in" };
    int diaryTicks;
    void Refresh2() {
        if (status == null) return;
        string s;
        bool dark = link.Kind == GameKind.Darkness;
        RefreshGameButtons();
        if (link.GameFolder == null) s = "No game found (Village, The Darkness, Condemned 2, Silent Hill 2, Fallout, Ashes 2063, or a game that announces itself): start one, or pick it under GAME; this window waits.";
        else if (!state.Alive) s = link.GameName + " is not in play with the mod (start the game; this window waits).";
        else if (link.Kind == GameKind.Shared) s = link.GameName + ", in play" + (state.Gun != 0 ? ", " + (string.IsNullOrEmpty(state.GunName) ? Setup.GunName(state.Gun) : state.GunName) : ", nothing in hand") +
                 (state.PartOk ? "   |   " + state.PartJoint.ToLowerInvariant() + " " + (state.PartP * 100).ToString("0") + " % pulled" : "") +
                 "   |   hold " + (state.Puppet ? "ON" + (state.Zone != "" ? " (" + state.Zone + ")" : "") : "off") + "   |   fly " + (state.Fly ? "ON" : "off") + (behind ? "   |   staying behind the game" : "");
        else if (link.Kind == GameKind.Condemned2) s = "Condemned 2, in play   |   fly " + (state.Fly ? "ON" : "off") + "   |   first step: the fly camera and the Game tab";
        else if (link.Kind == GameKind.SilentHill2) s = "Silent Hill 2, in play" + (state.Gun > 0 ? ", " + Setup.GunName(state.Gun) : ", no gun in hand") + "   |   first step: the Game tab (arms, shoulders, holsters) and Freeze";
        else if (link.Kind == GameKind.Fallout) s = "Fallout, in play" + (state.Gun != 0 ? ", " + (string.IsNullOrEmpty(state.GunName) ? Setup.GunName(state.Gun) : state.GunName) : ", nothing in hand") + "   |   fly " + (state.Fly ? "ON, the body is held where it stood" : "off") + "   |   first step: the fly camera and Freeze";
        else if (link.Kind == GameKind.Ashes) s = "Ashes 2063, in play" + (state.Gun != 0 ? ", " + (string.IsNullOrEmpty(state.GunName) ? Setup.GunName(state.Gun) : state.GunName) : ", nothing in hand") + "   |   fly " + (state.Fly ? "ON, the body stays on the head it had" : "off") + "   |   first step: the fly camera and Freeze";
        else if (state.Gun == 0) s = dark ? "The Darkness, in play, no gun in hand." : "In play, no gun in hand: take a gun out.";
        else if (dark) s = "The Darkness, in play, gun " + state.Gun + "   |   fly " + (state.Fly ? "ON" : (input.Playing && input.GameInFront() ? "off, PLAYING: W A S D walk, the mouse turns (Esc: the mouse back)" : "off")) +
                 "   |   hold " + (state.Puppet ? "ON" + (state.Zone != "" ? " (" + state.Zone + (state.Dock != 0 ? ", docked" : "") + ")" : "") : "off") + "   |   no moves yet";
        else s = "In play, " + (state.GunName != "" ? state.GunName : "gun " + state.Gun) + "   |   magazine: " + MAG[Math.Max(0, Math.Min(5, state.Mag % 10))] +
                 (state.PartOk ? "   |   " + state.PartJoint.ToLowerInvariant() + " " + (state.PartP * 100).ToString("0") + " % pulled" + (state.PartBy == "hand" ? " (by hand)" : "") : "") +
                 "   |   hold " + (state.Puppet ? "ON" : "off") + (vrFace ? "   |   VR face: the controller buttons (Window View)" : "   |   fly " + (state.Fly ? "ON" : (input.Playing && input.GameInFront() ? "off, PLAYING: W A S D walk, the mouse turns (Esc: the mouse back)" : "off"))) +
                 (retakes > 0 || link.WorstGapSec > 1.0 || link.Fails > 0 ? "   |   link: worst wait " + link.WorstGapSec.ToString("0.0") + " s, missed " + link.Fails + ", taken again " + retakes : "");
        if (notice != null && ticks < noticeUntil) s = notice + "   |   " + s; else notice = null;
        if (status.Text != s) status.Text = s;
        Title();
        TabCover();
        RefreshZones();
        RefreshFire();
        RefreshPoses();
        // 2026-12-20 (PoseDiary.cs, Tefa: "ride along and see what i'm doing"): the files hand tuning changes, twice a second
        if (++diaryTicks % 3 == 0 && link.Kind == GameKind.Village && link.DataDir != null)
            PoseDiary.Tick(link.DataDir, new System.Collections.Generic.Dictionary<string, object> {
                { "gun", state.GunName }, { "lspot", state.LSpot }, { "rspot", state.RSpot }, { "step", (double)link.Step } });
        RefreshWeapon();
        RefreshFreeze();
        RefreshCollision();
        RefreshSpheres();
        RefreshHolsters();
        RefreshBody();
        RefreshGame();
        RefreshHand();
        status.ForeColor = state.Alive && state.Gun != 0 ? Term.Good : Term.Warn;   // 2026-12-26: green with ANY gun in hand (was the LEMI only)
        var band = BandMove;
        bool ready = state.Alive && (band != null || state.Gun == 3046), moving = link.Puppet && link.Move != "";
        RefreshBand(band);
        moveButton.Enabled = ready && !moving;
        letGoButton.Enabled = moving;
        firstButton.Enabled = backButton.Enabled = onButton.Enabled = lastButton.Enabled = slider.Enabled = moving;
        moveButton.BackColor = moving ? Term.Lit : Term.ButtonBack;
        if (puppetBox.Checked != link.Puppet) puppetBox.Checked = link.Puppet;
        if (slider.Value != link.Step) slider.Value = link.Step;
        string f = "frame " + link.Step + " / " + Link.STEPS + (OnKey ? "  · KEY" : "");
        if (frameLabel.Text != f) frameLabel.Text = f;
        bool flying = cam.Flying && !leaving;
        Lit(flyBox, flying && TargetNow == "");
        Lit(moveAroundBox, handMode == 0 && !gameMenus);   // lit in FLY and in MOVE
        Lit(gameMenusBox, gameMenus);
        gameMenusBox.Enabled = RobotStick.There;
        Lit(ammoButton, ammoStep >= 0);
        flyBox.Enabled = state.Alive && !leaving;
        RefreshCamRow(flying);   // 2026-12-17 (RE8-166, CamRow.cs)
        Lit(handBox, handMode == 1); Lit(rightHandBox, handMode == 2); Lit(zoneHandOn, link.Zone != "" && !ApproachOn); Lit(zoneApproach, ApproachOn); Lit(zoneSphereOn, !zoneSphereHidden); Lit(zoneSphereOff, zoneSphereHidden); LightShowPairs();
        RobotPadRefresh();
        handBox.Enabled = rightHandBox.Enabled = state.Alive && RobotStick.There;
        input.Flying = (flying && !gameMenus) || handMode > 0;   // F-440: in GAME MENUS the mouse over the game is the game's
        bool playable = !cam.Flying && !leaving;
        if (!playable && input.Playing) PlayStick(0, 0);
        input.Playing = playable && !gameMenus;   // GAME MENUS: the keys and mouse are the game's, not the robot's stick
        bool onKey = moving && OnKey, end = link.Step == 0 || link.Step == Link.STEPS;
        foreach (var b in tuneButtons) if (b != null) b.Enabled = onKey;
        keyHereButton.Enabled = moving && keysNow != null && !OnKey && !end;
        removeKeyButton.Enabled = onKey && !end;
        prevKeyButton.Enabled = moving && keysNow != null && keysNow.Exists(k => k.At < link.Step);
        nextKeyButton.Enabled = moving && keysNow != null && keysNow.Exists(k => k.At > link.Step);
        marks.Enabled = moving;
        marks.SetKeys(keysNow, link.Step);
        marks.SetFinish(finishNow);
        finishButton.Enabled = moving && !end && finishNow != link.Step && !PartMoveOn;
        noFinishButton.Enabled = finishNow > 0 && !PartMoveOn;
        foreach (var b in turnButtons) if (b != null) b.Enabled = onKey && PartMoveOn;
        var keyNow = onKey ? keysNow.Find(k => k.At == link.Step) : null;
        string shown = (moving ? "m" : "-") + (onKey ? "k" : "-") + "@" + link.Step + "f" + finishNow + link.Move + (keyNow != null ? string.Join(",", keyNow.Pos) + string.Join(",", keyNow.RotOrZero) : "");
        if (tuneLabel != null && shown != tuneShown) {
            tuneShown = shown;
            var key = onKey ? keysNow.Find(k => k.At == link.Step) : null;
            string which = link.Step == 0 ? "THE FIRST FRAME" : link.Step == Link.STEPS ? "THE LAST FRAME" : "THE KEY AT FRAME " + link.Step;
            string fin = finishNow > 0 ? "   ·   the game finishes it from frame " + finishNow : "   ·   no finish mark";
            tuneLabel.Text = !moving ? "" :   // 2026-12-13 (Tefa: "TUNE: start the move first · no finish mark" is "of no use to me")
                 key == null ? "TUNE: frame " + link.Step + " is not a key. KEY HERE makes it one, or click a mark above the slider."
                : PartMoveOn ? "THE HAND ON THE PART, " + which + "   right " + (key.Pos[0] * 1000 * RIGHT_IS).ToString("0") + "   up " + (key.Pos[1] * 1000).ToString("0") + "   front " + (key.Pos[2] * 1000).ToString("0") +
                               "  mm from its hold   ·   tilt " + key.RotOrZero[0].ToString("0") + "   turn " + key.RotOrZero[1].ToString("0") + "   roll " + key.RotOrZero[2].ToString("0") + "  degrees   (" + keysNow.Count + " keys; the fingers: the Hand poses tab)"
                : "TUNE " + which + "   right " + (key.Pos[0] * 1000 * RIGHT_IS).ToString("0") + "   up " + (key.Pos[1] * 1000).ToString("0") + "   front " + (key.Pos[2] * 1000).ToString("0") + "  mm from the seat   (" + keysNow.Count + " keys)" + fin;
        }
    }

    // closing: the camera home, the magazine seated, everything off (and if this window dies instead, the mod lets go by
    // itself 2 s later)
    void CloseDown() {
        timer.Stop();
        if (helpTip != null) helpTip.Close();
        input.Dispose(); RobotStick.Left(0, 0);
        if (link.Fire || firePullAt >= 0 || fireReleaseAt >= 0) { link.Fire = false; RobotStick.Trigger(0); }
        pad.Dispose();
        link.StopBeat();
        if (link.Move == MAG_MOVE) { link.Command("letgo"); link.SayAndWait(); }
        if (cam.Flying) {
            cam.GoHome();
            for (int i = 0; i < 200 && !cam.AtHome; i++) { cam.Tick(); System.Threading.Thread.Sleep(10); }
        }
        System.Threading.Thread.Sleep(150);
        link.Puppet = false; link.Fly = false; link.Lg = false; link.Move = ""; link.Cmd = ""; link.Zone = ""; link.Fire = false;
        link.SayAndWait();
        if (zonePicked != "" && link.DataDir != null) Zones.WriteOpen(link.DataDir, "");
    }

    // ---- hotkeys (Hotkeys.cs): F = FLY on / off; 1..0 = the gun's own zones, Ctrl + a number puts it on the open zone ----
    void HotKey(int vk, bool ctrl) {
        if (vk == 0x46) { if (flyBox.Enabled) SetFly(!(cam.Flying && !leaving)); return; }
        // 2026-12-18 (Tefa: "assign F1, F2 and so on to these buttons"): F1 .. F5 = LEFT HAND, RIGHT HAND, MOVE AROUND, GAME MENUS, AMMO
        if (vk >= 0x70 && vk <= 0x74) {
            var b = new[] { handBox, rightHandBox, moveAroundBox, gameMenusBox, ammoButton }[vk - 0x70];
            if (b != null && b.Enabled && b.Visible) b.PerformClick();
            return;
        }
        int n = Hotkeys.NumberOfKey(vk);
        if (n == 0) return;
        if (!state.Alive || state.Gun <= 0) { Notice("the number keys: a gun in hand first (they are each gun's own)"); return; }
        string gun = Setup.GunName(state.Gun);
        if (ctrl) {
            if (zonePicked == "") { Notice("Ctrl + " + Hotkeys.KeyName(n) + ": open a zone first, then Ctrl + the number puts it on that zone"); return; }
            Hotkeys.Assign(state.Gun, n, zonePicked);
            zoneLayout = ""; zoneShown = null;
            Notice(Hotkeys.KeyName(n) + " is now the " + gun + "'s " + Zones.Label(zonePicked));
            return;
        }
        string row = Hotkeys.RowFor(state.Gun, n);
        if (row == null) { Notice("nothing on " + Hotkeys.KeyName(n) + " for the " + gun + " yet: open a zone and press Ctrl + " + Hotkeys.KeyName(n)); return; }
        if (!state.Zones.Exists(z => z.Id == row && z.Fitted)) { Notice(Hotkeys.KeyName(n) + " is the " + gun + "'s " + Zones.Label(row) + ", which it does not have right now"); return; }
        PickZone(row);
        ShowTab(TAB_ZONES);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) {
        // F and the number keys with this window in front (with the game in front Play.cs hands them over)
        Keys key = keyData & Keys.KeyCode;
        bool ctrlOnly = (keyData & Keys.Modifiers) == Keys.Control, none = (keyData & Keys.Modifiers) == Keys.None;
        if (key == Keys.F && none) { HotKey(0x46, false); return true; }
        if (key >= Keys.F1 && key <= Keys.F5 && none) { HotKey((int)key, false); return true; }
        if (key >= Keys.D0 && key <= Keys.D9 && (none || ctrlOnly)) { HotKey((int)key, ctrlOnly); return true; }
        // W A S D Z X fly the camera, Q / E step the ticked sliders: none of them may click the button that has the focus
        if (keyData == Keys.Q || keyData == Keys.E) return true;
        if (cam.Flying && (keyData == Keys.W || keyData == Keys.A || keyData == Keys.S || keyData == Keys.D || keyData == Keys.Z || keyData == Keys.X)) return true;
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
