// Help.cs -- Enhanced VR Presence: HELP & INFO (Tefa, 2026-12-06: "we need a button that says HELP & INFO for all the
// features and what each button does, it has to work by moving the mouse to a button and when HELP & INFO is on, then it
// shows what something does next to the mouse pointer in dark yellow bold font - text has to be on the left side of the
// mouse to not go beyond the edge of the screen").
//
// Every control that needs words gets them with Say(control, text). While HELP & INFO is on, the window looks five times a
// second at what is under the pointer and shows its words in a small box whose RIGHT edge is just left of the pointer.
// The box never takes the keyboard and never moves by itself; it only follows the pointer.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

class HelpTip : Form {
    readonly Label text;
    public HelpTip() {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(10, 10, 4);
        Padding = new Padding(8, 6, 8, 6);
        text = new Label { AutoSize = true, MaximumSize = new Size(420, 0), ForeColor = Term.Help, BackColor = BackColor, Font = Term.Bold(10f), Location = new Point(8, 6) };
        Controls.Add(text);
        Opacity = 0.97;   // (makes it a layered window, which WS_EX_TRANSPARENT needs to let the mouse through)
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams {
        // 2026-12-06 (Tefa: "when HELP & INFO box is showing, then F stops working"): it never takes the keyboard or the mouse:
        // layered + transparent = every click and move goes through it to what is under it
        get { var cp = base.CreateParams; cp.ExStyle |= 0x08000000 /* WS_EX_NOACTIVATE */ | 0x80 /* WS_EX_TOOLWINDOW */ | 0x80000 /* WS_EX_LAYERED */ | 0x20 /* WS_EX_TRANSPARENT */; return cp; }
    }
    protected override void WndProc(ref Message m) {
        if (m.Msg == 0x21 /* WM_MOUSEACTIVATE */) { m.Result = (IntPtr)3 /* MA_NOACTIVATE */; return; }
        base.WndProc(ref m);
    }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        using (var pen = new Pen(Term.Help)) e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }
    // the box's right edge 14 px left of the pointer, its middle at the pointer's height, kept on the screen
    public void ShowAt(string words, Point pointer) {
        if (text.Text != words) text.Text = words;
        var size = new Size(text.PreferredSize.Width + 16, text.PreferredSize.Height + 12);
        var area = Screen.FromPoint(pointer).WorkingArea;
        int x = Math.Max(area.Left, pointer.X - 14 - size.Width), y = Math.Max(area.Top, Math.Min(pointer.Y - size.Height / 2, area.Bottom - size.Height));
        if (Bounds != new Rectangle(x, y, size.Width, size.Height)) Bounds = new Rectangle(x, y, size.Width, size.Height);
        if (!Visible) Show();
    }
}

partial class MainWindow {
    readonly Dictionary<Control, string> helpWords = new Dictionary<Control, string>();
    HelpTip helpTip;
    SkinButton helpButton;
    bool helpOn;
    Control helpUnder;
    Point helpAt;

    void Say(Control c, string words) { if (c != null) helpWords[c] = words; }

    void ToggleHelp() {
        helpOn = !helpOn;
        helpButton.BackColor = helpOn ? Term.Lit : Term.ButtonBack;
        helpButton.ForeColor = helpOn ? Term.Help : Term.Ink;
        if (!helpOn && helpTip != null) helpTip.Hide();
        helpUnder = null;
    }

    // the deepest visible control under the pointer that has words (or a parent of it that has)
    Control HelpTarget(Point screen) {
        if (!Bounds.Contains(screen)) return null;
        Control c = this, found = null;
        while (c != null) {
            if (helpWords.ContainsKey(c)) found = c;
            Control next = null;
            var local = c.PointToClient(screen);
            for (int i = 0; i < c.Controls.Count; i++) {
                var k = c.Controls[i];
                if (k.Visible && k.Bounds.Contains(local)) { next = k; break; }
            }
            c = next;
        }
        return found;
    }

    void HelpTick() {
        if (!helpOn) return;
        var p = Cursor.Position;
        var c = HelpTarget(p);
        if (c == null) { if (helpTip != null && helpTip.Visible) helpTip.Hide(); helpUnder = null; return; }
        if (c == helpUnder && p == helpAt && helpTip != null && helpTip.Visible) return;
        helpUnder = c; helpAt = p;
        if (helpTip == null) helpTip = new HelpTip();
        helpTip.ShowAt(helpWords[c], p);
    }
}
