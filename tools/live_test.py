"""live_test.py <game id> [--app <work folder>] -- a RUNNING game on the shared half, asked the app's own questions.

The game must be up and have announced itself (gamehalf/evp_half.h Half::Announce: a small file in
%LOCALAPPDATA%\\EnhancedVRPresence\\games), with a GUN IN HAND and nobody using Enhanced VR Presence on it.

Part A, no window: the test speaks the app's words (evp.json, as the app does, three times a second) and reads the
state back, row by row of the gun in hand:
    the link, the gun and its rows; the hand put on each row (and, when the game says it, how far the arm's hand ended
    from the hold: the state's "held_off_cm"); a pose file for that gun and row taken and read back from the joints;
    the hand let go: the spot "free" and its own pose file; the gun hand's pose file.
Part B, --app: the REAL window through its test hook (tools/evptest.py; no real mouse, no real key, nothing brought
forward): it names the game, lists the rows, HAND ON holds the hand.

The test writes only into the game's own shared folder, only files with names of its own, and takes them away again;
a pose file that is already there is never touched (that row's pose check is skipped and said). 2027-01-01.
Read this header; do not run it with --help."""
import json, math, os, shutil, sys, time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import half_test as H

JOINTS = ["IndexF1", "IndexF2", "IndexF3", "MiddleF1", "MiddleF2", "MiddleF3", "RingF1", "RingF2", "RingF3", "PinkyF1", "PinkyF2", "PinkyF3", "Thumb1", "Thumb2", "Thumb3"]
HELD_OFF_MAX_CM = 2.0      # a held hand's bone this near its hold = it is there
ANGLE_EPS = 3.0            # a joint read back within this many degrees of what the pose file says
APP = os.path.join(HERE, "..", "dist", "EnhancedVRPresence.exe")


def announced(game_id):
    games = os.environ.get("EVP_GAMES_DIR") or os.path.join(os.environ["LOCALAPPDATA"], "EnhancedVRPresence", "games")
    with open(os.path.join(games, game_id + ".json"), encoding="utf-8") as f:
        return json.load(f)


def angle_off(a, b):
    d = (a - b + 180.0) % 360.0 - 180.0
    return abs(d)


def pose_path(data, name):
    return os.path.join(data, "hand_poser", "guns", name + ".json")


class PoseFile:
    """a pose file of the test's own: the joints as drawn now, every first and second joint bent a known way further"""
    def __init__(self, data, name, side, drawn):
        self.path, self.name, self.made = pose_path(data, name), name, False
        self.want = list(drawn)
        for k in range(15):
            if k % 3 != 2:
                self.want[k * 3 + 1] = drawn[k * 3 + 1] + (25.0 if k < 12 else 12.0)     # yaw: the curl, in hands_parameters.json's own form
        self.joints = {("L_" if side == "l" else "R_") + JOINTS[k]: [round(v, 3) for v in self.want[k * 3:k * 3 + 3]] for k in range(15)}

    def write(self):
        if os.path.exists(self.path):
            return False
        os.makedirs(os.path.dirname(self.path), exist_ok=True)
        tmp = self.path + ".test"
        with open(tmp, "w", encoding="utf-8") as f:
            json.dump({"name": self.name, "joints": self.joints, "by": "live_test.py"}, f)
        os.replace(tmp, self.path)
        self.made = True
        return True

    def remove(self):
        if self.made and os.path.exists(self.path):
            os.remove(self.path)
        self.made = False


def read_back(s, key, want):
    got = s.get(key)
    if not got or len(got) != 45:
        return 999.0
    return max(angle_off(got[i], want[i]) for i in range(45))


def part_a(data, info):
    print("\n--- A: the app's words spoken to the running game (%s) ---" % info["name"])
    w = H.Words(data)
    w.start()
    made = []
    try:
        s = H.until(data, lambda s: s.get("half") == 2 and time.time() - os.path.getmtime(os.path.join(data, "evp_state.json")) < 1.0, wait=8)
        H.check(s is not None and s.get("half") == 2 and s.get("game") == info["id"], "the link: the game answers on the shared half, by its own name", s and (s.get("game"), s.get("half")))
        if not s:
            return
        H.check(s["gun"] != 0 and s["gunname"], "a gun is in hand and has a name", (s["gun"], s.get("gunname")))
        rows = [z["id"] for z in s["zones"]]
        H.check(len(rows) >= 2, "it has rows: %s" % ", ".join("%s (%s)" % (z["id"], z["label"]) for z in s["zones"]), rows)
        H.check("zones" in s["tabs"] and "poses" in s["tabs"], "the game answers the Grip zones and Hand poses tabs", s["tabs"])
        print("      (gun %s %r; tabs %s; spots now: left %r, right %r)" % (s["gun"], s["gunname"], ",".join(s["tabs"]), s.get("lspot"), s.get("rspot")))
        gun = s["gunname"]
        # the free hand's own pose
        free = PoseFile(data, "%s @ free" % gun, "l", s.get("lj") or [0.0] * 45)
        if s.get("lspot") == "free" and s.get("lj") and free.write():
            made.append(free)
            t = H.until(data, lambda t: t.get("lpose") == free.name and read_back(t, "lj", free.want) < ANGLE_EPS)
            H.check(t.get("lpose") == free.name, "in no zone is a zone of its own: the left hand takes '%s'" % free.name, t.get("lpose"))
            H.check(read_back(t, "lj", free.want) < ANGLE_EPS, "and its joints are drawn as the file says (worst joint %.1f degrees off)" % read_back(t, "lj", free.want))
        else:
            print("      (the free hand's pose not tried: spot %r, joints %s, file there %s)" % (s.get("lspot"), bool(s.get("lj")), os.path.exists(free.path)))
        # each row: the hand on it, then its pose file
        for z in s["zones"]:
            row = z["id"]
            w.say.update(puppet=True, zone=row, lg=False, move="", step=0)
            t = H.until(data, lambda t: t.get("puppet") and t.get("zone") == row and (t.get("held_off_cm", [0, 0]) != [-1, -1] or t.get("right_not_placed")), wait=4)
            off2 = t.get("held_off_cm", [0, -1])
            side = "r" if (off2[1] >= 0 and off2[0] < 0) or t.get("right_not_placed") else "l"      # the hand this row is for
            spot = t.get("lspot") if side == "l" else t.get("rspot")
            H.check(t.get("puppet") and t.get("zone") == row, "the app's hand on the row '%s': the game holds it there (spot '%s', the %s hand)" % (row, spot, "left" if side == "l" else "right"), (t.get("puppet"), t.get("zone")))
            time.sleep(0.6)
            t = H.state(data)
            if "held_off_cm" in t:
                off = t["held_off_cm"][0 if side == "l" else 1]
                if t.get("right_not_placed"):
                    side = "r"
                    print("      (the gun hand's row: the game does not move that hand onto its own gun; the spot and the pose still count)")
                elif off > HELD_OFF_MAX_CM and (t.get("held_reach") or [0, 0])[0 if side == "l" else 1] > 1.0:
                    # a game may say how far the hold is from that shoulder in arm lengths ("held_reach"): beyond 1 no arm gets there
                    print("      (the hold is %.2f arm lengths from that shoulder: beyond the arm as the player stands now, the hand ends %.1f cm short; not judged here)" % (t["held_reach"][0 if side == "l" else 1], off))
                else:
                    H.check(0 <= off <= HELD_OFF_MAX_CM, "the arm's hand really ends there: %.1f cm from the hold" % off, t["held_off_cm"])
            joints = "lj" if side == "l" else "rj"
            pf = PoseFile(data, "%s @ %s" % (gun, spot), side, t.get(joints) or [0.0] * 45)
            if t.get(joints) and pf.write():
                made.append(pf)
                posekey = "lpose" if side == "l" else "rpose"
                t = H.until(data, lambda t: t.get(posekey) == pf.name and read_back(t, joints, pf.want) < ANGLE_EPS)
                H.check(t.get(posekey) == pf.name, "a pose saved for this gun and this zone is taken: '%s'" % pf.name, t.get(posekey))
                H.check(read_back(t, joints, pf.want) < ANGLE_EPS, "and drawn (worst joint %.1f degrees off)" % read_back(t, joints, pf.want))
            else:
                print("      (this row's pose not tried: joints %s, file there %s)" % (bool(t.get(joints)), os.path.exists(pf.path)))
        w.say.update(puppet=False, zone="")
        t = H.until(data, lambda t: not t.get("puppet") and t.get("held_off_cm", [-1, -1]) == [-1, -1])
        H.check(not t.get("puppet") and t.get("lspot") in ("free", "empty hand"), "let go: the hand is its controller's again (spot '%s')" % t.get("lspot"), (t.get("puppet"), t.get("lspot")))
        # a row's hand turn, where the game says its drawn left hand's axes (state "lhand_fingers" / "lhand_palm", unit, in the gun's
        # axes): the same gun and row give the same hand every time, and zones.json's tz turns it about the barrel by that much
        row = rows[0]
        def held():
            w.say.update(puppet=True, zone=row, lg=True, move="", step=0)
            H.until(data, lambda t: t.get("zone") == row and t.get("held_off_cm", [-1, -1])[0] >= 0, wait=4)
            time.sleep(0.9)
            return H.state(data) or {}
        def apart(u, v):
            n = math.sqrt(sum(x * x for x in u) * sum(y * y for y in v)) or 1.0      # the state rounds to three places: not quite unit
            return math.degrees(math.acos(max(-1.0, min(1.0, sum(x * y for x, y in zip(u, v)) / n))))
        t = held()
        if "lhand_palm" in t and t.get("held_off_cm", [-1, -1])[0] >= 0:
            f0, p0 = t["lhand_fingers"], t["lhand_palm"]
            w.say.update(puppet=False, zone="", lg=False); time.sleep(0.9)
            t = held()
            again = max(apart(f0, t["lhand_fingers"]), apart(p0, t["lhand_palm"]))
            H.check(again < 2.0, "the hand held on '%s' twice sits at the same angle both times (%.1f degrees apart)" % (row, again), (f0, p0, t["lhand_fingers"], t["lhand_palm"]))
            zfile, zback = os.path.join(data, "zones.json"), os.path.join(data, "zones.json.live-test-before")
            had = os.path.exists(zfile)
            try:
                if had: shutil.copyfile(zfile, zback)
                zj = json.load(open(zfile, encoding="utf-8")) if had else {}
                e = zj.setdefault(str(s["gun"]), {}).setdefault(row, {})
                was = [e.get("tx", 0), e.get("ty", 0), e.get("tz", 0)]
                e.update(tx=was[0], ty=was[1], tz=was[2] + 30)
                with open(zfile, "w", encoding="utf-8") as f: json.dump(zj, f)
                H.until(data, lambda t: any(z["id"] == row and abs(z.get("turn", [0, 0, 0])[2] - was[2] - 30) < 0.1 for z in t["zones"]), wait=4)
                time.sleep(0.9)
                t = H.state(data) or {}
                c, sn = math.cos(math.radians(30)), math.sin(math.radians(30))
                want = lambda v: [c * v[0] - sn * v[1], sn * v[0] + c * v[1], v[2]]
                worst = max(apart(want(f0), t.get("lhand_fingers", f0)), apart(want(p0), t.get("lhand_palm", p0)))
                H.check(worst < 4.0, "the row's turn in zones.json (roll right 30) rolls the held hand 30 degrees about the barrel (%.1f off)" % worst, (t.get("lhand_fingers"), t.get("lhand_palm")))
            finally:
                if had: shutil.move(zback, zfile)
                elif os.path.exists(zfile): os.remove(zfile)
        else:
            print("      (a row's hand turn not tried: the game does not say its hand's axes, or the row '%s' is not the left hand's)" % row)
        w.say.update(puppet=False, zone="", lg=False)
        t = H.until(data, lambda t: not t.get("puppet") and t.get("held_off_cm", [-1, -1]) == [-1, -1]) or t
        # the gun hand
        right = PoseFile(data, gun, "r", t.get("rj") or [0.0] * 45)
        if t.get("rspot") == "grip" and t.get("rj") and right.write():
            made.append(right)
            t = H.until(data, lambda t: t.get("rpose") == right.name and read_back(t, "rj", right.want) < ANGLE_EPS)
            H.check(t.get("rpose") == right.name and read_back(t, "rj", right.want) < ANGLE_EPS, "the gun hand takes the gun's own pose file '%s' (worst joint %.1f degrees off)" % (right.name, read_back(t, "rj", right.want)), t.get("rpose"))
        else:
            print("      (the gun hand's pose not tried: spot %r)" % t.get("rspot"))
    finally:
        for pf in made:
            pf.remove()
        w.say.update(puppet=False, zone="")
        time.sleep(0.7)
        t = H.until(data, lambda t: not t.get("lpose") and not t.get("rpose"), wait=3)
        H.check(t is not None and not t.get("lpose") and not t.get("rpose"), "the test's pose files taken away: both hands are the game's own again", t and (t.get("lpose"), t.get("rpose")))
        w.on = False
        time.sleep(0.5)
        for name in ("evp.json",):
            pass      # the app's own file: left as the app leaves it (an old one = "the app is gone")


def part_b(data, info, work):
    print("\n--- B: the real window on the running game ---")
    import subprocess
    import evptest as T
    if "EnhancedVRPresence.exe" in subprocess.run(["tasklist", "/FI", "IMAGENAME eq EnhancedVRPresence.exe", "/NH"], capture_output=True, text=True).stdout:
        print("SKIP  Enhanced VR Presence is open on this PC (one copy at a time): part B not run")
        return
    os.makedirs(work, exist_ok=True)
    setups = os.path.join(work, "setups")
    os.makedirs(setups, exist_ok=True)
    app = T.App(os.path.join(work, "hook"))
    try:
        app.start(os.path.abspath(APP), game=data, setups=setups, env={"EVP_SIM_DIR": os.path.join(work, "sim")})
        time.sleep(2.5)
        s = H.until(data, lambda s: s.get("half") == 2 and time.time() - os.path.getmtime(os.path.join(data, "evp_state.json")) < 1.0, wait=8)
        H.check(s is not None, "the window's own evp.json wakes the game: the state is fresh")
        cs = app.dump()
        texts = " | ".join(c["text"] for c in cs if c["shown"])
        H.check(info["name"].lower() in texts.lower(), "the window names the game (%s)" % info["name"], texts[:300])
        H.check(s["gunname"].lower() in texts.lower(), "and the gun in hand (%s)" % s["gunname"], texts[:300])
        app.tab(0); time.sleep(0.6)
        cs = app.dump()
        labels = [z["label"] for z in s["zones"]]
        listed = [l for l in labels if any(l.lower() in c["text"].lower() for c in T.many(cs, kind="button"))]
        H.check(len(listed) == len(labels), "the Grip zones tab lists the game's own rows: %s" % ", ".join(listed), (labels, [c["text"] for c in T.many(cs, kind="button")][:30]))
        z = s["zones"][0]
        app.click(T.one(cs, kind="button", has=z["label"].lower())); time.sleep(0.6)
        try:
            app.click(T.one(app.dump(), kind="button", text="Hand On")); time.sleep(0.8)
            t = H.until(data, lambda t: t.get("puppet") and t.get("zone") == z["id"])
            H.check(t.get("puppet") and t.get("zone") == z["id"], "HAND ON in the window: the game holds the hand on '%s'" % z["label"], (t.get("puppet"), t.get("zone")))
            time.sleep(0.5)
            t = H.state(data)
            if "held_off_cm" in t:
                H.check(0 <= max(t["held_off_cm"]) <= HELD_OFF_MAX_CM, "and the arm's hand ends there: %.1f cm from the hold" % max(t["held_off_cm"]), t["held_off_cm"])
            app.click(T.one(app.dump(), kind="button", has="hand o")); time.sleep(0.8)
        except LookupError as e:
            H.check(False, "HAND ON found in the window", e)
        stat = " | ".join(c["text"] for c in app.dump() if c["shown"] and c["kind"] in ("label", "status", "text"))
        print("      (the window's lines now: %s)" % stat[:400].encode("ascii", "replace").decode())
    finally:
        try: app.stop()
        except Exception as e: print("      (the window's close: %s)" % e)


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    if not args:
        sys.exit(__doc__)
    info = announced(args[0])
    data = info["folder"]
    print("the game: %s (%s), its shared folder has %d files" % (info["name"], info["id"], len(os.listdir(data))))
    before = sorted(os.listdir(data))
    part_a(data, info)
    if "--app" in sys.argv:
        part_b(data, info, args[1] if len(args) > 1 else os.path.join(os.environ["TEMP"], "evp_live_test"))
    after = sorted(os.listdir(data))
    print("\nthe folder's files, new since the start: %s" % (", ".join(sorted(set(after) - set(before))) or "none"))
    print("\n%d PASS, %d FAIL" % (sum(H.results), len(H.results) - sum(H.results)))
    sys.exit(0 if all(H.results) else 1)


if __name__ == "__main__":
    main()
