// PartMoves.cs -- Enhanced VR Presence, RE8-140 (2026-12-14): EVERY MOVING PART OF A GUN GETS ITS OWN MOVE, WITH THE HAND
// KEYED ALONG IT. Design: visceral-re8-vr modding-notes/2026-12-14-re8-140-part-moves-design.md.
//
// Tefa, 2026-12-13: "play every moving part of the weapon one frame at the time, with the hand on this part and each frame
// for me to be able to fine tune the hand pose ... change how the hand is positioned throughout the pull, giving it a much
// more natural feel and look."
//
// How it sits in the window:
//   - The mod says which Grip zones rows have a part that moves and what the move is called (evp_state.json "partmoves":
//     the slide's rows on a pistol "Slide rack", a pump gun's front grip "Pump action", a rifle's bolt "Bolt rack").
//   - With such a row open, the Moves band's first button carries that title. HAND ON (or that button) puts the hand on the
//     part and starts the move at frame 0 = the part at rest; the last frame = fully pulled. The big slider, FIRST / LAST,
//     the steps, KEY HERE and REMOVE KEY work on it as on the magazine's move.
//   - The keys sit on HOW FAR THE PART IS PULLED (frame / 60), not on time: a real pull in the headset reads the same keys.
//   - On a key: the six move buttons place the HAND on the part (1 mm), the six turn buttons here turn it (1 degree), and
//     the Hand poses tab poses its fingers (the key's own pose file, TabPoses.cs). Between keys everything blends.
// The magazine's move is unchanged; its keys get finger poses the same way.
using System;
using System.IO;
using System.Windows.Forms;

partial class MainWindow {
    const string MAG_MOVE = Link.MOVE;
    readonly SkinButton[] turnButtons = new SkinButton[6];

    // a part's move is on the slider (not the magazine's)
    bool PartMoveOn { get { return link.Move != "" && link.Move != MAG_MOVE; } }
    PartMoveSeen PartMoveOfRow(string row) { return row == "" || vrFace ? null : state.PartMoves.Find(m => m.Row == row); }
    // what the band plays: the open row's move when its part has one (null = the magazine's)
    PartMoveSeen BandMove { get { return PartMoveOfRow(zonePicked); } }

    // HAND ON on a row whose part moves: that move from frame 0 (pm null = the row has none: nothing on the slider)
    void StartPartMove(PartMoveSeen pm) {
        if (pm == null || state.Gun <= 0) return;
        link.TrackGun = state.Gun.ToString(); link.TrackMove = pm.Move;
        if (!link.EnsureMove(link.TrackGun, pm.Move)) { Notice("the move could not be written into tracks.json"); link.UseMagTrack(); ReadKeys(); return; }
        link.Move = pm.Move; link.Step = 0;
        ReadKeys();
    }
    void EndPartMove() {
        if (!PartMoveOn) return;
        link.Move = ""; link.Step = 0;
        link.UseMagTrack();
        ReadKeys();
    }
    // five times a second: another gun came into the hand, or the row lost its move: the hand is freed
    void PartMoveWatch() {
        if (!PartMoveOn || !state.Alive) return;
        if (ApproachWatch()) return;   // 2026-12-17 (RE8-153): an approach goes by its zone, not by a moving part
        if (state.Gun.ToString() != link.TrackGun || PartMoveOfRow(link.Zone) == null) ZoneHandFree();
    }

    // the band's first button and the slider's ends follow what it plays
    string bandShown;
    void RefreshBand(PartMoveSeen band) {
        if (moveButton == null || slider == null) return;
        bool near = ApproachOn;   // 2026-12-17 (RE8-153): HAND APPROACH plays the hand into the zone
        string title = near ? "Hand approach" : band != null ? band.Title : "Magazine insert";
        if (title == bandShown) return;
        bandShown = title;
        moveButton.Text = title;
        slider.LeftText = near ? "AT THE EDGE" : band != null ? "AT REST" : "AT THE MOUTH";
        slider.RightText = near ? "IN THE MIDDLE" : band != null ? "FULLY PULLED" : "SEATED";
        slider.Invalidate();
        Say(moveButton, band != null
            ? title.ToUpperInvariant() + ": the left hand goes onto this part (the same as HAND ON) and the slider plays its pull: the first frame = the part at rest, the last = fully pulled, the hand riding it.\nKEY HERE makes a frame a key: there the hand's place on the part (the buttons under the slider) and its fingers (the Hand poses tab) are tuned. Between keys it all blends. The keys sit on how far the part is pulled, so a real pull in the headset uses them too."
            : "MAGAZINE INSERT: the magazine leaves the gun into the left hand and the hand is put on the move's FIRST frame (the magazine at the mouth of the well). Then step through it.");
    }

    // the hand's turn on the part, per key: 1 degree a click (Shift: 5)
    void BuildTurnButtons(Control page, int x, int y) {
        string[] names = { "tilt −", "tilt +", "turn −", "turn +", "roll −", "roll +" };
        string[] helps = { "TILT the hand on the part, 1 degree (Shift: 5): about the gun's left-right line (the fingers dip toward the barrel, or lift).",
                           "TURN the hand on the part, 1 degree (Shift: 5): about the gun's up-down line.",
                           "ROLL the hand on the part, 1 degree (Shift: 5): about the barrel's line." };
        for (int i = 0; i < 6; i++) {
            int axis = i / 2; double sign = i % 2 == 0 ? -1 : 1;
            turnButtons[i] = Small(names[i], x + i * 82, y, 76, () => Turn(axis, sign), page,
                helps[axis] + "\nOnly on a part's move (slide, pump, bolt), on the KEY the slider stands on. Between keys the hand turns evenly from one key to the next.");
        }
    }
    void Turn(int axis, double sign) {
        if (!OnKey || !PartMoveOn) return;
        link.TurnKey(link.Step, axis, sign * (Down(Keys.ShiftKey) ? 5.0 : 1.0));
        ReadKeys();
        Changed();
        Refresh2();
    }

    // ---- the fingers per key (the Hand poses tab) ------------------------------------------------------------------------
    // the hand's spot the move on the slider belongs to (the mod's names, handpose.cpp)
    string PoseMoveSpot {
        get {
            if (link.Move == MAG_MOVE) return "magazine in hand";
            if (ApproachOn) return ReadyAtRow(link.Zone);   // 2026-12-17 (RE8-153): the fingers coming into the zone
            // 2026-12-22 (DRK-039): a game that names the spot of a row's move itself ("partmoves" "spot") is taken at its
            // word: The Darkness has a "magazine" and a "pump" this list does not know. (The list is searched directly:
            // PartMoveOfRow answers nothing in the headset's face.) Village says no spot and stays on the list below.
            var said = state.PartMoves.Find(m => m.Row == link.Zone && m.Move == link.Move);
            if (said != null && !string.IsNullOrEmpty(said.Spot)) return said.Spot;
            switch (link.Zone) { case "part": return "slide"; case "slide-left": return "slide from the left"; case "grip": return "front grip"; default: return ""; }
        }
    }
    // the left hand is on a move and at that move's spot: its pose is keyed along the move
    bool PoseKeyed { get { return link.Puppet && link.Move != "" && state.LSpot != "" && state.LSpot == PoseMoveSpot; } }
    // the pose file of a key: frame 0 = the spot's own, frame N = "... @ N"
    string PoseKeyName(int step) { return state.GunName + " @ " + PoseMoveSpot + (step > 0 ? " @ " + step : ""); }
    // REMOVE KEY: the key's pose file goes into the guns folder's "removed" (kept, as REMOVE THIS POSE did)
    void PoseKeyGone(int step) {
        if (step <= 0 || state.GunName == "" || PoseMoveSpot == "") return;
        string path = PosePath(PoseKeyName(step));
        if (path == null || !File.Exists(path)) return;
        try {
            string dir = Path.Combine(PoseGunsDir, "removed");
            Directory.CreateDirectory(dir);
            string to = Path.Combine(dir, Path.GetFileNameWithoutExtension(path) + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ".json");
            File.Move(path, to);
            poseLoadedFor = "";
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
