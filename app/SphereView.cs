// SphereView.cs -- Enhanced VR Presence, RE8-219 step E (2026-12-22): THE 3D VIEW of the picked collision sphere.
// Tefa: "in real time the 3d shape also changes in the app's separate window for it ... visible nodes around it that connect
// with a thin line to the spot on the sphere". A small window of its own (wide, not tall; nothing in it moves by itself):
// the picked sphere with its nodes and their lines, drawn by this file alone (shaded discs in depth order, no 3D library).
//   LEFT button held + move    turn the view
//   click a node               it is picked (white)
//   RIGHT button held on a node + move    the node moves in the view's plane; the game takes it at once
//   the wheel                  nearer / further
// The sphere's own axes: x left / right, y up / down, z back / front (its bone's, as the sliders); the shape's line is
// drawn along z turned by TURN and TILT.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

class SphereView : Form {
    public double R = 0.01, Len, Yaw, Pitch;                 // metres, degrees
    public readonly List<double[]> Nodes = new List<double[]>();   // x y z r, metres
    public int Picked = -1;
    public Color Ink = Color.FromArgb(120, 230, 140);
    public string Title = "";
    public Action<int> NodePicked;
    public Action<int, double, double, double> NodeMoved;
    double viewYaw = 0.6, viewPitch = 0.35, zoom = 1.0;
    Point last; int dragNode = -1; bool turning;

    public SphereView() {
        Text = "Sphere 3D view"; FormBorderStyle = FormBorderStyle.SizableToolWindow; ShowInTaskbar = false;
        ClientSize = new Size(560, 340); BackColor = Color.FromArgb(6, 14, 8); DoubleBuffered = true; StartPosition = FormStartPosition.Manual;
        MouseDown += (s, e) => { last = e.Location; int n = NodeAt(e.Location); if (e.Button == MouseButtons.Right && n >= 0) dragNode = n; else if (e.Button == MouseButtons.Left) { if (n >= 0) { Picked = n; if (NodePicked != null) NodePicked(n); Invalidate(); } else turning = true; } };
        MouseUp += (s, e) => { dragNode = -1; turning = false; };
        MouseMove += (s, e) => {
            int dx = e.X - last.X, dy = e.Y - last.Y; last = e.Location;
            if (turning) { viewYaw += dx * 0.01; viewPitch = Math.Max(-1.5, Math.Min(1.5, viewPitch + dy * 0.01)); Invalidate(); }
            else if (dragNode >= 0 && dragNode < Nodes.Count) {
                double k = Scale(); var d = Back(dx / k, -dy / k, 0);
                var n = Nodes[dragNode]; n[0] += d[0]; n[1] += d[1]; n[2] += d[2];
                if (NodeMoved != null) NodeMoved(dragNode, n[0], n[1], n[2]);
                Invalidate();
            }
        };
        MouseWheel += (s, e) => { zoom = Math.Max(0.3, Math.Min(4.0, zoom * (e.Delta > 0 ? 1.15 : 0.87))); Invalidate(); };
        Resize += (s, e) => Invalidate();
        FormClosing += (s, e) => { if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); } };
    }

    double Extent() { double m = R + Len * 0.5; foreach (var n in Nodes) m = Math.Max(m, Math.Sqrt(n[0] * n[0] + n[1] * n[1] + n[2] * n[2]) + n[3]); return Math.Max(m, 0.004); }
    double Scale() { return 0.42 * Math.Min(ClientSize.Width, ClientSize.Height - 24) / Extent() * zoom; }
    // the sphere's own axes -> the view (x right, y up, z toward the eye)
    double[] To(double x, double y, double z) {
        double cy = Math.Cos(viewYaw), sy = Math.Sin(viewYaw), cp = Math.Cos(viewPitch), sp = Math.Sin(viewPitch);
        double x1 = x * cy + z * sy, z1 = -x * sy + z * cy;
        return new[] { x1, y * cp - z1 * sp, y * sp + z1 * cp };
    }
    double[] Back(double x, double y, double z) {
        double cy = Math.Cos(viewYaw), sy = Math.Sin(viewYaw), cp = Math.Cos(viewPitch), sp = Math.Sin(viewPitch);
        double y1 = y * cp + z * sp, z1 = -y * sp + z * cp;
        return new[] { x * cy - z1 * sy, y1, x * sy + z1 * cy };
    }
    PointF Screen(double[] v, double k) { return new PointF((float)(ClientSize.Width * 0.5 + v[0] * k), (float)((ClientSize.Height + 20) * 0.5 - v[1] * k)); }
    double[] LineDir() { double a = Yaw * Math.PI / 180, b = Pitch * Math.PI / 180; return new[] { Math.Sin(a) * Math.Cos(b), Math.Sin(b), Math.Cos(a) * Math.Cos(b) }; }
    int NodeAt(Point p) {
        double k = Scale(); int best = -1; double bestZ = -1e9;
        for (int i = 0; i < Nodes.Count; i++) {
            var v = To(Nodes[i][0], Nodes[i][1], Nodes[i][2]); var s = Screen(v, k); double r = Math.Max(6, Nodes[i][3] * k);
            if ((p.X - s.X) * (p.X - s.X) + (p.Y - s.Y) * (p.Y - s.Y) <= r * r && v[2] > bestZ) { best = i; bestZ = v[2]; }
        }
        return best;
    }

    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        double k = Scale();
        // every disc: { depth, x, y, z (view), radius, kind (0 the sphere, 1 a node), index }
        var discs = new List<double[]>();
        var d = LineDir(); int steps = Len > 0.0005 ? 14 : 0;
        for (int i = 0; i <= steps; i++) { double t = steps == 0 ? 0 : (i / (double)steps - 0.5) * Len; var v = To(d[0] * t, d[1] * t, d[2] * t); discs.Add(new[] { v[2], v[0], v[1], v[2], R, 0, 0 }); }
        for (int i = 0; i < Nodes.Count; i++) { var v = To(Nodes[i][0], Nodes[i][1], Nodes[i][2]); discs.Add(new[] { v[2], v[0], v[1], v[2], Nodes[i][3], 1, i }); }
        discs.Sort((a, b) => a[0].CompareTo(b[0]));
        // the thin lines first (the discs in front cover them where they should)
        using (var pen = new Pen(Color.FromArgb(200, 255, 255, 255), 1f))
            foreach (var n in Nodes) g.DrawLine(pen, Screen(To(0, 0, 0), k), Screen(To(n[0], n[1], n[2]), k));
        foreach (var c in discs) {
            var s = Screen(new[] { c[1], c[2], c[3] }, k); float r = (float)Math.Max(2, c[4] * k);
            bool node = c[5] == 1, white = node ? (int)c[6] == Picked : Picked < 0;
            Color baseCol = white ? Color.White : node ? Ink : Picked >= 0 ? Color.FromArgb(184, 184, 184) : Ink;
            using (var path = new GraphicsPath()) {
                path.AddEllipse(s.X - r, s.Y - r, 2 * r, 2 * r);
                using (var br = new PathGradientBrush(path)) {
                    br.CenterPoint = new PointF(s.X - r * 0.35f, s.Y - r * 0.35f);
                    br.CenterColor = baseCol;
                    br.SurroundColors = new[] { Color.FromArgb(255, baseCol.R / 3, baseCol.G / 3, baseCol.B / 3) };
                    g.FillPath(br, path);
                }
            }
        }
        using (var f = new Font("Segoe UI", 9f)) using (var b = new SolidBrush(Color.FromArgb(150, 220, 160))) {
            g.DrawString(Title == "" ? "No sphere picked" : Title + "   ·   size " + (R * 1000).ToString("0") + " mm" + (Len > 0 ? ", length " + (Len * 1000).ToString("0") + " mm" : "") + "   ·   " + Nodes.Count + " nodes", f, b, 6, 4);
            g.DrawString("left drag: turn   ·   click a node: pick   ·   right drag a node: move it   ·   wheel: zoom", f, b, 6, ClientSize.Height - 20);
        }
    }
}
