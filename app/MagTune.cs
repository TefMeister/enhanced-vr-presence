// MagTune.cs -- Enhanced VR Presence, RE8-151 MAGAZINE IN HAND and RE8-152 SPARE (2026-12-17, the hand band's step C, app
// side). Design: visceral-re8-vr modding-notes/2026-12-16b-hand-tuning-grown-design.md section 4; the mod side (magtune.cpp,
// b240) is in 2026-12-16c.
//
// Tefa, 2026-12-14: "could tune the mag in my left hand"; "sliders for the spare mag2 when mag1 was still in the gun".
// Tefa, 2026-12-17: tuned PER GUN, and NO "copy to every gun" button ("i just do the guns separately and if i need to copy a
// similar thing, i'll screenshot the other guns sliders").
//
// magtune.json, in the mod's data folder beside tracks.json (written WHOLE through a side file and a swap, as tracks.json):
//   { "3046": { "hold": {"pos": [x, y, z], "rot": [tilt, turn, roll]}, "spare": {"pos": [...], "rot": [...]} }, "default": {...} }
// "pos" metres, "rot" degrees, IN THE MAGAZINE'S OWN AXES. The mod (magtune.cpp shift()) takes a gun's own "hold" / "spare",
// else "default"'s, else no shift; a "pos" past 0.30 m on any line is ignored there. This app only ever writes a gun's OWN
// entry; "default" is read (a gun with none starts from it, so nothing jumps) and never written.
using System;
using System.Collections.Generic;
using System.IO;

partial class Link {
    public const string MAG_HOLD = "hold", MAG_SPARE = "spare", MAG_DEFAULT = "default";
    string MagTunePath { get { return DataDir == null ? null : Path.Combine(DataDir, "magtune.json"); } }

    Dictionary<string, object> ReadMagTune() {
        string path = MagTunePath;
        try { if (path != null && File.Exists(path)) return Json.Obj(Json.Parse(File.ReadAllText(path))); } catch (IOException) { } catch (FormatException) { } catch (UnauthorizedAccessException) { }
        return null;
    }
    static Dictionary<string, object> Part(Dictionary<string, object> all, string gun, string what) {
        object g, p;
        var entry = all != null && all.TryGetValue(gun, out g) ? Json.Obj(g) : null;
        return entry != null && entry.TryGetValue(what, out p) ? Json.Obj(p) : null;
    }
    // the six numbers of one part ("pos" m, "rot" deg); a line that is missing or bad counts as 0 (the mod's own rule)
    static double[] SixOf(Dictionary<string, object> part) {
        var r = new double[6];
        if (part == null) return r;
        object v;
        var p = part.TryGetValue("pos", out v) ? Three(v) : null;
        var q = part.TryGetValue("rot", out v) ? Three(v) : null;
        if (p != null) { r[0] = p[0]; r[1] = p[1]; r[2] = p[2]; }
        if (q != null) { r[3] = q[0]; r[4] = q[1]; r[5] = q[2]; }
        return r;
    }

    // what is IN USE for this gun's "hold" or "spare", as the file has it now: its own, else "default"'s, else zeros.
    // from: "own", "default" or "none" (no file / nothing for it). Null only when there is no data folder.
    public double[] MagTuneValues(string gun, string what, out string from) {
        from = "none";
        if (MagTunePath == null) return null;
        var all = ReadMagTune();
        var own = Part(all, gun, what);
        if (own != null) { from = "own"; return SixOf(own); }
        var dflt = Part(all, MAG_DEFAULT, what);
        if (dflt != null) { from = "default"; return SixOf(dflt); }
        return new double[6];
    }

    // ONE number of the gun's own "hold" / "spare" set (which 0-2 the place in metres, 3-5 the turn in degrees). A gun with
    // no entry of its own gets one first, at what is in use for it now (so only the number asked for changes). Every other
    // gun, "default" and anything else in the file is kept as it is. Returns the six numbers as the FILE has them afterwards
    // (read back), or null when it could not be written.
    public double[] SetMagTune(string gun, string what, int which, double value) {
        string path = MagTunePath;
        if (path == null || !Directory.Exists(DataDir) || which < 0 || which > 5 || string.IsNullOrEmpty(gun) || gun == MAG_DEFAULT) return null;
        if (what != MAG_HOLD && what != MAG_SPARE) return null;
        string from;
        var now = MagTuneValues(gun, what, out from);
        if (now == null) return null;
        var all = ReadMagTune();
        if (all == null) {
            if (File.Exists(path)) return null;   // there but unreadable (being written, or broken): never written over
            all = new Dictionary<string, object>();
        }
        object g;
        var entry = all.TryGetValue(gun, out g) ? Json.Obj(g) : null;
        if (entry == null) { entry = new Dictionary<string, object>(); all[gun] = entry; }
        if (which < 3) now[which] = Math.Max(-MAG_MAX_M, Math.Min(MAG_MAX_M, value));
        else now[which] = Math.Max(-180, Math.Min(180, value));
        entry[what] = new Dictionary<string, object> {
            { "pos", new List<object> { Math.Round(now[0], 4), Math.Round(now[1], 4), Math.Round(now[2], 4) } },
            { "rot", new List<object> { Math.Round(now[3], 2), Math.Round(now[4], 2), Math.Round(now[5], 2) } },
        };
        if (!Swap(path, Json.Write(all))) return null;
        string after;
        var back = MagTuneValues(gun, what, out after);
        return after == "own" ? back : null;
    }
    // the mod ignores a place past this on any line (magtune.cpp MAX_M); the band's 150 mm stays well inside it
    public const double MAG_MAX_M = 0.30;
}
