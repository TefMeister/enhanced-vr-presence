// Ammo.cs -- Enhanced VR Presence, RE8-143 (2026-12-13). Tefa: "a button on the top row that puts ammo in ethan's hand,
// whenever i need it, so i can test activation zones with a spare mag or shells in hand - that means that hand must
// automatically travel to ammo pouch, LG HELD must go ON and hand must travel back to default position in front of me."
//
// The robot's left hand (puppet.py's command file) glides to the pouch, LG goes down there (the mod takes a magazine or a shell
// on LG pressed inside the pouch: reload.cpp track_pouch / can_grab), and it glides back to a spot in front, LG kept held.
// The pouch's place is the mod's own: reload.txt's last four numbers (cm: right of the head, up from the head, forward, size),
// the same numbers the Holsters tab tunes, so the trip follows the tuned pouch.
using System;
using System.IO;

partial class MainWindow {
    static readonly double[] AMMO_FRONT = { -0.15, 1.25, -0.30 };   // the left hand in front of you, clear of the gun's zones
    const double AMMO_HEAD_Y = 1.70;                                 // puppet.py's head height its places are written against
    const int AMMO_GLIDE_TICKS = 36, AMMO_GRAB_TICKS = 24;          // 0.6 s each way, 0.4 s at the pouch
    int ammoStep = -1, ammoAt;
    double[] ammoFrom, ammoPouch;

    void AmmoTrip() {
        if (ammoStep >= 0) return;
        RobotBack();
        if (!RobotStick.There || link.DataDir == null) { Notice("AMMO: the robot's hands are not running (start with the Village EVP test icon)"); return; }
        string file = Path.Combine(link.DataDir, "reload.txt");
        double[] p = null;
        try {
            var parts = File.ReadAllText(file).Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 6) p = new[] { double.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture), double.Parse(parts[3], System.Globalization.CultureInfo.InvariantCulture), double.Parse(parts[4], System.Globalization.CultureInfo.InvariantCulture) };
        } catch (Exception) { }
        if (p == null) { Notice("AMMO: the pouch's place could not be read (reload.txt)"); return; }
        if (link.Zone != "" || link.Puppet) { if (link.Move != "") LetGo(); link.Zone = ""; link.Puppet = false; link.Lg = false; link.Say(); }   // a held hand is never at the pouch
        if (handMode == 1) handMode = 0;
        padHeld[0] = false; RobotStick.Button("lg", 0);
        ammoFrom = RobotStick.HandNow("left");
        ammoPouch = new[] { p[0] * 0.01, AMMO_HEAD_Y + p[1] * 0.01, -p[2] * 0.01, ammoFrom[3], ammoFrom[4] };
        ammoStep = 0; ammoAt = ticks;
        Refresh2();
    }
    static double[] AmmoBlend(double[] a, double[] b, double t) {
        t = t * t * (3 - 2 * t);
        var v = new double[5];
        for (int i = 0; i < 5; i++) v[i] = a[i] + (b[i] - a[i]) * t;
        return v;
    }
    void AmmoTick() {
        if (ammoStep < 0) return;
        int n = ticks - ammoAt;
        if (ammoStep == 0) {
            RobotStick.SetHand("left", AmmoBlend(ammoFrom, ammoPouch, Math.Min(1.0, n / (double)AMMO_GLIDE_TICKS)));
            if (n >= AMMO_GLIDE_TICKS) { ammoStep = 1; ammoAt = ticks; padHeld[0] = true; RobotStick.Button("lg", 1); RobotPadRefresh(); }
        } else if (ammoStep == 1) {
            if (n >= AMMO_GRAB_TICKS) { ammoStep = 2; ammoAt = ticks; }
        } else {
            var front = new[] { AMMO_FRONT[0], AMMO_FRONT[1], AMMO_FRONT[2], ammoPouch[3], ammoPouch[4] };
            RobotStick.SetHand("left", AmmoBlend(ammoPouch, front, Math.Min(1.0, n / (double)AMMO_GLIDE_TICKS)));
            if (n >= AMMO_GLIDE_TICKS) { ammoStep = -1; Refresh2(); }
        }
    }
}
