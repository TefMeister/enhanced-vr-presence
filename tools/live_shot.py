"""live_shot.py <game id> --shoot "<command line that fires ONE shot>" -- the Timings tab's words on a RUNNING game.

The game must be up on the shared half with a loaded gun in hand, use the half's own shot clock (Half::UseShotClock) and
tell it of every shot (Half::Shot). The command is the game's own way to pull the trigger with nobody there (Silent
Hill 2 on the pretend headset:  --shoot "python <its repo>/dev-archive/tools/sim/press.py rt 0.2").
The test speaks the app's words (evp.json) and reads the state:
    the game answers the Timings tab; FIRE arms the next shot; the shot is HELD on the frame said, with that frame's kick
    (kick.json's keys for the gun, else the built-in); the slider to another frame; LET GO runs it out; an ordinary shot
    runs and ends by itself. Where the game says how far the drawn gun hand is from its controller ("rhand_off_cm":
    left / up / forward cm in the gun's axes), the kick is checked ON THE HAND, not only in the words.
Rounds are spent: three to five shots. Nothing is written but evp.json. 2027-01-01. Read this header; do not run it with --help."""
import math, os, shlex, subprocess, sys, threading, time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import half_test as H
import live_test as L

OFF_EPS_CM = 0.5


def main():
    args = sys.argv[1:]
    if len(args) < 3 or "--shoot" not in args:
        print(__doc__); return 2
    shoot = shlex.split(args[args.index("--shoot") + 1], posix=False)
    info = L.announced(args[0])
    data = info["folder"]
    w = H.Words(data)
    w.start()

    def pull():
        subprocess.run(shoot, capture_output=True, timeout=30)

    def off_ok(s, back, up):
        o = s.get("rhand_off_cm")
        return o is None or (abs(o[2] + back) < OFF_EPS_CM and abs(o[1] - up) < OFF_EPS_CM and abs(o[0]) < OFF_EPS_CM)

    try:
        s = H.until(data, lambda s: s.get("half") == 2 and s.get("gun") and time.time() - os.path.getmtime(os.path.join(data, "evp_state.json")) < 1.0, wait=8)
        if not s or not s.get("gun"):
            print("no answer from the game, or no gun in hand"); return 1
        print("\n--- the Timings tab's words spoken to the running game (%s, %s) ---" % (info["name"], s["gunname"]))
        H.check("timings" in s["tabs"] and "fire" in s, "the game answers the Timings tab", s["tabs"])
        hand = "rhand_off_cm" in s
        if not hand: print("      (the game does not say its gun hand's offset: the kick is checked in the words only)")
        rest = s.get("rhand_off_cm", [0, 0, 0])
        def muzzle_up(s):      # how far the gun's forward points up, in the room (its y): gun_w = place + turn x y z w, forward = the gun's +z
            x, y, z, q = s["gun_w"][3:7]
            return 2 * (y * z - q * x)
        up0 = muzzle_up(s)
        H.check(s["fire"]["state"] == "idle" and max(abs(x) for x in rest) < OFF_EPS_CM, "no shot running: idle, the gun hand where its controller has it", (s["fire"], rest))
        w.say.update(fire=True, fire_seq=int(time.time()) % 100000 + 1, fire_frame=2, fire_slow=0)
        s = H.until(data, lambda s: s["fire"]["state"] == "armed")
        H.check(s["fire"]["state"] == "armed", "FIRE: armed for the next shot", s["fire"])
        pull()
        s = H.until(data, lambda s: s["fire"]["state"] == "held", wait=5)
        if s["fire"]["state"] == "armed": print("      (still armed after the pull: NO SHOT CAME. Is the gun loaded, and does the command fire it?)")
        time.sleep(0.5)
        s = H.state(data) or s
        k = s.get("kick", {})
        H.check(s["fire"]["state"] == "held" and abs(s["fire"]["frame"] - 2) < 0.01 and k.get("back", 0) > 0.2, "the shot is HELD on frame 2, with that frame's kick (%.1f cm back, %.1f up, muzzle %.1f degrees up)" % (k.get("back", 0), k.get("up", 0), k.get("pitch", 0)), (s["fire"], k))
        if hand:
            H.check(off_ok(s, k["back"], k["up"]), "and the drawn gun hand IS there: %s cm left / up / forward of its controller" % s["rhand_off_cm"], (s["rhand_off_cm"], k))
        rise = math.degrees(math.asin(max(-1, min(1, muzzle_up(s))))) - math.degrees(math.asin(max(-1, min(1, up0))))
        H.check(abs(rise - k.get("pitch", 0)) < 1.5, "the muzzle is UP by the kick's angle (the gun's forward rose %.1f degrees)" % rise, (up0, muzzle_up(s)))
        back2 = k.get("back", 0)
        w.say.update(fire_frame=6)
        s = H.until(data, lambda s: abs(s["fire"]["frame"] - 6) < 0.01)
        time.sleep(0.5)
        s = H.state(data) or s
        k = s.get("kick", {})
        H.check(abs(s["fire"]["frame"] - 6) < 0.01 and 0 <= k.get("back", -1) < back2 and off_ok(s, k["back"], k["up"]), "the slider to frame 6: the kick on its way back (%.2f cm)%s" % (k.get("back", 0), ", the hand with it" if hand else ""), (s["fire"], k, s.get("rhand_off_cm")))
        w.say.update(fire=False)
        s = H.until(data, lambda s: s["fire"]["state"] == "idle" and s.get("kick", {}).get("back", 0) == 0)
        time.sleep(0.5)
        s = H.state(data) or s
        H.check(s["fire"]["state"] == "idle" and off_ok(s, 0, 0), "LET GO: the shot runs out, the gun hand is back at its controller", (s["fire"], s.get("rhand_off_cm")))
        # an ordinary shot: watched while it runs
        # (the state is written a few times a second and a kick is over in a sixth of one: up to three shots until a look catches it.
        # The state's hand offset is from the solve one frame BEFORE its kick words: a state written on a shot's very first frame
        # says the kick and a hand still at rest, so where the game says the hand, a look only counts once the hand has moved)
        seen, shots = [], 0
        while (not seen or (hand and min(f for _, f in seen) > -0.2)) and shots < 3:
            shots += 1
            t0 = time.time()
            th = threading.Thread(target=pull); th.start()
            while time.time() - t0 < 3.0:
                t = H.state(data)
                if t and t.get("kick", {}).get("back", 0) > 0.05: seen.append((t["kick"]["back"], (t.get("rhand_off_cm") or [0, 0, 0])[2]))
                time.sleep(0.02)
            th.join()
        s = H.state(data)
        H.check(len(seen) >= 1 and s["fire"]["state"] == "idle" and off_ok(s, 0, 0), "an ordinary shot: the kick shows (%d looks caught it, furthest %.1f cm) and ends by itself" % (len(seen), max([b for b, _ in seen] or [0])), seen[:6])
        if hand and seen:
            H.check(min(f for _, f in seen) < -0.2, "and the gun hand went back with it (%.1f cm at the most)" % -min(f for _, f in seen), seen[:6])
        w.say.update(fire=True, fire_seq=int(time.time()) % 100000 + 7, fire_frame=0, fire_slow=10)
        H.until(data, lambda s: s["fire"]["state"] == "armed")
        pull()
        s = H.until(data, lambda s: s["fire"]["state"] == "slow", wait=5)
        a = (time.time(), s["fire"]["frame"])
        time.sleep(1.0)
        s = H.state(data)
        rate = (s["fire"]["frame"] - a[1]) / ((time.time() - a[0]) * 60.0)
        H.check(s["fire"]["state"] == "slow" and 0.06 < rate < 0.14, "PLAY SLOW at 10 %%: the shot's frames run at a tenth of their pace (%.2f)" % rate, (s["fire"], round(rate, 3)))
    finally:
        w.say.update(fire=False, fire_slow=0)
        time.sleep(0.8)
        w.on = False
    print("\n%d PASS, %d FAIL" % (sum(H.results), len(H.results) - sum(H.results)))
    return 0 if all(H.results) else 1


if __name__ == "__main__":
    sys.exit(main())
