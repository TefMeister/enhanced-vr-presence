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
    check(s["tabs"] == ["zones", "poses", "weapon", "timings", "freeze"], "the tabs are the ones the game says it answers", s["tabs"])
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
        app.click(T.one(cs, kind="button", has="slide, right")); time.sleep(0.6)
        s = until(data, lambda s: s["pretend"]["shown"] == "part")
        check(s["pretend"]["shown"] == "part", "its rows work as any game's: the slide's row opened")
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
        part_c(work)
    print("\n%d PASS, %d FAIL" % (sum(results), len(results) - sum(results)))
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
