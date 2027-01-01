// ZonePicture.cs -- Enhanced VR Presence (2027-01-01, RE8-370 / RE8-369, step C): THE PICTURE OF THE OPEN ROW'S SHAPE.
//
// Tefa, 2027-01-01: "shape it how i want to, make a 3d star if i wanted to shape it with nodes that can be added or removed".
// The node editor (ZoneNodes.cs) works by numbers; not every game can draw a shape in its world, so the window draws it itself:
// beside the open row's tuners, every NODE a ball of its thickness, every LINK a tube going from one thickness to the other,
// the PICKED node white, the other shape of the row (the GRIP ANIMATION ZONE while the grip zone is worked on, and the other
// way round) see-through in another colour, the zone's middle marked, and the gun's own lines from the middle with a tick a
// centimetre, so a slider's number can be read off the picture.
//
// A STILL picture (the family rule: nothing in a helper window moves by itself): drawn once into a bitmap when something
// changed (the file, the picked node, the view), and only copied to the screen after that. Turned by the buttons under it
// (15 degrees a press), VIEW walks five set views, - / + zoom; as extras a left drag turns it and a click on a node picks it.
// Drawn by this file alone, as SphereView.cs is: shaded discs in depth order, no 3D library.
//
// Axes as zones.json has them: x = the gun's LEFT, y up, z forward, metres, about the worked shape's middle. The animation
// zone's middle is the middle of the row's PART, so on a row that rides a part and is moved off it the two shapes do not
// share a middle: the game says where the row stands on its part (the state's zones[].at and .onpart).
//
// The test hook reads what was drawn from this control's tag: shape, nodes, links, picked, lit, anim, animnodes, discs, view,
// and drawn (how often it was drawn anew: it stands still while nothing changes).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Text;
using System.Windows.Forms;

class ZonePicture : Control {
    public const int W = 330, BAR_H = 32, UNDER_H = 300;     // its width beside the tuners; the buttons' strip; its height when it has to go under them
    const double TURN_STEP_DEG = 15, ZOOM_STEP = 1.25, ZOOM_MIN = 0.4, ZOOM_MAX = 4.0, DRAG_DEG_PER_PX = 0.5;
    const int TUBE_STEPS_MAX = 48;
    static readonly double[][] VIEWS = { new[] { -35.0, 25.0 }, new[] { 0.0, 0.0 }, new[] { -90.0, 0.0 }, new[] { 90.0, 0.0 }, new[] { 0.0, 90.0 } };
    static readonly string[] VIEW_NAMES = { "from behind, a little right and above", "from behind (the shooter's eye)", "from the right side", "from the left side", "from above" };

    public Action<int> NodePicked;                            // a node clicked (its number from 0)
    double yawDeg = VIEWS[0][0], pitchDeg = VIEWS[0][1], zoom = 1.0;
    int view = 0;                                             // the set view shown (-1 = turned by hand)
    // what is shown (Show): both shapes of the row, each about its own middle
    List<double[]> grip = new List<double[]>(), anim = new List<double[]>();
    List<int[]> gripLinks = new List<int[]>(), animLinks = new List<int[]>();
    double[] animAt = { 0, 0, 0 };                            // the animation zone's middle about the grip zone's
    bool animAtKnown = true, gripMade, workAnim;
    int picked = -1;
    string title = "", shown;
    Color ink = Color.FromArgb(120, 230, 140);
    Bitmap pic;
    int drawn;                                                // how often the picture was drawn anew (the test hook: a still picture's count stands still)
    Point last; bool turning;
    // the last drawing's numbers (hit tests use them)
    double scale = 1; float midX, midY;

    public ZonePicture() {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        Size = new Size(W, UNDER_H);
        MouseDown += (s, e) => {
            if (e.Button != MouseButtons.Left || e.Y >= Height - BAR_H) return;
            last = e.Location;
            int n = NodeAt(e.Location);
            if (n >= 0) { if (NodePicked != null) NodePicked(n); } else turning = true;
        };
        MouseUp += (s, e) => { turning = false; };
        MouseMove += (s, e) => {
            if (!turning) return;
            int dx = e.X - last.X, dy = e.Y - last.Y; last = e.Location;
            if (dx == 0 && dy == 0) return;
            TurnBy(dx * DRAG_DEG_PER_PX, dy * DRAG_DEG_PER_PX);
        };
    }

    // ---- the view ----
    public void TurnBy(double yaw, double pitch) {
        yawDeg = ((yawDeg + yaw + 540) % 360) - 180;
        pitchDeg = Math.Max(-90, Math.Min(90, pitchDeg + pitch));
        view = -1;
        Render();
    }
    public void TurnStep(int yawSteps, int pitchSteps) { TurnBy(yawSteps * TURN_STEP_DEG, pitchSteps * TURN_STEP_DEG); }
    public void ZoomStep(int by) { zoom = Math.Max(ZOOM_MIN, Math.Min(ZOOM_MAX, by > 0 ? zoom * ZOOM_STEP : zoom / ZOOM_STEP)); Render(); }
    public void NextView() {
        view = (view + 1) % VIEWS.Length;
        yawDeg = VIEWS[view][0]; pitchDeg = VIEWS[view][1]; zoom = 1.0;
        Render();
    }
    public string ViewWords { get { return view >= 0 ? VIEW_NAMES[view] : "turned by hand"; } }

    // the buttons under the picture (made by the window, children of this control): kept in one row along its bottom
    public void PlaceBar() {
        int x = 4;
        foreach (Control c in Controls) { c.Location = new Point(x, Height - BAR_H + 2); x += c.Width + 4; }
    }
    protected override void OnResize(EventArgs e) { base.OnResize(e); PlaceBar(); if (shown != null) Render(); }

    // ---- what to show ----
    // Each node { x, y, z, r } in metres, the file's sense (+x = the gun's LEFT). gripMade = the grip zone HAS nodes in the file
    // (else the list is the plain ball or the stretched zone, shown as what ADD NODE would make of it).
    public void Show(string title, List<double[]> grip, List<int[]> gripLinks, bool gripMade, List<double[]> anim, List<int[]> animLinks,
                     double[] animAt, bool animAtKnown, bool workAnim, int picked, Color ink) {
        var b = new StringBuilder(title).Append('|').Append(gripMade).Append(workAnim).Append(animAtKnown).Append(picked).Append('|').Append(ink.ToArgb()).Append('|').Append(Term.Now.Name).Append('|');
        foreach (var n in grip) b.Append(n[0]).Append(',').Append(n[1]).Append(',').Append(n[2]).Append(',').Append(n[3]).Append(';');
        foreach (var l in gripLinks) b.Append(l[0]).Append('-').Append(l[1]).Append(';');
        b.Append('|');
        foreach (var n in anim) b.Append(n[0]).Append(',').Append(n[1]).Append(',').Append(n[2]).Append(',').Append(n[3]).Append(';');
        foreach (var l in animLinks) b.Append(l[0]).Append('-').Append(l[1]).Append(';');
        b.Append('|').Append(animAt[0]).Append(',').Append(animAt[1]).Append(',').Append(animAt[2]);
        string sig = b.ToString();
        if (sig == shown && pic != null) return;
        shown = sig;
        this.title = title; this.grip = grip; this.gripLinks = gripLinks; this.gripMade = gripMade; this.anim = anim; this.animLinks = animLinks;
        this.animAt = animAt; this.animAtKnown = animAtKnown; this.workAnim = workAnim; this.picked = picked; this.ink = ink;
        Render();
    }

    // ---- the drawing ----
    // the gun's axes -> the view: x right, y up, z toward the eye. Unturned, the eye is the shooter's: the gun's left is on the left.
    double[] To(double x, double y, double z) {
        double a = yawDeg * Math.PI / 180, b = pitchDeg * Math.PI / 180;
        double bx = -x, bz = -z;
        double x1 = bx * Math.Cos(a) + bz * Math.Sin(a), z1 = -bx * Math.Sin(a) + bz * Math.Cos(a);
        return new[] { x1, y * Math.Cos(b) - z1 * Math.Sin(b), y * Math.Sin(b) + z1 * Math.Cos(b) };
    }
    PointF Px(double[] v) { return new PointF((float)(midX + v[0] * scale), (float)(midY - v[1] * scale)); }
    static Color Shade(Color c, double by) { return Color.FromArgb(255, (int)Math.Min(255, c.R * by), (int)Math.Min(255, c.G * by), (int)Math.Min(255, c.B * by)); }
    static int Apart(Color a, Color b) { return Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B); }
    // the animation zone's colour: whichever of the two is further from the zone's own
    Color AnimInk { get { Color blue = Color.FromArgb(90, 170, 255), amber = Color.FromArgb(255, 190, 60); return Apart(blue, ink) >= Apart(amber, ink) ? blue : amber; } }

    // a shape's discs: { depth, x, y (view, metres), r (metres), kind (0 a node, 1 the picked node, 2 a tube), node index }
    int AddShape(List<double[]> discs, List<double[]> nodes, List<int[]> links, double[] at, int pickedNode) {
        foreach (var l in links) {
            if (l[0] >= nodes.Count || l[1] >= nodes.Count) continue;
            var na = nodes[l[0]]; var nb = nodes[l[1]];
            var va = To(na[0] + at[0], na[1] + at[1], na[2] + at[2]); var vb = To(nb[0] + at[0], nb[1] + at[1], nb[2] + at[2]);
            double len = Math.Sqrt((vb[0] - va[0]) * (vb[0] - va[0]) + (vb[1] - va[1]) * (vb[1] - va[1]) + (vb[2] - va[2]) * (vb[2] - va[2])) * scale;
            double thin = Math.Min(na[3], nb[3]) * scale;
            int steps = (int)Math.Max(2, Math.Min(TUBE_STEPS_MAX, Math.Ceiling(len / Math.Max(1.5, thin * 0.3))));
            for (int i = 1; i < steps; i++) {
                double t = i / (double)steps;
                discs.Add(new[] { va[2] + (vb[2] - va[2]) * t, va[0] + (vb[0] - va[0]) * t, va[1] + (vb[1] - va[1]) * t, na[3] + (nb[3] - na[3]) * t, 2, -1 });
            }
        }
        for (int i = 0; i < nodes.Count; i++) {
            var v = To(nodes[i][0] + at[0], nodes[i][1] + at[1], nodes[i][2] + at[2]);
            discs.Add(new[] { v[2], v[0], v[1], nodes[i][3], i == pickedNode ? 1 : 0, i });
        }
        return links.Count;
    }
    static double Reach(List<double[]> nodes, double[] at) {
        double m = Math.Sqrt(at[0] * at[0] + at[1] * at[1] + at[2] * at[2]);
        foreach (var n in nodes) { double x = n[0] + at[0], y = n[1] + at[1], z = n[2] + at[2]; m = Math.Max(m, Math.Sqrt(x * x + y * y + z * z) + n[3]); }
        return m;
    }

    void Render() {
        int w = Math.Max(40, ClientSize.Width), h = Math.Max(40, ClientSize.Height - BAR_H);
        // the worked shape stands in the middle; the other one where its own middle is
        var work = workAnim ? anim : grip; var workLinks = workAnim ? animLinks : gripLinks;
        var other = workAnim ? grip : anim; var otherLinks = workAnim ? gripLinks : animLinks;
        double[] zero = { 0, 0, 0 };
        double[] otherAt = workAnim ? new[] { -animAt[0], -animAt[1], -animAt[2] } : animAt;
        Color workInk = workAnim ? AnimInk : ink, otherInk = workAnim ? ink : AnimInk;
        bool workMade = workAnim ? anim.Count > 0 : gripMade;
        double extent = Math.Max(0.01, Math.Max(Reach(work, zero), other.Count > 0 ? Reach(other, otherAt) : 0));
        const int CAPTION_H = 50, FOOT_H = 18;
        scale = 0.40 * Math.Min(w, h - CAPTION_H - FOOT_H) / extent * zoom;
        midX = w * 0.5f; midY = CAPTION_H + (h - CAPTION_H - FOOT_H) * 0.5f;

        var discs = new List<double[]>(); var ghost = new List<double[]>();
        int links = AddShape(discs, work, workLinks, zero, workMade ? picked : -1);
        int ghostLinks = AddShape(ghost, other, otherLinks, otherAt, -1);
        discs.Sort((a, b) => a[0].CompareTo(b[0]));
        int lit = 0;
        bool ghostBehind = other.Count > 0 && Reach(other, otherAt) >= Reach(work, zero);

        var bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(bmp))
        using (var font = Term.F(8.5f)) using (var small = Term.F(7.5f)) using (var bold = Term.Bold(8.5f)) {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(Term.Back);
            // the gun's lines from the middle: plus is RIGHT, UP, FRONT as the sliders count; a tick a centimetre (5 cm on a big shape)
            double axisLen = extent * 1.25, tick = axisLen > 0.30 ? 0.05 : 0.01;
            string[] plusWords = { "RIGHT", "UP", "FRONT" }, minusWords = { "LEFT", "", "" };
            double[][] dirs = { new[] { -1.0, 0, 0 }, new[] { 0.0, 1, 0 }, new[] { 0.0, 0, 1 } };
            Action<int> axes = alpha => {
                using (var pen = new Pen(Color.FromArgb(alpha, Term.Dim), 1f))
                    for (int a = 0; a < 3; a++) {
                        var d = dirs[a];
                        PointF from = Px(To(-d[0] * axisLen, -d[1] * axisLen, -d[2] * axisLen)), to = Px(To(d[0] * axisLen, d[1] * axisLen, d[2] * axisLen));
                        double lx = to.X - from.X, ly = to.Y - from.Y, l = Math.Sqrt(lx * lx + ly * ly);
                        if (l < 12) continue;                          // the line points at the eye: nothing to read off it
                        g.DrawLine(pen, from, to);
                        float nx = (float)(-ly / l), ny = (float)(lx / l);
                        int count = (int)Math.Floor(axisLen / tick + 1e-6);
                        for (int i = -count; i <= count; i++) {
                            if (i == 0) continue;
                            var p = Px(To(d[0] * i * tick, d[1] * i * tick, d[2] * i * tick));
                            float half = i % 5 == 0 ? 4.5f : 2.5f;
                            g.DrawLine(pen, p.X - nx * half, p.Y - ny * half, p.X + nx * half, p.Y + ny * half);
                        }
                    }
            };
            axes(255);
            Action<float> drawGhost = alpha => {
                if (ghost.Count == 0) return;
                using (var layer = new Bitmap(w, h, PixelFormat.Format32bppPArgb)) {
                    using (var lg = Graphics.FromImage(layer)) {
                        lg.SmoothingMode = SmoothingMode.AntiAlias;
                        using (var edge = new SolidBrush(Shade(otherInk, 0.45))) using (var fill = new SolidBrush(otherInk)) {
                            foreach (var c in ghost) { var s = Px(new[] { c[1], c[2], c[3] }); float r = (float)Math.Max(2, c[3] * scale) + 1.5f; lg.FillEllipse(edge, s.X - r, s.Y - r, 2 * r, 2 * r); }
                            foreach (var c in ghost) { var s = Px(new[] { c[1], c[2], c[3] }); float r = (float)Math.Max(2, c[3] * scale); lg.FillEllipse(fill, s.X - r, s.Y - r, 2 * r, 2 * r); }
                        }
                    }
                    var m = new ColorMatrix(); m.Matrix33 = alpha;
                    using (var ia = new ImageAttributes()) { ia.SetColorMatrix(m); g.DrawImage(layer, new Rectangle(0, 0, w, h), 0, 0, w, h, GraphicsUnit.Pixel, ia); }
                }
            };
            // the other shape: behind when it is the bigger one (a halo round the worked shape), over it when it would be hidden inside
            if (ghostBehind) drawGhost(0.34f);
            foreach (var c in discs) {
                var s = Px(new[] { c[1], c[2], c[3] }); float r = (float)Math.Max(2, c[3] * scale);
                Color baseCol = c[4] == 1 ? Color.White : c[4] == 2 ? Shade(workInk, 0.78) : workInk;
                if (c[4] == 1) lit++;
                using (var path = new GraphicsPath()) {
                    path.AddEllipse(s.X - r, s.Y - r, 2 * r, 2 * r);
                    using (var br = new PathGradientBrush(path)) {
                        br.CenterPoint = new PointF(s.X - r * 0.35f, s.Y - r * 0.35f);
                        br.CenterColor = baseCol;
                        br.SurroundColors = new[] { Shade(baseCol, 0.34) };
                        g.FillPath(br, path);
                    }
                }
            }
            if (!ghostBehind) drawGhost(0.42f);
            axes(70);                                                  // the lines once more, faint, so they read through the shape
            using (var inkBrush = new SolidBrush(Term.Ink)) using (var dimBrush = new SolidBrush(Term.Dim)) using (var backBrush = new SolidBrush(Color.FromArgb(190, Term.Back))) {
                for (int a = 0; a < 3; a++) {
                    var d = dirs[a];
                    PointF o = Px(To(0, 0, 0)), to = Px(To(d[0] * axisLen, d[1] * axisLen, d[2] * axisLen)), from = Px(To(-d[0] * axisLen, -d[1] * axisLen, -d[2] * axisLen));
                    double lx = to.X - o.X, ly = to.Y - o.Y, l = Math.Sqrt(lx * lx + ly * ly);
                    if (l < 6) continue;
                    Action<string, PointF, Brush> word = (t, at, brush) => {
                        if (t == "") return;
                        var size = g.MeasureString(t, small);
                        float x = Math.Max(1, Math.Min(w - size.Width - 1, at.X - size.Width / 2)), y = Math.Max(CAPTION_H - 12, Math.Min(h - FOOT_H - size.Height, at.Y - size.Height / 2));
                        g.FillRectangle(backBrush, x, y + 1, size.Width, size.Height - 2);
                        g.DrawString(t, small, brush, x, y);
                    };
                    word(plusWords[a], new PointF((float)(to.X + lx / l * 14), (float)(to.Y + ly / l * 9)), inkBrush);
                    word(minusWords[a], new PointF((float)(from.X - lx / l * 14), (float)(from.Y - ly / l * 9)), dimBrush);
                }
                // the marks, over everything: the zone's middle, the part's middle where it is another place, the picked node, the numbers
                double[] gripMid = workAnim ? otherAt : zero, animMid = workAnim ? zero : animAt;
                var gm = Px(To(gripMid[0], gripMid[1], gripMid[2]));
                using (var shadow = new Pen(Color.FromArgb(220, 0, 0, 0), 3f)) using (var mark = new Pen(Term.Ink, 1.4f)) {
                    g.DrawLine(shadow, gm.X - 7, gm.Y, gm.X + 7, gm.Y); g.DrawLine(shadow, gm.X, gm.Y - 7, gm.X, gm.Y + 7);
                    g.DrawLine(mark, gm.X - 7, gm.Y, gm.X + 7, gm.Y); g.DrawLine(mark, gm.X, gm.Y - 7, gm.X, gm.Y + 7);
                    g.DrawEllipse(mark, gm.X - 3.5f, gm.Y - 3.5f, 7, 7);
                    bool apart = anim.Count > 0 && (Math.Abs(animAt[0]) + Math.Abs(animAt[1]) + Math.Abs(animAt[2])) > 0.0005;
                    if (apart) {
                        var am = Px(To(animMid[0], animMid[1], animMid[2]));
                        var pts = new[] { new PointF(am.X, am.Y - 6), new PointF(am.X + 6, am.Y), new PointF(am.X, am.Y + 6), new PointF(am.X - 6, am.Y) };
                        g.DrawPolygon(shadow, pts);
                        using (var ap = new Pen(AnimInk, 1.4f)) g.DrawPolygon(ap, pts);
                        g.DrawString("part", small, dimBrush, am.X + 7, am.Y - 6);
                    }
                    if (workMade) for (int i = 0; i < work.Count; i++) {
                        var s = Px(To(work[i][0], work[i][1], work[i][2])); float r = (float)Math.Max(2, work[i][3] * scale);
                        if (i == picked) { g.DrawEllipse(shadow, s.X - r - 2, s.Y - r - 2, 2 * r + 4, 2 * r + 4); using (var ring = new Pen(Color.White, 1.6f)) g.DrawEllipse(ring, s.X - r - 2, s.Y - r - 2, 2 * r + 4, 2 * r + 4); }
                        string n = (i + 1).ToString();
                        float off = Math.Max(7, r * 0.55f);
                        var size = g.MeasureString(n, bold);
                        float tx = s.X + off - size.Width / 2, ty = s.Y - off - size.Height / 2;
                        g.FillRectangle(backBrush, tx, ty + 1, size.Width, size.Height - 2);
                        using (var nb = new SolidBrush(i == picked ? Color.White : Term.Ink)) g.DrawString(n, bold, nb, tx, ty);
                    }
                }
                // the words
                string shapeWords = workAnim ? "ANIMATION ZONE" : "GRIP ZONE";
                g.DrawString(title + "   ·   " + shapeWords, bold, inkBrush, 5, 3);
                string what = workMade ? work.Count + (work.Count == 1 ? " node, " : " nodes, ") + links + (links == 1 ? " link" : " links")
                            : workAnim ? "no animation zone yet: ADD NODE makes one"
                            : work.Count == 2 ? "a stretched zone (no nodes yet)" : "a ball (no nodes yet)";
                if (workMade && picked >= 0 && picked < work.Count) {
                    var n = work[picked];
                    what = "node " + (picked + 1) + " of " + work.Count + ":  " + (n[0] <= 0 ? "right " : "left ") + Math.Abs(n[0] * 1000).ToString("0") + ", " + (n[1] >= 0 ? "up " : "down ") + Math.Abs(n[1] * 1000).ToString("0") + ", "
                         + (n[2] >= 0 ? "front " : "back ") + Math.Abs(n[2] * 1000).ToString("0") + ", size " + (n[3] * 1000).ToString("0") + " mm";
                }
                g.DrawString(what, font, inkBrush, 5, 18);
                // whose colour is whose
                float lx2 = 5;
                Action<Color, string> key = (c, t) => {
                    using (var cb = new SolidBrush(c)) g.FillRectangle(cb, lx2, 37, 9, 9);
                    g.DrawString(t, small, dimBrush, lx2 + 11, 34);
                    lx2 += 15 + g.MeasureString(t, small).Width;
                };
                key(ink, "grip zone");
                if (anim.Count > 0) key(AnimInk, animAtKnown ? "animation zone" : "animation zone (its part's middle not told: drawn on the zone's)");
                if (workMade && picked >= 0) key(Color.White, "picked");
                g.DrawString((tick >= 0.05 ? "a tick = 5 cm" : "a tick = 1 cm") + "   ·   " + ViewWords, small, dimBrush, 5, h - FOOT_H + 2);
            }
            using (var border = new Pen(Term.Edge, 1f)) g.DrawRectangle(border, 0, 0, w - 1, h - 1);
        }
        var old = pic; pic = bmp;
        if (old != null) old.Dispose();
        var inv = CultureInfo.InvariantCulture;
        Tag = "zone picture: shape=" + (workAnim ? "anim" : "grip") + " nodes=" + work.Count + " links=" + links + " made=" + (workMade ? "yes" : "no") + " picked=" + (workMade && picked >= 0 && picked < work.Count ? picked + 1 : 0)
            + " lit=" + lit + " anim=" + (anim.Count > 0 ? "yes" : "no") + " animnodes=" + anim.Count + " animlinks=" + animLinks.Count + " other=" + (ghost.Count == 0 ? "none" : ghostBehind ? "behind" : "over")
            + " discs=" + (discs.Count + ghost.Count) + " view=" + yawDeg.ToString("0", inv) + "/" + pitchDeg.ToString("0", inv) + " zoom=" + zoom.ToString("0.00", inv) + " size=" + w + "x" + h + " drawn=" + (++drawn);
        Invalidate();
    }

    int NodeAt(Point p) {
        bool made = workAnim ? anim.Count > 0 : gripMade;
        if (!made) return -1;
        var work = workAnim ? anim : grip;
        int best = -1; double bestZ = -1e9;
        for (int i = 0; i < work.Count; i++) {
            var v = To(work[i][0], work[i][1], work[i][2]); var s = Px(v); double r = Math.Max(6, work[i][3] * scale);
            if ((p.X - s.X) * (p.X - s.X) + (p.Y - s.Y) * (p.Y - s.Y) <= r * r && v[2] > bestZ) { best = i; bestZ = v[2]; }
        }
        return best;
    }

    protected override void OnPaintBackground(PaintEventArgs e) { e.Graphics.Clear(Term.Back); }
    protected override void OnPaint(PaintEventArgs e) { if (pic != null) e.Graphics.DrawImageUnscaled(pic, 0, 0); }
    protected override void Dispose(bool disposing) { if (disposing && pic != null) { pic.Dispose(); pic = null; } base.Dispose(disposing); }
}

partial class MainWindow {
    ZonePicture zonePic;
    const int ZONE_PIC_GAP = 8;
    int zonePicWideFrom = -1, zonePicWideTo = -1;      // the window's width before the picture widened it, and the width it was given
    bool zonePicWideLeft;                              // it grew to the LEFT (the window stood at the screen's right edge)
    // for a game on the shared half, and (2027-01-01, step D) for VILLAGE once its plugin takes the shapes. Village's plugin runs on
    // its own code; from the build that lifted the shape maths in it says where each row stands (zones[].at), and that is the sign:
    // an older build (no "at") takes no nodes, so the window draws none for it and says so in the node row.
    // 2027-01-01 (step E): THE DARKNESS the same way: its port took the shape maths from b156 on and says "at" per row.
    bool ZoneShapesTold { get { return link.Kind == GameKind.Shared || ((link.Kind == GameKind.Village || link.Kind == GameKind.Darkness) && state.Zones.Exists(z => z.At != null)); } }
    bool ZonePicOn { get { return ZoneShapesTold; } }
    int ZonePicPageNeed { get { return 30 + 1300 + ZONE_PIC_GAP + ZonePicture.W + 2; } }   // the page's width with the picture beside the tuners
    // the window's own width for that: the page's margins, and a scrollbar's width always counted (a tall page brings one, and
    // it must not take the picture's room: the same sum as Reflow.cs RoomWidth)
    int ZonePicClientNeed { get { return ZonePicPageNeed + 20 + SystemInformation.VerticalScrollBarWidth; } }
    bool ZonePicBeside { get { return zonePage != null && !Narrow && zonePage.ClientSize.Width >= ZonePicPageNeed; } }

    void BuildZonePicture(SkinPanel page) {
        zonePic = new ZonePicture { Location = new Point(30 + 1300 + ZONE_PIC_GAP, 40), Visible = false };
        page.Controls.Add(zonePic);
        Say(zonePic, "THE SHAPE of the open zone, as the game takes it: every node a ball of its thickness, every link a tube from one thickness to the other. The picked node is white; the row's other shape (the animation zone, or the grip zone while the animation zone is worked on) is see-through in another colour. The cross is the zone's middle; the lines from it are the gun's own (RIGHT, UP, FRONT as the sliders count), a tick a centimetre.\n\nA still picture: it changes only when a number does. The buttons under it turn it; a left drag turns it too, and a click on a node picks it.");
        zonePic.NodePicked = n => { if (n != zoneNode) { zoneNodeBefore = zoneNode; zoneNode = n; zoneShown = null; Refresh2(); } };
        string[] symbols = { "◀", "▶", "▲", "▼", "−", "+" };
        string[] helps = { "Turn the picture to the left, 15 degrees.", "Turn the picture to the right, 15 degrees.", "Tip the picture: look at the shape from higher up, 15 degrees.", "Tip the picture: look at the shape from lower down, 15 degrees.", "The picture smaller.", "The picture bigger." };
        Action[] does = { () => zonePic.TurnStep(-1, 0), () => zonePic.TurnStep(+1, 0), () => zonePic.TurnStep(0, +1), () => zonePic.TurnStep(0, -1), () => zonePic.ZoomStep(-1), () => zonePic.ZoomStep(+1) };
        for (int i = 0; i < symbols.Length; i++) {
            var b = Small(symbols[i], 0, 0, 36, does[i], zonePic, helps[i]);
            b.Font = new Font("Segoe UI Symbol", 11f, FontStyle.Bold);
        }
        Small("VIEW", 0, 0, ZonePicture.W - 8 - 6 * 40, () => zonePic.NextView(), zonePic, "VIEW: the next of five set views: from behind and a little right and above, from behind (the shooter's eye), from the right side, from the left side, from above. Also puts the size back.");
        zonePic.PlaceBar();
    }

    // a row opened: the window grows WIDER for the picture when the screen has the room right of it (never taller); closed: back
    void ZonePicWiden(bool open) {
        if (zonePage == null) return;
        if (!open || !ZonePicOn) {
            if (zonePicWideTo > 0 && ClientSize.Width == zonePicWideTo && WindowState == FormWindowState.Normal) {
                int back = zonePicWideTo - zonePicWideFrom;
                if (zonePicWideLeft) SetBounds(Left + back, Top, Width - back, Height); else ClientSize = new Size(zonePicWideFrom, ClientSize.Height);
            }
            zonePicWideFrom = zonePicWideTo = -1;
            return;
        }
        if (zonePicWideTo > 0 || Narrow || WindowState != FormWindowState.Normal || ClientSize.Width >= ZonePicClientNeed) return;
        int more = ZonePicClientNeed - ClientSize.Width;
        var area = Screen.FromControl(this).WorkingArea;
        // to the right when the screen has the room there, else to the left (the window stands at the right edge by itself);
        // neither: the picture goes under the tuners (LayoutZones)
        bool right = Right + more <= area.Right;
        if (!right && Left - more < area.Left) return;
        zonePicWideFrom = ClientSize.Width;
        zonePicWideLeft = !right;
        if (right) ClientSize = new Size(ClientSize.Width + more, ClientSize.Height); else SetBounds(Left - more, Top, Width + more, Height);
        zonePicWideTo = ClientSize.Width;
        zoneLayout = null;
        StartLog.Say("the shape's picture: the window widened by " + more + " px to the " + (right ? "right" : "left") + " (client " + zonePicWideFrom + " -> " + zonePicWideTo + ", page " + zonePage.ClientSize.Width + ")");
    }

    // the open row's two shapes out of zones.json, handed to the picture (RefreshZones: only when something changed)
    void ZonePicShow(Dictionary<string, object> all) {
        if (zonePic == null || !zonePic.Visible || zonePicked == "") return;
        var grip = ZoneShapes.Nodes(all, ZoneGroup, zonePicked, "nodes");
        var gripLinks = ZoneShapes.Links(all, ZoneGroup, zonePicked, "nodes", "links", grip.Count);
        bool made = grip.Count > 0;
        if (!made) grip = ZoneShapes.Plain(all, ZoneGroup, zonePicked, ZoneLiveR, gripLinks);
        var anim = ZoneShapes.Nodes(all, ZoneGroup, zonePicked, "anim");
        var animLinks = ZoneShapes.Links(all, ZoneGroup, zonePicked, "anim", "anim_links", anim.Count);
        // the animation zone's middle is the PART's; the grip zone stands where the row is on that part
        var z = state.Zones.Find(q => q.Id == zonePicked);
        double[] animAt = { 0, 0, 0 };
        bool known = z != null && z.At != null;
        if (known && z.OnPart) animAt = new[] { -z.At[0], -z.At[1], -z.At[2] };
        var cols = Colours.Load(link.DataDir)[Colours.GroupOfRow(zonePicked)];
        var ink = Color.FromArgb(255, (int)Math.Round(Math.Max(0, Math.Min(1, cols[0])) * 255), (int)Math.Round(Math.Max(0, Math.Min(1, cols[1])) * 255), (int)Math.Round(Math.Max(0, Math.Min(1, cols[2])) * 255));
        zonePic.Show(Zones.Label(zonePicked), grip, gripLinks, made, anim, animLinks, animAt, known, zoneAnim, zoneNode, ink);
    }
}
