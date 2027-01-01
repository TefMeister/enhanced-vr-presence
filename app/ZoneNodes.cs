// ZoneNodes.cs -- Enhanced VR Presence (2027-01-01, RE8-370 and RE8-369): A ZONE SHAPED WITH NODES, and THE GRIP ANIMATION ZONE.
//
// Tefa, 2027-01-01: "shape it how i want to, make a 3d star if i wanted to shape it with nodes that can be added or removed.
// same shaping tech would be great for all zones we use in all games"; and "a zone i can shape on the moving part as well and
// that zone to be different from the grip zone - it's centre would always be in the middle of the moving part ... once it
// reaches the outer edge of - lets call it grip animation zone for now - it gracefully and naturally gets placed on the slide".
//
// A shape is NODES (a place about the zone's middle and a thickness) joined by LINKS (a tube from one node to another, going
// from the one's thickness to the other's). One node = the ball; two linked = the stretched zone, turned any way; a middle
// with linked tips = a star. In zones.json, beside the row's x y z r (docs/SHARED-HALF.md section 3):
//   "nodes": [ {"x","y","z","r"} ... ], "links": [ [0,1], ... ]            the GRIP ZONE: where the hand takes hold
//   "anim":  [ ... ],                   "anim_links": [ ... ]              the GRIP ANIMATION ZONE: about the middle of the row's
//                                                                          part; how far IN the hand is plays HAND APPROACH's move
// Metres, the gun's own axes (+x = LEFT, as the row's own x). A game part that does not know the keys steps over them and
// goes on with the row's ball; one built on the shared game half takes them, and so does Village's plugin from the build that
// lifted the shape maths in (2027-01-01, step D: it says each row's "at", which is how the window knows, ZonePicture.cs).
//
// THE ROW UNDER THE TUNERS: SHAPE (grip zone / animation zone), the node picker (the zone itself, node 1, node 2 ...),
// ADD NODE, REMOVE NODE, LINK. While a node is picked the four sliders above (left / right, down / up, back / front, size)
// move and size THAT NODE; with "the zone itself" picked they move the whole zone, as before.
using System;
using System.Collections.Generic;
using System.Linq;

static class ZoneShapes {
    public const int NODES_MAX = 32;             // the shared half's own limit (evp_half_shapes.h)
    public const double NODE_R_MIN = 0.005, NODE_STEP_M = 0.03;

    static Dictionary<string, object> Child(Dictionary<string, object> o, string key, bool make) {
        object v;
        if (o != null && o.TryGetValue(key, out v) && v is Dictionary<string, object>) return (Dictionary<string, object>)v;
        if (!make || o == null) return null;
        var n = new Dictionary<string, object>();
        o[key] = n;
        return n;
    }
    // the row's entry that HAS this list: the gun's own first, then "default"'s (Zones.Layers' order); null = none
    static Dictionary<string, object> Holder(Dictionary<string, object> all, string group, string row, string key) {
        foreach (var at in Zones.Layers(group, Zones.FileKey(row))) {
            var e = Child(Child(all, at[0], false), at[1], false);
            if (e != null && e.ContainsKey(key) && Json.Arr(e[key]) != null && Json.Arr(e[key]).Count > 0) return e;
        }
        return null;
    }
    // the nodes: each { x, y, z, r } in metres, the file's own sense (+x = the gun's LEFT)
    public static List<double[]> Nodes(Dictionary<string, object> all, string group, string row, string key) {
        var list = new List<double[]>();
        var e = Holder(all, group, row, key);
        if (e == null) return list;
        foreach (var n in Json.Arr(e[key])) {
            var o = Json.Obj(n);
            if (o == null || list.Count >= NODES_MAX) continue;
            Func<string, double, double> num = (k, or) => { object v; return o.TryGetValue(k, out v) ? Json.Num(v, or) : or; };
            list.Add(new[] { num("x", 0), num("y", 0), num("z", 0), Math.Max(NODE_R_MIN, num("r", 0.03)) });
        }
        return list;
    }
    public static List<int[]> Links(Dictionary<string, object> all, string group, string row, string key, string linksKey, int count) {
        var list = new List<int[]>();
        var e = Holder(all, group, row, key);
        object v;
        if (e == null || !e.TryGetValue(linksKey, out v) || Json.Arr(v) == null) return list;
        foreach (var l in Json.Arr(v)) {
            var ab = Json.Arr(l);
            if (ab == null || ab.Count < 2) continue;
            int a = (int)Json.Num(ab[0], -1), b = (int)Json.Num(ab[1], -1);
            if (a >= 0 && b >= 0 && a != b && a < count && b < count && !list.Exists(q => (q[0] == a && q[1] == b) || (q[0] == b && q[1] == a))) list.Add(new[] { a, b });
        }
        return list;
    }
    // written into THIS group's own entry (a gun's first change copies the shape it showed, so nothing jumps); no nodes = both keys gone
    public static void Write(Dictionary<string, object> all, string group, string row, string key, string linksKey, List<double[]> nodes, List<int[]> links) {
        var e = Child(Child(all, group, true), Zones.FileKey(row), true);
        if (nodes.Count == 0) { e.Remove(key); e.Remove(linksKey); return; }
        e[key] = nodes.Select(n => (object)new Dictionary<string, object> { { "x", Math.Round(n[0], 4) }, { "y", Math.Round(n[1], 4) }, { "z", Math.Round(n[2], 4) }, { "r", Math.Round(n[3], 4) } }).ToList();
        e[linksKey] = links.Select(l => (object)new List<object> { (double)l[0], (double)l[1] }).ToList();
    }
    // the row's shape while it has NO nodes, as nodes: the ball (one), or the stretched zone's two ends, linked (what the first
    // ADD NODE makes of it, and what the picture shows until then)
    public static List<double[]> Plain(Dictionary<string, object> all, string group, string row, double liveR, List<int[]> links) {
        var nodes = new List<double[]>();
        double r = Zones.SizeMm(all, group, row, liveR) / 1000.0, len = Zones.LenMm(all, group, row) / 1000.0;
        if (len < 0.0005) { nodes.Add(new[] { 0.0, 0, 0, r }); return nodes; }
        string ax = Zones.Axis(all, group, row);
        int i = ax == "x" ? 0 : ax == "y" ? 1 : 2;
        var a = new[] { 0.0, 0, 0, r }; var b = new[] { 0.0, 0, 0, r };
        a[i] = -len / 2; b[i] = len / 2;
        nodes.Add(a); nodes.Add(b); links.Add(new[] { 0, 1 });
        return nodes;
    }
    // a node taken out: the links to it go, the links past it count one down
    public static void RemoveAt(List<double[]> nodes, List<int[]> links, int at) {
        nodes.RemoveAt(at);
        links.RemoveAll(l => l[0] == at || l[1] == at);
        foreach (var l in links) { if (l[0] > at) l[0]--; if (l[1] > at) l[1]--; }
    }
    public static bool ToggleLink(List<int[]> links, int a, int b) {
        int i = links.FindIndex(q => (q[0] == a && q[1] == b) || (q[0] == b && q[1] == a));
        if (i >= 0) { links.RemoveAt(i); return false; }
        links.Add(new[] { a, b });
        return true;
    }
}

partial class MainWindow {
    int zoneNode = -1, zoneNodeBefore = -1;      // the node the sliders move (-1 = the zone itself); the one picked before it (LINK joins the two)
    bool zoneAnim;                               // the shape worked on: the grip zone's, or the grip animation zone's
    SkinButton nodeShape, nodePrev, nodeNext, nodeAdd, nodeRemove, nodeLink;
    SkinLabel nodeInfo;
    bool NodeOn { get { return zoneNode >= 0 && zonePicked != ""; } }
    string NodesKey { get { return zoneAnim ? "anim" : "nodes"; } }
    string NodeLinksKey { get { return zoneAnim ? "anim_links" : "links"; } }

    void BuildNodeRow(int y) {
        nodeShape = Small("SHAPE: GRIP ZONE", 160, y, 190, NodeShape, zoneTuner, "SHAPE: which of the row's two shapes the buttons beside this one work on.\n\nGRIP ZONE: where the hand takes hold.\n\nANIMATION ZONE: a second shape about the middle of the row's moving part, moving with it. It does not hold the hand: how far IN the hand is (0 at its outer edge, 1 at its middle) plays HAND APPROACH's move and fingers, so the hand comes onto the part the way a person's would. Make it bigger than the grip zone.\n\nA game part that does not know shapes yet goes on with the row's ball.");
        nodePrev = Small("◀ NODE", 354, y, 84, () => NodeSel(-1), zoneTuner, "The node before (first: the zone itself: the sliders then move the whole zone).");
        nodeNext = Small("NODE ▶", 442, y, 84, () => NodeSel(+1), zoneTuner, "The next node. While a node is picked, the sliders above (left / right, down / up, back / front, size) move and size THAT node.");
        nodeAdd = Small("ADD NODE", 530, y, 104, NodeAdd, zoneTuner, "ADD NODE. The first press turns the shape as it is into nodes (a ball: one node; a stretched zone: two, linked). Every press after it adds a node 3 cm in front of the picked one, linked to it and as thick; then move it with the sliders. At most 32.");
        nodeRemove = Small("REMOVE NODE", 638, y, 124, NodeRemove, zoneTuner, "REMOVE NODE: the picked node and its links go. The last node removed: the shape is the row's plain ball again.");
        nodeLink = Small("LINK", 766, y, 70, NodeLink, zoneTuner, "LINK: joins the picked node and the node picked before it with a tube (from the one's thickness to the other's); pressed again it parts them. Two nodes that are not linked are two separate balls.");
        nodeInfo = Label("", 842, y + 5, 452, 20, Term.Dim, zoneTuner);
        nodeInfo.Font = Term.F(9.5f);
        Say(nodeInfo, "The shape worked on: its nodes and links, and what the sliders move now.");
    }

    void NodeShape() { zoneAnim = !zoneAnim; zoneNode = zoneNodeBefore = -1; zoneShown = null; Refresh2(); }
    void NodeSel(int by) {
        if (zonePicked == "" || link.DataDir == null) return;
        int n = ZoneShapes.Nodes(Zones.Load(link.DataDir), ZoneGroup, zonePicked, NodesKey).Count;
        int next = zoneNode + by;
        if (next < -1) next = n - 1; else if (next >= n) next = -1;
        if (next != zoneNode) { zoneNodeBefore = zoneNode; zoneNode = next; }
        zoneShown = null;
        Refresh2();
    }
    void NodeSave(Dictionary<string, object> all, List<double[]> nodes, List<int[]> links) {
        ZoneShapes.Write(all, ZoneGroup, zonePicked, NodesKey, NodeLinksKey, nodes, links);
        if (!Zones.Save(link.DataDir, all)) Notice("zones.json could not be written (held by another program?)");
        Changed();
        zoneShown = null;
        Refresh2();
    }
    void NodeAdd() {
        if (zonePicked == "" || link.DataDir == null) return;
        var all = Zones.Load(link.DataDir);
        var nodes = ZoneShapes.Nodes(all, ZoneGroup, zonePicked, NodesKey);
        var links = ZoneShapes.Links(all, ZoneGroup, zonePicked, NodesKey, NodeLinksKey, nodes.Count);
        if (nodes.Count >= ZoneShapes.NODES_MAX) { Notice("a shape has at most " + ZoneShapes.NODES_MAX + " nodes"); return; }
        if (nodes.Count == 0) {
            // the shape as it is, as nodes: the ball, or the stretched zone's two ends; the animation zone starts half as big again
            if (zoneAnim) nodes.Add(new[] { 0.0, 0, 0, Math.Round(Zones.SizeMm(all, ZoneGroup, zonePicked, ZoneLiveR) / 1000.0 * 1.5, 4) });
            else nodes = ZoneShapes.Plain(all, ZoneGroup, zonePicked, ZoneLiveR, links);
            zoneNodeBefore = -1; zoneNode = nodes.Count - 1;
        } else {
            int from = zoneNode >= 0 && zoneNode < nodes.Count ? zoneNode : nodes.Count - 1;
            var n = (double[])nodes[from].Clone();
            n[2] += ZoneShapes.NODE_STEP_M;
            nodes.Add(n);
            links.Add(new[] { from, nodes.Count - 1 });
            zoneNodeBefore = from; zoneNode = nodes.Count - 1;
        }
        NodeSave(all, nodes, links);
    }
    void NodeRemove() {
        if (!NodeOn || link.DataDir == null) return;
        var all = Zones.Load(link.DataDir);
        var nodes = ZoneShapes.Nodes(all, ZoneGroup, zonePicked, NodesKey);
        if (zoneNode >= nodes.Count) { zoneNode = -1; Refresh2(); return; }
        var links = ZoneShapes.Links(all, ZoneGroup, zonePicked, NodesKey, NodeLinksKey, nodes.Count);
        ZoneShapes.RemoveAt(nodes, links, zoneNode);
        zoneNode = Math.Min(zoneNode, nodes.Count - 1); zoneNodeBefore = -1;
        NodeSave(all, nodes, links);
    }
    void NodeLink() {
        if (!NodeOn || link.DataDir == null) return;
        var all = Zones.Load(link.DataDir);
        var nodes = ZoneShapes.Nodes(all, ZoneGroup, zonePicked, NodesKey);
        if (zoneNode >= nodes.Count || zoneNodeBefore < 0 || zoneNodeBefore >= nodes.Count || zoneNodeBefore == zoneNode) { Notice("LINK: pick one node, then the other (NODE ▶), then LINK"); return; }
        var links = ZoneShapes.Links(all, ZoneGroup, zonePicked, NodesKey, NodeLinksKey, nodes.Count);
        bool on = ZoneShapes.ToggleLink(links, zoneNodeBefore, zoneNode);
        Notice("node " + (zoneNodeBefore + 1) + " and node " + (zoneNode + 1) + (on ? " are linked" : " are parted"));
        NodeSave(all, nodes, links);
    }
    // the sliders while a node is picked: which 0 right, 1 up, 2 front, 3 size (mm); 4 (length) is the whole zone's, not a node's
    bool NodeStepMm(int which, double mm) {
        if (!NodeOn || link.DataDir == null) return false;
        if (which > 3) return true;
        var all = Zones.Load(link.DataDir);
        var nodes = ZoneShapes.Nodes(all, ZoneGroup, zonePicked, NodesKey);
        if (zoneNode >= nodes.Count) { zoneNode = -1; return false; }
        var links = ZoneShapes.Links(all, ZoneGroup, zonePicked, NodesKey, NodeLinksKey, nodes.Count);
        var n = nodes[zoneNode];
        if (which == 0) n[0] -= mm / 1000.0;                 // the window's "right" is the gun's -x
        else if (which == 3) n[3] = Math.Max(ZoneShapes.NODE_R_MIN, Math.Min(SIZE_MAX_MM / 1000.0, n[3] + mm / 1000.0));
        else n[which] += mm / 1000.0;
        NodeSave(all, nodes, links);
        return true;
    }
    // the picked node as the sliders show it: right, up, front, size in mm; false = no node picked (or it is gone)
    bool NodeNow(Dictionary<string, object> all, out double[] mm, out int count, out int linkCount) {
        mm = null;
        var nodes = ZoneShapes.Nodes(all, ZoneGroup, zonePicked, NodesKey);
        count = nodes.Count;
        linkCount = ZoneShapes.Links(all, ZoneGroup, zonePicked, NodesKey, NodeLinksKey, nodes.Count).Count;
        if (zoneNode >= count) zoneNode = -1;
        if (zoneNode < 0) return false;
        var n = nodes[zoneNode];
        mm = new[] { -n[0] * 1000, n[1] * 1000, n[2] * 1000, n[3] * 1000 };
        return true;
    }
    void RefreshNodeRow(int count, int linkCount) {
        if (nodeShape == null) return;
        string shape = zoneAnim ? "SHAPE: ANIMATION ZONE" : "SHAPE: GRIP ZONE";
        if (nodeShape.Text != shape) nodeShape.Text = shape;
        Lit(nodeShape, zoneAnim);
        nodeRemove.Enabled = nodeLink.Enabled = NodeOn;
        nodePrev.Enabled = nodeNext.Enabled = count > 0;
        var z = state.Zones.Find(q => q.Id == zonePicked);
        // a game part that never says its rows' shapes (an older Village build, a game on its own half): it takes none of this
        string seen = z == null ? "" : !ZoneShapesTold ? (count > 0 ? "   ·   this game's part does not take it yet" : "") : zoneAnim ? (z.Anim ? "   ·   the game has it" : count > 0 ? "   ·   this game's part does not take it yet" : "")
                                                : (count > 0 ? (z.Nodes == count ? "   ·   the game has it" : z.Nodes <= 1 ? "   ·   this game's part does not take it yet" : "") : "");
        string t = count == 0 ? (zoneAnim ? "no animation zone yet: ADD NODE makes one" : "a ball or a stretched zone: ADD NODE turns it into nodes")
                 : count + (count == 1 ? " node, " : " nodes, ") + linkCount + (linkCount == 1 ? " link" : " links") + "   ·   " + (NodeOn ? "the sliders move NODE " + (zoneNode + 1) : "the sliders move the whole zone") + seen;
        if (nodeInfo.Text != t) nodeInfo.Text = t;
    }
}
