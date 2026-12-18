// CamRow.cs -- Enhanced VR Presence, RE8-166 (2026-12-17): THE CAMERA ROW, a row of its own under the top row. Design:
// visceral-re8-vr modding-notes/2026-12-16-hands-up-play-slow-kick-camera-row-todo.md item 2; Tefa: "10 yes please!".
//
// LOOK AT  Gun / Left hand / Right hand / Magazine / Open zone   FROM  Your left / Your right / Above / Facing you / Behind you
//   20 cm / 40 cm / 80 cm   GO   ◀ ▶ ▲ ▼   To Ethan's eyes
// Each pick is lit and says in the status line where the camera WILL go ("40 cm to your left of the gun, looking at it"); GO
// takes it there (FLY AROUND goes on if it was off). The sides are YOURS: from where you stood when flying began (the fly
// camera's home turn), never the gun's own sides. The round buttons then go round it (◀ ▶) and over or under it (▲ ▼) at the
// same distance; To Ethan's eyes flies back into his head (FLY AROUND stays on). Widths come from the words (the text's
// measured width and a margin), never fixed small. The old Look: gun / Look: hand / ◀ ▶ / To head of the top row are these.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

partial class MainWindow {
    static readonly string[] CAM_TARGETS = { "Gun", "Left hand", "Right hand", "Magazine", "Open zone" };
    static readonly string[] CAM_TARGET_WORDS = { "the gun", "the left hand", "the right hand", "the magazine", "the open zone" };
    static readonly string[] CAM_SIDES = { "Your left", "Your right", "Above", "Facing you", "Behind you" };   // FlyCam.SIDE_* order
    static readonly int[] CAM_CM = { 20, 40, 80 };
    const string CAM_GO = "GO", CAM_EYES = "To Ethan's eyes", CAM_LOOK = "LOOK AT", CAM_FROM = "FROM";
    static readonly string[] CAM_ORBIT = { "◀", "▶", "▲", "▼" };
    const double CAM_ORBIT_DEG = 30, CAM_OVER_DEG = 20;
    const int CAM_GAP = 4, CAM_GROUP_GAP = GROUP_GAP, CAM_MARGIN = 12, CAM_ORBIT_W = 30;   // (measured to fit 1460 px: the self-test checks it)
    readonly List<Control> camRow = new List<Control>();
    readonly SkinButton[] camTargetButtons = new SkinButton[5], camSideButtons = new SkinButton[5], camDistButtons = new SkinButton[3], camOrbitButtons = new SkinButton[4];
    SkinButton camGoButton, camEyesButton;
    int camTarget, camSide, camDist = 1;

    static int CamTextW(string text) { return TextRenderer.MeasureText(Term.Title(text), Term.F(9.5f)).Width + CAM_MARGIN; }   // (RE8-188: the words as the button shows them)
    static int CamLabelW(string text) { return TextRenderer.MeasureText(text, Term.Bold(9.5f)).Width + 6; }
    // the row's whole width with these words (the self-test checks it fits the window)
    public static int CamRowWidth() {
        int w = 10 + CamLabelW(CAM_LOOK) + CAM_GAP;
        foreach (var t in CAM_TARGETS) w += CamTextW(t) + CAM_GAP;
        w += CAM_GROUP_GAP - CAM_GAP + CamLabelW(CAM_FROM) + CAM_GAP;
        foreach (var t in CAM_SIDES) w += CamTextW(t) + CAM_GAP;
        w += CAM_GROUP_GAP - CAM_GAP;
        foreach (int cm in CAM_CM) w += CamTextW(cm + " cm") + CAM_GAP;
        w += CAM_GROUP_GAP - CAM_GAP + CamTextW(CAM_GO);
        return w;   // (2026-12-18: the round arrows and To Ethan's Eyes are on the controller row now)
    }
    public const int CAM_ROOM = CW - 20;

    // where GO will put the camera, in words (said in the status line at every pick)
    public static string CamWords(int target, int side, int cm) {
        string t = CAM_TARGET_WORDS[target];
        switch (side) {
            case FlyCam.SIDE_LEFT: return cm + " cm to your left of " + t + ", looking at it";
            case FlyCam.SIDE_RIGHT: return cm + " cm to your right of " + t + ", looking at it";
            case FlyCam.SIDE_ABOVE: return cm + " cm above " + t + ", looking down at it";
            case FlyCam.SIDE_FACING: return cm + " cm beyond " + t + ", facing you, looking back at it";
            default: return cm + " cm on your side of " + t + ", looking at it the way you look";
        }
    }

    void BuildCamRow(Control parent, int y, int x2, int y2) {   // x2, y2: where the round arrows and To Ethan's Eyes go
        int x = 10;
        Func<string, SkinLabel> label = text => {
            var l = Label(text, x, y + 5, CamLabelW(text), 20, Term.Ink, parent);
            l.Font = Term.Bold(9.5f);
            camRow.Add(l);
            x += l.Width + CAM_GAP;
            return l;
        };
        Func<string, int, Action, string, SkinButton> button = (text, w, click, help) => {
            var b = Small(text, x, y, w, click, parent, help);
            camRow.Add(b);
            x += w + CAM_GAP;
            return b;
        };
        Say(label(CAM_LOOK), "THE CAMERA ROW: pick what to look at, from which side and how near, then GO. The sides are yours: from where you stood when flying began.");
        for (int i = 0; i < 5; i++) {
            int n = i;
            camTargetButtons[i] = button(CAM_TARGETS[i], CamTextW(CAM_TARGETS[i]), () => CamPick(n, -1, -1),
                "LOOK AT " + CAM_TARGET_WORDS[i].ToUpperInvariant() + (i == 4 ? " (the zone open on the Grip zones tab)" : "") + ". Then GO. Grey = the game does not say where it is now.");
        }
        x += CAM_GROUP_GAP - CAM_GAP; camRow.Add(Divider(parent, x - CAM_GROUP_GAP / 2 - 1, y));   // RE8-189: the groups apart
        label(CAM_FROM);
        for (int i = 0; i < 5; i++) {
            int n = i;
            camSideButtons[i] = button(CAM_SIDES[i], CamTextW(CAM_SIDES[i]), () => CamPick(-1, n, -1),
                "FROM " + CAM_SIDES[i].ToUpperInvariant() + ": seen from where you stood when flying began" + (i == FlyCam.SIDE_FACING ? " (the camera beyond it, looking back at you)" : i == FlyCam.SIDE_BEHIND ? " (the camera between you and it, looking the way you look)" : i == FlyCam.SIDE_ABOVE ? " (looking down; up in the picture is ahead)" : "") + ". Then GO.");
        }
        x += CAM_GROUP_GAP - CAM_GAP; camRow.Add(Divider(parent, x - CAM_GROUP_GAP / 2 - 1, y));   // RE8-189: the groups apart
        for (int i = 0; i < 3; i++) {
            int n = i;
            string t = CAM_CM[i] + " cm";
            camDistButtons[i] = button(t, CamTextW(t), () => CamPick(-1, -1, n), "HOW NEAR: " + t + " from it. Then GO.");
        }
        x += CAM_GROUP_GAP - CAM_GAP; camRow.Add(Divider(parent, x - CAM_GROUP_GAP / 2 - 1, y));   // RE8-189: the groups apart
        camGoButton = button(CAM_GO, CamTextW(CAM_GO), CamGo, "GO: the camera flies to the picked place and looks at the picked thing (FLY AROUND goes on if it was off). The status line says where, before you press it.");
        // RE8-190 (2026-12-18): the rest on the controller row's end (Michroma's words leave no room here)
        y = y2; x = x2 + CAM_GROUP_GAP; camRow.Add(Divider(parent, x - CAM_GROUP_GAP / 2 - 1, y));
        string[] orbitHelp = { "Round it to the LEFT, a twelfth of the way, the distance kept.", "Round it to the RIGHT, a twelfth of the way, the distance kept.",
                               "OVER it, " + CAM_OVER_DEG + " degrees up (to straight above at most), the distance kept.", "UNDER it, " + CAM_OVER_DEG + " degrees down, the distance kept." };
        for (int i = 0; i < 4; i++) {
            int n = i;
            camOrbitButtons[i] = button(CAM_ORBIT[i], CAM_ORBIT_W, () => CamOrbit(n), orbitHelp[i] + " On the thing last looked at (GO).");
            camOrbitButtons[i].Font = new Font("Segoe UI Symbol", 10f, FontStyle.Bold);
        }
        x += CAM_GROUP_GAP - CAM_GAP; camRow.Add(Divider(parent, x - CAM_GROUP_GAP / 2 - 1, y));   // RE8-189: the groups apart
        camEyesButton = button(CAM_EYES, CamTextW(CAM_EYES), () => cam.GoHome(), "TO ETHAN'S EYES: the camera flies back into Ethan's head. FLY AROUND stays on (MOVE AROUND or F turns it off).");
    }

    // the place of a target in the world now, or null (the game does not say)
    double[] CamTargetW(int target) {
        switch (target) {
            case 0: return state.GunW;
            case 1: return state.LHandW;
            case 2: return state.RHandW;
            case 3: return state.MagW;
            default:
                if (zonePicked == "") return null;
                var z = state.Zones.Find(q => q.Id == zonePicked);
                return z == null ? null : z.W;
        }
    }
    void CamPick(int target, int side, int dist) {
        if (target >= 0) camTarget = target;
        if (side >= 0) camSide = side;
        if (dist >= 0) camDist = dist;
        Notice("GO will put the camera " + CamWords(camTarget, camSide, CAM_CM[camDist]) +
               (CamTargetW(camTarget) == null ? "   (the game does not say where " + CAM_TARGET_WORDS[camTarget] + " is now" + (camTarget == 4 && zonePicked == "" ? ": open a Grip zones row" : "") + ")" : ""));
    }
    void CamGo() {
        var w = CamTargetW(camTarget);
        if (w == null) { Notice("GO: the game does not say where " + CAM_TARGET_WORDS[camTarget] + " is now"); return; }
        if (!cam.Flying || leaving) SetFly(true);
        if (!cam.Mapped) cam.Map(state.CamW, state.HmdRoom);
        if (!cam.View(w, camSide, CAM_CM[camDist] / 100.0)) { Notice("GO: the camera could not be placed (the game's camera is not read yet)"); return; }
        Notice("the camera goes " + CamWords(camTarget, camSide, CAM_CM[camDist]));
    }
    void CamOrbit(int which) {
        if (!cam.Flying) return;
        if (which < 2) cam.Orbit(which == 0 ? -CAM_ORBIT_DEG : CAM_ORBIT_DEG);
        else cam.OrbitOver(which == 2 ? CAM_OVER_DEG : -CAM_OVER_DEG);
    }

    // Refresh2: the picks lit, the greys
    void RefreshCamRow(bool flying) {
        if (camGoButton == null) return;
        for (int i = 0; i < 5; i++) {
            Lit(camTargetButtons[i], camTarget == i);
            camTargetButtons[i].Enabled = state.Alive && CamTargetW(i) != null;
            Lit(camSideButtons[i], camSide == i);
        }
        for (int i = 0; i < 3; i++) Lit(camDistButtons[i], camDist == i);
        camGoButton.Enabled = state.Alive && !leaving && CamTargetW(camTarget) != null && state.CamW != null;
        foreach (var b in camOrbitButtons) b.Enabled = flying;
        camEyesButton.Enabled = flying;
    }
}
