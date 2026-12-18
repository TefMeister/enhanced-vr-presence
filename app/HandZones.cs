// HandZones.cs -- Enhanced VR Presence, RE8-179 (2026-12-18, Tefa: "can i spawn more of these balls, as many as i need or
// is there a limit"; "i can basically make a finger out of these balls and only have a little skin showing to see the
// edge"): ZONE SPHERES ADDED ON THE HANDS, on the Collision tab under the game's own collision settings.
//
//   handzones.json   WRITTEN HERE, read by the mod (Visceral RE8 native/src/fingerwall.cpp) within a twentieth of a second:
//                    { "show": true, "sel": <the picked one>, "zones": [ { "arm": "L" | "R", "shape": 0..16 (the bone it
//                    rides, SHAPES' order), "x", "y", "z" (metres from that bone's first joint, in the joint's own axes),
//                    "len" (metres along the bone, 0 = a ball), "r" (metres), "rgb": [r, g, b] (optional, its own colour) } ] }
// Each one is a shape of its hand: the OTHER hand's fingers bump into it as into the 17 built-in shapes (an arm's own
// fingers never do, so they may overlap inside one hand freely). Up to 128 a hand (the mod's room). The picked one shows
// WHITE in the game. RE8-182: with one picked and this tab open, the mouse on the game's picture moves it (MouseTarget.cs).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

static class HandZones {
    public const int PER_HAND = 128;
    // the mod's 17 shapes an arm, in its order (fingerwall.cpp SHAPE_WORD)
    public static readonly string[] SHAPES = { "index knuckle", "index middle", "index tip", "middle knuckle", "middle middle", "middle tip",
        "ring knuckle", "ring middle", "ring tip", "little knuckle", "little middle", "little tip", "thumb base", "thumb middle", "thumb tip", "palm", "forearm" };
    public const double NEW_R = 0.009, NEW_LEN = 0.025;    // a new one: about a finger bone

    public static Dictionary<string, object> Load(string dataDir) {
        try {
            string p = Path.Combine(dataDir, "handzones.json");
            if (File.Exists(p)) { var o = Json.Obj(Json.Parse(File.ReadAllText(p))); if (o != null) return o; }
        } catch (IOException) { } catch (FormatException) { } catch (UnauthorizedAccessException) { }
        return new Dictionary<string, object>();
    }
    public static bool Save(string dataDir, Dictionary<string, object> all) {
        string p = Path.Combine(dataDir, "handzones.json"), tmp = p + ".evp-new";
        for (int i = 0; i < 20; i++) {
            try {
                File.WriteAllText(tmp, Json.Write(all));
                if (File.Exists(p)) File.Replace(tmp, p, null); else File.Move(tmp, p);
                return true;
            } catch (IOException) { System.Threading.Thread.Sleep(5); } catch (UnauthorizedAccessException) { System.Threading.Thread.Sleep(5); }
        }
        return false;
    }
    public static List<object> List(Dictionary<string, object> all) {
        object v;
        if (all.TryGetValue("zones", out v) && v is List<object>) return (List<object>)v;
        var l = new List<object>();
        all["zones"] = l;
        return l;
    }
    public static Dictionary<string, object> At(Dictionary<string, object> all, int i) {
        var l = List(all);
        return i >= 0 && i < l.Count ? Json.Obj(l[i]) : null;
    }
    public static int CountOn(Dictionary<string, object> all, string arm) {
        int n = 0;
        foreach (var o in List(all)) { var z = Json.Obj(o); object a; if (z != null && z.TryGetValue("arm", out a) && Json.Str(a) == arm) n++; }
        return n;
    }
    public static double Num(Dictionary<string, object> z, string key, double fallback) { object v; return z != null && z.TryGetValue(key, out v) ? Json.Num(v, fallback) : fallback; }
    // a new zone sphere on the hand "L" or "R", on the bone `shape`; its index, or -1 when that hand is full
    public static int Add(Dictionary<string, object> all, string arm, int shape) {
        if (CountOn(all, arm) >= PER_HAND) return -1;
        var z = new Dictionary<string, object> { { "arm", arm }, { "shape", (double)shape }, { "x", 0.0 }, { "y", 0.0 }, { "z", 0.0 }, { "len", NEW_LEN }, { "r", NEW_R } };
        var l = List(all);
        l.Add(z);
        all["sel"] = (double)(l.Count - 1);
        return l.Count - 1;
    }
    public static void Remove(Dictionary<string, object> all, int i) {
        var l = List(all);
        if (i < 0 || i >= l.Count) return;
        l.RemoveAt(i);
        all["sel"] = (double)Math.Min(i, l.Count - 1);
    }
    // moved by metres in the bone's own axes
    public static void MoveBy(Dictionary<string, object> all, int i, double x, double y, double z) {
        var e = At(all, i);
        if (e == null) return;
        e["x"] = Math.Round(Num(e, "x", 0) + x, 5); e["y"] = Math.Round(Num(e, "y", 0) + y, 5); e["z"] = Math.Round(Num(e, "z", 0) + z, 5);
    }
    public static string Describe(Dictionary<string, object> z) {
        if (z == null) return "";
        object a; string arm = z.TryGetValue("arm", out a) && Json.Str(a) == "R" ? "right hand" : "left hand";
        int s = (int)Num(z, "shape", 0);
        return arm + ", on the " + SHAPES[Math.Max(0, Math.Min(SHAPES.Length - 1, s))] + ", size " + (Num(z, "r", NEW_R) * 1000).ToString("0") + " mm, length " +
               (Num(z, "len", 0) * 1000).ToString("0") + " mm" + (z.ContainsKey("rgb") ? ", its own colour" : "");
    }
}

partial class MainWindow {
    // ---- the panel on the Collision tab ----
    const int HZ_COL_W = 466, HZ_ROW_H = 46, HZ_QUIET_TICKS = 60;
    static readonly string[] HZ_SLIDERS = { "size", "length", "bone x", "bone y", "bone z" };
    static readonly string[] HZ_KEYS = { "r", "len", "x", "y", "z" };
    static readonly int[] HZ_LO = { 2, 0, -100, -100, -100 }, HZ_HI = { 60, 150, 100, 100, 100 };
    static readonly string[] HZ_HELP = {
        "SIZE: the zone sphere's thickness (its radius), in mm.",
        "LENGTH: how far it stretches along its bone, in mm (0 = a round ball).",
        "BONE X: its place along the bone's own x axis, in mm from the bone's first joint (the mouse on the game's picture is easier: see the line above).",
        "BONE Y: its place along the bone's own y axis, in mm.", "BONE Z: its place along the bone's own z axis, in mm." };
    SkinPanel hzPanel;
    SkinLabel hzInfo, hzBone;
    SkinCheckBox hzShow;
    readonly FancySlider[] hzSliders = new FancySlider[5];
    readonly SkinLabel[] hzValues = new SkinLabel[5];
    readonly SkinButton[] hzGroupButtons = new SkinButton[Colours.COUNT];
    int hzSel = -1, hzChangedAt = -1000;
    bool hzSyncing;
    string hzShown;

    void BuildHandZonesPanel(SkinPanel page) {
        hzPanel = new SkinPanel { Location = new Point(10, 80), Size = new Size(2 * WALL_COL_W, 236), Tint = Term.BoxTint };
        page.Controls.Add(hzPanel);
        Label("ZONE SPHERES ON THE HANDS", 8, 12, 272, 22, Term.Ink, hzPanel).Font = Term.Bold(9f);   // (RE8-190: Michroma is wider)
        Small("ADD ON LEFT HAND", 262, 8, 150, () => HzAdd("L"), hzPanel, "ADD ON LEFT HAND: a new zone sphere on the left hand, on the bone named under it (the index finger's middle bone to start), picked at once. Up to " + HandZones.PER_HAND + " a hand.\nThe right hand's fingers bump into it as into the hand's own shapes; the left hand's own fingers never do, so they may overlap inside the hand.");
        Small("ADD ON RIGHT HAND", 416, 8, 160, () => HzAdd("R"), hzPanel, "ADD ON RIGHT HAND: a new zone sphere on the right hand (the left hand's fingers bump into it).");
        Small("◀", 584, 8, 36, () => HzPick(-1), hzPanel, "The one before: it is picked (WHITE in the game).");
        Small("▶", 624, 8, 36, () => HzPick(+1), hzPanel, "The next one: it is picked (WHITE in the game).");
        Small("REMOVE", 664, 8, 90, HzRemove, hzPanel, "REMOVE: the picked zone sphere goes.");
        Small("NONE PICKED", 758, 8, 120, () => { hzSel = -1; HzWriteSel(); Refresh2(); }, hzPanel, "NONE PICKED: no zone sphere is picked, so the mouse on the game's picture flies the camera again.");
        hzShow = new SkinCheckBox { Text = Term.Title("SHOW THEM"), Location = new Point(890, 10), Size = new Size(140, 24), ForeColor = Term.Ink, BackColor = Color.Transparent, Font = Term.Bold(10f), Checked = true };
        hzShow.CheckedChanged += (s, e) => { if (!hzSyncing) HzEdit(all => all["show"] = hzShow.Checked); };
        hzPanel.Controls.Add(hzShow);
        Say(hzShow, "SHOW THEM: the added zone spheres show in the game (drawn over the hands). Off: they still work, unseen. SHOW THE SHAPES above shows them too.");
        hzInfo = Label("", 8, 40, 1380, 20, Term.Dim, hzPanel);
        hzInfo.Font = Term.F(9.5f);
        Say(hzInfo, "The picked zone sphere, and how the mouse moves it.");
        Label("ON:", 8, 72, 34, 22, Term.Ink, hzPanel).Font = Term.Bold(10f);
        Small("◀", 44, 68, 36, () => HzShape(-1), hzPanel, "The bone it rides, the one before (it keeps its numbers, now from that bone).");
        hzBone = Label("", 84, 72, 160, 22, Term.Ink, hzPanel);
        hzBone.Font = Term.F(10f);
        Small("▶", 248, 68, 36, () => HzShape(+1), hzPanel, "The bone it rides, the next one.");
        Small("OWN COLOUR", 296, 68, 120, HzOwnColour, hzPanel, "OWN COLOUR: Windows' colour picker; the picked zone sphere gets that colour (it shows WHITE while picked).");
        Small("GROUP COLOUR", 420, 68, 130, HzNoOwnColour, hzPanel, "GROUP COLOUR: the picked zone sphere goes back to the finger shapes' colour (the group buttons at the bottom set that).");
        for (int i = 0; i < 5; i++) {
            int row = i, x0 = (i < 2 ? i : i - 2) * HZ_COL_W, y0 = i < 2 ? 100 : 100 + HZ_ROW_H;
            Label(HZ_SLIDERS[i], x0 + 8, y0 + 9, 70, 22, Term.Ink, hzPanel).Font = Term.Bold(9.5f);
            var s = new FancySlider { Location = new Point(x0 + 80, y0), Size = new Size(280, 44), Minimum = HZ_LO[i], Maximum = HZ_HI[i], SmallChange = 1, LargeChange = 5, Signed = HZ_LO[i] < 0 };
            s.LeftText = HZ_LO[i] + " mm"; s.RightText = HZ_HI[i] + " mm";
            s.ValueChanged += (o, e) => { if (!hzSyncing) HzSlider(row); };
            hzPanel.Controls.Add(s);
            Say(s, HZ_HELP[i] + " The mouse wheel or the arrow keys on it: 1 mm.");
            hzSliders[i] = s;
            hzValues[i] = Label("", x0 + 366, y0 + 9, 90, 22, Term.Ink, hzPanel);
            hzValues[i].Font = Term.F(10f);
        }
        // RE8-181: every group's colour, one button each (the zones tab's COLOUR sets its row's group too)
        Label("GROUP COLOURS:", 8, 200, 130, 22, Term.Ink, hzPanel).Font = Term.Bold(9.5f);
        for (int g = 0; g < Colours.COUNT; g++) {
            int group = g;
            hzGroupButtons[g] = Small(Colours.NAMES[g], 140 + g * 156, 196, 152, () => GroupColour(group), hzPanel,
                "The " + Colours.NAMES[g].ToUpperInvariant() + " group's colour: Windows' colour picker. Every zone sphere of the group takes it in the game within half a second (colours.txt).");
            hzGroupButtons[g].Font = Term.F(8.5f);
        }
    }

    void GroupColour(int group) {
        if (link.DataDir == null) { Notice("No game folder: start the game first"); return; }
        if (Colours.PickGroup(this, link.DataDir, group)) { Notice("Colour of the " + Colours.NAMES[group] + " zone spheres changed"); Changed(); }
        hzShown = null;
        Refresh2();
    }

    void HzEdit(Action<Dictionary<string, object>> change) {
        if (link.DataDir == null) { Notice("No game folder: start the game first"); return; }
        var all = HandZones.Load(link.DataDir);
        change(all);
        all["sel"] = (double)hzSel;
        if (!all.ContainsKey("show")) all["show"] = hzShow.Checked;
        if (!HandZones.Save(link.DataDir, all)) Notice("handzones.json could not be written (held by another program?)");
        hzChangedAt = ticks;
        hzShown = null;
        Changed();
    }
    void HzWriteSel() { HzEdit(all => { }); }
    void HzAdd(string arm) {
        int got = -1;
        HzEdit(all => { got = HandZones.Add(all, arm, 1); if (got >= 0) hzSel = got; });
        if (got < 0) Notice("That hand has " + HandZones.PER_HAND + " zone spheres already (the mod's room)");
        else { TargetPicked("hz"); hzShow.Checked = true; }
        Refresh2();
    }
    void HzRemove() {
        if (hzSel < 0) return;
        HzEdit(all => { HandZones.Remove(all, hzSel); object s; hzSel = all.TryGetValue("sel", out s) ? (int)Json.Num(s, -1) : -1; });
        Refresh2();
    }
    void HzPick(int way) {
        if (link.DataDir == null) return;
        int n = HandZones.List(HandZones.Load(link.DataDir)).Count;
        if (n == 0) return;
        hzSel = hzSel < 0 ? (way > 0 ? 0 : n - 1) : ((hzSel + way) % n + n) % n;
        TargetPicked("hz");
        HzWriteSel();
        Refresh2();
    }
    void HzShape(int way) {
        if (hzSel < 0) return;
        HzEdit(all => { var z = HandZones.At(all, hzSel); if (z != null) { int s = (int)HandZones.Num(z, "shape", 0); z["shape"] = (double)(((s + way) % HandZones.SHAPES.Length + HandZones.SHAPES.Length) % HandZones.SHAPES.Length); } });
        Refresh2();
    }
    void HzOwnColour() {
        if (hzSel < 0 || link.DataDir == null) return;
        var z = HandZones.At(HandZones.Load(link.DataDir), hzSel);
        if (z == null) return;
        object v; var l = z.TryGetValue("rgb", out v) ? Json.Arr(v) : null;
        double[] now = l != null && l.Count >= 3 ? new[] { Json.Num(l[0], 1), Json.Num(l[1], 1), Json.Num(l[2], 1) } : Colours.Load(link.DataDir)[Colours.FINGER];
        var c = Colours.Pick(this, now);
        if (c == null) return;
        HzEdit(all => { var e = HandZones.At(all, hzSel); if (e != null) e["rgb"] = new List<object> { c[0], c[1], c[2] }; });
        Refresh2();
    }
    void HzNoOwnColour() { if (hzSel >= 0) { HzEdit(all => { var e = HandZones.At(all, hzSel); if (e != null) e.Remove("rgb"); }); Refresh2(); } }
    void HzSlider(int row) {
        if (hzSel < 0) return;
        double mm = hzSliders[row].Value;
        HzEdit(all => { var e = HandZones.At(all, hzSel); if (e != null) e[HZ_KEYS[row]] = Math.Round(mm / 1000.0, 4); });
        hzValues[row].Text = mm.ToString("0") + " mm";
    }

    // five times a second, with the Collision tab open (RefreshCollision)
    void RefreshHandZones(int top) {
        if (hzPanel == null) return;
        if (hzPanel.Top != top) hzPanel.Top = top;
        if (link.DataDir == null) { hzInfo.Text = "Start the game: the zone spheres live in its data folder."; return; }
        string path = Path.Combine(link.DataDir, "handzones.json");
        string sig = hzSel + "|" + mouseTarget + "|" + state.HzSelOk + "|" + (File.Exists(path) ? File.GetLastWriteTimeUtc(path).Ticks : 0);
        bool dragging = false;
        foreach (var s in hzSliders) if (s.Capture) dragging = true;
        if (sig == hzShown || dragging || ticks - hzChangedAt < 6) return;
        hzShown = sig;
        var all = HandZones.Load(link.DataDir);
        var list = HandZones.List(all);
        if (hzSel >= list.Count) hzSel = list.Count - 1;
        var z = HandZones.At(all, hzSel);
        bool target = TargetNow == "hz";
        hzInfo.Text = list.Count == 0 ? "None yet: ADD ON LEFT HAND or ADD ON RIGHT HAND."
                    : z == null ? list.Count + " zone spheres (left hand " + HandZones.CountOn(all, "L") + ", right hand " + HandZones.CountOn(all, "R") + "); none picked: ◀ ▶ pick one."
                    : (hzSel + 1) + " of " + list.Count + ": " + HandZones.Describe(z) + ".   WHITE in the game." +
                      (target ? "   Mouse on the game: LEFT button = across and in depth, RIGHT button = up / down / left / right." : "   Pick it again (◀ ▶) to move it with the mouse.") +
                      (state.HzSelOk ? "" : "   (The game has not placed it yet.)");
        hzBone.Text = z == null ? "" : HandZones.SHAPES[Math.Max(0, Math.Min(16, (int)HandZones.Num(z, "shape", 0)))];
        hzSyncing = true;
        hzShow.Checked = !all.ContainsKey("show") || Json.Bool(all["show"]);
        for (int i = 0; i < 5; i++) {
            hzSliders[i].Enabled = z != null;
            double mm = z == null ? 0 : HandZones.Num(z, HZ_KEYS[i], i == 0 ? HandZones.NEW_R : 0) * 1000;
            hzSliders[i].Value = (int)Math.Round(Math.Max(HZ_LO[i], Math.Min(HZ_HI[i], mm)));
            hzValues[i].Text = z == null ? "" : mm.ToString("0") + " mm";
        }
        hzSyncing = false;
        var cols = Colours.Load(link.DataDir);
        for (int g = 0; g < Colours.COUNT; g++) { var c = Colours.ToColor(cols[g]); if (hzGroupButtons[g].ForeColor != c) hzGroupButtons[g].ForeColor = c; }
    }
}
