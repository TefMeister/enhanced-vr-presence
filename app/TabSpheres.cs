// TabSpheres.cs -- Enhanced VR Presence, RE8-219 (2026-12-22): THE SPHERES TAB: collision spheres ONE AT A TIME.
// Tefa: "i need to be able to create individual spheres that i can name ... a whole new tab for this ... a set of tuning
// sliders for just one sphere at a time, and to be able to tune that named sphere in any shape or angle ... categories, like
// right forearm, index finger, thumb, hand ... a create sphere button, while i'm on a certain category ... all the different
// category zones need their own colour, and only a selected sphere that i'm tuning at the moment, needs to be white ...
// categories for guns as well, but the whole gun is one colour ... place nodes to the sphere".
// Design: visceral-re8-vr modding-notes/2026-12-22-collision-spheres-tab-design.md.
//
// It works on the SAME two files the Collision tab's panels write, so nothing made before is lost:
//   handzones.json   the spheres on the hands (HandZones.cs); new here: "name", "yaw" / "pitch" (degrees: its line turned in
//                    its bone's own axes; without them it lies along the bone, as before), "nodes", and the file's "node"
//   gunshapes.json   the gun's shapes (GunShapes.cs); new here: "nodes" and the file's "node"
//   A NODE is a small sphere of its own: { "x","y","z" (metres from the sphere's middle, in its bone's own axes), "r" }.
//   The sphere plus its nodes IS the shape: drawn as it collides; the game draws a thin line from each node to its sphere.
//   sphere_colours.json   each category's colour (written here; every sphere of the category carries it as its "rgb")
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

partial class MainWindow {
    const int TAB_SPHERES = 9;
    static readonly string[] SP_PARTS = { "index finger", "middle finger", "ring finger", "little finger", "thumb", "hand", "forearm" };
    static readonly int[] SP_FIRST = { 0, 3, 6, 9, 12, 15, 16 }, SP_COUNT = { 3, 3, 3, 3, 3, 1, 1 };   // HandZones.SHAPES' rows of each part
    // 0..6 the left arm's parts, 7..13 the right arm's, 14 the gun in hand, 15..29 the body's parts, 30 the world
    const int SP_GUN = 14, SP_BODY = 15, SP_WORLD = 30, SP_CATS = 31;
    // 2026-12-22 (RE8-219 F / RE8-238): the BODY's parts (solids.json, the mod's solids.cpp: both hands stop at them) and the WORLD
    static readonly string[] SP_BODY_PARTS = { "head", "neck", "chest", "stomach", "hips", "left shoulder", "right shoulder", "left upper arm", "right upper arm",
                                               "left thigh", "right thigh", "left shin", "right shin", "left foot", "right foot" };
    static readonly string[] SP_BODY_JOINTS = { "Head", "Neck_0", "Spine_2", "Spine_0", "Hip", "L_Shoulder", "R_Shoulder", "L_UpperArm", "R_UpperArm",
                                                "L_Thigh", "R_Thigh", "L_Shin", "R_Shin", "L_Foot", "R_Foot" };
    static readonly double[] SP_BODY_R = { 0.10, 0.06, 0.14, 0.13, 0.14, 0.07, 0.07, 0.055, 0.055, 0.08, 0.08, 0.055, 0.055, 0.05, 0.05 };
    int slSel = -1;
    bool SpIsSolid { get { return spCat >= SP_BODY; } }
    bool SpIsWorld { get { return spCat == SP_WORLD; } }
    static readonly double[][] SP_DEFAULT = {                  // a colour a part (the right arm's a little lighter), the gun's last
        new[] { 0.95, 0.35, 0.35 }, new[] { 0.95, 0.65, 0.25 }, new[] { 0.90, 0.90, 0.30 }, new[] { 0.40, 0.85, 0.40 },
        new[] { 0.35, 0.80, 0.90 }, new[] { 0.45, 0.50, 0.95 }, new[] { 0.80, 0.45, 0.90 }, new[] { 0.25, 0.85, 0.80 } };
    static readonly string[] SP_ROWS = { "left / right", "up / down", "back / front", "size", "length", "turn", "tilt" };
    static readonly string[] SP_KEYS = { "x", "y", "z", "r", "len", "yaw", "pitch" };
    static readonly int[] SP_LO = { -300, -300, -300, 1, 0, -180, -90 }, SP_HI = { 300, 300, 300, 300, 600, 180, 90 };
    static readonly string[] SP_NODE_ROWS = { "node left / right", "node up / down", "node back / front", "node size" };
    static readonly string[] SP_NODE_KEYS = { "x", "y", "z", "r" };
    static readonly int[] SP_NODE_LO = { -150, -150, -150, 1 }, SP_NODE_HI = { 150, 150, 150, 60 };
    const int SP_NODES_MAX = 12, SP_COL_W = 345;

    int spCat, spNode = -1;
    readonly SkinButton[] spCatButtons = new SkinButton[SP_CATS];
    readonly List<SkinButton> spListButtons = new List<SkinButton>();
    readonly FancySlider[] spSliders = new FancySlider[7], spNodeSliders = new FancySlider[4];
    readonly SkinLabel[] spValues = new SkinLabel[7], spNodeValues = new SkinLabel[4];
    SkinPanel spPage, spListPanel;
    SkinLabel spInfo, spBone, spNodeInfo;
    TextBox spName;
    SkinCheckBox spShow;
    bool spSyncing;
    string spShown, spListSig;
    int spChangedAt = -1000;
    readonly List<string[]> spUndo = new List<string[]>(), spRedo = new List<string[]>();   // { file name, its text before the change }
    DateTime spUndoAt = DateTime.MinValue;
    string spUndoKey = "";

    bool SpIsGun { get { return spCat == SP_GUN; } }
    string SpArm { get { return spCat >= 7 ? "R" : "L"; } }
    int SpPart { get { return spCat % 7; } }
    int SpSel { get { return SpIsSolid ? slSel : SpIsGun ? gsSel : hzSel; } set { if (SpIsSolid) slSel = value; else if (SpIsGun) gsSel = value; else hzSel = value; } }
    string SpFile { get { return SpIsSolid ? "solids.json" : SpIsGun ? "gunshapes.json" : "handzones.json"; } }
    string SpCatName(int c) { return c == SP_WORLD ? "the world" : c >= SP_BODY ? SP_BODY_PARTS[c - SP_BODY] : c == SP_GUN ? (state.GunName != "" ? state.GunName : "the gun in hand") : (c >= 7 ? "right " : "left ") + SP_PARTS[c % 7]; }
    static string SpCatKey(int c, string gun) { return c == SP_WORLD ? "world" : c >= SP_BODY ? "body:" + SP_BODY_PARTS[c - SP_BODY] : c == SP_GUN ? "gun:" + gun : (c >= 7 ? "R:" : "L:") + SP_PARTS[c % 7]; }
    // solids.json, read and written like the other two files
    Dictionary<string, object> SolidsLoad() {
        try {
            string f = Path.Combine(link.DataDir, "solids.json");
            if (File.Exists(f)) { var o = Json.Obj(Json.Parse(File.ReadAllText(f))); if (o != null) return o; }
        } catch (IOException) { } catch (FormatException) { } catch (UnauthorizedAccessException) { }
        return new Dictionary<string, object>();
    }
    bool SolidsSave(Dictionary<string, object> all) {
        string f = Path.Combine(link.DataDir, "solids.json"), tmp = f + ".evp-new";
        for (int i = 0; i < 20; i++) {
            try { File.WriteAllText(tmp, Json.Write(all)); if (File.Exists(f)) File.Replace(tmp, f, null); else File.Move(tmp, f); return true; }
            catch (IOException) { System.Threading.Thread.Sleep(5); } catch (UnauthorizedAccessException) { System.Threading.Thread.Sleep(5); }
        }
        return false;
    }
    static List<object> SolidsList(Dictionary<string, object> all) {
        object v;
        if (all.TryGetValue("spheres", out v) && v is List<object>) return (List<object>)v;
        var l = new List<object>(); all["spheres"] = l; return l;
    }

    // ---- the categories' colours ----
    Dictionary<string, object> SpColours() {
        try {
            string p = Path.Combine(link.DataDir, "sphere_colours.json");
            if (File.Exists(p)) { var o = Json.Obj(Json.Parse(File.ReadAllText(p))); if (o != null) return o; }
        } catch (IOException) { } catch (FormatException) { } catch (UnauthorizedAccessException) { }
        return new Dictionary<string, object>();
    }
    double[] SpColourOf(int c) {
        object v; var l = link.DataDir != null && SpColours().TryGetValue(SpCatKey(c, GsGun), out v) ? Json.Arr(v) : null;
        if (l != null && l.Count >= 3) return new[] { Json.Num(l[0], 1), Json.Num(l[1], 1), Json.Num(l[2], 1) };
        if (c == SP_WORLD) return new[] { 0.95, 0.55, 0.15 };
        if (c >= SP_BODY) { double h = (c - SP_BODY) / 15.0 * 6.2832; return new[] { 0.6 + 0.35 * Math.Cos(h), 0.6 + 0.35 * Math.Cos(h + 2.1), 0.6 + 0.35 * Math.Cos(h + 4.2) }; }
        var d = SP_DEFAULT[c == SP_GUN ? 7 : c % 7];
        return c >= 7 && c != SP_GUN ? new[] { d[0] * 0.6 + 0.4, d[1] * 0.6 + 0.4, d[2] * 0.6 + 0.4 } : d;
    }
    static List<object> SpRgb(double[] c) { return new List<object> { Math.Round(c[0], 3), Math.Round(c[1], 3), Math.Round(c[2], 3) }; }

    // ---- the open category's spheres: each with its place in its file's own list ----
    Dictionary<string, object> SpLoad() { return SpIsSolid ? SolidsLoad() : SpIsGun ? GunShapes.Load(link.DataDir) : HandZones.Load(link.DataDir); }
    List<object> SpAll(Dictionary<string, object> all) { return SpIsSolid ? SolidsList(all) : SpIsGun ? GunShapes.List(all, GsGun) : HandZones.List(all); }
    bool SpMine(Dictionary<string, object> z) {
        if (z == null) return false;
        if (SpIsSolid) return GunShapes.Str(z, "on") == (SpIsWorld ? "world" : SP_BODY_JOINTS[spCat - SP_BODY]);
        if (SpIsGun) return true;
        int s = (int)HandZones.Num(z, "shape", 0);
        return GunShapes.Str(z, "arm") == SpArm && s >= SP_FIRST[SpPart] && s < SP_FIRST[SpPart] + SP_COUNT[SpPart];
    }
    List<int> SpIndexes(Dictionary<string, object> all) {
        var l = SpAll(all); var got = new List<int>();
        for (int i = 0; i < l.Count; i++) if (SpMine(Json.Obj(l[i]))) got.Add(i);
        return got;
    }
    Dictionary<string, object> SpAt(Dictionary<string, object> all, int i) { var l = SpAll(all); return i >= 0 && i < l.Count ? Json.Obj(l[i]) : null; }
    static List<object> SpNodes(Dictionary<string, object> z, bool make) {
        object v;
        if (z != null && z.TryGetValue("nodes", out v) && v is List<object>) return (List<object>)v;
        var l = new List<object>();
        if (make && z != null) z["nodes"] = l;
        return l;
    }
    string SpNameOf(Dictionary<string, object> z, int i) { string n = GunShapes.Str(z, "name"); return n != "" ? n : "sphere " + (i + 1); }

    // one change to the open category's file: the text before it kept for UNDO (a run of one slider counts once)
    void SpEdit(string undoKey, Action<Dictionary<string, object>> change) {
        if (link.DataDir == null) { Notice("No game folder: start the game first"); return; }
        if (SpIsGun && GsGun == "") { Notice("No gun in hand that the game has named yet"); return; }
        string path = Path.Combine(link.DataDir, SpFile), before = "";
        try { if (File.Exists(path)) before = File.ReadAllText(path); } catch (IOException) { }
        if (undoKey != "" && (undoKey != spUndoKey || (DateTime.UtcNow - spUndoAt).TotalSeconds > 1.5)) { spUndo.Add(new[] { SpFile, before }); if (spUndo.Count > 200) spUndo.RemoveAt(0); spRedo.Clear(); }
        if (undoKey != "") { spUndoKey = undoKey; spUndoAt = DateTime.UtcNow; }
        var all = SpLoad();
        change(all);
        all["sel"] = (double)SpSel;
        all["node"] = (double)spNode;
        if (!all.ContainsKey("show")) all["show"] = true;
        if (!(SpIsSolid ? SolidsSave(all) : SpIsGun ? GunShapes.Save(link.DataDir, all) : HandZones.Save(link.DataDir, all))) Notice(SpFile + " could not be written (held by another program?)");
        spChangedAt = ticks; spShown = null; hzShown = null; gsShown = null;
        Changed();
    }
    void SpStep(bool undo) {
        var from = undo ? spUndo : spRedo; var to = undo ? spRedo : spUndo;
        if (from.Count == 0 || link.DataDir == null) { Notice(undo ? "Nothing to undo on this tab" : "Nothing to redo"); return; }
        var s = from[from.Count - 1]; from.RemoveAt(from.Count - 1);
        string path = Path.Combine(link.DataDir, s[0]), now = "";
        try { if (File.Exists(path)) now = File.ReadAllText(path); File.WriteAllText(path, s[1] == "" ? "{}" : s[1]); } catch (IOException) { Notice(s[0] + " could not be written"); return; }
        to.Add(new[] { s[0], now });
        spUndoKey = ""; spShown = null; spListSig = null; hzShown = null; gsShown = null; spChangedAt = -1000;
        Notice(undo ? "Undone" : "Redone");
    }

    void BuildSpheresTab(SkinPanel page) {
        spPage = page;
        for (int c = 0; c <= SP_GUN; c++) {
            int cat = c, row = c == SP_GUN ? 2 : c / 7, col = c == SP_GUN ? 0 : c % 7;
            if (col == 0) Label(row == 0 ? "LEFT ARM" : row == 1 ? "RIGHT ARM" : "GUN", 10, 12 + row * 30, 90, 22, Term.Ink, page).Font = Term.Bold(9.5f);
            spCatButtons[c] = Small(c == SP_GUN ? "gun" : SP_PARTS[col], 104 + col * 134, 8 + row * 30, c == SP_GUN ? 264 : 130, () => SpOpen(cat), page,
                "The category " + (c == SP_GUN ? "of the gun in hand (every gun has its own spheres, all one colour)" : (c >= 7 ? "RIGHT " : "LEFT ") + SP_PARTS[col].ToUpperInvariant()) + ": its spheres are listed below; CREATE SPHERE makes a new one in it.");
        }
        // the body's parts and the world: shapes BOTH hands stop at (the mod's solids.cpp)
        Label("BODY", 1050, 12, 50, 22, Term.Ink, page).Font = Term.Bold(9.5f);
        for (int k = 0; k < SP_BODY_PARTS.Length; k++) {
            int cat = SP_BODY + k;
            spCatButtons[cat] = Small(SP_BODY_PARTS[k], 1104 + (k % 3) * 104, 8 + (k / 3) * 30, 100, () => SpOpen(cat), page,
                "The category " + SP_BODY_PARTS[k].ToUpperInvariant() + " of the body: spheres that ride that part; both hands stop at them (a hand rests on the chest or the thigh instead of going through).");
            spCatButtons[cat].Font = Term.F(8.5f);
        }
        spCatButtons[SP_WORLD] = Small("World", 1104, 8 + 5 * 30, 308, () => SpOpen(SP_WORLD), page,
            "The category WORLD: spheres fixed in the game world (a wall, a window sill, a hand rail). CREATE SPHERE puts one where the RIGHT hand is now; the game remembers it there and both hands stop at it. Only the ones within 8 m are drawn and counted.");
        Small("Category Colour", 376, 68, 150, SpCategoryColour, page, "CATEGORY COLOUR: Windows' colour picker for the open category; every sphere of the category takes it (the picked sphere stays WHITE in the game).");
        spShow = new SkinCheckBox { Checked = true, Visible = false };
        spShow.CheckedChanged += (s, e) => { if (!spSyncing) SpShowAll(spShow.Checked); };
        page.Controls.Add(spShow);
        ShowPair(spShow, page, 534, 68, "the hands' and the gun's spheres of this tab");
        Small("↶ Undo", 850, 68, 90, () => SpStep(true), page, "UNDO: the last change on this tab taken back (a drag of one slider counts as one change).");
        Small("↷ Redo", 944, 68, 90, () => SpStep(false), page, "REDO: the change UNDO took back, put back.");
        spInfo = Label("", 10, 172, 1060, 20, Term.Dim, page);
        spInfo.Font = Term.F(9.5f);
        // the open category's spheres, and what is done to the list
        spListPanel = new SkinPanel { Location = new Point(10, 102), Size = new Size(1080, 64), Tint = Term.BoxTint };
        page.Controls.Add(spListPanel);
        int y = 196;
        Small("Create Sphere", 10, y, 130, SpCreate, page, "CREATE SPHERE: a new sphere in the open category, on that part's surface (half in, half out), named by itself, picked at once (WHITE in the game).");
        Small("Copy", 144, y, 70, SpCopy, page, "COPY: a copy of the picked sphere beside it, picked.");
        Small("Remove", 218, y, 80, SpRemove, page, "REMOVE: the picked sphere goes (UNDO brings it back).");
        Small("None Picked", 302, y, 110, () => { SpSel = -1; spNode = -1; SpEdit("", all => { }); Refresh2(); }, page, "NONE PICKED: no sphere is white.");
        Label("NAME:", 424, y + 5, 50, 22, Term.Ink, page).Font = Term.Bold(9.5f);
        spName = new TextBox { Location = new Point(476, y + 2), Size = new Size(230, 24), BackColor = Color.FromArgb(10, 24, 12), ForeColor = Term.Ink, BorderStyle = BorderStyle.FixedSingle, Font = Term.F(10f), MaxLength = 40 };
        spName.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; SpRename(); } };
        page.Controls.Add(spName);
        Say(spName, "The picked sphere's NAME: type it, then Enter or RENAME.");
        Small("Rename", 712, y, 80, SpRename, page, "RENAME: the picked sphere takes the name in the box.");
        Label("ON:", 806, y + 5, 34, 22, Term.Ink, page).Font = Term.Bold(9.5f);
        Small("◀", 842, y, 36, () => SpBone(-1), page, "The bone (or the gun's part) the sphere rides: the one before.");
        spBone = Label("", 882, y + 5, 170, 22, Term.Ink, page);
        spBone.Font = Term.F(10f);
        Small("▶", 1056, y, 36, () => SpBone(+1), page, "The bone (or the gun's part) the sphere rides: the next one.");
        Small("3D View", 1104, y, 110, SpToggleView, page, "3D VIEW: a small window of its own with the picked sphere, its nodes and their lines; turn it with the mouse, click a node to pick it, drag a node with the right button to move it. It follows every change at once.");
        // the picked sphere's own sliders
        y = 230;
        for (int i = 0; i < 7; i++) {
            int row = i;
            spSliders[i] = SpRow(page, SP_ROWS[i], (i % 4) * SP_COL_W + 10, y + (i / 4) * 46, SP_LO[i], SP_HI[i], i >= 5, () => SpSlider(row), d => SpNudge(row, d), out spValues[i],
                i == 3 ? "SIZE: the sphere's thickness (its radius)." : i == 4 ? "LENGTH: 0 = a round ball; more = a sausage along its line." : i == 5 ? "TURN: its line turned left / right, in degrees." : i == 6 ? "TILT: its line tilted up / down, in degrees." : "Its place: " + SP_ROWS[i] + ", along its bone's own axes, in mm.");
        }
        // the nodes
        y = 328;
        Label("NODES", 10, y + 5, 60, 22, Term.Ink, page).Font = Term.Bold(9.5f);
        Small("Add Node", 74, y, 100, SpAddNode, page, "ADD NODE: a small sphere of its own on the picked sphere's surface, joined to it: pull it out for a bump, move it to shape the surface. What you see is what collides. Up to " + SP_NODES_MAX + " a sphere.");
        Small("◀", 178, y, 36, () => SpPickNode(-1), page, "The node before: it is picked (white; its sphere turns pale).");
        Small("▶", 218, y, 36, () => SpPickNode(+1), page, "The next node.");
        Small("Remove Node", 258, y, 120, SpRemoveNode, page, "REMOVE NODE: the picked node goes.");
        Small("No Node", 382, y, 90, () => { spNode = -1; SpEdit("", all => { }); Refresh2(); }, page, "NO NODE: no node is picked; the whole sphere is white again.");
        spNodeInfo = Label("", 482, y + 5, 600, 20, Term.Dim, page);
        spNodeInfo.Font = Term.F(9.5f);
        for (int i = 0; i < 4; i++) {
            int row = i;
            spNodeSliders[i] = SpRow(page, SP_NODE_ROWS[i], i * SP_COL_W + 10, y + 34, SP_NODE_LO[i], SP_NODE_HI[i], false, () => SpNodeSlider(row), d => SpNodeNudge(row, d), out spNodeValues[i],
                i == 3 ? "NODE SIZE: the node's own radius." : "The node's place from its sphere's middle: " + SP_NODE_ROWS[i].Substring(5) + ", in mm.");
        }
        SetPageHeight(TAB_SPHERES, y + 34 + 50);   // (no SpOpen here: the window is still being built; the first category is open by default)
    }

    // one slider row: its words, - and +, the slider, its value
    FancySlider SpRow(Control page, string words, int x, int y, int lo, int hi, bool deg, Action changed, Action<int> nudge, out SkinLabel value, string help) {
        var l = Label(words, x, y + 9, 112, 22, Term.Ink, page);
        l.Font = Term.Bold(9f);
        Small("−", x + 112, y + 4, 26, () => nudge(Down(Keys.ShiftKey) ? -5 : -1), page, "1 less (Shift: 5).");
        var s = new FancySlider { Location = new Point(x + 140, y), Size = new Size(118, 44), Minimum = lo, Maximum = hi, SmallChange = 1, LargeChange = 5, Signed = lo < 0 };
        s.ValueChanged += (o, e) => { if (!spSyncing) changed(); };
        page.Controls.Add(s);
        Say(s, help + (deg ? " The mouse wheel or the arrow keys on it: 1 degree." : " The mouse wheel or the arrow keys on it: 1 mm."));
        Small("+", x + 260, y + 4, 26, () => nudge(Down(Keys.ShiftKey) ? 5 : 1), page, "1 more (Shift: 5).");
        value = Label("", x + 290, y + 9, 54, 22, Term.Ink, page);
        value.Font = Term.F(9.5f);
        return s;
    }

    void SpOpen(int cat) {
        spCat = cat; spNode = -1; spShown = null; spListSig = null;
        if (link.DataDir != null) {
            // the first sphere of the category is picked; a category's spheres without a colour take the category's
            var all = SpLoad(); var mine = SpIndexes(all);
            if (!mine.Contains(SpSel)) SpSel = mine.Count > 0 ? mine[0] : -1;
            bool bare = false;
            foreach (int i in mine) if (!SpAt(all, i).ContainsKey("rgb")) bare = true;
            var col = SpColourOf(cat);
            SpEdit("", a => { if (bare) foreach (int i in SpIndexes(a)) { var z = SpAt(a, i); if (!z.ContainsKey("rgb")) z["rgb"] = SpRgb(col); } });
            // the other file's picked sphere is let go, so only one sphere is white
            if (!SpIsGun || SpIsSolid) { if (gsSel >= 0 && GsGun != "") { gsSel = -1; GsWriteSel(); } }
            if (SpIsGun || SpIsSolid) { if (hzSel >= 0) { hzSel = -1; HzWriteSel(); } }
            if (!SpIsSolid && slSel >= 0) { slSel = -1; var sl = SolidsLoad(); sl["sel"] = -1.0; sl["node"] = -1.0; SolidsSave(sl); }
        }
        Refresh2();
    }

    void SpCreate() {
        if (link.DataDir == null) { Notice("No game folder: start the game first"); return; }
        int got = -1; var col = SpColourOf(spCat);
        SpEdit("create", all => {
            int n = SpIndexes(all).Count + 1;
            string name = (SpIsGun ? "gun" : SP_PARTS[SpPart]) + " " + n;
            if (SpIsSolid) {
                var l = SolidsList(all);
                if (l.Count >= 80) return;
                var z = new Dictionary<string, object> { { "name", SpCatName(spCat) + " " + n }, { "on", SpIsWorld ? "world" : SP_BODY_JOINTS[spCat - SP_BODY] },
                    { "x", 0.0 }, { "y", 0.0 }, { "z", 0.0 }, { "len", 0.0 }, { "r", SpIsWorld ? 0.06 : SP_BODY_R[spCat - SP_BODY] }, { "yaw", 0.0 }, { "pitch", 0.0 }, { "rgb", SpRgb(col) } };
                // a world sphere starts where the right hand is (its "wx" "wy" "wz"; the sliders then move it from there)
                if (SpIsWorld) { var h = state.RHandW ?? state.LHandW; if (h == null) return; z["wx"] = Math.Round(h[0], 4); z["wy"] = Math.Round(h[1], 4); z["wz"] = Math.Round(h[2], 4); }
                l.Add(z); got = l.Count - 1;
            } else if (SpIsGun) {
                got = GunShapes.Add(all, GsGun, "");
                var z = SpAt(all, got);
                if (z != null) { z["name"] = name; z["len"] = 0.0; z["r"] = 0.012; z["rgb"] = SpRgb(col); }
            } else {
                // on the part's first bone, a ball half out of the skin: its middle one radius off the bone's line
                got = HandZones.Add(all, SpArm, SP_FIRST[SpPart]);
                var z = SpAt(all, got);
                double r = SpPart == 6 ? 0.03 : SpPart == 5 ? 0.02 : 0.008;
                if (z != null) { z["name"] = name; z["len"] = 0.0; z["r"] = r; z["y"] = r; z["rgb"] = SpRgb(col); }
            }
            if (got >= 0) { SpSel = got; spNode = -1; }
        });
        if (got < 0 && SpIsSolid) Notice(SpIsWorld ? "No hand place from the game yet (is the game in play?), or 80 body and world spheres already" : "80 body and world spheres already (the mod's room)");
        else if (got < 0) Notice("No room for another sphere here (the mod's room: " + (SpIsGun ? GunShapes.PER_GUN + " a gun" : HandZones.PER_HAND + " a hand") + ")");
        spListSig = null;
        Refresh2();
    }
    void SpCopy() {
        if (SpSel < 0) return;
        SpEdit("copy", all => {
            var z = SpAt(all, SpSel); var l = SpAll(all);
            if (z == null || l.Count >= (SpIsGun ? GunShapes.PER_GUN : 2 * HandZones.PER_HAND)) return;
            var c = Json.Obj(Json.Parse(Json.Write(z)));
            c["name"] = SpNameOf(z, SpSel) + " copy";
            c["x"] = Math.Round(GunShapes.Num(z, "x", 0) + 0.01, 4);
            l.Add(c); SpSel = l.Count - 1; spNode = -1;
        });
        spListSig = null;
        Refresh2();
    }
    void SpRemove() {
        if (SpSel < 0) return;
        SpEdit("remove", all => {
            var l = SpAll(all);
            if (SpSel < l.Count) l.RemoveAt(SpSel);
            var mine = SpIndexes(all);
            SpSel = mine.Count > 0 ? mine[mine.Count - 1] : -1; spNode = -1;
        });
        spListSig = null;
        Refresh2();
    }
    void SpRename() {
        string n = (spName.Text ?? "").Trim().Replace("\"", "");
        if (SpSel < 0 || n == "") return;
        SpEdit("rename", all => { var z = SpAt(all, SpSel); if (z != null) z["name"] = n; });
        spListSig = null;
        Refresh2();
    }
    void SpPick(int index) { SpSel = index; spNode = -1; SpEdit("", all => { }); Refresh2(); }
    void SpBone(int way) {
        if (SpSel < 0) return;
        SpEdit("bone", all => {
            var z = SpAt(all, SpSel);
            if (z == null) return;
            if (SpIsGun) {
                if (SpIsSolid) return;   // a body shape stays on its part; a world shape is in the world
                var joints = new List<string> { "" };
                foreach (var j in (state.GsJoints ?? "").Split(',')) if (j.Trim() != "") joints.Add(j.Trim());
                int at = Math.Max(0, joints.IndexOf(GunShapes.Str(z, "on")));
                z["on"] = joints[((at + way) % joints.Count + joints.Count) % joints.Count];
            } else {
                int first = SP_FIRST[SpPart], n = SP_COUNT[SpPart], s = (int)HandZones.Num(z, "shape", first) - first;
                z["shape"] = (double)(first + ((s + way) % n + n) % n);
            }
        });
        Refresh2();
    }
    void SpCategoryColour() {
        if (link.DataDir == null) { Notice("No game folder: start the game first"); return; }
        var c = Colours.Pick(this, SpColourOf(spCat));
        if (c == null) return;
        var cols = SpColours();
        cols[SpCatKey(spCat, GsGun)] = SpRgb(c);
        try { File.WriteAllText(Path.Combine(link.DataDir, "sphere_colours.json"), Json.Write(cols)); } catch (IOException) { Notice("sphere_colours.json could not be written"); }
        SpEdit("colour", all => { foreach (int i in SpIndexes(all)) SpAt(all, i)["rgb"] = SpRgb(c); });
        Refresh2();
    }
    void SpShowAll(bool on) {
        if (link.DataDir == null) return;
        var h = HandZones.Load(link.DataDir); h["show"] = on; HandZones.Save(link.DataDir, h);
        var g = GunShapes.Load(link.DataDir); g["show"] = on; GunShapes.Save(link.DataDir, g);
        var sl = SolidsLoad(); sl["show"] = on; SolidsSave(sl);
        hzShown = null; gsShown = null; spShown = null;
        Notice(on ? "The spheres show in the game" : "The spheres are hidden in the game (they still work)");
    }

    void SpSlider(int row) {
        if (SpSel < 0) return;
        double v = spSliders[row].Value;
        SpEdit("slider" + row, all => { var z = SpAt(all, SpSel); if (z != null) z[SP_KEYS[row]] = row >= 5 ? v : Math.Round(v / 1000.0, 4); });
        spValues[row].Text = v.ToString("0") + (row >= 5 ? "°" : " mm");
    }
    void SpNudge(int row, int by) { var s = spSliders[row]; if (SpSel >= 0) s.Value = Math.Max(s.Minimum, Math.Min(s.Maximum, s.Value + by)); }

    // ---- nodes ----
    void SpAddNode() {
        if (SpSel < 0) { Notice("Pick a sphere first"); return; }
        bool full = false;
        SpEdit("node+", all => {
            var z = SpAt(all, SpSel); var nodes = SpNodes(z, true);
            if (nodes.Count >= SP_NODES_MAX) { full = true; return; }
            double r = GunShapes.Num(z, "r", 0.01);
            // on the surface, each new one a step further round the sphere
            double a = nodes.Count * 2.4;
            nodes.Add(new Dictionary<string, object> { { "x", Math.Round(Math.Cos(a) * r, 4) }, { "y", Math.Round(Math.Sin(a) * r, 4) }, { "z", 0.0 }, { "r", Math.Round(Math.Max(0.003, r * 0.4), 4) } });
            spNode = nodes.Count - 1;
        });
        if (full) Notice("This sphere has " + SP_NODES_MAX + " nodes already");
        Refresh2();
    }
    void SpPickNode(int way) {
        if (SpSel < 0 || link.DataDir == null) return;
        int n = SpNodes(SpAt(SpLoad(), SpSel), false).Count;
        if (n == 0) return;
        spNode = spNode < 0 ? (way > 0 ? 0 : n - 1) : ((spNode + way) % n + n) % n;
        SpEdit("", all => { });
        Refresh2();
    }
    void SpRemoveNode() {
        if (SpSel < 0 || spNode < 0) return;
        SpEdit("node-", all => { var nodes = SpNodes(SpAt(all, SpSel), false); if (spNode < nodes.Count) nodes.RemoveAt(spNode); spNode = Math.Min(spNode, nodes.Count - 1); });
        Refresh2();
    }
    void SpNodeSlider(int row) {
        if (SpSel < 0 || spNode < 0) return;
        double v = spNodeSliders[row].Value;
        SpEdit("node" + row, all => { var nodes = SpNodes(SpAt(all, SpSel), false); if (spNode < nodes.Count) Json.Obj(nodes[spNode])[SP_NODE_KEYS[row]] = Math.Round(v / 1000.0, 4); });
        spNodeValues[row].Text = v.ToString("0") + " mm";
    }
    void SpNodeNudge(int row, int by) { var s = spNodeSliders[row]; if (SpSel >= 0 && spNode >= 0) s.Value = Math.Max(s.Minimum, Math.Min(s.Maximum, s.Value + by)); }

    // ---- the 3D view (SphereView.cs) ----
    SphereView spView;
    void SpToggleView() {
        if (spView == null) {
            spView = new SphereView { Owner = this, Location = new Point(Right - 580, Top + 60) };
            spView.NodePicked = n => { spNode = n; SpEdit("", all => { }); Refresh2(); };
            spView.NodeMoved = (n, x, y, z) => {
                if (SpSel < 0) return;
                SpEdit("node3d", all => { var nodes = SpNodes(SpAt(all, SpSel), false); if (n < nodes.Count) { var o = Json.Obj(nodes[n]); o["x"] = Math.Round(x, 4); o["y"] = Math.Round(y, 4); o["z"] = Math.Round(z, 4); } });
            };
        }
        if (spView.Visible) spView.Hide(); else { spView.Show(); spShown = null; }
    }
    void SpViewTake(Dictionary<string, object> z, List<object> nodes) {
        if (spView == null || !spView.Visible || Control.MouseButtons == MouseButtons.Right && spView.ContainsFocus) return;
        spView.Title = z == null ? "" : SpNameOf(z, SpSel);
        spView.R = z == null ? 0.01 : GunShapes.Num(z, "r", 0.01); spView.Len = z == null ? 0 : GunShapes.Num(z, "len", 0);
        spView.Yaw = z == null ? 0 : GunShapes.Num(z, "yaw", 0); spView.Pitch = z == null ? 0 : GunShapes.Num(z, "pitch", 0);
        spView.Nodes.Clear();
        foreach (var o in nodes) { var n = Json.Obj(o); if (n != null) spView.Nodes.Add(new[] { GunShapes.Num(n, "x", 0), GunShapes.Num(n, "y", 0), GunShapes.Num(n, "z", 0), GunShapes.Num(n, "r", 0.004) }); }
        spView.Picked = spNode; spView.Ink = Colours.ToColor(SpColourOf(spCat));
        spView.Invalidate();
    }

    // five times a second, with the Spheres tab open
    void RefreshSpheres() {
        if (spPage == null || tabNow != TAB_SPHERES) return;
        for (int c = 0; c < SP_CATS; c++) Lit(spCatButtons[c], c == spCat);
        if (SpIsSolid && state.Alive && ticks % 30 == 0) spShown = null;
        string gunWords = "gun: " + (state.GunName != "" ? state.GunName : "none in hand");
        if (spCatButtons[SP_GUN].Text != gunWords) spCatButtons[SP_GUN].Text = gunWords;
        if (link.DataDir == null) { spInfo.Text = "Start the game: the spheres live in its data folder."; return; }
        string path = Path.Combine(link.DataDir, SpFile);
        string sig = spCat + "|" + SpSel + "|" + spNode + "|" + GsGun + "|" + (File.Exists(path) ? File.GetLastWriteTimeUtc(path).Ticks : 0);
        bool dragging = spName.Focused;
        foreach (var s in spSliders) if (s.Capture) dragging = true;
        foreach (var s in spNodeSliders) if (s.Capture) dragging = true;
        if (sig == spShown || dragging || ticks - spChangedAt < 6) return;
        spShown = sig;
        var all = SpLoad(); var mine = SpIndexes(all);
        if (SpSel >= 0 && !mine.Contains(SpSel)) SpSel = -1;
        var z = SpAt(all, SpSel);
        var nodes = SpNodes(z, false);
        if (spNode >= nodes.Count) spNode = nodes.Count - 1;
        // the list's buttons, built again when the names or their number change
        string ls = spCat + "|" + GsGun;
        foreach (int i in mine) ls += "|" + i + ":" + SpNameOf(SpAt(all, i), i);
        if (ls != spListSig) {
            spListSig = ls;
            foreach (var b in spListButtons) { spListPanel.Controls.Remove(b); b.Dispose(); }
            spListButtons.Clear();
            int x = 6, y = 4;
            foreach (int i in mine) {
                int index = i; string name = SpNameOf(SpAt(all, i), i);
                int w = Math.Max(70, Math.Min(220, 22 + name.Length * 8));
                if (x + w > spListPanel.Width - 6) { x = 6; y += 30; }
                var b = Small(name, x, y, w, () => SpPick(index), spListPanel, "The sphere \"" + name + "\": click to pick it (WHITE in the game); its sliders are below.");
                b.Tag = index;
                spListButtons.Add(b);
                x += w + 4;
            }
            int h = Math.Max(34, y + 34);
            if (spListPanel.Height != h) spListPanel.Height = h;
        }
        foreach (var b in spListButtons) Lit(b, (int)b.Tag == SpSel);
        var col = Colours.ToColor(SpColourOf(spCat));
        foreach (var b in spListButtons) if (b.ForeColor != col) b.ForeColor = col;
        spInfo.Text = SpCatName(spCat) + ": " + mine.Count + (mine.Count == 1 ? " sphere" : " spheres") + (z == null ? "; none picked" : "");
        if (!spName.Focused) spName.Text = z == null ? "" : SpNameOf(z, SpSel);
        spBone.Text = z == null ? "" : SpIsWorld ? "the world" : SpIsSolid ? "the " + SP_BODY_PARTS[spCat - SP_BODY] : SpIsGun ? (GunShapes.Str(z, "on") == "" ? "the gun itself" : GunShapes.Str(z, "on"))
                                              : HandZones.SHAPES[Math.Max(0, Math.Min(16, (int)HandZones.Num(z, "shape", 0)))];
        spSyncing = true;
        object sh; spShow.Checked = !all.TryGetValue("show", out sh) || Json.Bool(sh);
        for (int i = 0; i < 7; i++) {
            spSliders[i].Enabled = z != null;
            double v = z == null ? 0 : i >= 5 ? GunShapes.Num(z, SP_KEYS[i], 0) : GunShapes.Num(z, SP_KEYS[i], i == 3 ? 0.01 : 0) * 1000;
            spSliders[i].Value = (int)Math.Round(Math.Max(SP_LO[i], Math.Min(SP_HI[i], v)));
            spValues[i].Text = z == null ? "" : v.ToString("0") + (i >= 5 ? "°" : " mm");
        }
        var node = spNode >= 0 && spNode < nodes.Count ? Json.Obj(nodes[spNode]) : null;
        for (int i = 0; i < 4; i++) {
            spNodeSliders[i].Enabled = node != null;
            double v = node == null ? 0 : GunShapes.Num(node, SP_NODE_KEYS[i], i == 3 ? 0.004 : 0) * 1000;
            spNodeSliders[i].Value = (int)Math.Round(Math.Max(SP_NODE_LO[i], Math.Min(SP_NODE_HI[i], v)));
            spNodeValues[i].Text = node == null ? "" : v.ToString("0") + " mm";
        }
        spSyncing = false;
        SpViewTake(z, nodes);
        LightShowPairs();
        spNodeInfo.Text = z == null ? "Pick a sphere to give it nodes." : nodes.Count == 0 ? "No nodes on this sphere yet: ADD NODE."
                        : node == null ? nodes.Count + " nodes; none picked: ◀ ▶." : "Node " + (spNode + 1) + " of " + nodes.Count + " (white in the game; its sphere pale).";
    }
}
