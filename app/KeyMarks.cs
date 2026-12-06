// KeyMarks.cs -- Enhanced VR Presence, step 2b (2026-12-06): a mark per key frame, in a thin strip right above the
// timeline's slider, each over the slider's own place for that frame. Clicking a mark puts the slider on that key (and so
// "picks" it: the six tune buttons then move it). The key the slider stands on is drawn amber, the others green. Nothing in
// it moves by itself (the family rule for helper windows).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

class KeyMarks : Control {
    const int PAD = 14;                    // the kit's slider keeps its track this far in from both sides (Skin.cs FancySlider.PAD)
    const int HALF_W = 6, HIT_PX = 9;
    public int Steps = 60;
    public int Current = -1;               // the frame the slider stands on
    public int Finish = -1;                // 2026-12-06: the finish mark (FINISH FROM HERE), -1 = none: a red bar with a flag
    List<int> keys = new List<int>();
    public event Action<int> Picked;       // a mark was clicked: its frame

    public KeyMarks() {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
    }

    public void SetFinish(int finish) { if (finish != Finish) { Finish = finish; Invalidate(); } }
    public void SetKeys(List<TrackKey> now, int current) {
        var at = new List<int>();
        if (now != null) foreach (var k in now) at.Add(k.At);
        bool same = at.Count == keys.Count && current == Current;
        for (int i = 0; same && i < at.Count; i++) same = at[i] == keys[i];
        if (same) return;
        keys = at; Current = current;
        Invalidate();
    }

    float XOf(int step) { return PAD + Math.Max(1, ClientSize.Width - 2 * PAD) * (Steps == 0 ? 0f : step / (float)Steps); }

    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float h = ClientSize.Height - 1;
        if (Finish > 0) {   // the finish mark: from here the game finishes the move by itself
            float x = XOf(Finish);
            using (var pen = new Pen(Enabled ? Term.Bad : Term.Dim, 3f)) g.DrawLine(pen, x, 0, x, h);
            using (var br = new SolidBrush(Enabled ? Term.Bad : Term.Dim)) g.FillPolygon(br, new[] { new PointF(x, 0), new PointF(x + 9, 2), new PointF(x, 5) });
        }
        foreach (int k in keys) {
            float x = XOf(k);
            Color c = !Enabled ? Term.Dim : k == Current ? Term.Warn : Term.Ink;
            using (var br = new SolidBrush(c))
                g.FillPolygon(br, new[] { new PointF(x - HALF_W, 0), new PointF(x + HALF_W, 0), new PointF(x, h) });
        }
    }

    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnMouseDown(MouseEventArgs e) {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || !Enabled) return;
        int best = -1; float bestD = HIT_PX + 1;
        foreach (int k in keys) { float d = Math.Abs(XOf(k) - e.X); if (d < bestD) { bestD = d; best = k; } }
        if (Finish > 0) { float d = Math.Abs(XOf(Finish) - e.X); if (d < bestD) { bestD = d; best = Finish; } }   // the flag too (Tefa 2026-12-06)
        if (best >= 0 && Picked != null) Picked(best);
    }
}
