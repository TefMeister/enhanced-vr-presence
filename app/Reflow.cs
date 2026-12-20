// Reflow.cs -- Enhanced VR Presence (2026-12-20, RE8-191; Tefa 2026-12-18: "the buttons rearranged so a non-wide screen
// scrolls only up and down, never sideways").
//
// The window is laid out for 1480 px (CW: Tefa's 3440-wide screen with the game 1936 wide beside it). On a 16:9 screen
// SORT LAYOUT leaves the app the room right of the game (1920 - 1280 = 640 px), and everything scrolled sideways.
// Now, whenever the window is narrower than CW, its rows WRAP: each row's groups of buttons (a gap or a divider line
// between groups) move onto a line of their own under it when they do not fit, wide things (sliders, labels, boxes)
// get narrower, a box's own rows wrap the same way inside it, and everything under a row that grew moves down. The
// window then scrolls up and down only. As wide as CW or wider, every control is back exactly where it was built.
//
// How: the first time the window goes narrow, every control's place, size and anchor as built is kept (the design);
// each narrow width is worked out from the design, never from the last wrap. Controls made later (a tab that fills
// itself from the game) are kept when first seen. The tabs that place their own rows (Grip zones, Holsters) are asked
// to place them again after a wrap.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class MainWindow {
    const int WRAP_MARGIN = 8;         // px kept free at the right edge
    const int WRAP_LINE_GAP = 4;       // px between a row and the line wrapped under it
    const int WRAP_GROUP_GAP = 11;     // a horizontal gap wider than this between two controls starts a new group
    const int WRAP_MIN_W = 60;         // a stretched thing is never made narrower than this

    struct Design { public Rectangle B; public AnchorStyles A; }
    readonly Dictionary<Control, Design> design = new Dictionary<Control, Design>();
    int wrapWidth = -1;                // the width the window is wrapped for now (-1 = as built)
    readonly Dictionary<int, int> wrapCounts = new Dictionary<int, int>();   // each page's control count at the last wrap

    bool Narrow { get { return wrapWidth > 0; } }
    Dictionary<Control, Design> restoring;   // the anchors to put back after a restore's layout
    static int Depth(Control c) { int d = 0; for (var p = c.Parent; p != null; p = p.Parent) d++; return d; }
    // a box that lays ITSELF out when narrow (a table whose columns must stay under their titles): given the box's new
    // width it places its own children (Keep() each first) and returns how much taller it became; -1 = back as built
    readonly Dictionary<Control, Func<int, int>> ownWrap = new Dictionary<Control, Func<int, int>>();

    // the room the rows have: the root's width less a vertical scrollbar (always counted, so the two cannot see-saw)
    int RoomWidth() { return Math.Max(200, ClientSize.Width - SystemInformation.VerticalScrollBarWidth); }

    void ReflowIfNeeded() {
        if (root == null || middle == null) return;
        // as wide as the design (or wider): as built, whatever the scrollbar takes (the wide layout is never touched)
        int want = ClientSize.Width >= CW ? -1 : RoomWidth();
        if (want == wrapWidth) return;
        Reflow(want);
    }

    // called now and then by the tick: a tab that made new controls since the last wrap is wrapped again
    void ReflowWatch() {
        if (!Narrow || tabNow < 0 || tabNow >= tabPages.Count) return;
        int n = CountAll(tabPages[tabNow]), was;
        if (!wrapCounts.TryGetValue(tabNow, out was) || n != was) Reflow(wrapWidth);
    }

    static int CountAll(Control c) { int n = c.Controls.Count; foreach (Control k in c.Controls) n += CountAll(k); return n; }

    void Reflow(int width) {
        // places are worked out in the content's own numbers: a scrolled window would add its scroll to every one of them
        // (2026-12-20, found by the width test: back to wide after scrolling, everything sat a page lower)
        int scrolledY = -root.AutoScrollPosition.Y;
        root.AutoScrollPosition = new Point(0, 0);
        SuspendLayout(); root.SuspendLayout();
        try {
            if (width < 0) {                                   // back to the design
                // the design's width first: an anchor is measured against its parent's size when it is set (2026-12-20,
                // the width test: set while the root was still narrow, the right-edge buttons came back 17 px off)
                root.AutoScrollMinSize = new Size(CW, root.AutoScrollMinSize.Height);
                foreach (var f in ownWrap.Values) f(-1);
                foreach (var kv in design) { kv.Key.Anchor = AnchorStyles.Top | AnchorStyles.Left; kv.Key.Bounds = kv.Value.B; }
                restoring = new Dictionary<Control, Design>(design);
                design.Clear();
                wrapWidth = -1;
            } else {
                wrapWidth = width;
                root.AutoScrollMinSize = new Size(width, root.AutoScrollMinSize.Height);
                WrapKids(root, width, new HashSet<Control> { middle, tabNotYet });
                Keep(middle);
                middle.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                middle.Bounds = new Rectangle(design[middle].B.Left, PageY, width - design[middle].B.Left - WRAP_MARGIN, middle.Height);
                foreach (var page in tabPages) WrapKids(page, middle.Width, null);
                for (int i = 0; i < tabPages.Count; i++) wrapCounts[i] = CountAll(tabPages[i]);
            }
            if (middle != null) middle.Top = PageY;
            if (tabNotYet != null) tabNotYet.Width = Narrow ? Math.Max(WRAP_MIN_W, wrapWidth - tabNotYet.Left - WRAP_MARGIN) : 1300;
            zoneLayout = null;                                 // the tabs that place their own rows, again
            LayoutZones();
            if (pouchTuner != null) PouchLayout();
        } finally { root.ResumeLayout(true); ResumeLayout(true); }
        if (restoring != null) {                               // the anchors back once every box has its own size again,
            foreach (var kv in restoring.OrderBy(kv => Depth(kv.Key))) kv.Key.Anchor = kv.Value.A;   // outer boxes first
            restoring = null;
        }
        FitHeight();
        root.AutoScrollPosition = new Point(0, scrolledY);
        StartLog.Say(width < 0 ? "layout: as built (" + CW + " px)" : "layout: wrapped for " + width + " px");
    }

    void Keep(Control c) {
        if (!design.ContainsKey(c)) design[c] = new Design { B = c.Bounds, A = c.Anchor };
    }

    // a control whose width may be cut to the room: never a button or a tick box (their words would be cut)
    static bool Stretchy(Control c) { return !(c is ButtonBase); }
    static bool IsBox(Control c) { return c is Panel && c.Controls.Count > 0; }
    static bool IsDivider(Control c) { return c is Panel && c.Controls.Count == 0 && c.Width <= 4; }

    // lays the parent's own children out for `width`, from their design; returns how much taller the content became
    int WrapKids(Control parent, int width, HashSet<Control> skip) {
        var kids = new List<Control>();
        foreach (Control c in parent.Controls)
            if (c.Dock == DockStyle.None && (skip == null || !skip.Contains(c))) { Keep(c); kids.Add(c); }
        if (kids.Count == 0) return 0;
        foreach (var c in kids) c.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        kids.Sort((a, b) => design[a].B.Top != design[b].B.Top ? design[a].B.Top.CompareTo(design[b].B.Top) : design[a].B.Left.CompareTo(design[b].B.Left));
        // rows: controls whose design spans overlap top to bottom
        var rows = new List<List<Control>>();
        int rowBottom = int.MinValue;
        foreach (var c in kids) {
            var b = design[c].B;
            if (rows.Count == 0 || b.Top >= rowBottom - 1) { rows.Add(new List<Control>()); rowBottom = b.Bottom; }
            rows[rows.Count - 1].Add(c);
            rowBottom = Math.Max(rowBottom, b.Bottom);
        }
        int shift = 0;
        int left = kids.Min(c => design[c].B.Left);
        foreach (var row in rows) {
            int rowTop = row.Min(c => design[c].B.Top), rowH = row.Max(c => design[c].B.Bottom) - rowTop;
            // groups: split where the gap to the next control is wide, or at a divider line
            row.Sort((a, b) => design[a].B.Left.CompareTo(design[b].B.Left));
            var groups = new List<List<Control>>();
            int groupRight = int.MinValue;
            foreach (var c in row) {
                var b = design[c].B;
                bool split = groups.Count == 0 || b.Left - groupRight > WRAP_GROUP_GAP || IsDivider(c) || IsDivider(groups[groups.Count - 1].Last());
                if (split) { groups.Add(new List<Control>()); groupRight = int.MinValue; }
                groups[groups.Count - 1].Add(c);
                groupRight = Math.Max(groupRight, b.Right);
            }
            int lineDy = 0, dx = 0, lineGrow = 0, rowGrow = 0;
            bool lineHasAny = false;
            foreach (var g in groups) {
                int gl = g.Min(c => design[c].B.Left), gr = g.Max(c => design[c].B.Right);
                if (lineHasAny && gr + dx > width - WRAP_MARGIN) {   // the group does not fit: a new line under this one
                    rowGrow += lineGrow; lineGrow = 0;
                    lineDy += rowH + WRAP_LINE_GAP;
                    dx = left - gl;
                    lineHasAny = false;
                }
                if (!lineHasAny && IsDivider(g[0]) && lineDy > 0) {   // a divider first on a wrapped line: not needed there
                    foreach (var c in g) c.Bounds = new Rectangle(left, design[c].B.Top + shift + lineDy, 0, design[c].B.Height);   // no width: not drawn
                    continue;
                }
                foreach (var c in g) {
                    var b = design[c].B;
                    int x = b.Left + dx, y = b.Top + shift + lineDy, w = b.Width, h = b.Height;
                    if (x + w > width - WRAP_MARGIN) {
                        if (Stretchy(c)) w = Math.Max(WRAP_MIN_W, width - WRAP_MARGIN - x);
                        else if (x > left) {                       // a button past the edge inside a group: onto a new line
                            rowGrow += lineGrow; lineGrow = 0;
                            lineDy += rowH + WRAP_LINE_GAP; dx = left - b.Left; x = left; y = b.Top + shift + lineDy;
                        }
                    }
                    Func<int, int> own;
                    if (ownWrap.TryGetValue(c, out own)) h = b.Height + own(w);   // a table: its own narrow layout
                    else if (IsBox(c)) h = b.Height + WrapKids(c, w, null);   // a box's own rows, wrapped inside it
                    c.Bounds = new Rectangle(x, y, w, h);
                    lineGrow = Math.Max(lineGrow, h - b.Height);
                    lineHasAny = true;
                }
            }
            rowGrow += lineGrow;
            shift += lineDy + rowGrow;
        }
        return shift;
    }

    // the open page's height as its controls now reach (narrow), never less than the tab says
    int PageNeed(int said) {
        if (!Narrow || tabNow < 0 || tabNow >= tabPages.Count) return said;
        int bottom = 0;
        foreach (Control c in tabPages[tabNow].Controls) if (c.Visible || !tabPages[tabNow].Visible) bottom = Math.Max(bottom, c.Bottom);
        return Math.Max(said, bottom + 8);
    }
}
