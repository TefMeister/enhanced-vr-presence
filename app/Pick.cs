// Pick.cs -- Enhanced VR Presence, step 2d (2026-12-06): a LEFT CLICK ON THE GAME'S PICTURE PICKS A PART (plan 2026-12-06b,
// D4). Tefa, 2026-12-06: "left mouse button to select parts that light up on the app".
//
// Worked out in the app, never in the game: the click becomes a line from the camera, and the thing whose ball that line
// passes nearest the middle of (measured in that ball's own size, as the mod picks a zone for a hand) is picked.
//
// THE WINDOW'S RULE, measured 2026-12-06 on the OpenXR Simulator (visceral-re8-vr tools/sim/pickmark.py; the marks sat on
// the gun, both wrists and the slide from three camera spots, by eye): Village's own window shows the WHOLE LEFT EYE,
// stretched to the window (its width and its height each scaled to the window's; the eye is 1280 x 1400, the window
// 1920 x 1421 on Tefa's screen). The eye's lens angles and size come from the simulator's projection_log.json (the last
// frame's left_fov and left_rect); the eye stands EYE_X from the game camera along the camera's own x (half of a 63 mm IPD,
// to the left). The camera looks down its -Z, x right, y up (the RE Engine's way).
//
// Things that can be picked: the gun's zones (b209 lists them with their sizes), the gun, both hands, the magazine.
using System;
using System.Collections.Generic;
using System.IO;

class PickThing { public string Kind, Id; public double[] W; public double R; }

static class Pick {
    public const double EYE_X = -0.0315;                      // the left eye from the game camera, metres along the camera's x
    // the simulator's left eye when its log cannot be read (its values on 2026-12-06)
    static double aL = -0.942478, aR = 0.698132, aU = 0.767596, aD = -0.94719;
    static DateTime fovRead = DateTime.MinValue;
    public const double GUN_R = 0.07, HAND_R = 0.06, MAG_R = 0.045;   // the balls of the things the mod gives no size for

    static void ReadFov() {
        if ((DateTime.UtcNow - fovRead).TotalSeconds < 5) return;
        fovRead = DateTime.UtcNow;
        try {
            var d = Json.Obj(Json.Parse(File.ReadAllText(Path.Combine(Link.SimDir, "projection_log.json"))));
            object e; var list = d != null && d.TryGetValue("entries", out e) ? Json.Arr(e) : null;
            var last = list != null && list.Count > 0 ? Json.Obj(list[list.Count - 1]) : null;
            object f; var fov = last != null && last.TryGetValue("left_fov", out f) ? Json.Obj(f) : null;
            if (fov == null) return;
            aL = Json.Num(fov["aL"], aL); aR = Json.Num(fov["aR"], aR); aU = Json.Num(fov["aU"], aU); aD = Json.Num(fov["aD"], aD);
        } catch (Exception) { }
    }

    static double[] Rot(double[] q, double[] v) {        // q = x y z w
        double x = q[0], y = q[1], z = q[2], w = q[3];
        double tx = 2 * (y * v[2] - z * v[1]), ty = 2 * (z * v[0] - x * v[2]), tz = 2 * (x * v[1] - y * v[0]);
        return new[] { v[0] + w * tx + (y * tz - z * ty), v[1] + w * ty + (z * tx - x * tz), v[2] + w * tz + (x * ty - y * tx) };
    }

    // the line from the eye through a point of the window (fx, fy: 0..1 from its top-left), in the world: origin and direction
    public static bool Ray(double[] camW, double fx, double fy, out double[] origin, out double[] dir) {
        origin = dir = null;
        if (camW == null) return false;
        ReadFov();
        double l = Math.Tan(aL), r = Math.Tan(aR), u = Math.Tan(aU), d = Math.Tan(aD);
        double tx = l + fx * (r - l), ty = u - fy * (u - d);
        double n = Math.Sqrt(tx * tx + ty * ty + 1);
        var q = new[] { camW[3], camW[4], camW[5], camW[6] };
        var o = Rot(q, new[] { EYE_X, 0, 0 });
        origin = new[] { camW[0] + o[0], camW[1] + o[1], camW[2] + o[2] };
        dir = Rot(q, new[] { tx / n, ty / n, -1 / n });
        return true;
    }

    // where a point of the world lands in the window (0..1 from its top-left); null = behind the eye
    public static double[] ToWindow(double[] camW, double[] p) {
        ReadFov();
        var q = new[] { -camW[3], -camW[4], -camW[5], camW[6] };
        var v = Rot(q, new[] { p[0] - camW[0], p[1] - camW[1], p[2] - camW[2] });
        v[0] -= EYE_X;
        if (v[2] >= -1e-4) return null;
        double tx = v[0] / -v[2], ty = v[1] / -v[2];
        double l = Math.Tan(aL), r = Math.Tan(aR), u = Math.Tan(aU), d = Math.Tan(aD);
        return new[] { (tx - l) / (r - l), (u - ty) / (u - d) };
    }

    public static List<PickThing> Things(GameState s) {
        var r = new List<PickThing>();
        foreach (var z in s.Zones) if (z.Fitted) r.Add(new PickThing { Kind = "zone", Id = z.Id, W = z.W, R = z.R });
        if (s.GunW != null) r.Add(new PickThing { Kind = "gun", Id = "gun", W = s.GunW, R = GUN_R });
        if (s.MagW != null) r.Add(new PickThing { Kind = "mag", Id = "mag", W = s.MagW, R = MAG_R });
        if (s.LHandW != null) r.Add(new PickThing { Kind = "hand", Id = "left", W = s.LHandW, R = HAND_R });
        if (s.RHandW != null) r.Add(new PickThing { Kind = "hand", Id = "right", W = s.RHandW, R = HAND_R });
        return r;
    }

    // the thing the line passes nearest the middle of, in its own size; null = it passes through none
    public static PickThing Best(List<PickThing> things, double[] o, double[] d) {
        PickThing best = null; double bestN = 1.0;
        foreach (var t in things) {
            double px = t.W[0] - o[0], py = t.W[1] - o[1], pz = t.W[2] - o[2];
            double along = px * d[0] + py * d[1] + pz * d[2];
            if (along <= 0) continue;
            double cx = px - along * d[0], cy = py - along * d[1], cz = pz - along * d[2];
            double n = Math.Sqrt(cx * cx + cy * cy + cz * cz) / t.R;
            if (n <= bestN) { bestN = n; best = t; }
        }
        return best;
    }
}
