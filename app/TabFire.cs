// TabFire.cs -- Enhanced VR Presence, RE8-110 step a (2026-12-09): FIRE on the Timings tab. Tefa, 2026-12-06: "a FIRE
// animation button and slider for the shooting animation with all guns, from the start of trigger pull to the end of the
// muzzle flash dissapearing - and the slide movement in between where it applies, same for recoil kick, to make sure that
// hands ride the gun all the way through the recoil animation"; 2026-12-09: "11 yes but you have to explain how to use it
// later in a MS session".
//
// FIRE arms the mod (Visceral RE8 b216, fireclip.h) for the next shot; on the desktop face the app then pulls the robot's
// trigger itself, in the headset the player's own trigger is the shot. The shot's clips (the gun's and the body's) are held
// on the slider's frame: the slider is the clip's real frames (the LEMI: 42), found by itself for every gun. LET GO lets
// the clip run out. PLAY SLOW (the muzzle flash, which runs on its own clock) and the recoil kick come in the next steps.
using System;
using System.Drawing;
using System.Windows.Forms;

partial class MainWindow {
    const int FIRE_ARM_TICKS = 30;        // half a second after FIRE before the robot pulls: the mod has read "fire" by then
    const int FIRE_PULL_TICKS = 12;       // the robot's trigger held a fifth of a second
    SkinPanel firePanel;
    SkinButton fireButton, fireLetGo, fireSlow, fireBack, fireOn;
    FancySlider fireSlowSpeed;
    SkinLabel fireSlowLabel;
    FancySlider fireSlider;
    SkinCheckBox fireTick;
    SkinLabel fireState, fireFrameLabel, fireInfo, handSpots;   // handSpots: the Hand poses tab's line (TabPoses.cs)
    int firePullAt = -1, fireReleaseAt = -1;
    bool fireSyncing;

    void BuildFireTab(SkinPanel page) {
        page.Controls.Clear();
        firePanel = new SkinPanel { Location = new Point(10, 6), Size = new Size(1300, 132), Tint = Term.BoxTint };
        page.Controls.Add(firePanel);
        fireButton = Small("FIRE", 8, 6, 90, FireArm, firePanel, "FIRE: the next shot is held on its first frame. On the desktop the robot pulls the trigger by itself; in the headset pull yours.\nThen the slider below is the shot's own frames: drag it, or step with the buttons (or tick the box: Q / E, the right stick).");
        fireLetGo = Small("LET GO", 102, 6, 84, FireLetGo, firePanel, "LET GO: the shot runs out from where it stands and the gun is the game's again.");
        fireSlow = Small("PLAY SLOW", 190, 6, 110, FireArmSlow, firePanel, "PLAY SLOW: the next shot plays with the WHOLE GAME slowed to the speed beside it, from the trigger to the end of the gun's firing clip, then the game runs at full speed again. The muzzle flash runs on its own clock and cannot be held on a frame: this is how it is seen together with the slide and the hands.");
        fireSlowSpeed = new FancySlider { Location = new Point(306, 2), Size = new Size(200, 40), Minimum = 5, Maximum = 100, SmallChange = 5, LargeChange = 10, Value = 20 };
        fireSlowSpeed.LeftText = "5 %"; fireSlowSpeed.RightText = "100 %";
        fireSlowSpeed.ValueChanged += (s, e) => { fireSlowLabel.Text = "speed " + fireSlowSpeed.Value + " %"; };
        firePanel.Controls.Add(fireSlowSpeed);
        Say(fireSlowSpeed, "PLAY SLOW's speed: 5 % (twenty times slower) to 100 % (as in play).");
        fireSlowLabel = Label("speed 20 %", 512, 11, 100, 20, Term.Ink, firePanel);
        fireSlowLabel.Font = Term.F(10f);
        fireState = Label("", 620, 11, 670, 20, Term.Ink, firePanel);
        fireState.Font = Term.F(10f);
        Say(fireState, "What FIRE is doing: idle, armed (waiting for the trigger) or holding the shot; the clip and its length.");
        fireTick = new SkinCheckBox { Location = new Point(8, 56), Size = new Size(22, 22), BackColor = Color.Transparent };
        firePanel.Controls.Add(fireTick);
        Say(fireTick, "TICK: Q steps the shot one frame back, E one on (held: over and over). In the headset: the right stick.");
        fireBack = Small("◀", 34, 52, 40, () => FireStep(-1), firePanel, "One frame back.");
        fireSlider = new FancySlider { Location = new Point(80, 44), Size = new Size(SLIDER_W + 200, 44), Minimum = 0, Maximum = 42, SmallChange = 1, LargeChange = 5 };
        fireSlider.LeftText = "TRIGGER"; fireSlider.RightText = "END OF THE SHOT";
        fireSlider.ValueChanged += (s, e) => { if (!fireSyncing) FireSet(fireSlider.Value); };
        firePanel.Controls.Add(fireSlider);
        Say(fireSlider, "THE SHOT, frame by frame: from the trigger to the end of the gun's firing clip. The slide moves on the first few frames.");
        fireOn = Small("▶", 80 + SLIDER_W + 206, 52, 40, () => FireStep(+1), firePanel, "One frame on.");
        fireFrameLabel = Label("", 80 + SLIDER_W + 254, 57, 200, 20, Term.Ink, firePanel);
        fireFrameLabel.Font = Term.F(10f);
        fireInfo = Label("", 8, 100, 1280, 20, Term.Dim, firePanel);
        fireInfo.Font = Term.F(9.5f);
        Say(fireInfo, "Which body layers are held with the gun (the arms' own firing clips), as the mod found them.");
        BuildKickPanel(page, firePanel.Bottom + 6);       // 2026-12-11 (RE8-133): the recoil kick's keys (TabKick.cs)
        SetPageHeight(TAB_TIMINGS, kickPanel.Bottom + 8);
    }

    // 2026-12-28 (docs/PORTING.md step 16, DRK-039): no longer Village's alone. A game whose part lists "timings" answers the same
    // words (The Darkness, port b120: there a shot's frames are the port's own clock, 60 a second; the slide and the kick are on it).
    bool TimingsAnswered { get { return link.Kind == GameKind.Village || (state.Tabs != null && state.Tabs.Contains("timings")); } }
    bool FireReady { get { return TimingsAnswered && state.Alive && state.Gun > 0 && state.FireState != ""; } }

    void FireArm() {
        if (!FireReady) { Notice(link.Kind == GameKind.Village ? "FIRE: Village in play with a gun in hand, and the mod b216 or newer" : "FIRE: a game in play that answers this tab, with a gun in hand"); return; }
        link.Fire = true; link.FireSeq++; link.FireFrame = 0;
        link.FireSlow = fireSlowNext; fireSlowNext = 0;
        link.Say();
        if (!vrFace && RobotStick.There) { firePullAt = ticks + FIRE_ARM_TICKS; fireReleaseAt = -1; Notice("FIRE: armed; the robot pulls the trigger in half a second"); }
        else Notice("FIRE: armed: pull the trigger");
        Refresh2();
    }
    // PLAY SLOW: armed the same way, the shot then runs slowed instead of held (the mod's fireclip, b222)
    double fireSlowNext;
    void FireArmSlow() { fireSlowNext = Math.Min(99, fireSlowSpeed.Value);   /* 2026-12-26 (EVP-T-273): 100 was sent as 0 = HELD; the mod slows only under 100 */ FireArm(); }
    void FireLetGo() { link.Fire = false; link.Say(); Refresh2(); }
    void FireSet(int frame) {
        if (state.FireState != "held") return;
        link.FireFrame = Math.Max(0, Math.Min(FireLast, frame));
        link.Say();
    }
    // 2026-12-26 (EVP-T-276, F-687): the game leaves the clip on its last frame but one (41 of 42 on the LEMI): the hold ended there,
    // the slider went grey and the shot could not be stepped back. The slider and the steps stop two frames before the end.
    double FireLast { get { return state.FireFrames > 2 ? state.FireFrames - 2 : state.FireFrames > 0 ? state.FireFrames : 600; } }
    void FireStep(int n) { if (state.FireState == "held") { FireSet((int)Math.Round(link.FireFrame) + n); Refresh2(); } }

    // every tick: the robot's trigger pulled and let go
    void FireTick() {
        if (firePullAt >= 0 && ticks >= firePullAt) { firePullAt = -1; RobotStick.Trigger(1); fireReleaseAt = ticks + FIRE_PULL_TICKS; }
        if (fireReleaseAt >= 0 && ticks >= fireReleaseAt) { fireReleaseAt = -1; RobotStick.Trigger(0); }
    }

    // a shot's frames: the gun's own firing clip in Village, a clock of the port's own elsewhere
    string FireWhat { get { return link.Kind == GameKind.Village ? "the gun's clip " + state.FireClip : "the shot"; } }

    void RefreshFire() {
        if (firePanel == null) return;
        RefreshKick();
        bool held = state.FireState == "held";
        fireButton.Enabled = FireReady;
        fireSlow.Enabled = FireReady;
        fireSlow.BackColor = link.Fire && link.FireSlow > 0 ? Term.Lit : Term.ButtonBack;
        fireLetGo.Enabled = link.Fire;
        fireSlider.Enabled = fireBack.Enabled = fireOn.Enabled = held;
        fireButton.BackColor = link.Fire ? Term.Lit : Term.ButtonBack;
        string s = !state.Alive ? "start the game with a gun in hand" : state.FireState == "" ? (link.Kind == GameKind.Village ? "this mod has no FIRE yet (b216 or newer)" : link.GameName + "'s part has no FIRE yet")
                 : state.FireState == "armed" ? (link.FireSlow > 0 ? "ARMED: the next shot plays at " + link.FireSlow + " %" : "ARMED: the next shot is held on its first frame") + (vrFace ? ": pull the trigger" : "")
                 : state.FireState == "slow" ? "PLAYING SLOW at " + link.FireSlow + " %: " + FireWhat + ", frame " + state.FireFrame.ToString("0") + " / " + state.FireFrames.ToString("0")
                 : held ? "HOLDING THE SHOT: " + FireWhat + ", " + state.FireFrames.ToString("0") + " frames"
                 : link.Fire ? "waiting for the game" : "press FIRE";
        if (fireState.Text != s) fireState.Text = s;
        if (held) {
            int max = Math.Max(1, (int)Math.Round(FireLast));
            fireSyncing = true;
            if (fireSlider.Maximum != max) fireSlider.Maximum = max;
            if (!fireSlider.Capture) fireSlider.Value = Math.Max(0, Math.Min(max, (int)Math.Round(link.FireFrame)));
            fireSyncing = false;
        }
        string f = held ? "frame " + link.FireFrame.ToString("0") + " / " + state.FireFrames.ToString("0") : "";
        if (fireFrameLabel.Text != f) fireFrameLabel.Text = f;
        string info = !held ? "" : link.Kind == GameKind.Village ? "held with it: the body's layers " + state.FireBody + "   ·   LET GO lets the shot run out"
                    : "held: the gun's place in the hand and its slide. " + link.GameName + "'s own part of the shot (the flash) runs on; PLAY SLOW slows the kick and the slide only   ·   LET GO lets the shot run out";
        if (fireInfo.Text != info) fireInfo.Text = info;
    }
}
