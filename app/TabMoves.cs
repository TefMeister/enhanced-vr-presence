// TabMoves.cs -- Enhanced VR Presence, step 2a (2026-12-06): the Moves tab. The move's own buttons (the timeline) live in
// the bottom band (Shell.cs); this tab holds what belongs to the move but not to the slider: PUPPET and tuning the frame
// the slider stands on (Tefa, 2026-12-06: "i really need to be able to tune all the moving parts").
using System.Drawing;
using System.Windows.Forms;

partial class MainWindow {
    void BuildMovesTab(SkinPanel page) {
        Label("MOVES  (LEMI)", 14, 10, 300, 24, Look.Ink, page).Font = new Font(Font, FontStyle.Bold);
        puppetBox = new SkinCheckBox { Text = "PUPPET: the left hand is placed by the move", Location = new Point(14, 40), Size = new Size(380, 28), ForeColor = Look.Ink, BackColor = Color.Transparent };
        puppetBox.Font = Small();
        puppetBox.CheckedChanged += (s, e) => SetPuppet(puppetBox.Checked);
        page.Controls.Add(puppetBox);
        Label("\"Magazine insert\" (below) puts the magazine in the left hand at the mouth of the well. LET GO seats it and gives the hand back.",
              400, 44, 900, 22, Look.Dim, page).Font = Tiny();

        tuneLabel = Label("", 14, 84, 900, 22, Look.Ink, page);
        tuneLabel.Font = Small();
        string[] names = { "◀ left", "right ▶", "down", "up", "back", "front" };
        for (int i = 0; i < 6; i++) {
            int axis = i / 2; double sign = (i % 2 == 0 ? -1 : 1) * (axis == 0 ? RIGHT_IS : 1);
            tuneButtons[i] = Button(names[i], 14 + i * 84, 112, 78, 30, () => Nudge(axis, sign), page);
            tuneButtons[i].Font = Small();
        }
        Label("1 mm a click, Shift: 5 mm", 526, 118, 300, 22, Look.Dim, page).Font = Tiny();
    }
}
