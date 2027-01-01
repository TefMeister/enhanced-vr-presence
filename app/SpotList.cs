// SpotList.cs -- Enhanced VR Presence, RE8-150 (2026-12-17): A POSE FOR EVERY SPOT, the list's rules (no window here, so the
// self-test checks them). Design: visceral-re8-vr modding-notes/2026-12-16b-hand-tuning-grown-design.md section 5; the mod
// side (b240, handpose.cpp left_chain, puppet.cpp show_spot) in 2026-12-16c.
//
// Tefa, 2026-12-17: "11 yes" (a click on a spot shows its fingers on the hand wherever it is), "i need everything to be a zone
// that saves the pose, so hand in no activation zone is also a tunable zone", "12 no, just one pose per just a free hand is
// enough".
//
// The spots are the ones the mod can name (handpose.cpp, b240): for the LEFT hand with a gun out, docked on each grip zone's
// part and "ready at" it, the magazine's spots (in the hand, a spare, the spare docked, the old one in the palm), "ready at
// pouch" and "free"; the RIGHT hand on the grip (the gun's own pose file) and "trigger pulled"; with no gun out, each hand's
// "empty hand". The pose file of a spot is "<gun> @ <spot>" (the right hand's grip: "<gun>"; no gun: "no gun @ empty hand").
using System;
using System.Collections.Generic;
using System.Linq;

static class SpotList {
    public const string GRIP = "grip";               // the right hand on the grip: shown with show_spot "grip", posed in the gun's own file
    public const string EMPTY = "empty hand", FREE = "free", POUCH = "ready at pouch", NO_GUN = "no gun";
    public const string MAG_IN_HAND = "magazine in hand", SPARE = "spare in hand", SPARE_DOCKED = "spare in hand, docked on the magazine",
                        OLD_IN_PALM = "old magazine in palm, the new one going in";
    // a Grip zones row -> the part's name in the mod's spots (handpose.cpp area_name); "well" is no place the hand holds
    static readonly string[][] ZONE_PART = {
        new[] { "part", "slide" }, new[] { "slide-left", "slide from the left" }, new[] { "mag", "magazine" }, new[] { "mag-hc", "magazine" },
        new[] { "grip", "front grip" } };
    public static string PartOf(string zone) { foreach (var z in ZONE_PART) if (z[0] == zone) return z[1]; return null; }

    // the spots of one hand (0 left, 1 right) for the gun in hand (gunOut) with these grip zones, in the order a reload meets them
    public static List<string> For(int hand, bool gunOut, IEnumerable<string> zones) {
        var list = new List<string>();
        if (!gunOut) { list.Add(EMPTY); return list; }
        if (hand == 1) { list.Add(GRIP); list.Add("trigger pulled"); return list; }
        var parts = new List<string>();
        foreach (string z in zones ?? Enumerable.Empty<string>()) { string p = PartOf(z); if (p != null && !parts.Contains(p)) parts.Add(p); }
        foreach (string p in new[] { "slide", "slide from the left", "magazine", "front grip" }) {
            if (!parts.Contains(p)) continue;
            list.Add("ready at " + p);
            list.Add(p);
            if (p == "magazine") { list.Add(MAG_IN_HAND); list.Add(SPARE); list.Add(SPARE_DOCKED); list.Add(OLD_IN_PALM); }
        }
        list.Add(POUCH);
        list.Add(FREE);
        return list;
    }

    // 2027-01-01: a game on the shared half lists its OWN spots. rows: each { the row's spot word, whose hand ("l" / "r"; "" =
    // the left), "1" when the hand can be walked onto it (HAND APPROACH) }, in the game's order. The left hand: "free" (in no
    // zone is a zone of its own), then per row "ready at <spot>" and the spot; the gun hand: the grip, the trigger pulled, then
    // its own rows (a bolt the right hand works). Two rows on one spot word (the magazine and the big one) are one spot.
    public static List<string> ForShared(int hand, bool gunOut, IEnumerable<string[]> rows) {
        var list = new List<string>();
        if (!gunOut) { list.Add(EMPTY); return list; }
        if (hand == 1) { list.Add(GRIP); list.Add("trigger pulled"); } else list.Add(FREE);
        foreach (var r in rows ?? Enumerable.Empty<string[]>()) {
            if (r == null || r.Length < 3 || string.IsNullOrEmpty(r[0]) || (r[1] == "r") != (hand == 1)) continue;
            if (r[2] == "1" && !list.Contains("ready at " + r[0])) list.Add("ready at " + r[0]);
            if (!list.Contains(r[0])) list.Add(r[0]);
        }
        return list;
    }

    // the pose file a spot is tuned in (the mod's first try, handpose.cpp run_hand): "" = none
    public static string PoseName(string gunName, bool gunOut, int hand, string spot) {
        if (string.IsNullOrEmpty(spot)) return "";
        if (!gunOut) return spot == EMPTY ? NO_GUN + " @ " + EMPTY : "";
        if (string.IsNullOrEmpty(gunName)) return "";
        if (hand == 1 && spot == GRIP) return gunName;
        return gunName + " @ " + spot;
    }

    // the spot's name in Hand Poser's numbering (spot_numbers.json): the grip has no number ("" there, as Hand Poser named it)
    public static string NumberName(int hand, string spot) { return hand == 1 && spot == GRIP ? "" : spot; }

    // the words on the list (the file names stay the long ones)
    static readonly Dictionary<string, string> SHORT = new Dictionary<string, string> {
        { GRIP, "on the grip" }, { SPARE_DOCKED, "spare, docked on the mag" }, { OLD_IN_PALM, "old mag in palm, new going in" },
        { "ready at slide from the left", "ready at slide (left)" }, { "slide from the left", "slide (from the left)" },
        { FREE, "free (in no zone)" } };
    public static string Short(string spot) { string s; return SHORT.TryGetValue(spot, out s) ? s : spot; }
}
