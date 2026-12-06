// TermButton.cs -- Enhanced VR Presence (2026-12-06): a button that is greyed out keeps readable words. Tefa, 2026-12-06:
// "cannot see the grayed out button texts, please make them a sligtly dareker green than the selectable ones". The stock
// flat button draws a disabled button's words in the system's grey, which all but vanishes on this black; here a disabled
// button is drawn by the app itself: the same box, a darker edge, the words in Term.Off. An enabled button is left to the
// kit (kit\Skin.cs SkinButton, a copy that is not edited here).
using System.Drawing;
using System.Windows.Forms;

class TermButton : SkinButton {
    protected override void OnPaint(PaintEventArgs e) {
        if (Enabled) { base.OnPaint(e); return; }
        var g = e.Graphics;
        var r = ClientRectangle;
        using (var back = new SolidBrush(BackColor)) g.FillRectangle(back, r);
        using (var edge = new Pen(Term.OffEdge)) g.DrawRectangle(edge, 0, 0, r.Width - 1, r.Height - 1);
        TextRenderer.DrawText(g, Text, Font, r, Term.Off,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }
    protected override void OnEnabledChanged(System.EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
}
