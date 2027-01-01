// Approach.cs -- Enhanced VR Presence, RE8-153 (2026-12-17): HAND APPROACH, the hand coming into a grip zone. Design:
// visceral-re8-vr modding-notes/2026-12-16b-hand-tuning-grown-design.md section 2; the mod side (b240, approach.cpp and
// puppet.cpp) in 2026-12-16c.
//
// Tefa, 2026-12-14: "i need to be tune frame by frame how the hand pose changes based on distance from the middle of the grip
// zone to the very edge, and be able to use all the tilt, rotate and jaw sliders for that too". 2026-12-17: "8 yes" (frame 0
// at the zone's edge, the last frame in the middle).
//
// With a Grip zones row open, HAND APPROACH (beside HAND ON) holds the app's hand on the line from the zone's edge to its
// middle and the big slider walks it in: "AT THE EDGE" ... "IN THE MIDDLE". The move is tracks.json "near-<row>" (60 steps,
// the format of every move); the hand band's six sliders move the hand at the frame on the slider (the drawn hand's shift from
// where the controller has it); the key at frame 0 is LOCKED at zero (Link refuses it), so a hand crossing the edge never
// jumps. The fingers: the Hand poses tab writes "<gun> @ ready at <part> @ N" on a key at frame N (frame 0: the spot's own
// file), the names handpose.cpp blends. evp.json: "zone": "<row>", "move": "near-<row>", "step": n, "near_dir": [x, y, z],
// the side the hand comes from in the gun's own axes: where the hand was when the button was pressed (the state file's drawn
// left hand against the zone's middle), or the gun's left when it was already inside.
using System;
using System.Linq;

static class ApproachMath {
    public const string PREFIX = "near-";
    public static readonly string[] ROWS = { "part", "slide-left", "mag", "mag-hc", "grip" };   // the rows the mod has an approach for
    public static readonly double[] GUN_LEFT = { 1, 0, 0 };                                  // the gun's own +x (the app's "right" is -x)
    public static bool IsApproach(string move) { return move != null && move.StartsWith(PREFIX, StringComparison.Ordinal); }

    // q (x y z w) turning v
    static double[] Rotate(double qx, double qy, double qz, double qw, double[] v) {
        double tx = 2 * (qy * v[2] - qz * v[1]), ty = 2 * (qz * v[0] - qx * v[2]), tz = 2 * (qx * v[1] - qy * v[0]);
        return new[] { v[0] + qw * tx + (qy * tz - qz * ty), v[1] + qw * ty + (qz * tx - qx * tz), v[2] + qw * tz + (qx * ty - qy * tx) };
    }
    // the side the hand comes from, in the gun's own axes (unit length, 3 decimals): from the zone's middle toward the hand;
    // the gun's left when the hand is inside the zone already; null when a number is missing (the mod then uses the gun's left)
    public static double[] Dir(double[] handW, double[] centreW, double radius, double[] gunW) {
        if (handW == null || centreW == null || gunW == null || handW.Length < 3 || centreW.Length < 3 || gunW.Length < 7) return null;
        if (handW.Take(3).Concat(centreW.Take(3)).Concat(gunW.Take(7)).Any(x => double.IsNaN(x) || double.IsInfinity(x))) return null;
        var d = new[] { handW[0] - centreW[0], handW[1] - centreW[1], handW[2] - centreW[2] };
        double len = Math.Sqrt(d[0] * d[0] + d[1] * d[1] + d[2] * d[2]);
        if (len <= radius || len < 1e-6) return (double[])GUN_LEFT.Clone();
        double n = Math.Sqrt(gunW[3] * gunW[3] + gunW[4] * gunW[4] + gunW[5] * gunW[5] + gunW[6] * gunW[6]);
        if (n < 1e-9) return null;
        var local = Rotate(-gunW[3] / n, -gunW[4] / n, -gunW[5] / n, gunW[6] / n, d);   // into the gun's axes: the turn undone
        return new[] { Math.Round(local[0] / len, 3), Math.Round(local[1] / len, 3), Math.Round(local[2] / len, 3) };
    }
}

partial class MainWindow {
    SkinButton zoneApproach;
    bool ApproachOn { get { return ApproachMath.IsApproach(link.Move); } }
    bool ApproachRow(string row) { return link.Kind == GameKind.Shared || Array.IndexOf(ApproachMath.ROWS, row) >= 0; }   // a shared-half game: any of its rows

    // HAND APPROACH on the open row
    void ZoneApproach() {
        if (zonePicked == "" || vrFace) return;
        if (!ApproachRow(zonePicked)) { Notice("HAND APPROACH: this row has no approach (a magazine goes in here, no hand holds it)"); return; }
        ApproachStart(zonePicked);
    }
    void ApproachStart(string row) {
        if (state.Gun <= 0 || !ApproachRow(row)) return;
        RobotBack();
        if (link.Move == MAG_MOVE) { link.Command("letgo"); link.Move = ""; letGoAt = -1; }   // the magazine back in first
        var z = state.Zones.Find(q => q.Id == row);
        var dir = z == null ? null : ApproachMath.Dir(state.LHandW, z.W, z.R, state.GunW);
        EndPartMove();
        link.TrackGun = state.Gun.ToString(); link.TrackMove = ApproachMath.PREFIX + row;
        if (!link.EnsureMove(link.TrackGun, link.TrackMove)) { link.UseMagTrack(); ReadKeys(); Notice("the approach could not be written into tracks.json"); return; }
        link.NearDir = dir;
        link.Puppet = true; link.Lg = false; link.Zone = row; link.Move = link.TrackMove; link.Step = 0;
        ReadKeys();
        link.Say();
        Refresh2();
    }
    // five times a second (PartMoveWatch): another gun, or the zone is gone: the hand is freed
    bool ApproachWatch() {
        if (!ApproachOn) return false;
        if (state.Gun.ToString() != link.TrackGun || !state.Zones.Exists(q => q.Id == link.Zone)) ZoneHandFree();
        return true;
    }
    // the fingers' spot of an approach (handpose.cpp / approach.cpp spot_of_row)
    static string ReadyAtRow(string row) {
        string part = SpotList.PartOf(row);
        string own;
        // 2027-01-01: the game's own spot word (the row's NAME in the window may be another: "slide, right" on the spot "slide")
        if (Link.Current == GameKind.Shared && Zones.GameSpots.TryGetValue(row, out own) && own != "") return "ready at " + own;
        // 2027-01-01 (step E): The Darkness says each row's spot word too (zones[].spot: "pump", "bolt", "magazine well" ...)
        // from the build that takes an approach; an older build says none and stays on the list below
        if (Link.Current == GameKind.Darkness && Zones.GameSpots.TryGetValue(row, out own) && own != "") return "ready at " + own;
        if (Link.Current == GameKind.Shared && Zones.GameLabels.TryGetValue(row, out own) && own != "") return "ready at " + own;
        return part == null ? "" : "ready at " + part;
    }
}
