// FlyCam.cs -- Enhanced VR Presence: the fly camera. It is the OpenXR Simulator's head, flown through its command file,
// while the mod's fly switch keeps the body where it is (Visceral RE8, native/src/puppet.h; proven 2026-12-05: the camera
// 90 cm away and all round a hand at 20 cm, hands and gun still, body 0.0 cm).
//
// The head lives in the ROOM (metres; yaw: 0 looks down -Z, positive turns left; pitch: positive looks up; measured
// 2026-12-05). The game's things live in the WORLD. The room sits in the world turned about the up axis and moved; both
// are read off one reading of the mod's state file (the camera in the world against the headset in the room).
//
// The head never jumps: every tick it goes toward where it is wanted by at most MAX_STEP_M and MAX_TURN_DEG.
using System;

class FlyCam {
    public const double MAX_STEP_M = 0.03, MAX_TURN_DEG = 3.0;       // per tick (60 a second): 1.8 m/s, 180 deg/s
    // Tefa, 2026-12-06: 0.6 m/s was "way too fast" for work at 20 cm. Plain = close work; Shift = faster (as in every
    // editor); Ctrl = finest. The wheel goes nearer / further by a step.
    public const double SPEED_MPS = 0.10, FAST_MPS = 0.40, FINE_MPS = 0.03, LOOK_DEG_PER_PIXEL = 0.18, PITCH_MAX = 85.0;
    public const double WHEEL_M = 0.02, WHEEL_FINE_M = 0.005;
    public const double ORBIT_STEP_DEG = 2.0;

    public double X, Y = 1.7, Z, Yaw, Pitch;        // where the head is (as last sent)
    double wx, wy = 1.7, wz, wyaw, wpitch;          // where it is wanted
    double[] home;                                  // where it was when flying started
    public bool Flying { get; private set; }
    public double HomeYaw { get { return home != null ? home[3] : Yaw; } }   // the turn when flying began (the body's, for the hands)
    // the room in the world: world = origin + turn(mapYaw) * room
    double mapYaw, ox, oy, oz;
    public bool Mapped { get; private set; }
    // an orbit under way: degrees still to go round the centre (room); orbitUp: degrees still to go over it (RE8-166)
    double orbitLeft, orbitUp, cx, cy, cz;

    public void Start(double[] headNow) {
        if (headNow != null) { X = headNow[0]; Y = headNow[1]; Z = headNow[2]; Yaw = headNow[3]; Pitch = headNow[4]; }
        wx = X; wy = Y; wz = Z; wyaw = Yaw; wpitch = Pitch;
        home = new[] { X, Y, Z, Yaw, Pitch };
        Flying = true; Mapped = false; orbitLeft = 0; orbitUp = 0;
    }
    public void Stop() { Flying = false; }
    public void GoHome() { if (home == null) return; orbitLeft = 0; orbitUp = 0; wx = home[0]; wy = home[1]; wz = home[2]; wyaw = home[3]; wpitch = home[4]; }
    public bool AtHome { get { return home == null || (Dist(X, Y, Z, home[0], home[1], home[2]) < 0.002 && Math.Abs(Wrap(Yaw - home[3])) < 0.2 && Math.Abs(Pitch - home[4]) < 0.2); } }

    static double Dist(double ax, double ay, double az, double bx, double by, double bz) { return Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by) + (az - bz) * (az - bz)); }
    static double Wrap(double deg) { while (deg > 180) deg -= 360; while (deg < -180) deg += 360; return deg; }
    static double Rad(double deg) { return deg * Math.PI / 180.0; }

    // the map, from one reading with the head standing still: the camera's turn in the world against the headset's in the room
    public void Map(double[] camW, double[] hmdRoom) {
        if (camW == null || hmdRoom == null) return;
        double camYaw = YawOf(camW[3], camW[4], camW[5], camW[6]), hmdYaw = YawOf(hmdRoom[3], hmdRoom[4], hmdRoom[5], hmdRoom[6]);
        mapYaw = camYaw - hmdYaw;
        double c = Math.Cos(mapYaw), s = Math.Sin(mapYaw);
        // a turn by mapYaw about the up axis: x' = c x + s z, z' = -s x + c z
        ox = camW[0] - (c * hmdRoom[0] + s * hmdRoom[2]);
        oz = camW[2] - (-s * hmdRoom[0] + c * hmdRoom[2]);
        oy = camW[1] - hmdRoom[1];
        Mapped = true;
    }
    // the turn about the up axis of a quaternion (x y z w), radians
    public static double YawOf(double x, double y, double z, double w) { return Math.Atan2(2.0 * (w * y + x * z), 1.0 - 2.0 * (y * y + x * x)); }

    public double[] ToRoom(double[] world) {
        double c = Math.Cos(mapYaw), s = Math.Sin(mapYaw), x = world[0] - ox, z = world[2] - oz;
        return new[] { c * x - s * z, world[1] - oy, s * x + c * z };
    }

    // ---- flying by hand -------------------------------------------------------------------------------------------------
    public void Look(int dxPixels, int dyPixels) {
        orbitLeft = 0; orbitUp = 0;
        wyaw = Wrap(wyaw - dxPixels * LOOK_DEG_PER_PIXEL);
        wpitch = Math.Max(-PITCH_MAX, Math.Min(PITCH_MAX, wpitch - dyPixels * LOOK_DEG_PER_PIXEL));
    }
    // forward / right / up: -1, 0 or 1 each; dt seconds
    public void Move(int forward, int right, int up, bool fast, bool fine, double dt) {
        if (forward == 0 && right == 0 && up == 0) return;
        orbitLeft = 0;
        double v = (fine ? FINE_MPS : fast ? FAST_MPS : SPEED_MPS) * dt, yaw = Rad(wyaw), pitch = Rad(wpitch);
        // ahead: (-sin yaw cos pitch, sin pitch, -cos yaw cos pitch); to the right: (cos yaw, 0, -sin yaw)
        wx += v * (forward * -Math.Sin(yaw) * Math.Cos(pitch) + right * Math.Cos(yaw));
        wy += v * (forward * Math.Sin(pitch) + up);
        wz += v * (forward * -Math.Cos(yaw) * Math.Cos(pitch) + right * -Math.Sin(yaw));
    }

    // 2026-12-06 (Tefa: "middle mouse button move the picture up down left right flat, then left mb does the forward and back
    // part, mittle does the up and down and rmb does the rotation"). On the game's picture, PAN_M_PER_PIXEL a pixel
    // (Shift 4 times, Ctrl a third):
    //   Ahead: the left button held, the mouse up = ahead, down = back, right / left = right / left, level (the height stays;
    //          Tefa, the same day: "have left mouse also be able to go left and right as well as forward and back")
    //   Slide: the middle button held, the picture slides with the mouse: right / left and up / down
    public const double PAN_M_PER_PIXEL = 0.002;
    static double PanK(bool fast, bool fine) { return PAN_M_PER_PIXEL * (fast ? 4.0 : fine ? 0.3 : 1.0); }
    public void Ahead(int dxPixels, int dyPixels, bool fast, bool fine) {
        orbitLeft = 0;
        double k = PanK(fast, fine), ahead = -dyPixels * k, right = dxPixels * k, yaw = Rad(wyaw);
        wx += ahead * -Math.Sin(yaw) + right * Math.Cos(yaw);
        wz += ahead * -Math.Cos(yaw) + right * -Math.Sin(yaw);
    }
    public void Slide(int dxPixels, int dyPixels, bool fast, bool fine) {
        orbitLeft = 0;
        double k = PanK(fast, fine), yaw = Rad(wyaw), right = dxPixels * k;
        wx += right * Math.Cos(yaw); wz += right * -Math.Sin(yaw);
        wy -= dyPixels * k;
    }

    // the wheel: nearer (positive) or further along where the camera looks
    public void Dolly(double metres) {
        orbitLeft = 0;
        double yaw = Rad(wyaw), pitch = Rad(wpitch);
        wx += metres * -Math.Sin(yaw) * Math.Cos(pitch); wy += metres * Math.Sin(pitch); wz += metres * -Math.Cos(yaw) * Math.Cos(pitch);
    }

    // ---- flying by button ------------------------------------------------------------------------------------------------
    void Aim(double tx, double ty, double tz) {
        double dx = tx - wx, dy = ty - wy, dz = tz - wz, len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        if (len < 1e-4) return;
        wyaw = Math.Atan2(-dx, -dz) * 180.0 / Math.PI;
        wpitch = Math.Asin(Math.Max(-1.0, Math.Min(1.0, dy / len))) * 180.0 / Math.PI;
    }
    // look at a thing of the world from `metres` away, coming from where the camera is now (from the left when it is too near to tell)
    public void LookAt(double[] world, double metres) {
        if (!Mapped || world == null) return;
        var t = ToRoom(world);
        cx = t[0]; cy = t[1]; cz = t[2];
        double dx = wx - cx, dz = wz - cz, len = Math.Sqrt(dx * dx + dz * dz);
        if (len < 0.02) { dx = -1; dz = 0; len = 1; }
        wx = cx + dx / len * metres; wz = cz + dz / len * metres; wy = cy + 0.04;
        orbitLeft = 0;
        Aim(cx, cy, cz);
    }
    // go round the thing last looked at, by degrees (positive = to the left as seen from above), keeping the distance
    public void Orbit(double degrees) { orbitLeft += degrees; }

    // ---- RE8-166, the camera row (2026-12-17; design: visceral-re8-vr modding-notes 2026-12-16-hands-up-play-slow-kick-camera-row-todo.md
    // item 2, Tefa: "10 yes please!"): a thing looked at from one of five sides, named from where YOU stand (the fly
    // camera's home turn, Ethan's view when flying began), never from the gun's own sides; and over / under it
    public const int SIDE_LEFT = 0, SIDE_RIGHT = 1, SIDE_ABOVE = 2, SIDE_FACING = 3, SIDE_BEHIND = 4;
    public const double ABOVE_LEAN = 0.10;     // "above" leans this much of the distance toward you, so "up" in the picture is ahead
    public const double ELEVATION_MAX = 85.0;  // an orbit over the top stops here (no flip at the pole)
    public double[] Wanted { get { return new[] { wx, wy, wz, wyaw, wpitch }; } }   // where the head is going (room, degrees)
    public bool View(double[] world, int side, double metres) {
        if (!Mapped || world == null || world.Length < 3 || metres <= 0) return false;
        var t = ToRoom(world);
        cx = t[0]; cy = t[1]; cz = t[2];
        double hy = Rad(home != null ? home[3] : wyaw);
        double fx = -Math.Sin(hy), fz = -Math.Cos(hy), rx = Math.Cos(hy), rz = -Math.Sin(hy);   // your ahead and your right (level)
        double ox = 0, oy = 0, oz = 0;
        switch (side) {
            case SIDE_LEFT: ox = -rx; oz = -rz; break;
            case SIDE_RIGHT: ox = rx; oz = rz; break;
            case SIDE_ABOVE: oy = 1; ox = -fx * ABOVE_LEAN; oz = -fz * ABOVE_LEAN; break;
            case SIDE_FACING: ox = fx; oz = fz; break;          // beyond it, looking back at you
            case SIDE_BEHIND: ox = -fx; oz = -fz; break;        // between you and it, looking the way you look
            default: return false;
        }
        double len = Math.Sqrt(ox * ox + oy * oy + oz * oz);
        wx = cx + ox / len * metres; wy = cy + oy / len * metres; wz = cz + oz / len * metres;
        orbitLeft = 0; orbitUp = 0;
        Aim(cx, cy, cz);
        return true;
    }
    // over (positive) or under the thing last looked at, by degrees, keeping the distance and the side
    public void OrbitOver(double degrees) { orbitUp += degrees; }
    // one step of it, at once (Tick walks it 2 degrees at a time); false = nothing looked at yet
    public bool ApplyUp(double degrees) {
        double dx = wx - cx, dy = wy - cy, dz = wz - cz, h = Math.Sqrt(dx * dx + dz * dz), r = Math.Sqrt(h * h + dy * dy);
        if (r < 1e-4) return false;
        double e = Math.Atan2(dy, h) * 180.0 / Math.PI, e2 = Math.Max(-ELEVATION_MAX, Math.Min(ELEVATION_MAX, e + degrees));
        double ux = h > 1e-6 ? dx / h : 0, uz = h > 1e-6 ? dz / h : 1, c = Math.Cos(Rad(e2)), s = Math.Sin(Rad(e2));
        wx = cx + ux * r * c; wy = cy + r * s; wz = cz + uz * r * c;
        Aim(cx, cy, cz);
        return true;
    }

    // one tick: true when the head moved (the file was written)
    public bool Tick() {
        if (!Flying) return false;
        if (Math.Abs(orbitUp) > 0.01) {   // RE8-166: over / under, along the arc as the orbit round
            double step = Math.Max(-ORBIT_STEP_DEG, Math.Min(ORBIT_STEP_DEG, orbitUp));
            orbitUp -= step;
            if (!ApplyUp(step)) orbitUp = 0;
            X = wx; Y = wy; Z = wz; Yaw = wyaw; Pitch = wpitch;
            Link.Head(X, Y, Z, Yaw, Pitch);
            return true;
        }
        if (Math.Abs(orbitLeft) > 0.01) {
            double step = Math.Max(-ORBIT_STEP_DEG, Math.Min(ORBIT_STEP_DEG, orbitLeft)), a = Rad(step);
            orbitLeft -= step;
            double dx = wx - cx, dz = wz - cz, c = Math.Cos(a), s = Math.Sin(a);
            wx = cx + c * dx + s * dz; wz = cz - s * dx + c * dz;
            Aim(cx, cy, cz);
            X = wx; Y = wy; Z = wz; Yaw = wyaw; Pitch = wpitch;       // along the arc itself, never a short cut through the middle
            Link.Head(X, Y, Z, Yaw, Pitch);
            return true;
        }
        double d = Dist(X, Y, Z, wx, wy, wz), dyaw = Wrap(wyaw - Yaw), dpitch = wpitch - Pitch;
        if (d < 1e-5 && Math.Abs(dyaw) < 1e-3 && Math.Abs(dpitch) < 1e-3) return false;
        double k = d > MAX_STEP_M ? MAX_STEP_M / d : 1.0;
        X += (wx - X) * k; Y += (wy - Y) * k; Z += (wz - Z) * k;
        Yaw = Wrap(Yaw + Math.Max(-MAX_TURN_DEG, Math.Min(MAX_TURN_DEG, dyaw)));
        Pitch += Math.Max(-MAX_TURN_DEG, Math.Min(MAX_TURN_DEG, dpitch));
        Link.Head(X, Y, Z, Yaw, Pitch);
        return true;
    }
}
