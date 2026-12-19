// GunShapes.cs -- Enhanced VR Presence, RE8-198 (2026-12-19, Tefa: "place the collision zones to follow fingers as accurately
// as possible ... the mag colliding with the rest of the gun"): THE GUN'S OWN COLLISION SHAPES, on the Collision tab under the
// zone spheres on the hands. LEMI first; every gun has its own list.
//
//   gunshapes.json   WRITTEN HERE, read by the mod (Visceral RE8 native/src/gunshapes.cpp) within a twentieth of a second:
//                    { "show": true, "sel": <the picked one in the gun in hand's list>, "guns": { "<gun id>": [ { "name",
//                    "on": "<the gun's joint it rides: Slide, Magazine ... ; empty = the gun itself>", "x", "y", "z" (metres
//                    from that joint, in its own axes), "len" (metres, 0 = a ball), "r" (metres), "yaw", "pitch" (degrees:
//                    the tube's line, 0 / 0 = the joint's own z), "rgb": [r, g, b] (optional) } ] } }
// A shape on the slide moves with the slide, one on the magazine with the magazine. The game draws them WITH depth: a shape
// shows only where it stands out of the gun, so the band you see is how far the collision surface sits outside the metal.
// The fingers of both hands are measured to them (the state's "gunshapes": l_mm / r_mm, the shape each finger is nearest).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

static class GunShapes {
    public const int PER_GUN = 64;                          // the mod's room (gunshapes.h MAX)
    public const double NEW_R = 0.008, NEW_LEN = 0.04;

    public static Dictionary<string, object> Load(string dataDir) {
        try {
            string p = Path.Combine(dataDir, "gunshapes.json");
            if (File.Exists(p)) { var o = Json.Obj(Json.Parse(File.ReadAllText(p))); if (o != null) return o; }
        } catch (IOException) { } catch (FormatException) { } catch (UnauthorizedAccessException) { }
        return new Dictionary<string, object>();
    }
    public static bool Save(string dataDir, Dictionary<string, object> all) {
        string p = Path.Combine(dataDir, "gunshapes.json"), tmp = p + ".evp-new";
        for (int i = 0; i < 20; i++) {
            try {
                File.WriteAllText(tmp, Json.Write(all));
                if (File.Exists(p)) File.Replace(tmp, p, null); else File.Move(tmp, p);
                return true;
            } catch (IOException) { System.Threading.Thread.Sleep(5); } catch (UnauthorizedAccessException) { System.Threading.Thread.Sleep(5); }
        }
        return false;
    }
    // the gun's list (made when missing)
    public static List<object> List(Dictionary<string, object> all, string gun) {
        object g;
        Dictionary<string, object> guns = all.TryGetValue("guns", out g) ? Json.Obj(g) : null;
        if (guns == null) { guns = new Dictionary<string, object>(); all["guns"] = guns; }
        object v;
        if (guns.TryGetValue(gun ?? "", out v) && v is List<object>) return (List<object>)v;
        var l = new List<object>();
        guns[gun ?? ""] = l;
        return l;
    }
    public static Dictionary<string, object> At(Dictionary<string, object> all, string gun, int i) {
        var l = List(all, gun);
        return i >= 0 && i < l.Count ? Json.Obj(l[i]) : null;
    }
    public static double Num(Dictionary<string, object> z, string key, double fallback) { object v; return z != null && z.TryGetValue(key, out v) ? Json.Num(v, fallback) : fallback; }
    public static string Str(Dictionary<string, object> z, string key) { object v; return z != null && z.TryGetValue(key, out v) ? (Json.Str(v) ?? "") : ""; }
    // a new shape on the joint `on`; its index, or -1 when the gun is full
    public static int Add(Dictionary<string, object> all, string gun, string on) {
        var l = List(all, gun);
        if (l.Count >= PER_GUN) return -1;
        l.Add(new Dictionary<string, object> { { "name", "shape " + (l.Count + 1) }, { "on", on ?? "" }, { "x", 0.0 }, { "y", 0.0 }, { "z", 0.0 },
                                               { "len", NEW_LEN }, { "r", NEW_R }, { "yaw", 0.0 }, { "pitch", 0.0 } });
        return l.Count - 1;
    }
    // a copy of shape i; mirrored: its x and yaw turned over (the other side of the gun). Its index, or -1
    public static int Copy(Dictionary<string, object> all, string gun, int i, bool mirrored) {
        var l = List(all, gun);
        var z = At(all, gun, i);
        if (z == null || l.Count >= PER_GUN) return -1;
        var c = new Dictionary<string, object>(z);
        c["name"] = Str(z, "name") + (mirrored ? " (other side)" : " (copy)");
        if (mirrored) { c["x"] = -Num(z, "x", 0); c["yaw"] = -Num(z, "yaw", 0); }
        l.Add(c);
        return l.Count - 1;
    }
    public static void Remove(Dictionary<string, object> all, string gun, int i) {
        var l = List(all, gun);
        if (i >= 0 && i < l.Count) l.RemoveAt(i);
    }
    public static void MoveBy(Dictionary<string, object> all, string gun, int i, double x, double y, double z) {
        var e = At(all, gun, i);
        if (e == null) return;
        e["x"] = Math.Round(Num(e, "x", 0) + x, 5); e["y"] = Math.Round(Num(e, "y", 0) + y, 5); e["z"] = Math.Round(Num(e, "z", 0) + z, 5);
    }
    public static string Describe(Dictionary<string, object> z) {
        if (z == null) return "";
        string on = Str(z, "on");
        return "\"" + Str(z, "name") + "\" on " + (on == "" ? "the gun itself" : "its " + on) + ", size " + (Num(z, "r", NEW_R) * 1000).ToString("0") +
               " mm, length " + (Num(z, "len", 0) * 1000).ToString("0") + " mm" + (z.ContainsKey("rgb") ? ", its own colour" : "");
    }
}

partial class MainWindow {
    const int GS_COL_W = 466, GS_ROW_H = 46;
    static readonly string[] GS_SLIDERS = { "size", "length", "x", "y", "z", "turn", "tilt" };
    static readonly string[] GS_KEYS = { "r", "len", "x", "y", "z", "yaw", "pitch" };
    static readonly int[] GS_LO = { 1, 0, -300, -300, -300, -180, -90 }, GS_HI = { 60, 300, 300, 300, 300, 180, 90 };
    static readonly bool[] GS_DEG = { false, false, false, false, false, true, true };
    static readonly string[] GS_HELP = {
        "SIZE: the shape's thickness (its radius), in mm.",
        "LENGTH: how long the shape is along its line, in mm (0 = a round ball).",
        "X: its place along its joint's own x axis, in mm (the mouse on the game's picture is easier: see the line above).",
        "Y: its place along its joint's own y axis, in mm.", "Z: its place along its joint's own z axis, in mm.",
        "TURN: its line turned left / right, in degrees (0 = along the joint's z; 90 = along its x).",
        "TILT: its line tilted up / down, in degrees (90 = along the joint's y)." };
    SkinPanel gsPanel;
    SkinLabel gsTitle, gsInfo, gsJoint, gsGaps;
    SkinCheckBox gsShow;
    readonly FancySlider[] gsSliders = new FancySlider[7];
    readonly SkinLabel[] gsValues = new SkinLabel[7];
    int gsSel = -1, gsChangedAt = -1000;
    bool gsSyncing;
    string gsShown;

    string GsGun { get { return state.GsGun ?? ""; } }

    void BuildGunShapesPanel(SkinPanel page, int top) {
        gsPanel = new SkinPanel { Location = new Point(10, top), Size = new Size(2 * WALL_COL_W, 300), Tint = Term.BoxTint };
        page.Controls.Add(gsPanel);
        gsTitle = Label("COLLISION SHAPES ON THE GUN", 8, 12, 300, 22, Term.Ink, gsPanel);
        gsTitle.Font = Term.Bold(10f);
        Small("ADD", 312, 8, 70, GsAdd, gsPanel, "ADD: a new collision shape on the gun in hand, on the joint named under it (the gun itself to start), picked at once. Up to " + GunShapes.PER_GUN + " a gun.\nThe fingers of both hands are measured to it; it shows only where it stands out of the gun.");
        Small("COPY", 386, 8, 76, () => GsCopy(false), gsPanel, "COPY: a copy of the picked shape, picked (move it on with the mouse or the sliders).");
        Small("OTHER SIDE", 466, 8, 120, () => GsCopy(true), gsPanel, "OTHER SIDE: a copy of the picked shape mirrored to the gun's other side (its x and its turn turned over).");
        Small("◀", 590, 8, 36, () => GsPick(-1), gsPanel, "The one before: it is picked (WHITE in the game).");
        Small("▶", 630, 8, 36, () => GsPick(+1), gsPanel, "The next one: it is picked (WHITE in the game).");
        Small("REMOVE", 670, 8, 90, GsRemove, gsPanel, "REMOVE: the picked shape goes.");
        Small("NONE PICKED", 764, 8, 120, () => { gsSel = -1; GsWriteSel(); Refresh2(); }, gsPanel, "NONE PICKED: no shape is picked, so the mouse on the game's picture flies the camera again.");
        gsShow = new SkinCheckBox { Text = Term.Title("SHOW THEM"), Location = new Point(896, 10), Size = new Size(140, 24), ForeColor = Term.Ink, BackColor = Color.Transparent, Font = Term.Bold(10f), Checked = true };
        gsShow.CheckedChanged += (s, e) => { if (!gsSyncing) GsEdit(all => all["show"] = gsShow.Checked); };
        gsPanel.Controls.Add(gsShow);
        Say(gsShow, "SHOW THEM: the gun's collision shapes show in the game (cyan; the picked one white). Off: they still work, unseen.");
        gsInfo = Label("", 8, 40, 1380, 20, Term.Dim, gsPanel);
        gsInfo.Font = Term.F(9.5f);
        Say(gsInfo, "The picked shape, and how the mouse moves it.");
        Label("ON:", 8, 72, 34, 22, Term.Ink, gsPanel).Font = Term.Bold(10f);
        Small("◀", 44, 68, 36, () => GsJoint(-1), gsPanel, "The gun's joint it rides, the one before (it keeps its numbers, now from that joint). A shape on the slide moves with the slide.");
        gsJoint = Label("", 84, 72, 180, 22, Term.Ink, gsPanel);
        gsJoint.Font = Term.F(10f);
        Small("▶", 268, 68, 36, () => GsJoint(+1), gsPanel, "The gun's joint it rides, the next one.");
        Small("OWN COLOUR", 316, 68, 120, GsOwnColour, gsPanel, "OWN COLOUR: Windows' colour picker; the picked shape gets that colour (it shows WHITE while picked).");
        Small("CYAN", 440, 68, 80, () => { if (gsSel >= 0) { GsEdit(all => { var e = GunShapes.At(all, GsGun, gsSel); if (e != null) e.Remove("rgb"); }); Refresh2(); } }, gsPanel, "CYAN: the picked shape back to the gun shapes' own colour.");
        for (int i = 0; i < 7; i++) {
            int row = i, col = i < 2 ? i : i < 5 ? i - 2 : i - 5, line = i < 2 ? 0 : i < 5 ? 1 : 2;
            int x0 = col * GS_COL_W, y0 = 100 + line * GS_ROW_H;
            string unit = GS_DEG[i] ? "°" : " mm";
            Label(GS_SLIDERS[i], x0 + 8, y0 + 9, 70, 22, Term.Ink, gsPanel).Font = Term.Bold(9.5f);
            var s = new FancySlider { Location = new Point(x0 + 80, y0), Size = new Size(280, 44), Minimum = GS_LO[i], Maximum = GS_HI[i], SmallChange = 1, LargeChange = 5, Signed = GS_LO[i] < 0 };
            s.LeftText = GS_LO[i] + unit; s.RightText = GS_HI[i] + unit;
            s.ValueChanged += (o, e) => { if (!gsSyncing) GsSlider(row); };
            gsPanel.Controls.Add(s);
            Say(s, GS_HELP[i] + (GS_DEG[i] ? " The mouse wheel or the arrow keys on it: 1 degree." : " The mouse wheel or the arrow keys on it: 1 mm."));
            gsSliders[i] = s;
            gsValues[i] = Label("", x0 + 366, y0 + 9, 90, 22, Term.Ink, gsPanel);
            gsValues[i].Font = Term.F(10f);
        }
        gsGaps = Label("", 8, 100 + 3 * GS_ROW_H + 4, 1380, 40, Term.Ink, gsPanel);
        gsGaps.Font = Term.F(9.5f);
        Say(gsGaps, "Every finger's gap to the gun's shapes, in mm (minus = inside the shape), and the shape it is nearest.");
    }

    void GsEdit(Action<Dictionary<string, object>> change) {
        if (link.DataDir == null) { Notice("No game folder: start the game first"); return; }
        if (GsGun == "") { Notice("No gun in hand that the game has named yet"); return; }
        var all = GunShapes.Load(link.DataDir);
        change(all);
        all["sel"] = (double)gsSel;
        if (!all.ContainsKey("show")) all["show"] = gsShow.Checked;
        if (!GunShapes.Save(link.DataDir, all)) Notice("gunshapes.json could not be written (held by another program?)");
        gsChangedAt = ticks;
        gsShown = null;
        Changed();
    }
    void GsWriteSel() { GsEdit(all => { }); }
    void GsAdd() {
        int got = -1;
        GsEdit(all => { got = GunShapes.Add(all, GsGun, ""); if (got >= 0) gsSel = got; });
        if (got < 0 && GsGun != "") Notice("This gun has " + GunShapes.PER_GUN + " shapes already (the mod's room)");
        else if (got >= 0) { TargetPicked("gs"); gsShow.Checked = true; }
        Refresh2();
    }
    void GsCopy(bool mirrored) {
        if (gsSel < 0) return;
        int got = -1;
        GsEdit(all => { got = GunShapes.Copy(all, GsGun, gsSel, mirrored); if (got >= 0) gsSel = got; });
        if (got >= 0) TargetPicked("gs");
        Refresh2();
    }
    void GsRemove() {
        if (gsSel < 0) return;
        GsEdit(all => { GunShapes.Remove(all, GsGun, gsSel); gsSel = Math.Min(gsSel, GunShapes.List(all, GsGun).Count - 1); });
        Refresh2();
    }
    void GsPick(int way) {
        if (link.DataDir == null) return;
        int n = GunShapes.List(GunShapes.Load(link.DataDir), GsGun).Count;
        if (n == 0) return;
        gsSel = gsSel < 0 ? (way > 0 ? 0 : n - 1) : ((gsSel + way) % n + n) % n;
        TargetPicked("gs");
        GsWriteSel();
        Refresh2();
    }
    // the joints the game found on this gun, the gun itself ("") first
    List<string> GsJoints() {
        var l = new List<string> { "" };
        foreach (var j in (state.GsJoints ?? "").Split(',')) if (j.Trim() != "") l.Add(j.Trim());
        return l;
    }
    void GsJoint(int way) {
        if (gsSel < 0) return;
        var js = GsJoints();
        GsEdit(all => {
            var z = GunShapes.At(all, GsGun, gsSel);
            if (z == null) return;
            int at = Math.Max(0, js.IndexOf(GunShapes.Str(z, "on")));
            z["on"] = js[((at + way) % js.Count + js.Count) % js.Count];
        });
        Refresh2();
    }
    void GsOwnColour() {
        if (gsSel < 0 || link.DataDir == null) return;
        var c = Colours.Pick(this, new[] { 0.1, 0.85, 0.9 });
        if (c == null) return;
        GsEdit(all => { var e = GunShapes.At(all, GsGun, gsSel); if (e != null) e["rgb"] = new List<object> { c[0], c[1], c[2] }; });
        Refresh2();
    }
    void GsSlider(int row) {
        if (gsSel < 0) return;
        double v = gsSliders[row].Value;
        GsEdit(all => { var e = GunShapes.At(all, GsGun, gsSel); if (e != null) e[GS_KEYS[row]] = GS_DEG[row] ? v : Math.Round(v / 1000.0, 4); });
        gsValues[row].Text = v.ToString("0") + (GS_DEG[row] ? "°" : " mm");
    }

    static readonly string[] GS_FINGER = { "index", "middle", "ring", "little", "thumb" };
    string GsGapLine(string side, double[] mm, int[] with) {
        if (mm == null || with == null) return side + ": not near";
        var parts = new List<string>();
        for (int f = 0; f < 5 && f < mm.Length; f++) if (with.Length > f && with[f] >= 0 && mm[f] < 900) parts.Add(GS_FINGER[f] + " " + mm[f].ToString("0.0", CultureInfo.InvariantCulture) + " (" + (with[f] + 1) + ")");
        return side + ": " + (parts.Count == 0 ? "nothing measured" : string.Join("   ", parts));
    }

    // five times a second, with the Collision tab open (RefreshCollision)
    void RefreshGunShapes(int top) {
        if (gsPanel == null) return;
        if (gsPanel.Top != top) gsPanel.Top = top;
        string gaps = GsGapLine("LEFT HAND", state.GsLmm, state.GsLwith) + "\n" + GsGapLine("RIGHT HAND", state.GsRmm, state.GsRwith) + "      mm to the gun's shapes, minus = inside; (n) = the shape";
        if (gsGaps.Text != gaps) gsGaps.Text = gaps;
        if (link.DataDir == null) { gsInfo.Text = "Start the game: the gun's shapes live in its data folder."; return; }
        string path = Path.Combine(link.DataDir, "gunshapes.json");
        string sig = gsSel + "|" + GsGun + "|" + mouseTarget + "|" + state.GsSelOk + "|" + state.GsJoints + "|" + (File.Exists(path) ? File.GetLastWriteTimeUtc(path).Ticks : 0);
        bool dragging = false;
        foreach (var s in gsSliders) if (s.Capture) dragging = true;
        if (sig == gsShown || dragging || ticks - gsChangedAt < 6) return;
        gsShown = sig;
        gsTitle.Text = "COLLISION SHAPES ON THE GUN" + (state.GunName != null && state.GunName != "" ? ": " + state.GunName.ToUpperInvariant() : "");
        if (GsGun == "") { gsInfo.Text = "Take a gun in hand: each gun has its own shapes."; return; }
        var all = GunShapes.Load(link.DataDir);
        var list = GunShapes.List(all, GsGun);
        if (gsSel >= list.Count) gsSel = list.Count - 1;
        var z = GunShapes.At(all, GsGun, gsSel);
        bool target = TargetNow == "gs";
        gsInfo.Text = list.Count == 0 ? "None yet on this gun: ADD."
                    : z == null ? list.Count + " shapes on this gun; none picked: ◀ ▶ pick one."
                    : (gsSel + 1) + " of " + list.Count + ": " + GunShapes.Describe(z) + ".   WHITE in the game." +
                      (target ? "   Mouse on the game: LEFT button = across and in depth, RIGHT button = up / down / left / right." : "   Pick it again (◀ ▶) to move it with the mouse.") +
                      (state.GsSelOk ? "" : "   (The game has not placed it yet.)");
        gsJoint.Text = z == null ? "" : GunShapes.Str(z, "on") == "" ? "the gun itself" : GunShapes.Str(z, "on");
        gsSyncing = true;
        gsShow.Checked = !all.ContainsKey("show") || Json.Bool(all["show"]);
        for (int i = 0; i < 7; i++) {
            gsSliders[i].Enabled = z != null;
            double v = z == null ? 0 : GunShapes.Num(z, GS_KEYS[i], i == 0 ? GunShapes.NEW_R : 0) * (GS_DEG[i] ? 1 : 1000);
            gsSliders[i].Value = (int)Math.Round(Math.Max(GS_LO[i], Math.Min(GS_HI[i], v)));
            gsValues[i].Text = z == null ? "" : v.ToString("0") + (GS_DEG[i] ? "°" : " mm");
        }
        gsSyncing = false;
    }
}
