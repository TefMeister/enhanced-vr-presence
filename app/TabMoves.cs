// TabMoves.cs -- Enhanced VR Presence, step 2a (2026-12-06): the Moves tab. The move's own buttons (the timeline) live in
// the bottom band (Shell.cs); this tab holds what belongs to the move but not to the slider: HOLD and tuning the frame the
// slider stands on, and (step 2b, 2026-12-06) making and removing key frames (Tefa, 2026-12-06: "i really need to be able to tune all the moving parts"; "PUPPET to be changed to
// HOLD and no description of what it does": what everything does is in HELP & INFO).
using System.Drawing;
using System.Windows.Forms;

partial class MainWindow {
    void BuildMovesTab(SkinPanel page) {
        puppetBox = new SkinCheckBox { Text = "HOLD", Location = new Point(10, 8), Size = new Size(90, 24), ForeColor = Term.Ink, BackColor = Color.Transparent, Font = Term.Bold(10f) };
        puppetBox.CheckedChanged += (s, e) => SetPuppet(puppetBox.Checked);
        page.Controls.Add(puppetBox);
        Say(puppetBox, "HOLD: the left hand is placed by the move instead of by the controller, so it stays exactly still while you look and tune.\nOff, or this window closed: the hand is the controller's again within 2 seconds.");
        keyHereButton = Small("KEY HERE", 110, 6, 100, KeyHere, page, "KEY HERE: the frame the slider stands on becomes a key frame, at the place the magazine has there now (nothing jumps).\nThen the six buttons below move it, and the move runs straight from key to key.");
        finishButton = Small("FINISH FROM HERE", 340, 6, 150, () => SetFinish(link.Step), page, "FINISH FROM HERE: in VR, once the player has pushed the magazine this far along its path, the game pushes it home by itself (also if the left grip is let go then); the hand stays on it, then glides back to the controller.\nBefore this mark, letting go drops it. A red flag over the slider shows where it is. Saved with the move and in setups.");
        noFinishButton = Small("REMOVE FLAG", 494, 6, 120, () => SetFinish(-1), page, "REMOVE FLAG: the finish mark (the red flag) goes; in VR the magazine goes in by itself the moment it touches the well, as before.");
        removeKeyButton = Small("REMOVE KEY", 214, 6, 110, RemoveKey, page, "REMOVE KEY: the key on this frame goes; the move runs straight past it again.\nThe first and the last frame always stay keys.");

        tuneLabel = Label("", 10, 40, 1000, 20, Term.Ink, page);
        tuneLabel.Font = Term.F(9.5f);
        Say(tuneLabel, "Which key frame the six buttons below move, and where it is now, in mm from where the magazine sits when seated.");
        string[] names = { "◀ left", "right ▶", "down", "up", "back", "front" };
        string[] helps = { "Move this frame 1 mm to the LEFT (Shift: 5 mm).", "Move this frame 1 mm to the RIGHT (Shift: 5 mm).", "Move this frame 1 mm DOWN (Shift: 5 mm).",
                           "Move this frame 1 mm UP (Shift: 5 mm).", "Move this frame 1 mm BACK, toward you (Shift: 5 mm).", "Move this frame 1 mm to the FRONT, toward the muzzle (Shift: 5 mm)." };
        for (int i = 0; i < 6; i++) {
            int axis = i / 2; double sign = (i % 2 == 0 ? -1 : 1) * (axis == 0 ? RIGHT_IS : 1);
            tuneButtons[i] = Small(names[i], 10 + i * 82, 66, 76, () => Nudge(axis, sign), page, helps[i] + "\nThey move the KEY the slider stands on (a mark above the slider, amber when it is this one). Not on a key: KEY HERE first.");
        }
    }
}
