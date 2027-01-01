"""half_test.py -- the shared game half (gamehalf/evp_half.h) run with no game: the pretend game stands in.

    python tools/half_test.py <work folder> [--app]

Part A speaks the app's own words (evp.json, zones.json, zones_open.json, tracks.json, the pose files) into a stand-in
folder and reads evp_state.json back, as dk_moves.py did for The Darkness. Part B (--app) starts the real window on the
same folder through its test hook (tools/evptest.py: no real mouse, no real keyboard, nothing brought forward) and looks
at what it shows and what its buttons make the pretend game do.
Everything lives under <work folder>; the real game's files and the real setups are not touched.
PASS / FAIL per line; exit code 0 = every line PASS.
"""
import json, os, shutil, subprocess, sys, threading, time

HERE = os.path.dirname(os.path.abspath(__file__))
EXE = os.path.join(HERE, "..", "build", "gamehalf", "pretend_game.exe")
APP = os.path.join(HERE, "..", "dist", "EnhancedVRPresence.exe")
results = []


def check(ok, what, detail=""):
    results.append(bool(ok))
    print("%s  %s%s" % ("PASS" if ok else "FAIL", what, ("   [" + str(detail) + "]") if detail and not ok else ""))
    sys.stdout.flush()


def near(a, b, eps=0.002):
    return abs(a - b) <= eps


class Words(threading.Thread):
    """the app's side of the link: evp.json rewritten three times a second, in place, as the app does"""
    def __init__(self, data):
        super().__init__(daemon=True)
        self.data, self.say, self.on, self.speak = data, {"fly": False, "puppet": False, "lg": False, "move": "", "zone": "", "step": 0}, True, True

    def run(self):
        while self.on:
            if self.speak:
                try:
                    with open(os.path.join(self.data, "evp.json"), "w", encoding="utf-8") as f:
                        json.dump(self.say, f)
                except OSError:
                    pass
            time.sleep(0.3)


def write(data, name, obj):
    path = os.path.join(data, name)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    tmp = path + ".test"
    with open(tmp, "w", encoding="utf-8") as f:
        json.dump(obj, f)
    os.replace(tmp, path)


def state(data):
    for _ in range(40):
        try:
            with open(os.path.join(data, "evp_state.json"), encoding="utf-8") as f:
                return json.load(f)
        except (OSError, ValueError):
            time.sleep(0.05)
    return None


def until(data, test, wait=4.0):
    """the state once test(state) holds, or the last state read"""
    end, s = time.time() + wait, None
    while time.time() < end:
        s = state(data)
        try:
            if s is not None and test(s):
                return s
        except (KeyError, IndexError, TypeError):
            pass
        time.sleep(0.1)
    return s


def zone(s, row):
    return next(z for z in s["zones"] if z["id"] == row)


def part_a(data):
    print("\n--- A: the app's words, spoken by this test ---")
    game = subprocess.Popen([EXE, data], stdout=open(os.path.join(data, "..", "pretend_out.txt"), "w"))
    time.sleep(1.2)
    check(not os.path.exists(os.path.join(data, "evp_state.json")), "no app: the game part writes no state file")
    w = Words(data); w.start()
    s = until(data, lambda s: s["gun"] == 3046)
    check(s is not None and s["gun"] == 3046 and s["gunname"] == "LEMI" and s["game"] == "pretend", "the app there: the state names the game and the gun", s and (s.get("gun"), s.get("gunname")))
    check(s["tabs"] == ["zones", "poses", "timings", "freeze"], "the tabs are the ones the game says it answers", s["tabs"])
    check([z["id"] for z in s["zones"]] == ["mag", "well", "part", "slide-left", "grip", "mag-hc"], "six rows, in the game's order")
    check([(m["row"], m["move"], m["spot"]) for m in s["partmoves"]] == [("part", "slide-rack", "slide"), ("slide-left", "slide-rack", "slide")], "the two rows with a move, each with its spot word")
    check(s["lspot"] == "free" and s["rspot"] == "grip", "the left hand in no zone is at the spot 'free', the right on the grip", (s["lspot"], s["rspot"]))
    check(near(zone(s, "part")["w"][2], -0.45 - 0.05) and near(zone(s, "part")["w"][1], 1.33), "the slide's row lies on the slide, in the room", zone(s, "part")["w"])

    w.say["fly"] = True
    s = until(data, lambda s: s["pretend"]["fly"])
    check(s["fly"] and s["pretend"]["fly"], "fly said: the game is told")
    w.say["fly"] = False

    w.say.update(puppet=True, zone="part", lg=True)
    s = until(data, lambda s: s["pretend"]["held_row"] == "part")
    zp = zone(s, "part")["w"]
    check(s["puppet"] and s["zone"] == "part" and s["lg"] and s["dock"] == 1, "a row opened with HAND ON: the state says the hand is the app's, on that row")
    check(all(near(s["lhand_w"][i], zp[i]) for i in range(3)), "the left hand is in the middle of the slide's row", (s["lhand_w"][:3], zp))
    check(s["lspot"] == "slide", "its spot is the row's word", s["lspot"])

    write(data, "tracks.json", {"3046": {"slide-rack": {"steps": 60, "keys": [{"at": 0, "pos": [0, 0, 0]}, {"at": 30, "pos": [0.01, 0, 0], "rot": [0, 20, 0]}, {"at": 60, "pos": [0, 0.02, 0]}]}}})
    w.say.update(move="slide-rack", step=30)
    s = until(data, lambda s: near(s["part"]["p"], 0.5))
    check(near(s["part"]["p"], 0.5) and s["part"]["by"] == "app" and s["part"]["joint"] == "Slide" and near(s["pretend"]["pull"], 0.5), "the move at frame 30: the slide is pulled half way, by the app", s["part"])
    zp = zone(s, "part")["w"]
    check(near(zp[2], -0.45 - 0.05 - 0.015), "the row rides the slide: 1.5 cm further back", zp)
    check(near(s["lhand_w"][0], zp[0] + 0.01) and near(s["lhand_w"][2], zp[2]), "the hand rides with it, moved by the key at frame 30 (1 cm to the gun's left)", (s["lhand_w"][:3], zp))
    check(s["move"] == "slide-rack" and near(s["step"], 30) and s["steps"] == 60, "the move and its frame are said back")

    write(data, "hand_poser/guns/LEMI @ slide.json", {"joints": {"L_IndexF1": [10, 0, 0]}})
    write(data, "hand_poser/guns/LEMI @ slide @ 60.json", {"joints": {"L_IndexF1": [70, 0, 0]}})
    s = until(data, lambda s: near(s["lj"][0], 40, 0.6))
    check(near(s["lj"][0], 40, 0.6) and s["lpose"] == "LEMI @ slide", "the fingers at frame 30 are half way between the key poses at 0 and 60 (10 and 70 degrees)", (s["lj"][0], s["lpose"]))
    w.say["step"] = 60
    s = until(data, lambda s: near(s["lj"][0], 70, 0.6))
    check(near(s["lj"][0], 70, 0.6) and near(s["part"]["p"], 1.0), "at frame 60: the last key's fingers, the slide fully pulled", (s["lj"][0], s["part"]["p"]))

    before = s["pretend"]["given_back"]
    w.say.update(zone="grip", move="", step=0)
    s = until(data, lambda s: s["pretend"]["held_row"] == "grip")
    check(s["pretend"]["held_row"] == "grip" and s["pretend"]["given_back"] > before, "another row named without letting go: the hand is let go once and put on the new row")
    check(not s["pretend"]["pulling"] and near(s["part"]["p"], 0), "the slide goes back to the game")
    write(data, "hand_poser/guns/LEMI @ front grip.json", {"joints": {"L_IndexF1": [55, 1, 2], "L_Thumb3": [5, 6, 7]}})
    s = until(data, lambda s: s["lpose"] == "LEMI @ front grip" and near(s["lj"][0], 55, 0.2))
    check(s["lpose"] == "LEMI @ front grip" and near(s["lj"][0], 55, 0.2) and near(s["lj"][44], 7, 0.2), "that row's pose file is taken and read back joint for joint", (s["lpose"], s["lj"][0], s["lj"][44]))

    w.say.update(puppet=False, zone="", lg=False)
    s = until(data, lambda s: not s["pretend"]["held"] and s["lspot"] == "free")
    check(not s["puppet"] and not s["pretend"]["held"] and near(s["lhand_w"][0], -0.15), "HAND ON off: the hand is back at its controller")
    check(s["lpose"] == "" and not s["pretend"]["fingers_l"], "in no zone and with no 'free' file: the game's own fingers", s["lpose"])
    write(data, "hand_poser/guns/any gun @ free.json", {"joints": {"L_IndexF1": [15, 0, 0]}})
    s = until(data, lambda s: s["lpose"] == "any gun @ free")
    check(s["lpose"] == "any gun @ free" and near(s["lj"][0], 15, 0.2), "'any gun @ free' is taken: in no zone is a zone of its own")
    write(data, "hand_poser/guns/LEMI @ free.json", {"joints": {"L_IndexF1": [25, 0, 0]}})
    s = until(data, lambda s: s["lpose"] == "LEMI @ free")
    check(s["lpose"] == "LEMI @ free" and near(s["lj"][0], 25, 0.2), "the gun's own 'free' file wins over any gun's")

    write(data, "hand_poser/guns/LEMI.json", {"joints": {"R_IndexF1": [30, 0, 0]}})
    write(data, "hand_poser/guns/LEMI @ trigger pulled.json", {"joints": {"R_IndexF1": [80, 0, 0]}})
    s = until(data, lambda s: s["rpose"] == "LEMI" and near(s["rj"][0], 30, 0.2))
    check(s["rpose"] == "LEMI" and near(s["rj"][0], 30, 0.2), "the gun hand takes the gun's own file")
    write(data, "pretend_cmd.json", {"gun": 3046, "trigger": 1})
    s = until(data, lambda s: s["rpose"] == "LEMI @ trigger pulled" and near(s["rj"][0], 80, 0.2))
    check(s["rspot"] == "trigger pulled" and near(s["rj"][0], 80, 0.2), "trigger pulled: its own spot and file", (s["rspot"], s["rj"][0]))
    write(data, "pretend_cmd.json", {"gun": 3046, "trigger": 0})

    w.say["show_spot"] = {"hand": "l", "spot": "slide"}
    s = until(data, lambda s: s["lspot"] == "slide")
    check(s["lspot"] == "slide" and s["lpose"] == "LEMI @ slide", "a spot SHOWN from the list is taken wherever the hand is", (s["lspot"], s["lpose"]))
    del w.say["show_spot"]

    # the left hand walked into a row by itself: the nearest-zone rule, then a row's own shape
    write(data, "pretend_cmd.json", {"gun": 3046, "lhand": [0.02, 1.26, -0.30]})
    s = until(data, lambda s: s["lspot"] == "front grip")
    check(s["lspot"] == "front grip", "the left hand moved into the front grip's ball: its spot follows", s["lspot"])
    write(data, "zones.json", {"default": {"grip": {"r": 0.2}}, "3046": {
        "slide": {"x": 0, "y": 0, "z": 0, "r": 0.05, "nodes": [{"x": 0, "y": 0, "z": -0.06, "r": 0.02}, {"x": 0, "y": 0, "z": 0.06, "r": 0.02}], "links": [[0, 1]],
                  "anim": [{"x": 0, "y": 0, "z": 0, "r": 0.10}]}}})
    s = until(data, lambda s: zone(s, "part")["nodes"] == 2)
    check(zone(s, "part")["nodes"] == 2 and near(zone(s, "part")["r"], 0.05) and zone(s, "part")["tuned"] and zone(s, "part")["fitted"] and zone(s, "part")["anim"], "zones.json: the slide's row takes its size, its two nodes and an animation zone (file key 'slide')", zone(s, "part"))
    check(near(zone(s, "grip")["r"], 0.2) and near(zone(s, "mag")["r"], 0.12) and not zone(s, "mag")["tuned"] and zone(s, "mag")["fitted"], "'default' sizes the front grip; a row the file does not name keeps the game's numbers")
    slide = [0.02, 1.33, -0.50]
    write(data, "pretend_cmd.json", {"gun": 3046, "lhand": [slide[0], slide[1], slide[2] + 0.07]})
    s = until(data, lambda s: s["lspot"] == "slide")
    check(s["lspot"] == "slide", "7 cm along the slide: inside its stretched shape (a 5 cm ball would not reach)", s["lspot"])
    check(near(s["pretend"]["anim_depth"], 0.3, 0.02), "the animation zone says how far in the hand is: 7 cm into a 10 cm zone = 0.3", s["pretend"]["anim_depth"])
    # 7 cm to the gun's right of the slide: outside every grip zone (the "slide, left" row's ball lies on the other side)
    write(data, "pretend_cmd.json", {"gun": 3046, "lhand": [slide[0] - 0.07, slide[1], slide[2]]})
    s = until(data, lambda s: s["lspot"] == "free" and near(s["pretend"]["anim_depth"], 0.3, 0.02))
    check(s["lspot"] == "free" and near(s["pretend"]["anim_depth"], 0.3, 0.02), "7 cm beside it: in no grip zone ('free'), yet 0.3 deep in the animation zone (two zones, two jobs)", (s["lspot"], s["pretend"]["anim_depth"]))

    write(data, "zones_open.json", {"key": "part", "t": time.time()})
    s = until(data, lambda s: s["pretend"]["shown"] == "part")
    check(s["pretend"]["shown"] == "part" and s["pretend"]["shown_nodes"] == 2, "a row open: the game is handed its shape to draw, both nodes")
    write(data, "zones_open.json", {"key": "", "t": time.time()})
    s = until(data, lambda s: s["pretend"]["shown"] == "")
    check(s["pretend"]["shown"] == "", "no row open: nothing to draw")

    w.say.update(fire=True, fire_seq=1, fire_frame=12, fire_slow=0)
    s = until(data, lambda s: s["fire"]["state"] == "held")
    check(s["fire"]["state"] == "held" and near(s["fire"]["frame"], 12), "FIRE held on frame 12: the game is told", s["fire"])
    w.say.update(fire=False)

    write(data, "pretend_cmd.json", {"gun": 0})
    s = until(data, lambda s: s["gun"] == 0)
    check(s["gun"] == 0 and s["zones"] == [] and s["lspot"] == "empty hand" and s["lpose"] == "", "no gun out: no rows, each hand an empty hand")
    write(data, "hand_poser/guns/no gun @ empty hand.json", {"joints": {"L_IndexF1": [5, 0, 0], "R_IndexF1": [6, 0, 0]}})
    s = until(data, lambda s: s["lpose"] == "no gun @ empty hand" and s["rpose"] == "no gun @ empty hand")
    check(s["lpose"] == "no gun @ empty hand" and near(s["rj"][0], 6, 0.2), "the empty hand's own pose file, both hands")
    write(data, "pretend_cmd.json", {"gun": 3046})
    w.say.update(puppet=True, zone="part", lg=True, fly=True)
    s = until(data, lambda s: s["pretend"]["held"] and s["pretend"]["fly"])
    check(s["pretend"]["held"] and s["pretend"]["fly"], "the gun back, the hand held and the camera flying, for the last check")

    # a half-written evp.json is "not yet"
    w.speak = False
    time.sleep(0.35)
    with open(os.path.join(data, "evp.json"), "w") as f:
        f.write('{"fly": true, "puppet": true, "zo')
    time.sleep(0.5)
    s = state(data)
    check(s["pretend"]["held"] and s["pretend"]["fly"], "evp.json caught half-written: the hand and the camera stay as they were")
    # the app gone: everything given back
    stamp = os.path.getmtime(os.path.join(data, "evp_state.json"))
    time.sleep(3.2)
    out_path = os.path.join(data, "..", "pretend_out.txt")
    still = os.path.getmtime(os.path.join(data, "evp_state.json"))
    time.sleep(0.6)
    check(os.path.getmtime(os.path.join(data, "evp_state.json")) == still and still - stamp < 2.6, "the app gone for two seconds: the state file is no longer written")
    w.on = False
    open(os.path.join(data, "stop"), "w").close()
    game.wait(5)
    log = open(out_path).read()
    check("the app is gone: everything given back" in log and "fly off" in log, "and the game was told: fly off, everything given back", log[-300:])
    return game.returncode == 0


def part_b(work):
    print("\n--- B: the real window on the pretend game ---")
    sys.path.insert(0, HERE)
    import evptest as T
    running = subprocess.run(["tasklist", "/FI", "IMAGENAME eq EnhancedVRPresence.exe", "/NH"], capture_output=True, text=True).stdout
    if "EnhancedVRPresence.exe" in running:
        print("SKIP  Enhanced VR Presence is open on this PC (one copy at a time): part B not run")
        return
    stand = os.path.join(work, "stand")
    data = os.path.join(stand, "reframework", "data", "visceral_re8")
    shutil.rmtree(stand, ignore_errors=True)
    os.makedirs(data); os.makedirs(os.path.join(stand, "sim"))
    with open(os.path.join(stand, "re8.exe"), "w") as f: f.write("stand-in")
    cmd = os.path.join(stand, "puppet_cmd.json")
    with open(cmd, "w") as f: json.dump({"right": [0.2, 1.4, -0.4, 0, 0], "left": [-0.2, 1.2, -0.3, 0, 0], "lstick": [0, 0], "stop": 0}, f)
    game = subprocess.Popen([EXE, data], stdout=open(os.path.join(work, "pretend_out_b.txt"), "w"))
    app = T.App(os.path.join(stand, "hook"))
    try:
        app.start(os.path.abspath(APP), game=stand, setups=stand, env={"EVP_SIM_DIR": os.path.join(stand, "sim"), "PUPPET_CMD": cmd})
        time.sleep(2.0)
        s = until(data, lambda s: s["gun"] == 3046, wait=6)
        check(s is not None and s["gun"] == 3046, "the window's own evp.json wakes the game part: a state file appears")
        cs = app.dump()
        texts = " | ".join(c["text"] for c in cs if c["shown"])
        check("LEMI" in texts, "the window names the gun the pretend game says", texts[:300])
        app.tab(0); time.sleep(0.5)
        cs = app.dump()
        rows = [c["text"].strip() for c in T.many(cs, kind="button") if any(k in c["text"].lower() for k in ("slide, right", "slide, left", "front grip", "magazine", "the well"))]
        check(len(rows) >= 5, "the Grip zones tab lists the game's rows", rows)
        row = T.one(cs, kind="button", has="slide, right")
        answer = app.click(row); time.sleep(0.6)
        print("      (the row: %r enabled %s, the click answered %r)" % (row["text"].encode("ascii", "replace").decode(), row.get("enabled"), answer))
        s = until(data, lambda s: s["pretend"]["shown"] == "part")
        check(s["pretend"]["shown"] == "part", "a click on the slide's row: the game is handed that row's shape to draw", s["pretend"])
        try:
            app.click(T.one(app.dump(), kind="button", text="Hand On")); time.sleep(0.6)
            s = until(data, lambda s: s["pretend"]["held_row"] == "part")
            check(s["pretend"]["held_row"] == "part" and s["lspot"] == "slide", "HAND ON: the pretend game's left hand goes onto the slide's row", s["pretend"])
            zp = zone(s, "part")["w"]
            check(all(near(s["lhand_w"][i], zp[i], 0.03) for i in range(3)), "and sits within 3 cm of the row's middle (a key of the window's own may move it)", (s["lhand_w"][:3], zp))
        except LookupError as e:
            check(False, "HAND ON found in the window", e)
        cs = app.dump()
        stat = " | ".join(c["text"] for c in cs if c["shown"] and c["kind"] in ("label", "status", "text"))
        print("      (the window's lines now: %s)" % stat[:400])
    finally:
        try: app.stop()
        except Exception as e: print("      (the window's close: %s)" % e)
        time.sleep(2.6)
        open(os.path.join(data, "stop"), "w").close()
        try: game.wait(5)
        except subprocess.TimeoutExpired: game.kill()
    log = open(os.path.join(work, "pretend_out_b.txt")).read()
    check("the app is there" in log, "the game part's own log saw the window come", log[-300:])


def main():
    if len(sys.argv) < 2:
        print(__doc__); return 2
    work = os.path.abspath(sys.argv[1])
    data = os.path.join(work, "a", "data")
    shutil.rmtree(os.path.join(work, "a"), ignore_errors=True)
    os.makedirs(data)
    if not os.path.exists(EXE):
        print("build first: gamehalf\\build.bat"); return 2
    part_a(data)
    if "--app" in sys.argv:
        part_b(work)
    print("\n%d PASS, %d FAIL" % (sum(results), len(results) - sum(results)))
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
