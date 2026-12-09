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
    FancySlider fireSlider;
    SkinCheckBox fireTick;
    SkinLabel fireState, fireFrameLabel, fireInfo, handSpots;
    int firePullAt = -1, fireReleaseAt = -1;
    bool fireSyncing;

    void BuildFireTab(SkinPanel page) {
        page.Controls.Clear();
        firePanel = new SkinPanel { Location = new Point(10, 6), Size = new Size(1300, 132), Tint = Term.BoxTint };
        page.Controls.Add(firePanel);
        fireButton = Small("FIRE", 8, 6, 90, FireArm, firePanel, "FIRE: the next shot is held on its first frame. On the desktop the robot pulls the trigger by itself; in the headset pull yours.\nThen the slider below is the shot's own frames: drag it, or step with the buttons (or tick the box: Q / E, the right stick).");
        fireLetGo = Small("LET GO", 102, 6, 84, FireLetGo, firePanel, "LET GO: the shot runs out from where it stands and the gun is the game's again.");
        fireSlow = Small("PLAY SLOW", 190, 6, 110, () => { }, firePanel, "PLAY SLOW (the next step): the shot played with the whole game slowed, so the muzzle flash is seen with the slide and the hands.");
        fireSlow.Enabled = false;
        fireState = Label("", 312, 11, 980, 20, Term.Ink, firePanel);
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
        SetPageHeight(4, firePanel.Bottom + 8);
    }

    // the Hand poses tab's live line (step 2e has the mod's part only: b216): where each hand is, which pose file it took
    void BuildHandLine(SkinPanel page) {
        handSpots = Label("", 10, 36, 1280, 22, Term.Ink, page);
        handSpots.Font = Term.F(10f);
        Say(handSpots, "Where each hand is on the gun now, and the pose file it took (Hand Poser's per-gun files; none yet: the poses are made from scratch).");
        SetPageHeight(2, 66);
    }

    bool FireReady { get { return link.Kind == GameKind.Village && state.Alive && state.Gun > 0 && state.FireState != ""; } }

    void FireArm() {
        if (!FireReady) { Notice("FIRE: Village in play with a gun in hand, and the mod b216 or newer"); return; }
        link.Fire = true; link.FireSeq++; link.FireFrame = 0;
        link.Say();
        if (!vrFace && RobotStick.There) { firePullAt = ticks + FIRE_ARM_TICKS; fireReleaseAt = -1; Notice("FIRE: armed; the robot pulls the trigger in half a second"); }
        else Notice("FIRE: armed: pull the trigger");
        Refresh2();
    }
    void FireLetGo() { link.Fire = false; link.Say(); Refresh2(); }
    void FireSet(int frame) {
        if (state.FireState != "held") return;
        link.FireFrame = Math.Max(0, Math.Min(state.FireFrames > 0 ? state.FireFrames : 600, frame));
        link.Say();
    }
    void FireStep(int n) { if (state.FireState == "held") { FireSet((int)Math.Round(link.FireFrame) + n); Refresh2(); } }

    // every tick: the robot's trigger pulled and let go
    void FireTick() {
        if (firePullAt >= 0 && ticks >= firePullAt) { firePullAt = -1; RobotStick.Trigger(1); fireReleaseAt = ticks + FIRE_PULL_TICKS; }
        if (fireReleaseAt >= 0 && ticks >= fireReleaseAt) { fireReleaseAt = -1; RobotStick.Trigger(0); }
    }

    void RefreshFire() {
        if (firePanel == null) return;
        bool held = state.FireState == "held";
        fireButton.Enabled = FireReady;
        fireLetGo.Enabled = link.Fire;
        fireSlider.Enabled = fireBack.Enabled = fireOn.Enabled = held;
        fireButton.BackColor = link.Fire ? Term.Lit : Term.ButtonBack;
        string s = !state.Alive ? "start Village with a gun in hand" : state.FireState == "" ? "this mod has no FIRE yet (b216 or newer)"
                 : state.FireState == "armed" ? "ARMED: the next shot is held on its first frame" + (vrFace ? ": pull the trigger" : "")
                 : held ? "HOLDING THE SHOT: the gun's clip " + state.FireClip + ", " + state.FireFrames.ToString("0") + " frames"
                 : link.Fire ? "waiting for the game" : "press FIRE";
        if (fireState.Text != s) fireState.Text = s;
        if (held) {
            int max = Math.Max(1, (int)Math.Round(state.FireFrames));
            fireSyncing = true;
            if (fireSlider.Maximum != max) fireSlider.Maximum = max;
            if (!fireSlider.Capture) fireSlider.Value = Math.Max(0, Math.Min(max, (int)Math.Round(link.FireFrame)));
            fireSyncing = false;
        }
        string f = held ? "frame " + link.FireFrame.ToString("0") + " / " + state.FireFrames.ToString("0") : "";
        if (fireFrameLabel.Text != f) fireFrameLabel.Text = f;
        string info = held ? "held with it: the body's layers " + state.FireBody + "   ·   LET GO lets the shot run out" : "";
        if (fireInfo.Text != info) fireInfo.Text = info;
        if (handSpots != null) {
            string h = !state.Alive ? "" : "LEFT HAND: " + (state.LSpot == "" ? "at no spot" : "at " + state.LSpot) + (state.LPose != "" ? "  ·  pose \"" + state.LPose + "\"" : "  ·  no pose kept")
                     + "      RIGHT HAND: " + (state.Gun == 0 ? "no gun" : state.RSpot == "" ? "on the grip" : state.RSpot) + (state.RPose != "" ? "  ·  pose \"" + state.RPose + "\"" : "  ·  no pose kept");
            if (handSpots.Text != h) handSpots.Text = h;
        }
    }
}
