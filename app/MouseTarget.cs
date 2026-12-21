// MouseTarget.cs -- Enhanced VR Presence, RE8-182 (2026-12-18): ONE MOUSE LAYOUT FOR THE WHOLE APP, FLYING ALWAYS ON.
// Tefa: "so i can still fly around with wasd, zx up and down and middle mouse button held is turning the camera, mouse wheel
// is zoom camera - then LMB moves the zone around horizontally and depth as well, as i can move the hand right now, right
// mouse button moves the zone up down left right without changing depth. that sort of button mapping could really do for
// the whole app, so i always have free flying around AND the functionality of the highlighted button."
//
// On the game's picture (Input.cs hooks), always:
//   MIDDLE button held + move = turn the camera (Alt held: turn the hand, in LEFT / RIGHT HAND);  the wheel = zoom (nearer /
//   further);  W A S D, Z / X (this window in front) = fly.
// LEFT and RIGHT buttons work on THE HIGHLIGHTED THING, the lit button's:
//   LEFT HAND / RIGHT HAND lit        the robot's hand
//   a zone open on the Grip zones tab  that zone (zones.json, this gun's own numbers)
//   a zone sphere picked on Collision  that zone sphere (handzones.json)
//   nothing (FLY AROUND lit)           the camera itself
//   LEFT button held + move = across (left / right) and in depth (ahead / back), level, as seen from the camera;
//   RIGHT button held + move = up / down and left / right, never in depth.  Shift 4 times faster, Ctrl a third.
// A zone or zone sphere counts only while its tab is open; FLY AROUND puts the mouse on the camera alone; a zone whose
// sphere is hidden (SPHERE HIDDEN, 2026-12-21) is never dragged: the buttons work the camera.
using System;
using System.Windows.Forms;

partial class MainWindow {
    const double TARGET_M_PER_PIXEL = 0.0005;     // half a millimetre a pixel: 10 cm across a 200-pixel drag
    const int TARGET_FLUSH_TICKS = 3;             // a drag is written 20 times a second, not on every mouse move
    string mouseTarget = "";                      // "zone" or "hz": what was last picked on its tab ("" = the camera)
    readonly double[] pendZone = new double[3], pendHz = new double[3], pendGs = new double[3];   // metres in the thing's own axes, not yet written
    int targetFlushAt;

    // what the LEFT and RIGHT buttons work on now: "hand", "zone", "hz" or "" (the camera)
    string TargetNow { get {
        if (handMode > 0) return "hand";
        // 2026-12-21 (Tefa: with the sphere hidden, "holding either right mouse or left mouse button and moving the mouse, changes
        // these 3 sliders"): a hidden sphere is never dragged; the buttons fly the camera instead
        if (mouseTarget == "zone" && tabNow == TAB_ZONES && zonePicked != "" && !zoneSphereHidden) return "zone";
        if (mouseTarget == "hz" && tabNow == TAB_COLLISION && hzSel >= 0) return "hz";
        if (mouseTarget == "gs" && tabNow == TAB_COLLISION && gsSel >= 0) return "gs";   // 2026-12-19 (RE8-198): a gun shape
        return "";
    } }

    // a zone or zone sphere picked: the camera flies, so the mouse on the game's picture is this app's (not in the headset
    // face, not in GAME MENUS)
    void TargetPicked(string what) {
        mouseTarget = what;
        if (!vrFace && !gameMenus && !(cam.Flying && !leaving)) SetFly(true);
    }

    // ---- the routing (MainWindow's input.Look / Pan / Slide / Wheel) ----
    void MouseLook(int dx, int dy) {
        if (handMode > 0 && Down(Keys.Menu)) { HandTurn(dx, dy); return; }
        if (cam.Flying && !leaving) cam.Look(dx, dy);
    }
    void MouseLeft(int dx, int dy) {
        if (!MoveTarget(dx, dy, false) && cam.Flying && !leaving) cam.Ahead(dx, dy, Down(Keys.ShiftKey), Down(Keys.ControlKey));
    }
    void MouseRight(int dx, int dy) {
        if (!MoveTarget(dx, dy, true) && cam.Flying && !leaving) cam.Slide(dx, dy, Down(Keys.ShiftKey), Down(Keys.ControlKey));
    }
    void MouseWheelZoom(int notches) { if (cam.Flying && !leaving) Zoom(notches); }

    // the camera's level right and ahead in the WORLD, from the game's own camera (the state file's cam_w turn)
    bool CameraLevel(out double[] right, out double[] ahead) {
        right = ahead = null;
        var c = state.CamW;
        if (c == null || c.Length < 7) return false;
        double yaw = FlyCam.YawOf(c[3], c[4], c[5], c[6]);
        right = new[] { Math.Cos(yaw), 0, -Math.Sin(yaw) };
        ahead = new[] { -Math.Sin(yaw), 0, -Math.Cos(yaw) };
        return true;
    }
    // a drag in pixels to metres in the world: vertical = the RIGHT button (up / down, left / right), else the LEFT (across, depth)
    public static double[] DragToWorld(int dx, int dy, bool vertical, double[] right, double[] ahead, double k) {
        double r = dx * k, f = -dy * k;    // the mouse up = ahead / up
        return vertical ? new[] { right[0] * r, f, right[2] * r } : new[] { right[0] * r + ahead[0] * f, 0, right[2] * r + ahead[2] * f };
    }
    // a world vector into an object's own axes (its turn x y z w): the inverse turn
    public static double[] ToLocal(double[] q, double[] v) {
        double x = -q[0], y = -q[1], z = -q[2], w = q[3];
        double n = Math.Sqrt(x * x + y * y + z * z + w * w); if (n < 1e-9) return v;
        x /= n; y /= n; z /= n; w /= n;
        // v' = v + 2 w (u x v) + 2 u x (u x v), u = (x, y, z)
        double cx = y * v[2] - z * v[1], cy = z * v[0] - x * v[2], cz = x * v[1] - y * v[0];
        double ccx = y * cz - z * cy, ccy = z * cx - x * cz, ccz = x * cy - y * cx;
        return new[] { v[0] + 2 * (w * cx + ccx), v[1] + 2 * (w * cy + ccy), v[2] + 2 * (w * cz + ccz) };
    }

    bool MoveTarget(int dx, int dy, bool vertical) {
        string t = TargetNow;
        if (t == "") return false;
        if (t == "hand") {                   // as the hand moved before (RE8-137): LEFT across and in depth, RIGHT up / down
            if (vertical) HandMove(dx, -dy, 0); else HandMove(dx, 0, dy);
            return true;
        }
        double[] right, ahead;
        if (!CameraLevel(out right, out ahead)) return true;   // no camera yet: the drag does nothing rather than fly
        double k = TARGET_M_PER_PIXEL * (Down(Keys.ShiftKey) ? 4.0 : Down(Keys.ControlKey) ? 0.3 : 1.0);
        var w = DragToWorld(dx, dy, vertical, right, ahead, k);
        if (t == "zone") {
            var g = state.GunW;
            if (g == null || g.Length < 7) return true;
            var l = ToLocal(new[] { g[3], g[4], g[5], g[6] }, w);
            for (int i = 0; i < 3; i++) pendZone[i] += l[i];
        } else if (t == "gs") {
            var q = state.GsSelQ;
            if (q == null || !state.GsSelOk) return true;
            var l = ToLocal(q, w);
            for (int i = 0; i < 3; i++) pendGs[i] += l[i];
        } else {
            var q = state.HzSelQ;
            if (q == null || !state.HzSelOk) return true;
            var l = ToLocal(q, w);
            for (int i = 0; i < 3; i++) pendHz[i] += l[i];
        }
        return true;
    }

    // from the tick: what the drag has gathered, written
    void TargetTick() {
        if (ticks < targetFlushAt) return;
        targetFlushAt = ticks + TARGET_FLUSH_TICKS;
        if (Math.Abs(pendZone[0]) + Math.Abs(pendZone[1]) + Math.Abs(pendZone[2]) > 1e-5 && zonePicked != "" && link.DataDir != null) {
            // the gun's own axes: +x is LEFT (Zones.cs), so the window's "right" is -x; up is +y, forward +z
            double[] mm = { -pendZone[0] * 1000, pendZone[1] * 1000, pendZone[2] * 1000 };
            var all = Zones.Load(link.DataDir);
            for (int a = 0; a < 3; a++) if (Math.Abs(mm[a]) >= 0.05) { ZoneRemember(all, a); Zones.Step(all, ZoneGroup, zonePicked, a, mm[a], ZoneLiveR); }
            Zones.Save(link.DataDir, all);
            zoneShown = null;
            Changed();
        }
        Array.Clear(pendZone, 0, 3);
        if (Math.Abs(pendHz[0]) + Math.Abs(pendHz[1]) + Math.Abs(pendHz[2]) > 1e-5 && hzSel >= 0 && link.DataDir != null) {
            double x = pendHz[0], y = pendHz[1], z = pendHz[2];
            HzEdit(all => HandZones.MoveBy(all, hzSel, x, y, z));
        }
        Array.Clear(pendHz, 0, 3);
        if (Math.Abs(pendGs[0]) + Math.Abs(pendGs[1]) + Math.Abs(pendGs[2]) > 1e-5 && gsSel >= 0 && link.DataDir != null) {
            double x = pendGs[0], y = pendGs[1], z = pendGs[2];
            GsEdit(all => GunShapes.MoveBy(all, GsGun, gsSel, x, y, z));
        }
        Array.Clear(pendGs, 0, 3);
    }
}
