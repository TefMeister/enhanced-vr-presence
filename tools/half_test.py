"""half_test.py -- the shared game half (gamehalf/evp_half.h) run with no game: the pretend game stands in.

    python tools/half_test.py <work folder> [--app]

Part E (step F, 2027-01-01) writes the Body and Spheres tabs' files (body.json, handzones.json, solids.json) as the app
does and reads back what the half made of them and what the pretend game was told.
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
    line = "%s  %s%s" % ("PASS" if ok else "FAIL", what, ("   [" + str(detail) + "]") if detail and not ok else "")
    print(line.encode("ascii", "replace").decode())
    sys.stdout.flush()
    if not ok:   # kept, with the time: a check that fails once in many runs is named the next time it does
        try:
            with open(os.path.join(HERE, "..", "build", "half_test_fails.txt"), "a", encoding="utf-8") as f:
                f.write("%s  %s  %s\n" % (time.strftime("%Y-%m-%d %H:%M:%S"), "file thread" if os.environ.get("PRETEND_FILE_THREAD") else "plain", line))
        except OSError:
            pass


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
    game = subprocess.Popen([EXE, data], stdout=open(os.path.join(data, "..", "pretend_out.txt"), "w"), env=dict(os.environ, PRETEND_AS_VILLAGE="1"))
    time.sleep(1.2)
    check(not os.path.exists(os.path.join(data, "evp_state.json")), "no app: the game part writes no state file")
    w = Words(data); w.start()
    cmd = {"gun": 3046}

    def steer(**kw):
        cmd.update(kw)
        write(data, "pretend_cmd.json", cmd)

    s = until(data, lambda s: s["gun"] == 3046)
    check(s is not None and s["gun"] == 3046 and s["gunname"] == "LEMI" and s["game"] == "pretend", "the app there: the state names the game and the gun", s and (s.get("gun"), s.get("gunname")))
    check(s["tabs"] == ["zones", "poses", "weapon", "timings", "freeze", "body", "spheres"], "the tabs are the ones the game says it answers", s["tabs"])
    check([z["id"] for z in s["zones"]] == ["mag", "well", "part", "slide-left", "grip", "mag-hc"], "six rows, in the game's order")
    check([(m["row"], m["move"], m["spot"]) for m in s["partmoves"]] == [("part", "slide-rack", "slide"), ("slide-left", "slide-rack", "slide from the left")], "the two rows with a move, each with its spot word")
    check(s["lspot"] == "free" and s["rspot"] == "grip", "the left hand in no zone is at the spot 'free', the right on the grip", (s["lspot"], s["rspot"]))
    check(near(zone(s, "part")["w"][2], -0.45 - 0.05) and near(zone(s, "part")["w"][1], 1.33), "the slide's row lies on the slide, in the room", zone(s, "part")["w"])

    print("  . the fly camera, the app's hand on a row, a move")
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
    s = until(data, lambda s: near(s["part"]["p"], 0.5) and near(s["lhand_w"][0], 0.03))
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

    print("  . no zone is a zone; the gun hand; a spot shown")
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
    steer(trigger=1)
    s = until(data, lambda s: s["rpose"] == "LEMI @ trigger pulled" and near(s["rj"][0], 80, 0.2))
    check(s["rspot"] == "trigger pulled" and near(s["rj"][0], 80, 0.2), "trigger pulled: its own spot and file", (s["rspot"], s["rj"][0]))
    steer(trigger=0)

    w.say["show_spot"] = {"hand": "l", "spot": "slide"}
    s = until(data, lambda s: s["lspot"] == "slide" and near(s["lj"][0], 10, 0.3))
    check(s["lspot"] == "slide" and s["lpose"] == "LEMI @ slide" and near(s["lj"][0], 10, 0.3), "a spot SHOWN from the list is taken wherever the hand is", (s["lspot"], s["lpose"], s["lj"][0]))
    del w.say["show_spot"]

    print("  . a real hand: coming onto a row, gripping it, pulling the slide")
    grip_at = [0.02, 1.26, -0.30]
    steer(lhand=[grip_at[0] + 0.05, grip_at[1], grip_at[2]])
    s = until(data, lambda s: s["lspot"] == "ready at front grip")
    check(s["lspot"] == "ready at front grip" and near(s["near"]["depth"], 0.5, 0.02) and s["near"]["row"] == "grip", "the left hand half way into the front grip's zone: 'ready at front grip', depth 0.5", (s["lspot"], s.get("near")))
    check(not s["pretend"]["held"], "not gripping: the hand is its controller's")
    steer(lgrip=True)
    s = until(data, lambda s: s["pretend"]["held_row"] == "grip")
    check(s["lspot"] == "front grip" and s["pretend"]["held_row"] == "grip" and all(near(s["lhand_w"][i], grip_at[i]) for i in range(3)), "the grip button held there: the hand is ON the row, drawn at its middle (the half's own dock)", (s["lspot"], s["lhand_w"][:3]))
    steer(lhand=[0.5, 1.0, 0.5])
    time.sleep(0.5)
    s = state(data)
    check(s["pretend"]["held_row"] == "grip", "the controller moved away with the button still held: the hand stays on the row")
    steer(lgrip=False)
    s = until(data, lambda s: not s["pretend"]["held"])
    check(not s["pretend"]["held"] and s["lspot"] == "free", "the button let go: the hand is given back")

    write(data, "zones.json", {"default": {"grip": {"r": 0.2}}, "3046": {
        "aim": {"pitch": 5, "yaw": 0, "roll": 0, "x": 0, "y": 0, "z": 0, "size": 10},
        "slide": {"x": 0, "y": 0, "z": 0, "r": 0.05, "tx": 10, "ty": -20, "tz": 30, "nodes": [{"x": 0, "y": 0, "z": -0.06, "r": 0.02}, {"x": 0, "y": 0, "z": 0.06, "r": 0.02}], "links": [[0, 1]],
                  "anim": [{"x": 0, "y": 0, "z": 0, "r": 0.10}]}}})
    s = until(data, lambda s: zone(s, "part")["nodes"] == 2)
    check(zone(s, "part")["nodes"] == 2 and near(zone(s, "part")["r"], 0.05) and zone(s, "part")["tuned"] and zone(s, "part")["fitted"] and zone(s, "part")["anim"], "zones.json: the slide's row takes its size, its two nodes and an animation zone (file key 'slide')", zone(s, "part"))
    check(near(zone(s, "grip")["r"], 0.2) and near(zone(s, "mag")["r"], 0.12) and not zone(s, "mag")["tuned"] and zone(s, "mag")["fitted"], "'default' sizes the front grip; a row the file does not name keeps the game's numbers")
    check(zone(s, "part")["turn"] == [10, -20, 30] and zone(s, "grip")["turn"] == [0, 0, 0], "zones.json's turn for the hand held on the slide's row is taken (tx ty tz); a row without one has none", zone(s, "part")["turn"])
    check(s["pretend"]["aim"] and near(s["pretend"]["aim_pitch"], 5) and near(s["pretend"]["aim_size"], 10), "the Weapon tab's aim for this gun is handed to the game", s["pretend"])

    slide = [0.02, 1.33, -0.50]
    write(data, "tracks.json", {"3046": {
        "slide-rack": {"steps": 60, "keys": [{"at": 0, "pos": [0, 0, 0]}, {"at": 30, "pos": [0.01, 0, 0], "rot": [0, 20, 0]}, {"at": 60, "pos": [0, 0.02, 0]}]},
        "near-part": {"steps": 60, "keys": [{"at": 0, "pos": [0, 0, 0]}, {"at": 60, "pos": [0, 0.02, 0]}]}}})
    write(data, "hand_poser/guns/LEMI @ ready at slide.json", {"joints": {"L_IndexF1": [0, 0, 0]}})
    write(data, "hand_poser/guns/LEMI @ ready at slide @ 60.json", {"joints": {"L_IndexF1": [60, 0, 0]}})
    # 7 cm to the gun's right of the slide: outside every grip zone, inside the slide's animation zone (10 cm)
    steer(lhand=[slide[0] - 0.07, slide[1], slide[2]])
    s = until(data, lambda s: s["lspot"] == "ready at slide" and near(s["lj"][0], 18, 0.6))
    check(s["lspot"] == "ready at slide" and near(s["near"]["depth"], 0.3, 0.01) and s["near"]["move"] == "near-part", "7 cm beside the slide: in no grip zone, 0.3 deep in its animation zone (two zones, two jobs)", (s["lspot"], s.get("near")))
    check(s["pretend"]["nudged"] and near(s["pretend"]["nudge"][1], 0.006, 0.0005) and near(s["lhand_w"][1], slide[1] + 0.006, 0.0005), "the hand's way in is played by the depth: the drawn hand 6 mm up, the key at frame 18 of 60", (s["pretend"]["nudge"], s["lhand_w"][:3]))
    check(near(s["lj"][0], 18, 0.6) and s["lpose"] == "LEMI @ ready at slide", "and its fingers 18 degrees, between the key poses at the edge and in the middle", (s["lj"][0], s["lpose"]))
    depths = []
    for cm in (9, 6, 3, 1):
        steer(lhand=[slide[0] - cm / 100.0, slide[1], slide[2]])
        s = until(data, lambda s, cm=cm: near(s["near"]["depth"], 1 - cm / 10.0, 0.01))
        depths.append((s["near"]["depth"], s["pretend"]["nudge"][1], s["lj"][0]))
    check(all(near(d[0], e, 0.01) and near(d[1], 0.02 * e, 0.0005) and near(d[2], 60 * e, 0.8) for d, e in zip(depths, (0.1, 0.4, 0.7, 0.9))), "walking in from the edge: depth, the hand's shift and the fingers all rise together", depths)
    steer(lhand=[slide[0], slide[1], slide[2] + 0.07])
    s = until(data, lambda s: s["lspot"] == "ready at slide" and near(s["near"]["depth"], 0.3, 0.01))
    steer(lgrip=True)
    s = until(data, lambda s: s["pretend"]["held_row"] == "part")
    check(s["pretend"]["held_row"] == "part" and s["lspot"] == "slide", "gripping 7 cm along the slide: inside its stretched grip shape (a 5 cm ball would not reach), so ON the slide", (s["lspot"], s["pretend"]["held_row"]))
    check(not s["pretend"]["nudged"], "a hand ON the row is held, no longer nudged")
    check(s["pretend"]["held_turn"] == [10, -20, 30], "and the game is handed the row's turn with the hold", s["pretend"]["held_turn"])
    steer(pull=0.5)
    s = until(data, lambda s: near(s["part"]["p"], 0.5) and near(s["lhand_w"][0], slide[0] + 0.01))
    check(s["part"]["by"] == "hand" and near(s["lhand_w"][0], slide[0] + 0.01) and near(s["lhand_w"][2], slide[2] - 0.015), "the player pulls the slide half way: the held hand reads the rack's keys by the pull (1 cm left) and rides the slide", (s["part"], s["lhand_w"][:3]))
    check(near(s["lj"][0], 40, 0.8), "and its fingers are the rack's key poses at that pull (40 degrees)", s["lj"][0])
    steer(pull=0, lgrip=False, lhand=[-0.15, 1.25, -0.30])
    s = until(data, lambda s: not s["pretend"]["held"] and s["lspot"] == "free")

    print("  . HAND APPROACH from the app, a zone shown")
    w.say.update(puppet=True, zone="part", lg=False, move="near-part", step=30, near_dir=[-1, 0, 0])
    s = until(data, lambda s: s["pretend"]["held_row"] == "part" and near(s["near"]["depth"], 0.5, 0.01))
    check(s["puppet"] and s["lspot"] == "ready at slide" and near(s["near"]["depth"], 0.5, 0.01), "HAND APPROACH at frame 30: the app's hand is half way in")
    check(near(s["lhand_w"][0], slide[0] - 0.05) and near(s["lhand_w"][1], slide[1] + 0.01) and near(s["lhand_w"][2], slide[2]), "on the line from the side it was told, 5 cm from the middle of a 10 cm zone, 1 cm up by the key", s["lhand_w"][:3])
    check(near(s["lj"][0], 30, 0.8), "with the fingers of that depth (30 degrees)", s["lj"][0])
    w.say.update(puppet=False, zone="", move="", step=0)
    del w.say["near_dir"]
    until(data, lambda s: not s["pretend"]["held"])

    write(data, "zones_open.json", {"key": "part", "t": time.time()})
    s = until(data, lambda s: s["pretend"]["shown"] == "part")
    check(s["pretend"]["shown"] == "part" and s["pretend"]["shown_nodes"] == 2, "a row open: the game is handed its shape to draw, both nodes")
    write(data, "zones_open.json", {"key": "", "t": time.time()})
    s = until(data, lambda s: s["pretend"]["shown"] == "")
    check(s["pretend"]["shown"] == "", "no row open: nothing to draw")

    print("  . a shot: FIRE held, the kick, PLAY SLOW")
    steer(shot=1)
    s = until(data, lambda s: s["pretend"]["kicks"] > 0 and not s["pretend"]["kick_in_shot"], wait=3)
    check(s["pretend"]["kicks"] > 5 and s["fire"]["state"] == "idle", "an ordinary shot: the kick is handed over frame by frame and ends by itself", (s["pretend"]["kicks"], s["fire"]))
    w.say.update(fire=True, fire_seq=1, fire_frame=2, fire_slow=0)
    s = until(data, lambda s: s["fire"]["state"] == "armed")
    check(s["fire"]["state"] == "armed" and s["pretend"]["fires"] > 0, "FIRE: armed for the next shot (and a game with its own clip is told too)", s["fire"])
    steer(shot=2)
    s = until(data, lambda s: s["fire"]["state"] == "held")
    check(s["fire"]["state"] == "held" and near(s["fire"]["frame"], 2) and near(s["pretend"]["kick_pitch"], 7.0, 0.01) and near(s["pretend"]["kick_back"], 2.5, 0.01), "the shot is held on frame 2: the built-in kick, all of it", (s["fire"], s["pretend"]["kick_pitch"]))
    write(data, "kick.json", {"3046": {"keys": [[0, 0, 0, 0], [2, 5, 1, 10], [10, 0, 0, 0]]}})
    s = until(data, lambda s: near(s["pretend"]["kick_back"], 5.0, 0.01))
    check(near(s["pretend"]["kick_back"], 5.0, 0.01) and near(s["pretend"]["kick_pitch"], 10.0, 0.01), "kick.json for this gun: the held frame shows the new key at once")
    w.say.update(fire_frame=6)
    s = until(data, lambda s: near(s["fire"]["frame"], 6))
    check(near(s["pretend"]["kick_back"], 2.5, 0.02), "the slider moved to frame 6: half way back (2.5 cm)", s["pretend"]["kick_back"])
    w.say.update(fire=False)
    s = until(data, lambda s: s["fire"]["state"] == "idle" and not s["pretend"]["kick_in_shot"])
    check(s["fire"]["state"] == "idle" and near(s["pretend"]["kick_back"], 0, 0.01), "LET GO: the shot runs out and the gun is back")
    w.say.update(fire=True, fire_seq=2, fire_frame=0, fire_slow=10)
    until(data, lambda s: s["fire"]["state"] == "armed")
    steer(shot=3)
    s = until(data, lambda s: s["fire"]["state"] == "slow")
    t0, f0 = time.time(), s["fire"]["frame"]
    time.sleep(1.0)
    s = state(data)
    rate = (s["fire"]["frame"] - f0) / ((time.time() - t0) * 60.0)
    check(s["fire"]["state"] == "slow" and 0.07 < rate < 0.13, "PLAY SLOW at 10 %: the shot's frames run at a tenth of their pace", (s["fire"], round(rate, 3)))
    w.say.update(fire=False, fire_slow=0)

    print("  . no gun, a half-written file, the app gone")
    steer(gun=0)
    s = until(data, lambda s: s["gun"] == 0)
    check(s["gun"] == 0 and s["zones"] == [] and s["lspot"] == "empty hand" and s["lpose"] == "", "no gun out: no rows, each hand an empty hand")
    write(data, "hand_poser/guns/no gun @ empty hand.json", {"joints": {"L_IndexF1": [5, 0, 0], "R_IndexF1": [6, 0, 0]}})
    s = until(data, lambda s: s["lpose"] == "no gun @ empty hand" and s["rpose"] == "no gun @ empty hand")
    check(s["lpose"] == "no gun @ empty hand" and near(s["rj"][0], 6, 0.2), "the empty hand's own pose file, both hands")
    steer(gun=3046)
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


def part_e(work):
    print("\n--- E: the Body and Spheres tabs' files, written by this test (body.json, handzones.json, solids.json) ---")
    data = os.path.join(work, "e", "data")
    shutil.rmtree(os.path.join(work, "e"), ignore_errors=True)
    os.makedirs(data)
    out_path = os.path.join(work, "e", "pretend_out.txt")
    cmd = {"gun": 3046}

    def start():
        return subprocess.Popen([EXE, data], stdout=open(out_path, "a"), env=dict(os.environ, PRETEND_AS_VILLAGE="1"))

    def steer(**kw):
        cmd.update(kw)
        write(data, "pretend_cmd.json", cmd)

    def stop(game):
        open(os.path.join(data, "stop"), "w").close()
        try: game.wait(5)
        except subprocess.TimeoutExpired: game.kill()

    def dist(a, b): return sum((x - y) ** 2 for x, y in zip(a, b)) ** 0.5

    game = start()
    w = Words(data); w.start()
    steer()
    try:
        s = until(data, lambda s: s["gun"] == 3046 and "body" in s)
        check(s is not None and "body" in s["tabs"] and "spheres" in s["tabs"], "the game answers the Body and Spheres tabs", s and s.get("tabs"))
        check(s["body"]["file"] is False and s["body"]["arm_l"] == [1, 1, 1, 1, 1, 1] and s["handzones"]["n"] == 0 and s["solids"]["n"] == 0 and s["solids"]["push_mm"] == [0, 0],
              "no file of the three: the game's own body, no sphere, no push", (s["body"], s["handzones"], s["solids"]))

        # ---- body.json ----
        write(data, "body.json", {"joints": {"L_UpperArm": {"length": 10, "width": -5, "size": 20}, "R_Hand": {"size": 80}, "L_Thigh": {"width": 12, "size": 40}, "R_Shoulder": {"length": -7}}})
        s = until(data, lambda s: s["body"]["file"])
        b, f = s["body"], s["pretend_f"]
        check(near(b["arm_l"][1], 1.32) and near(b["arm_l"][2], 1.14) and near(b["arm_r"][5], 1.5) and near(b["arm_r"][0], 0.93) and near(b["leg_l"][0], 1.12),
              "body.json: the left upper arm 1.32 long and 1.14 thick, the right hand held to 1.5, the right shoulder 0.93, the left thigh 1.12 thick (Village's sums)", b)
        check(b["not_yet"] == 1, "... and one number no build does is counted (a leg's size)", b["not_yet"])
        check(f["body_told"] and near(f["arm_l_along"], 1.32) and near(f["arm_l_across"], 1.14) and near(f["arm_r_hand"], 1.5) and near(f["leg_l_across"], 1.12) and f["arm_l_lengths"],
              "the game was told: the same factors, and that the left arm's joints move (its arm solve must know first)", f)
        calls = f["body_calls"]
        with open(os.path.join(data, "body.json"), "w") as fh: fh.write('{"joints": {"L_UpperArm": {"length": 40, "wid')
        time.sleep(0.7)
        s = state(data)
        check(near(s["body"]["arm_l"][1], 1.32) and s["pretend_f"]["body_calls"] == calls, "a body.json caught half-written changes nothing and tells the game nothing", (s["body"]["arm_l"], s["pretend_f"]["body_calls"]))
        write(data, "body.json", {"joints": {"L_Forearm": {"length": -20}}})
        s = until(data, lambda s: near(s["body"]["arm_l"][3], 0.8))
        check(near(s["body"]["arm_l"][3], 0.8) and near(s["body"]["arm_l"][1], 1.0) and s["body"]["not_yet"] == 0, "the file written again: the forearm 0.8 long, the upper arm its own again", s["body"])
        os.remove(os.path.join(data, "body.json"))
        s = until(data, lambda s: not s["body"]["file"])
        check(not s["body"]["file"] and not s["pretend_f"]["body_told"] and s["body"]["arm_l"] == [1, 1, 1, 1, 1, 1], "body.json gone: the game is told, the body is its own again", (s["body"], s["pretend_f"]["body_told"]))

        # ---- handzones.json: the left controller at -0.15 1.25 -0.30, its index finger's tip bone starts at -0.18 1.25 -0.455 and runs ahead (-z)
        ball = {"arm": "L", "shape": 2, "x": 0.016, "y": 0, "z": 0, "len": 0, "r": 0.03}
        palm = {"arm": "R", "shape": 15, "r": 0.02, "nodes": [{"x": 0, "y": 0.01, "z": 0, "r": 0.004}]}
        write(data, "handzones.json", {"show": True, "sel": 0, "node": -1, "zones": [ball, palm]})
        s = until(data, lambda s: s["handzones"]["n"] == 3)
        hz, f = s["handzones"], s["pretend_f"]
        check(hz["n"] == 3 and hz["sel"] == 0 and hz["sel_ok"], "handzones.json: a ball on the left index tip and a sphere with a node on the right palm make three shapes; the picked one is placed", hz)
        check(dist(hz["sel_at"], [-0.18, 1.25, -0.471]) < 0.002, "the picked ball sits 16 mm along the tip bone, in the room", hz["sel_at"])
        check(f["spheres_l"] == 1 and f["spheres_r"] == 2 and dist(f["sphere_l_at"], [-0.18, 1.25, -0.471]) < 0.002 and near(f["sphere_l_r"], 0.03),
              "the game was handed them per arm: one on the left (where the state says, 3 cm), two on the right", f)
        steer(lhand=[-0.25, 1.35, -0.30])
        s = until(data, lambda s: dist(s["handzones"]["sel_at"], [-0.28, 1.35, -0.471]) < 0.002)
        check(dist(s["handzones"]["sel_at"], [-0.28, 1.35, -0.471]) < 0.002, "the hand moved 10 cm left and up: the ball went with its finger", s["handzones"]["sel_at"])
        steer(lhand=[-0.15, 1.25, -0.30])
        ball2 = dict(ball, yaw=0, pitch=90, len=0.04)
        write(data, "handzones.json", {"show": True, "sel": 0, "node": -1, "zones": [ball2]})
        s = until(data, lambda s: s["handzones"]["n"] == 1 and s["pretend_f"]["spheres_r"] == 0)
        check(s["handzones"]["n"] == 1 and s["pretend_f"]["spheres_r"] == 0, "the right palm's sphere taken out of the file: the game is told its right arm has none", (s["handzones"], s["pretend_f"]["spheres_r"]))
        write(data, "handzones.json", {"show": True, "sel": -1, "node": -1, "zones": []})
        s = until(data, lambda s: s["handzones"]["n"] == 0 and s["pretend_f"]["spheres_l"] == 0)
        check(s["handzones"]["n"] == 0 and not s["handzones"]["sel_ok"] and s["pretend_f"]["spheres_l"] == 0, "an empty list: no sphere on either hand, nothing picked", (s["handzones"], s["pretend_f"]))

        # ---- solids.json: the pretend chest is 40 cm under the head (0 1.3 0), its front is the room's -z
        chest = {"name": "chest 1", "on": "Spine_2", "x": 0, "y": 0, "z": 0.10, "len": 0, "r": 0.10, "yaw": 0, "pitch": 0}
        write(data, "solids.json", {"show": True, "sel": 0, "node": -1, "spheres": [chest]})
        s = until(data, lambda s: s["solids"]["n"] == 1)
        so = s["solids"]
        check(so["n"] == 1 and so["shapes"] == 1 and so["sel_ok"] and dist(so["sel_at"], [0, 1.3, -0.10]) < 0.002, "solids.json: a 10 cm ball 10 cm in front of the chest stands there in the room", so)
        check(so["push_mm"] == [0, 0] and not s["pretend_f"]["pushed_l"], "both hands are clear of it: nothing pushed", (so["push_mm"], s["pretend_f"]))
        steer(lhand=[0, 1.30, -0.20])               # 10 cm from the ball's middle: the hand's 3.5 cm ball is 3.5 cm inside
        s = until(data, lambda s: s["solids"]["push_mm"][0] > 1)
        f = s["pretend_f"]
        check(near(s["solids"]["push_mm"][0], 35, 1.0) and s["solids"]["push_mm"][1] == 0, "the left hand put 3.5 cm into it: pushed 35 mm, the right hand not", s["solids"]["push_mm"])
        check(f["pushed_l"] and dist(f["push_l"], [0, 0, -0.035]) < 0.002 and not f["pushed_r"], "the game was told which way: 3.5 cm straight out, ahead", f)
        check(dist(s["lhand_w"][:3], [0, 1.30, -0.235]) < 0.002, "the state draws the hand where the two only touch", s["lhand_w"][:3])
        w.say.update(puppet=True, zone="grip")       # HAND ON: the app holds the left hand on the front grip
        s = until(data, lambda s: s["pretend"]["held"] and s["solids"]["push_mm"][0] == 0)
        check(s["pretend"]["held"] and s["solids"]["push_mm"][0] == 0 and not s["pretend_f"]["pushed_l"], "a hand held on a row is not pushed (its controller still inside the ball): the game is told the push is over",
              (s["pretend"]["held"], s["solids"]["push_mm"], s["pretend_f"]["pushed_l"]))
        w.say.update(puppet=False, zone="")
        s = until(data, lambda s: not s["pretend"]["held"] and s["solids"]["push_mm"][0] > 1)
        check(s["solids"]["push_mm"][0] > 1 and s["pretend_f"]["pushed_l"], "let go: pushed again")
        steer(lhand=[-0.15, 1.25, -0.30])
        s = until(data, lambda s: s["solids"]["push_mm"][0] == 0 and not s["pretend_f"]["pushed_l"])
        check(s["solids"]["push_mm"][0] == 0 and not s["pretend_f"]["pushed_l"], "the hand taken out: no push, and the game told so")

        # ---- a sphere in the world, a player who walks, a new start
        wall = {"name": "wall", "on": "world", "wx": 0.5, "wy": 1.2, "wz": -0.5, "x": 0, "y": 0, "z": 0, "len": 0, "r": 0.05}
        write(data, "solids.json", {"show": True, "sel": 1, "node": -1, "spheres": [chest, wall]})
        s = until(data, lambda s: s["solids"]["shapes"] == 2 and s["solids"]["sel_ok"])
        so = s["solids"]
        check(so["n"] == 2 and so["world_near"] == 1 and dist(so["sel_at"], [0.5, 1.2, -0.5]) < 0.002, "a sphere made in the world at a room place stands at that place", so)
        kept = os.path.join(data, "solids_world.txt")
        for _ in range(40):
            if os.path.exists(kept): break
            time.sleep(0.05)
        lines = open(kept).read().splitlines() if os.path.exists(kept) else []
        check(len(lines) == 1 and lines[0].startswith("world\t0.5000 1.2000 -0.5000\t"), "its world place is kept in solids_world.txt, under the level's name and the place it was made at", lines)
        steer(rhand=[0.5, 1.2, -0.45])              # 5 cm from its middle: 3.5 cm inside
        s = until(data, lambda s: s["solids"]["push_mm"][1] > 1)
        check(near(s["solids"]["push_mm"][1], 35, 1.0) and dist(s["pretend_f"]["push_r"], [0, 0, 0.035]) < 0.002, "the right hand put into it is pushed out 35 mm, back toward the player", (s["solids"]["push_mm"], s["pretend_f"]["push_r"]))
        steer(room=[1, 0, 0, 0])                    # the player walked a metre to the world's +x: the room went with him
        s = until(data, lambda s: dist(s["solids"]["sel_at"], [-0.5, 1.2, -0.5]) < 0.002)
        check(dist(s["solids"]["sel_at"], [-0.5, 1.2, -0.5]) < 0.002 and s["solids"]["push_mm"][1] == 0, "the player walked a metre: the sphere stayed on its wall (a metre further left in the room), the hand is free of it",
              (s["solids"]["sel_at"], s["solids"]["push_mm"]))
        steer(room=[0, 0, 0, 90])                   # ... and turned a quarter to the left where he first stood
        s = until(data, lambda s: dist(s["solids"]["sel_at"], [0.5, 1.2, 0.5]) < 0.002)
        check(dist(s["solids"]["sel_at"], [0.5, 1.2, 0.5]) < 0.002, "the room turned a quarter: the sphere is where the world has it, now behind the player's right", s["solids"]["sel_at"])
        steer(level="")
        s = until(data, lambda s: s["solids"]["world_near"] == 0)
        check(s["solids"]["world_near"] == 0 and s["solids"]["n"] == 1, "the level not known yet: no world sphere is placed, the chest's still is", s["solids"])
        steer(level="world", room=[30, 0, 0, 0])
        s = until(data, lambda s: s["solids"]["n"] == 1 and s["solids"]["world_near"] == 0 and not s["solids"]["sel_ok"], wait=3.0)
        check(s["solids"]["world_near"] == 0 and not s["solids"]["sel_ok"], "thirty metres away it is not looked at (only places within 8 m count)", s["solids"])

        # a new start of the game, the player standing a metre on: the sphere comes back from the kept file, not from the room place
        steer(room=[1, 0, 0, 0])
        stop(game)
        time.sleep(0.5)
        os.remove(os.path.join(data, "evp_state.json"))
        game = start()
        s = until(data, lambda s: s["solids"]["sel_ok"], wait=6.0)
        check(s is not None and s["solids"]["sel_ok"] and dist(s["solids"]["sel_at"], [-0.5, 1.2, -0.5]) < 0.002, "after a new start it is on its wall again, from the kept place (not made anew where the room now is)", s and s["solids"])
        lines = open(kept).read().splitlines()
        check(len(lines) == 1, "and the kept file still has the one line", lines)
    except (KeyError, TypeError, IndexError) as e:
        check(False, "part E: the state file did not have what was asked", repr(e))
    finally:
        w.on = False
        stop(game)
    log = open(out_path).read()
    check("body.json read" in log and "body.json is gone" in log and "a world shape made at 0.5000 1.2000 -0.5000 in world" in log, "the game's own log says what was read and made", log[-400:])


# the shape's picture (ZonePicture.cs): what it says it drew, from its tag; None = no picture shown
def picture(app):
    found = [c for c in app.dump() if c["kind"] == "ZonePicture" and c["shown"]]
    if not found: return None
    c = dict(found[0])
    c.update(kv.split("=", 1) for kv in c["tag"].split(": ", 1)[-1].split() if "=" in kv)
    return c


def node_words(app): return " | ".join(c["text"] for c in app.dump() if c["shown"] and "node" in c["text"].lower())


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
    game = subprocess.Popen([EXE, data], stdout=open(os.path.join(work, "pretend_out_b.txt"), "w"), env=dict(os.environ, PRETEND_AS_VILLAGE="1"))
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
        check(not [c for c in cs if c["kind"] == "slider" and c["shown"] and c.get("right") == "ROLL RIGHT"], "a game that is not on the shared half: no hand-turn sliders shown")
        # 2027-01-01, step D: VILLAGE'S PLUGIN TAKES THE SHAPES. This pretend game answers as Village's plugin does from the build that
        # lifted the shape maths in: it says each row's "at". So the picture and the node row are there for Village too, and the
        # slide's row is written under Village's own file key ("slide").
        def press(words):
            app.click(T.one(app.dump(), kind="button", text=words)); time.sleep(0.5)
        def slide_row(): return json.load(open(os.path.join(data, "zones.json"), encoding="utf-8")).get("3046", {}).get("slide", {})
        p = picture(app)
        check(p is not None and p["shape"] == "grip" and p["nodes"] == "1" and p["made"] == "no" and p["anim"] == "no",
              "Village, a plugin that says its rows' shapes: the open row has its shape's picture (the plain ball as one node)", p and p["tag"])
        press("Add Node"); press("Add Node")
        s = until(data, lambda s: zone(s, "part")["nodes"] == 2)
        shape = slide_row()
        check(zone(s, "part")["nodes"] == 2 and len(shape.get("nodes", [])) == 2 and shape.get("links") == [[0, 1]],
              "Village: ADD NODE twice writes two linked nodes under the file's own key for the slide (\"slide\"), and the game part takes both", shape)
        check("the game has it" in node_words(app), "Village: the node row says the game has it", node_words(app)[:300])
        p = picture(app)
        check(p is not None and p["nodes"] == "2" and p["links"] == "1" and p["made"] == "yes", "Village: the picture drew the two nodes and their link", p and p["tag"])
        press("Shape: Grip Zone"); press("Add Node")
        s = until(data, lambda s: zone(s, "part")["anim"])
        check(zone(s, "part")["anim"] and len(slide_row().get("anim", [])) == 1 and "the game has it" in node_words(app),
              "Village: SHAPE: ANIMATION ZONE + ADD NODE: the row gets its grip animation zone and the game part has it", slide_row().get("anim"))
        p = picture(app)
        check(p is not None and p["shape"] == "anim" and p["anim"] == "yes" and p["other"] == "over", "Village: the picture shows the animation zone as the worked shape, the grip zone over it", p and p["tag"])
        at = zone(s, "part")
        check(at.get("onpart") is True and len(at.get("at", [])) == 3, "Village: the game part says where the row stands on its part", at)
        # and back to the plain ball, so what follows runs on the folder as it was
        press("Remove Node"); press("Shape: Animation Zone"); press("Node \u25b6"); press("Remove Node"); press("Remove Node")   # the node left stays the picked one
        s = until(data, lambda s: zone(s, "part")["nodes"] == 1 and not zone(s, "part")["anim"])
        shape = slide_row()
        check(zone(s, "part")["nodes"] == 1 and not zone(s, "part")["anim"] and "nodes" not in shape and "anim" not in shape,
              "Village: every node removed again: the row is its plain ball, in the file and in the game", shape)
        app.tab(1); time.sleep(0.8)
        old = [c["text"].lower() for c in T.many(app.dump(), kind="button") if c["text"][:1] in ("\u25cb", "\u25cf")]
        check(any("magazine in hand" in t for t in old) and any("ready at pouch" in t for t in old), "the Hand poses tab of a game on its own half keeps the spot list it had", old)
        app.tab(0); time.sleep(0.3)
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


def part_c(work):
    print("\n--- C: a game that announces itself, picked by its folder; STAY BEHIND ---")
    sys.path.insert(0, HERE)
    import evptest as T
    running = subprocess.run(["tasklist", "/FI", "IMAGENAME eq EnhancedVRPresence.exe", "/NH"], capture_output=True, text=True).stdout
    if "EnhancedVRPresence.exe" in running:
        print("SKIP  Enhanced VR Presence is open on this PC (one copy at a time): part C not run")
        return
    base = os.path.join(work, "c")
    shutil.rmtree(base, ignore_errors=True)
    data, games, setups = os.path.join(base, "my game", "evp"), os.path.join(base, "games"), os.path.join(base, "docs", "setups")
    for d in (data, games, setups, os.path.join(base, "sim")): os.makedirs(d)
    cmd = os.path.join(base, "puppet_cmd.json")
    with open(cmd, "w") as f: json.dump({"right": [0.2, 1.4, -0.4, 0, 0], "left": [-0.2, 1.2, -0.3, 0, 0], "lstick": [0, 0], "stop": 0}, f)
    env = dict(os.environ, EVP_GAMES_DIR=games)
    game = subprocess.Popen([EXE, data], stdout=open(os.path.join(base, "pretend_out.txt"), "w"), env=env)
    time.sleep(1.0)
    note = os.path.join(games, "pretend.json")
    ann = json.load(open(note, encoding="utf-8")) if os.path.exists(note) else {}
    check(ann.get("name") == "Pretend Game" and ann.get("exe") == "pretend_game" and os.path.normcase(ann.get("folder", "")) == os.path.normcase(data), "the game part announces itself: its name, its program, its folder", ann)
    app = T.App(os.path.join(base, "hook"))
    try:
        # the game is NAMED (--game): a test never lets the window follow whatever runs on this PC
        app.start(os.path.abspath(APP), game=data, setups=setups, env={"EVP_SIM_DIR": os.path.join(base, "sim"), "PUPPET_CMD": cmd, "EVP_GAMES_DIR": games})
        time.sleep(2.0)
        s = until(data, lambda s: s["gun"] == 3046, wait=6)
        check(s is not None and s["gun"] == 3046, "the window takes the announced game's folder: the game part wakes")
        cs = app.dump()
        texts = " | ".join(c["text"] for c in cs if c["shown"])
        check("Pretend Game, in play, LEMI" in texts, "the window's line names the game by the name it announced, and its gun", texts[:200])
        check(any(c["text"].lower().startswith("game: pretend game") for c in T.many(cs, kind="button")), "the GAME button names it")
        app.tab(0); time.sleep(0.5)
        cs = app.dump()
        def pic(): return picture(app)
        def client(cs): return max(c["x"] + c["w"] for c in cs if c["kind"] == "button" and c["shown"] and c["text"].lower() == "sort layout") + 10
        wide_before, tall_before = client(cs), None
        check(pic() is None, "no row open: no picture of a shape")
        app.click(T.one(cs, kind="button", has="slide, right")); time.sleep(0.6)
        s = until(data, lambda s: s["pretend"]["shown"] == "part")
        check(s["pretend"]["shown"] == "part", "its rows work as any game's: the slide's row opened")
        p, cs = pic(), app.dump()
        tuner = max((c for c in cs if c["kind"] == "panel" and c["shown"] and p and c["parent"] == p["parent"]), key=lambda c: c["h"], default=None) if p else None
        check(p is not None and p["shape"] == "grip" and p["nodes"] == "1" and p["made"] == "no" and p["picked"] == "0" and p["lit"] == "0" and p["anim"] == "no",
              "the open row has its shape's picture: the plain ball as one node, nothing picked, no animation zone", p and p["tag"])
        check(p is not None and tuner is not None and p["x"] >= tuner["x"] + tuner["w"] and p["y"] == tuner["y"] and p["h"] == tuner["h"] and client(cs) > wide_before,
              "it stands BESIDE the row's tuners, as tall as they are: the window grew wider for it, not taller", p and (p["x"], p["y"], p["w"], p["h"], client(cs), wide_before))
        app.click(T.one(app.dump(), kind="button", text="Hand On")); time.sleep(0.6)
        s = until(data, lambda s: s["pretend"]["held_row"] == "part")
        check(s["pretend"]["held_row"] == "part", "HAND ON holds the pretend hand on it")
        check(any("the stock" in c["text"].lower() for c in T.many(app.dump(), kind="button")), "a row this app was never told about (the stock) is listed, by the game's own word")
        def press(words):
            app.click(T.one(app.dump(), kind="button", text=words)); time.sleep(0.5)
        def slider(right):
            return next(c for c in app.dump() if c["kind"] == "slider" and c["shown"] and c.get("right") == right)
        app.set(slider("ROLL RIGHT"), 25); time.sleep(0.3)
        app.set(slider("SWING RIGHT"), 10); time.sleep(0.3)
        s = until(data, lambda s: zone(s, "part")["turn"] == [0, -10, 25] and s["pretend"]["held_turn"] == [0, -10, 25])
        part = json.load(open(os.path.join(data, "zones.json"), encoding="utf-8")).get("3046", {}).get("part", {})
        check((part.get("tx"), part.get("ty"), part.get("tz")) == (0, -10, 25), "the hand's ROLL and SWING sliders: zones.json gets the row's turn (swing right is the file's minus)", part)
        check(zone(s, "part")["turn"] == [0, -10, 25] and s["pretend"]["held_turn"] == [0, -10, 25], "the game takes it and the held hand is turned by it at once", (zone(s, "part")["turn"], s["pretend"]["held_turn"]))
        check(slider("ROLL RIGHT")["value"] == 25 and slider("TIP FORWARD")["value"] == 0, "the sliders show what the file has")
        press("Add Node"); press("Add Node")
        s = until(data, lambda s: zone(s, "part")["nodes"] == 2)
        zj = json.load(open(os.path.join(data, "zones.json"), encoding="utf-8"))
        shape = zj.get("3046", {}).get("part", {})
        check(zone(s, "part")["nodes"] == 2 and len(shape.get("nodes", [])) == 2 and shape.get("links") == [[0, 1]] and abs(shape["nodes"][1]["z"] - 0.03) < 1e-6,
              "ADD NODE twice: the ball becomes a node, a second one 3 cm in front, linked; the file says so and the game takes both", shape)
        p = pic()
        check(p["nodes"] == "2" and p["links"] == "1" and p["made"] == "yes" and p["picked"] == "2" and p["lit"] == "1", "the picture drew them: two nodes, one link, the picked node (2) lit", p["tag"])
        press("\u25c0 Node")
        p = pic()
        check(p["picked"] == "1" and p["lit"] == "1", "NODE back: node 1 is the lit one", p["tag"])
        press("View"); p1 = pic()
        app.click(next(c for c in app.dump() if c["kind"] == "button" and c["shown"] and c["text"] == "\u25b6")); time.sleep(0.4)
        p2 = pic()
        check(p1["view"] == "0/0" and p2["view"] == "15/0" and int(p2["drawn"]) == int(p1["drawn"]) + 1, "VIEW sets the shooter's eye, the turn button turns the picture 15 degrees (one new drawing)", (p1["view"], p2["view"]))
        time.sleep(1.5)
        check(pic()["drawn"] == p2["drawn"], "a STILL picture: nothing drawn anew in a second and a half with nothing changed", (p2["drawn"], pic()["drawn"]))
        press("Node \u25b6")
        press("Remove Node")   # the node just added is the picked one
        s = until(data, lambda s: zone(s, "part")["nodes"] == 1)
        check(zone(s, "part")["nodes"] == 1, "REMOVE NODE: one node again")
        press("Shape: Grip Zone"); press("Add Node")
        s = until(data, lambda s: zone(s, "part")["anim"])
        zj = json.load(open(os.path.join(data, "zones.json"), encoding="utf-8"))
        anim = zj.get("3046", {}).get("part", {}).get("anim", [])
        check(zone(s, "part")["anim"] and len(anim) == 1 and abs(anim[0]["r"] - 0.21) < 1e-6, "SHAPE: ANIMATION ZONE + ADD NODE: the row gets its animation zone, half as big again as the grip zone (21 cm), and the game has it", anim)
        info = " | ".join(c["text"] for c in app.dump() if c["shown"] and "node" in c["text"].lower())
        check("the game has it" in info, "the window says the game has it", info[:300])
        p = pic()
        check(p["shape"] == "anim" and p["nodes"] == "1" and p["anim"] == "yes" and p["animnodes"] == "1" and p["other"] == "over" and p["lit"] == "1",
              "the picture shows the animation zone as the worked shape, its node lit, the grip zone see-through over it", p["tag"])
        press("Shape: Animation Zone")
        p = pic()
        check(p["shape"] == "grip" and p["anim"] == "yes" and p["other"] == "behind", "SHAPE back: the grip zone worked on, the animation zone drawn behind it in its own colour", p["tag"])
        at = zone(until(data, lambda s: "at" in zone(s, "part")), "part")
        check(at.get("onpart") is True and len(at.get("at", [])) == 3, "the game says where the row stands on its part (the picture sets the animation zone's middle by it)", at)
        press("Close")
        cs = app.dump()
        check(pic() is None and client(cs) == wide_before, "the row closed: the picture goes and the window is as wide as it was", (client(cs), wide_before))
        # the Hand poses tab's spot list from the game's own rows (SpotList.ForShared)
        import re
        def spots():
            out = []
            for c in T.many(app.dump(), kind="button"):
                if c["text"][:1] in ("\u25cb", "\u25cf"):
                    out.append((re.sub(r"^[lrhamf]\d*\s\s", "", c["text"][2:].lower()).replace("\u25c0", "").strip(), c))
            return out
        def go_of(c): return next(g for g in T.many(app.dump(), kind="button", text="Go") if g["y"] == c["y"] and g["parent"] == c["parent"])
        app.tab(1); time.sleep(0.8)
        app.click(max(T.many(app.dump(), kind="button", text="Left Hand"), key=lambda c: c["y"]))   # the tab's own, not LOOK AT's; time.sleep(0.6)
        names = [n for n, c in spots()]
        want = ["free (in no zone)", "ready at magazine", "magazine", "ready at the well", "the well", "ready at slide", "slide", "ready at slide (left)", "slide (from the left)",
                "ready at front grip", "front grip", "ready at stock", "stock"]
        check(names == want, "the Hand poses tab lists the GAME's own spots for the left hand: free, then each row's way in and its spot (the stock too; the two magazines once)", names)
        here = [n for n, c in spots() if "\u25c0" in c["text"]]
        check(here == ["free (in no zone)"], "the mark stands on where the hand is: free", here)
        app.click(dict(spots())["slide"]); time.sleep(0.5)
        s = until(data, lambda s: s["lspot"] == "slide" and s.get("lspot_at") == "free")
        check(s["lspot"] == "slide" and s.get("lspot_at") == "free" and s["pretend"]["held_row"] == "", "a click on a spot SHOWS it: the game takes the slide's fingers on the hand, says the hand is really free, and holds nothing", (s["lspot"], s.get("lspot_at")))
        app.click(T.one(app.dump(), kind="button", text="Follow The Hand")); time.sleep(0.5)
        s = until(data, lambda s: s["lspot"] == "free" and "lspot_at" not in s)
        check(s["lspot"] == "free" and "lspot_at" not in s, "FOLLOW THE HAND gives the hand back")
        app.click(go_of(dict(spots())["slide (from the left)"])); time.sleep(0.8)
        s = until(data, lambda s: s["pretend"]["held_row"] == "slide-left")
        check(s["pretend"]["held_row"] == "slide-left" and s["lspot"] == "slide from the left", "GO on a row's spot: HAND ON that row, the hand is at the spot", (s["pretend"]["held_row"], s["lspot"]))
        app.tab(1); time.sleep(0.6)   # GO on a row's spot opens the Grip zones tab (so the row's tuners are at hand)
        app.click(go_of(dict(spots())["ready at front grip"])); time.sleep(0.8)
        s = until(data, lambda s: s["lspot"] == "ready at front grip")
        check(s["lspot"] == "ready at front grip", "GO on a row's way in: HAND APPROACH on that row", s["lspot"])
        app.tab(1); time.sleep(0.6)
        app.click(max(T.many(app.dump(), kind="button", text="Right Hand"), key=lambda c: c["y"]))   # the tab's own, not LOOK AT's; time.sleep(0.6)
        names = [n for n, c in spots()]
        check(names == ["on the grip", "trigger pulled"], "the gun hand: the grip and the trigger pulled (this pistol has no row for it)", names)
        app.click(max(T.many(app.dump(), kind="button", text="Left Hand"), key=lambda c: c["y"]))   # the tab's own, not LOOK AT's; time.sleep(0.3)
        app.tab(0); time.sleep(0.4)
        press("Close")

        # ---- step F: the real window's Body and Spheres tabs write the files the half reads ----
        app.tab(6); time.sleep(0.8)
        rows = [c for c in app.dump() if c["kind"] == "slider" and c["shown"] and c["enabled"] and c.get("right") in ("WIDER", "LONGER", "THICKER", "BIGGER")]
        check(len(rows) == 10, "the Body tab is open for this game (it says it answers it): its ten sliders", len(rows))
        if len(rows) == 10:
            longer = sorted((c for c in rows if c["right"] == "LONGER"), key=lambda c: (c["x"], c["y"]))
            bigger = sorted((c for c in rows if c["right"] == "BIGGER"), key=lambda c: (c["x"], c["y"]))
            app.set(longer[0], 20); time.sleep(0.3)    # upper arm length (the forearm's is below it)
            app.set(bigger[-1], -10)                   # hand size (the last of the three sizes)
            s = until(data, lambda s: s["body"]["file"] and near(max(s["body"]["arm_l"][1], s["body"]["arm_r"][1]), 1.2) and near(min(s["body"]["arm_l"][5], s["body"]["arm_r"][5]), 0.9))
            check(s["body"]["file"] and near(max(s["body"]["arm_l"][1], s["body"]["arm_r"][1]), 1.2) and near(min(s["body"]["arm_l"][5], s["body"]["arm_r"][5]), 0.9),
                  "the Body tab's sliders (upper arm 20 % longer, hand 10 % smaller) reach the half through body.json", s["body"])
            check(s["pretend_f"]["body_told"] and (near(s["pretend_f"]["arm_l_along"], 1.2) or near(s["body"]["arm_r"][1], 1.2)), "... and the game is told", s["pretend_f"])
            press("Reset The Body"); time.sleep(0.3)
            s = until(data, lambda s: s["body"]["arm_l"] == [1, 1, 1, 1, 1, 1] and s["body"]["arm_r"] == [1, 1, 1, 1, 1, 1])
            check(s["body"]["arm_l"] == [1, 1, 1, 1, 1, 1] and s["body"]["arm_r"] == [1, 1, 1, 1, 1, 1], "RESET THE BODY: the game's own body again", s["body"])
        app.tab(9); time.sleep(0.8)
        press("Index Finger"); press("Create Sphere")
        s = until(data, lambda s: s["handzones"]["n"] == 1 and s["handzones"]["sel_ok"])
        f = s["pretend_f"]
        check(s["handzones"]["n"] == 1 and s["handzones"]["sel_ok"] and f["spheres_l"] + f["spheres_r"] == 1, "the Spheres tab: CREATE SPHERE on the index finger puts one sphere on a hand of the game, picked", (s["handzones"], f))
        press("Chest"); press("Create Sphere")
        s = until(data, lambda s: s["solids"]["n"] == 1 and s["solids"]["sel_ok"])
        at = s["solids"]["sel_at"]
        check(s["solids"]["n"] == 1 and s["solids"]["sel_ok"] and abs(at[0]) < 0.01 and near(at[1], 1.3, 0.01), "... on the chest: one shape both hands stop at, standing on the pretend chest", s["solids"])
        press("World"); press("Create Sphere")
        s = until(data, lambda s: s["solids"]["world_near"] == 1 and s["solids"]["sel_ok"] and s["solids"]["n"] == 2)
        rh, at = s["rhand_w"][:3], s["solids"]["sel_at"]
        check(s["solids"]["world_near"] == 1 and s["solids"]["n"] == 2 and max(abs(a - b) for a, b in zip(rh, at)) < 0.002 and s["solids"]["push_mm"][1] == 0,
              "... in the world: it is made where the right hand is (a hand dead in its middle has no way out to choose and is left alone)", (s["solids"], rh))
        write(data, "pretend_cmd.json", {"gun": 3046, "rhand": [rh[0] + 0.03, rh[1], rh[2]]})
        s = until(data, lambda s: s["solids"]["push_mm"][1] > 1)
        check(near(s["solids"]["push_mm"][1], 65, 1.5) and s["pretend_f"]["pushed_r"], "the right hand 3 cm off its middle: pushed out the 6.5 cm to its surface", (s["solids"]["push_mm"], s["pretend_f"]))
        write(data, "pretend_cmd.json", {"gun": 3046, "rhand": rh})
        check(os.path.exists(os.path.join(data, "solids_world.txt")), "... and its world place is kept beside the app's files")
        for name in ("handzones.json", "solids.json", "body.json"):       # taken away again: the lines below this are about other things
            try: os.remove(os.path.join(data, name))
            except OSError: pass
        s = until(data, lambda s: s["solids"]["n"] == 0 and s["handzones"]["n"] == 0)
        check(s["solids"]["n"] == 0 and s["handzones"]["n"] == 0 and s["solids"]["push_mm"] == [0, 0], "the files taken away: no sphere, no push", (s["solids"], s["handzones"]))
        app.tab(0); time.sleep(0.4)
        behind_file = os.path.join(setups, "behind.txt")   # --setups X keeps the window's own files in X, never in Documents
        app.click(T.one(app.dump(), kind="button", text="Stay Behind")); time.sleep(0.8)
        texts = " | ".join(c["text"] for c in app.dump() if c["shown"])
        check(os.path.exists(behind_file) and open(behind_file).read().strip() == "1" and "staying behind the game" in texts, "STAY BEHIND: kept in its file, said in the window's line", texts[:260])
        app.click(T.one(app.dump(), kind="button", text="Stay Behind")); time.sleep(0.6)
        check(open(behind_file).read().strip() == "0", "and off again")
    finally:
        try: app.stop()
        except Exception as e: print("      (the window's close: %s)" % e)
        time.sleep(2.6)
        open(os.path.join(data, "stop"), "w").close()
        try: game.wait(5)
        except subprocess.TimeoutExpired: game.kill()


def part_d(work):
    print("\n--- D: the real window on an OLDER Village plugin (it says nothing about shapes) ---")
    sys.path.insert(0, HERE)
    import evptest as T
    stand = os.path.join(work, "stand_old")
    data = os.path.join(stand, "reframework", "data", "visceral_re8")
    shutil.rmtree(stand, ignore_errors=True)
    os.makedirs(data); os.makedirs(os.path.join(stand, "sim"))
    with open(os.path.join(stand, "re8.exe"), "w") as f: f.write("stand-in")
    cmd = os.path.join(stand, "puppet_cmd.json")
    with open(cmd, "w") as f: json.dump({"right": [0.2, 1.4, -0.4, 0, 0], "left": [-0.2, 1.2, -0.3, 0, 0], "lstick": [0, 0], "stop": 0}, f)
    mod = T.FakeMod(data)          # Village's plugin before step D: zones with no "at", "nodes" or "anim"
    mod.start()
    app = T.App(os.path.join(stand, "hook"))
    try:
        app.start(os.path.abspath(APP), game=stand, setups=stand, env={"EVP_SIM_DIR": os.path.join(stand, "sim"), "PUPPET_CMD": cmd})
        time.sleep(2.5)
        app.tab(0); time.sleep(0.5)
        app.click(T.one(app.dump(), kind="button", has="slide, right")); time.sleep(0.8)
        check(picture(app) is None, "an older Village plugin (its rows say no place): no picture of a shape it would not take")
        app.click(T.one(app.dump(), kind="button", text="Add Node")); time.sleep(0.5)
        app.click(T.one(app.dump(), kind="button", text="Add Node")); time.sleep(0.8)
        words = node_words(app)
        check("does not take it yet" in words and "the game has it" not in words, "... and the node row says so: this game's part does not take it yet", words[:300])
        check(picture(app) is None, "... still no picture after nodes were added")
    except LookupError as e:
        check(False, "the older plugin's window: a control was not found", e)
    finally:
        try: app.stop()
        except Exception as e: print("      (the window's close: %s)" % e)
        mod.stop()
        time.sleep(1.0)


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
    part_e(work)
    if "--app" in sys.argv:
        part_b(work)
        part_c(work)
        part_d(work)
    print("\n%d PASS, %d FAIL" % (sum(results), len(results) - sum(results)))
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
