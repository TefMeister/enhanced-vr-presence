// Zones.cs -- Enhanced VR Presence, step 2c (2026-12-06): the Grip zones tab's files, the SAME ones the Grip Zones app
// (grip-zones-vr app\ZoneFile.cs, ZonesUi.cs) and the mod use (plan 2026-12-06b, D1: one source of truth; the five poser apps
// stay as they are). The rules below are the Grip Zones app's, lifted, not new:
//
//   zones.json       per gun number ("3046") over "default": each zone's offset from its anchor in the gun's own axes
//                    (x, y, z metres; the gun's +x points LEFT, so "right" is -x, measured 2026-11-08) and its size r.
//                    The mod takes x, y and z together once any is set, so all three are written. Read again by the mod
//                    within a third of a second.
//   zones_open.json  { "key": "<row>", "t": <unix seconds> }: the row open, whose sphere the mod draws. Written on every
//                    pick and once a second while one is open; "" when none.
// Row names: "part" (the slide / pump / bolt; in the file its key is "slide"), "slide-left", "mag", "mag-hc", "grip", "well".
using System;
using System.Collections.Generic;
using System.IO;

static class Zones {
    // the row's name to the key zones.json uses for it
    // (The Darkness's port reads it as "part", vr_zones_link.cpp)
    public static string FileKey(string row) { return row == "part" && Link.Current != GameKind.Darkness && Link.Current != GameKind.Shared ? "slide" : row; }   // a shared-half game: the row's own name

    // 2026-12-26 (EVP-T-130): the gun in hand (MainWindow keeps it), so a row is named for what the part IS on that gun: every
    // gun's "part" row read "slide, right", also on a rifle's bolt, the GM 79's barrel and a revolver's drum
    public static int GunNow;
    static readonly HashSet<int> VILLAGE_BOLT = new HashSet<int> { 3042, 3087 }, VILLAGE_HANDLE = new HashSet<int> { 3049, 3125, 3129, 3048, 3086 },
                                 VILLAGE_PUMP = new HashSet<int> { 3021, 3085, 3036, 3084, 3147 }, VILLAGE_DRUM = new HashSet<int> { 3008, 3116 };
    const int VILLAGE_GM79 = 3023, VILLAGE_WOLFSBANE = 3008;
    // 2027-01-01: a game that announced itself names its own rows (the state file's "label" per zone; MainWindow keeps them here)
    public static readonly Dictionary<string, string> GameLabels = new Dictionary<string, string>();
    // and the hand's SPOT word on each of its rows (the pose files are named by it: "<gun> @ <spot>"), MainWindow.SharedSpot
    public static readonly Dictionary<string, string> GameSpots = new Dictionary<string, string>();
    public static string Label(string row) {
        string own;
        if (Link.Current == GameKind.Shared && GameLabels.TryGetValue(row, out own) && own != "") return own;
        if (Link.Current == GameKind.Village) {
            if (row == "part") {
                if (VILLAGE_BOLT.Contains(GunNow)) return "bolt";
                if (VILLAGE_HANDLE.Contains(GunNow)) return "charging handle";
                if (GunNow == VILLAGE_GM79) return "barrel";
                if (VILLAGE_DRUM.Contains(GunNow)) return "the drum";
            }
            if (row == "grip" && VILLAGE_PUMP.Contains(GunNow)) return "pump";
            if (row == "well" && GunNow == VILLAGE_GM79) return "the chamber";
            if (row == "well" && GunNow == VILLAGE_WOLFSBANE) return "the loading cover";
        }
        switch (row) {
            case "mag": return "magazine";
            case "mag-hc": return "big magazine";
            case "well": return "the well";
            case "part": return Link.Current == GameKind.Darkness ? "slide" : "slide, right";
            case "slide-left": return "slide, left";
            case "grip": return "front grip";
            case "handle": return "grip handle";
            case "drum": return "the drum";
            case "insert": return "insert point";
            default: return row;
        }
    }
    // the mod's own sizes when zones.json names none (leftgrip.cpp; the well: reload.cpp), centimetres
    public static double BuiltInCm(string row) { return row == "mag" || row == "mag-hc" ? 12 : row == "well" ? 16 : row == "grip" ? 10 : row == "slide-left" ? 10 : 14; }

    public static Dictionary<string, object> Load(string dataDir) {
        try {
            string p = Path.Combine(dataDir, "zones.json");
            if (File.Exists(p)) { var o = Json.Obj(Json.Parse(File.ReadAllText(p))); if (o != null) return o; }
        } catch (IOException) { } catch (FormatException) { } catch (UnauthorizedAccessException) { }
        return new Dictionary<string, object>();
    }

    public static bool Save(string dataDir, Dictionary<string, object> all) {
        string p = Path.Combine(dataDir, "zones.json"), tmp = p + ".evp-new";
        for (int i = 0; i < 20; i++) {
            try {
                File.WriteAllText(tmp, Json.Write(all));
                if (File.Exists(p)) File.Replace(tmp, p, null); else File.Move(tmp, p);
                return true;
            } catch (IOException) { System.Threading.Thread.Sleep(5); } catch (UnauthorizedAccessException) { System.Threading.Thread.Sleep(5); }
        }
        return false;
    }

    static Dictionary<string, object> Child(Dictionary<string, object> o, string key, bool make) {
        object v;
        if (o.TryGetValue(key, out v) && v is Dictionary<string, object>) return (Dictionary<string, object>)v;
        if (!make) return null;
        var c = new Dictionary<string, object>();
        o[key] = c;
        return c;
    }

    // a number as the mod resolves it: the gun's own over "default"; NaN = neither (the mod's built-in applies)
    public static double Effective(Dictionary<string, object> all, string group, string key, string axis) {
        foreach (var at in Layers(group, key)) {
            var gr = Child(all, at[0], false);
            var z = gr == null ? null : Child(gr, at[1], false);
            object v;
            if (z != null && z.TryGetValue(axis, out v) && v is double) return (double)v;
        }
        return double.NaN;
    }
    // 2026-12-26 (EVP-T-130, the reader's S2 and S3): where the MOD looks for a zone's number, nearest first (Visceral RE8
    // leftgrip.cpp zone_of / layers), so the tuners show what the game uses and a first step never jumps the zone:
    //   - the guns that open to load (GM 79, Wolfsbane, Handcannon) do NOT take "default" (it is tuned for a slide and a magazine)
    //   - the big magazine starts from the magazine's numbers, its own over them
    static readonly HashSet<string> VILLAGE_NO_DEFAULT = new HashSet<string> { "3023", "3008", "3116" };
    public static List<string[]> Layers(string group, string key) {
        var groups = new List<string> { group };
        if (group != "default" && !(Link.Current == GameKind.Village && VILLAGE_NO_DEFAULT.Contains(group))) groups.Add("default");
        var keys = new List<string> { key };
        if (key == "mag-hc" && Link.Current == GameKind.Village) keys.Add("mag");
        var outList = new List<string[]>();
        foreach (var k in keys) foreach (var g in groups) outList.Add(new[] { g, k });
        return outList;
    }

    // the zone's place as the window shows it: millimetres right, up, forward (right = -x)
    public static double[] PlaceMm(Dictionary<string, object> all, string group, string row) {
        string k = FileKey(row);
        Func<string, double> mm = a => { double v = Effective(all, group, k, a); return double.IsNaN(v) ? 0 : v * 1000; };
        return new[] { -mm("x"), mm("y"), mm("z") };
    }
    public static double SizeMm(Dictionary<string, object> all, string group, string row, double liveR) {
        double r = Effective(all, group, FileKey(row), "r");
        return !double.IsNaN(r) ? r * 1000 : liveR > 0 ? liveR * 1000 : BuiltInCm(row) * 10;
    }

    // 2026-12-18 (RE8-180, Tefa: "can the same stretched spheres logic apply to grip zones and other activation zones?"): a
    // zone's LENGTH ("len", metres; 0 = a ball) along one of the gun's own axes ("axis": "z" along the barrel, the default,
    // "y" up-down, "x" left-right). The mod (leftgrip.cpp) then takes hold anywhere within the size of that line.
    public const double LEN_MAX_MM = 300;
    public static double LenMm(Dictionary<string, object> all, string group, string row) {
        double v = Effective(all, group, FileKey(row), "len");
        return double.IsNaN(v) ? 0 : v * 1000;
    }
    public static string Axis(Dictionary<string, object> all, string group, string row) {
        foreach (var at in Layers(group, FileKey(row))) {
            var gr = Child(all, at[0], false);
            var z = gr == null ? null : Child(gr, at[1], false);
            object v;
            if (z != null && z.TryGetValue("axis", out v) && v is string && ((string)v == "x" || (string)v == "y" || (string)v == "z")) return (string)v;
        }
        return "z";
    }
    public static void SetAxis(Dictionary<string, object> all, string group, string row, string axis) { Child(Child(all, group, true), FileKey(row), true)["axis"] = axis; }
    public static string AxisWords(string axis) { return axis == "y" ? "UP / DOWN" : axis == "x" ? "LEFT / RIGHT" : "ALONG THE BARREL"; }

    // 2027-01-01 (a game on the shared half): the HELD HAND'S TURN on this row, degrees, as the window shows it: tip forward (about
    // the gun's left, "tx"), swing right (about its up, the file's "ty" the other way round, as "right" is -x) and roll right
    // (about the barrel, "tz"). The game part adds it to the turn it has built in. Written all three together, as the place is.
    public const int TURN_FIRST = 5, TURN_MAX_DEG = 180;
    public static double[] TurnDeg(Dictionary<string, object> all, string group, string row) {
        string k = FileKey(row);
        Func<string, double> d = a => { double v = Effective(all, group, k, a); return double.IsNaN(v) ? 0 : v; };
        return new[] { d("tx"), -d("ty"), d("tz") };
    }

    // a step on one of the window's directions (0 right, 1 up, 2 forward, 3 size, 4 length), in millimetres, written for this group;
    // 5 6 7: the held hand's turn, in degrees
    public static void Step(Dictionary<string, object> all, string group, string row, int which, double mm, double liveR) {
        string k = FileKey(row);
        var e = Child(Child(all, group, true), k, true);
        if (which >= TURN_FIRST) {
            var t = TurnDeg(all, group, row);
            t[which - TURN_FIRST] = Math.Max(-TURN_MAX_DEG, Math.Min(TURN_MAX_DEG, t[which - TURN_FIRST] + mm));
            e["tx"] = Math.Round(t[0], 1); e["ty"] = Math.Round(-t[1], 1); e["tz"] = Math.Round(t[2], 1);
            return;
        }
        if (which == 4) {
            e["len"] = Math.Round(Math.Max(0, Math.Min(LEN_MAX_MM, LenMm(all, group, row) + mm)) / 1000.0, 4);
            return;
        }
        if (which == 3) {
            double r = SizeMm(all, group, row, liveR) + mm;
            e["r"] = Math.Round(Math.Max(10, Math.Min(400, r)) / 1000.0, 4);
            return;
        }
        var p = PlaceMm(all, group, row);
        p[which] += mm;
        e["x"] = Math.Round(-p[0] / 1000.0, 4); e["y"] = Math.Round(p[1] / 1000.0, 4); e["z"] = Math.Round(p[2] / 1000.0, 4);
    }

    // 2026-12-06 (Tefa: "reset should be for every row, not the whole thing"): ONE row back to the all-guns number: the place's
    // three numbers stay this gun's own (the mod takes them together) with that one set to "default"'s; the size simply goes
    public static void ForgetOne(Dictionary<string, object> all, string group, string row, int which) {
        string k = FileKey(row);
        var g = Child(all, group, false);
        var e = g == null ? null : Child(g, k, false);
        if (e == null) return;
        if (which == 3) { e.Remove("r"); return; }
        if (which == 4) { e.Remove("len"); return; }
        if (which >= TURN_FIRST) {
            var t = TurnDeg(all, group, row);
            t[which - TURN_FIRST] = Layers(group, k).Exists(at => at[0] == "default") && group != "default" ? TurnDeg(all, "default", row)[which - TURN_FIRST] : 0;
            e["tx"] = Math.Round(t[0], 1); e["ty"] = Math.Round(-t[1], 1); e["tz"] = Math.Round(t[2], 1);
            return;
        }
        var p = PlaceMm(all, group, row);
        p[which] = Layers(group, k).Exists(at => at[0] == "default") ? PlaceMm(all, "default", row)[which] : 0;   // a gun that takes no "default": the mod's own
        e["x"] = Math.Round(-p[0] / 1000.0, 4); e["y"] = Math.Round(p[1] / 1000.0, 4); e["z"] = Math.Round(p[2] / 1000.0, 4);
    }
    // a zone's own entry for a group, as text (null = none): what UNDO / REDO put back
    public static string EntryText(Dictionary<string, object> all, string group, string row) {
        var g = Child(all, group, false);
        var e = g == null ? null : Child(g, FileKey(row), false);
        return e == null ? null : Json.Write(e);
    }
    public static void SetEntryText(Dictionary<string, object> all, string group, string row, string text) {
        if (text == null) { var g = Child(all, group, false); if (g != null) g.Remove(FileKey(row)); return; }
        Child(all, group, true)[FileKey(row)] = Json.Obj(Json.Parse(text));
    }

    // RESET: this group's numbers for the zone go; "default" (or the built-in) applies again
    public static void Forget(Dictionary<string, object> all, string group, string row) {
        var g = Child(all, group, false);
        if (g != null) g.Remove(FileKey(row));
    }

    public static void WriteOpen(string dataDir, string row) {
        try {
            long t = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
            string path = Path.Combine(dataDir, "zones_open.json"), tmp = path + ".evp-new";
            File.WriteAllText(tmp, "{ \"key\": \"" + (row ?? "").Replace("\"", "") + "\", \"t\": " + t + " }");
            if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
