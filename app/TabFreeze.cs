// TabFreeze.cs -- Enhanced VR Presence, RE8-113 step V6 (2026-12-11): the Freeze tab, Hand Freeze's buttons. Tefa,
// 2026-12-11: "can you now build the other tabs into the app and i'll be testing them on Sunday".
//
// Hand Freeze's OpenXR layer holds a controller still in the game while the real one moves on, so a hand can be posed (the
// Hand poses tab) or a zone tuned without it drifting. This tab speaks to the layer through the same shared block the Hand
// Freeze app uses (Local\FlatToVR_HandFreeze_v4, hand-freeze-vr shared.h; the block's numbers copied from HandFreeze.cs
// Shared, nothing changed): FREEZE after a short countdown with a beep (time to hold the hand where it should stay), LET GO,
// BUTTONS TOO (the frozen hand's buttons held as they were), RIGHT STICK CLICK FREEZES (the layer's own toggle, while this
// window is open). The layer itself is turned on once in the Hand Freeze app (it registers its DLL from its own folder);
// this tab only says whether it is on and whether the game has it.
using System;
using System.Drawing;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class MainWindow {
    const string FREEZE_BLOCK = @"Local\FlatToVR_HandFreeze_v4";
    const uint FREEZE_MAGIC = 0x5A465248, FREEZE_VERSION = 4;
    const int FREEZE_SIZE = 208, FZ_FROZEN = 8, FZ_GEN_LEFT = 12, FZ_HEARTBEAT = 16, FZ_GAME_NAME = 40, FZ_GEN_RIGHT = 168,
              FZ_BUTTONS = 180, FZ_STICK_TOGGLE = 188, FZ_TOGGLE_BUTTONS = 192, FZ_APP_HEARTBEAT = 200;
    const int FZ_LEFT = 1, FZ_RIGHT = 2, FZ_BOTH = 3;
    const int FREEZE_COUNT_MS = 3000;            // three seconds to hold the hand still before it is frozen (real time: the
                                                 // app's tick is slower than its 16 ms under load, found 2026-12-11)
    const ulong FREEZE_CONNECTED_MS = 3000;
    [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
    [DllImport("kernel32.dll")] static extern bool Beep(int hz, int ms);
    MemoryMappedFile freezeFile;
    MemoryMappedViewAccessor freezeView;
    SkinPanel freezePanel;
    SkinLabel freezeState, freezeLayer;
    SkinCheckBox freezeButtons, freezeStick;
    SkinButton freezeLeft, freezeRight, freezeBoth, freezeLetGo;
    int freezeCountHands, freezeMine, freezeBeeped;
    long freezeCountUntil = -1;                  // Environment.TickCount64-style ms (-1 = no countdown)
    static long NowMs { get { return (long)GetTickCount64(); } }

    void BuildFreezeTab(SkinPanel page) {
        page.Controls.Clear();
        freezePanel = new SkinPanel { Location = new Point(10, 6), Size = new Size(1300, 132), Tint = Term.BoxTint };
        page.Controls.Add(freezePanel);
        freezeLeft = Small("FREEZE LEFT", 8, 6, 140, () => FreezeStart(FZ_LEFT), freezePanel, "FREEZE LEFT: three beeps' time to hold the left controller where the hand should stay, then it stays there in the game while yours moves on.");
        freezeRight = Small("FREEZE RIGHT", 152, 6, 140, () => FreezeStart(FZ_RIGHT), freezePanel, "FREEZE RIGHT: the same for the right controller (the gun hand).");
        freezeBoth = Small("FREEZE BOTH", 296, 6, 140, () => FreezeStart(FZ_BOTH), freezePanel, "FREEZE BOTH: both controllers, after the countdown.");
        freezeLetGo = Small("LET GO", 440, 6, 100, FreezeLetGo, freezePanel, "LET GO: both hands follow the controllers again.");
        freezeButtons = new SkinCheckBox { Text = Term.Title("BUTTONS TOO"), Location = new Point(560, 8), Size = new Size(150, 24), ForeColor = Term.Ink, BackColor = Color.Transparent, Font = Term.Bold(10f) };
        freezePanel.Controls.Add(freezeButtons);
        Say(freezeButtons, "BUTTONS TOO: a frozen hand's grip, trigger and buttons are held as they were at the freeze, so letting go of the real grip does not drop what the hand holds.");
        freezeStick = new SkinCheckBox { Text = Term.Title("RIGHT STICK CLICK FREEZES"), Location = new Point(716, 8), Size = new Size(270, 24), ForeColor = Term.Ink, BackColor = Color.Transparent, Font = Term.Bold(10f) };
        freezePanel.Controls.Add(freezeStick);
        Say(freezeStick, "RIGHT STICK CLICK FREEZES: in the headset, clicking the right stick in freezes both hands, and again lets them go (Hand Freeze's own toggle, while this window is open).");
        freezeState = Label("", 8, 50, 1280, 22, Term.Ink, freezePanel);
        freezeState.Font = Term.F(10.5f);
        Say(freezeState, "Which hands are frozen now.");
        freezeLayer = Label("", 8, 80, 1280, 40, Term.Dim, freezePanel);
        freezeLayer.Font = Term.F(9.5f);
        Say(freezeLayer, "Whether Hand Freeze's layer is on and whether the game has it.");
        SetPageHeight(TAB_FREEZE, freezePanel.Bottom + 8);
    }

    bool FreezeOpen() {
        if (freezeView != null) return true;
        try {
            freezeFile = MemoryMappedFile.CreateOrOpen(FREEZE_BLOCK, FREEZE_SIZE);
            freezeView = freezeFile.CreateViewAccessor(0, FREEZE_SIZE);
            if (freezeView.ReadUInt32(0) != FREEZE_MAGIC) { freezeView.Write(4, FREEZE_VERSION); freezeView.Write(0, FREEZE_MAGIC); }
            return true;
        } catch (Exception) { freezeView = null; return false; }
    }
    int Frozen { get { return freezeView == null ? 0 : freezeView.ReadInt32(FZ_FROZEN); } }
    bool FreezeLayerOn() {
        try {
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Khronos\OpenXR\1\ApiLayers\Implicit")) {
                if (k == null) return false;
                foreach (var n in k.GetValueNames())
                    if (n.EndsWith("hand_freeze_layer.json", StringComparison.OrdinalIgnoreCase) && k.GetValue(n) is int && (int)k.GetValue(n) == 0) return true;
            }
        } catch (Exception) { }
        return false;
    }
    void FreezeStart(int hands) {
        if (!FreezeOpen()) { Notice("Hand Freeze's block could not be opened"); return; }
        freezeCountHands = hands;
        freezeCountUntil = NowMs + FREEZE_COUNT_MS;
        freezeBeeped = 4;
        Refresh2();
    }
    void FreezeNow(int hands) {
        if (!FreezeOpen()) return;
        bool buttons = freezeButtons.Checked;
        if ((hands & FZ_LEFT) != 0) freezeView.Write(FZ_GEN_LEFT, freezeView.ReadInt32(FZ_GEN_LEFT) + 1);   // fresh poses for these hands
        if ((hands & FZ_RIGHT) != 0) freezeView.Write(FZ_GEN_RIGHT, freezeView.ReadInt32(FZ_GEN_RIGHT) + 1);
        int b = freezeView.ReadInt32(FZ_BUTTONS);
        freezeView.Write(FZ_BUTTONS, buttons ? b | hands : b & ~hands);                                   // before the poses
        freezeView.Write(FZ_FROZEN, Frozen | hands);
        freezeMine |= hands;
    }
    void FreezeLetGo() {
        freezeCountUntil = -1;
        if (!FreezeOpen()) return;
        freezeView.Write(FZ_FROZEN, 0);
        freezeView.Write(FZ_BUTTONS, 0);
        freezeMine = 0;
        Refresh2();
    }
    // the app closing: a freeze this window made is let go (as the Hand Freeze app does)
    void FreezeClosing() {
        if (freezeView == null) return;
        try {
            if (freezeMine != 0) { freezeView.Write(FZ_FROZEN, Frozen & ~freezeMine); freezeView.Write(FZ_BUTTONS, freezeView.ReadInt32(FZ_BUTTONS) & ~freezeMine); }
            freezeView.Write(FZ_STICK_TOGGLE, 0); freezeView.Write(FZ_APP_HEARTBEAT, 0UL);
            freezeView.Dispose(); freezeFile.Dispose();
        } catch (Exception) { }
        freezeView = null;
    }

    // every tick: the countdown, the stick toggle's heartbeat (only once the block is open: opening the Freeze tab or a
    // FREEZE opens it, so a window that never used Freeze leaves the layer alone)
    void FreezeTick() {
        if (freezeView == null) return;
        if (freezeCountUntil >= 0) {
            long left = freezeCountUntil - NowMs;
            int second = (int)((left + 999) / 1000);
            if (left > 0 && second < freezeBeeped) { freezeBeeped = second; Beep(880, 60); }
            if (left <= 0) { FreezeNow(freezeCountHands); freezeCountUntil = -1; Beep(1320, 160); Refresh2(); }
        }
        bool stick = freezeStick != null && freezeStick.Checked;
        freezeView.Write(FZ_STICK_TOGGLE, stick ? 1 : 0);
        freezeView.Write(FZ_TOGGLE_BUTTONS, freezeButtons != null && freezeButtons.Checked ? 1 : 0);
        freezeView.Write(FZ_APP_HEARTBEAT, stick ? GetTickCount64() : 0UL);
    }

    // five times a second (Refresh2)
    void RefreshFreeze() {
        if (freezeState == null) return;
        if (tabNow == TAB_FREEZE) FreezeOpen();
        int f = Frozen;
        string s = freezeCountUntil >= 0 ? "Hold still: " + (freezeCountHands == FZ_BOTH ? "both hands" : freezeCountHands == FZ_LEFT ? "the left hand" : "the right hand") + " freeze in " + Math.Max(1, (freezeCountUntil - NowMs + 999) / 1000) + " ..."
                 : f == 0 ? "No hand is frozen: both follow the controllers." : "FROZEN: " + (f == FZ_BOTH ? "both hands" : f == FZ_LEFT ? "the left hand" : "the right hand") + ".   LET GO gives them back.";
        if (freezeState.Text != s) { freezeState.Text = s; freezeState.ForeColor = f != 0 ? Term.Good : Term.Ink; }
        bool on = FreezeLayerOn(), game = false;
        string name = "";
        if (freezeView != null) {
            ulong hb = freezeView.ReadUInt64(FZ_HEARTBEAT);
            game = hb != 0 && GetTickCount64() - hb < FREEZE_CONNECTED_MS;
            var chars = new char[64];
            freezeView.ReadArray(FZ_GAME_NAME, chars, 0, 64);
            int n = Array.IndexOf(chars, '\0');
            name = new string(chars, 0, n < 0 ? 64 : n);
        }
        string l = !on ? "Hand Freeze's layer is OFF: turn it on once in the Hand Freeze app (its ON button), then start the game again. Until then the buttons here do nothing in the game."
                 : game ? "Hand Freeze's layer is on and the game has it (" + name + ")."
                 : "Hand Freeze's layer is on, but no game has it right now (start the game in VR, or on the OpenXR Simulator).";
        if (freezeLayer.Text != l) freezeLayer.Text = l;
    }
}
