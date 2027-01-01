"""live_pull.py <game id> -- the app's pull of a row's PART (the Moves band's slider) on a RUNNING game.

The game must be up on the shared half (gamehalf/evp_half.h), have announced itself, and have a GUN IN HAND; nobody
using Enhanced VR Presence on it. For every row of the gun in hand that has a move, the test speaks the app's words
(evp.json: the hand on the row, the row's move, the slider at 0, half way, the end, 0 again) and reads the state:
    the game says the part is pulled BY THE APP and how far (state "part": by "app", p = step / steps);
    where the row's zone is in the room at each step, so how far the part carried it (cm, and along which of the gun's
    axes): a row that rides its part moves with it; a part that turns about its own middle does not move the row, and
    a game may draw a part in two places only (both said, neither is a fail);
    the hand the game holds on the row stays on its hold the whole way (state "held_off_cm", where the game says it);
    the slider back at 0 and the hand let go: the part is the game's own again.
Nothing is written but evp.json. 2027-01-01. Read this header; do not run it with --help."""
import math, os, sys, time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import half_test as H
import live_test as L

HELD_OFF_MAX_CM = 2.0


def turned_back(q, v):      # a room direction into the gun's own axes (q = the gun's turn x y z w)
    x, y, z, w = -q[0], -q[1], -q[2], q[3]
    tx, ty, tz = 2 * (y * v[2] - z * v[1]), 2 * (z * v[0] - x * v[2]), 2 * (x * v[1] - y * v[0])
    return [v[0] + w * tx + (y * tz - z * ty), v[1] + w * ty + (z * tx - x * tz), v[2] + w * tz + (x * ty - y * tx)]


def in_gun(s, row):         # the row's middle in the gun's own axes, metres (the gun may drift in the room between two looks)
    z = next(z for z in s["zones"] if z["id"] == row)
    g = s["gun_w"]
    return turned_back(g[3:7], [z["w"][i] - g[i] for i in range(3)])


def main():
    args = sys.argv[1:]
    if not args:
        print(__doc__); return 2
    info = L.announced(args[0])
    data = info["folder"]
    w = H.Words(data)
    w.start()
    try:
        s = H.until(data, lambda s: s.get("half") == 2 and s.get("gun") and time.time() - os.path.getmtime(os.path.join(data, "evp_state.json")) < 1.0, wait=8)
        if not s or not s.get("gun"):
            print("no answer from the game, or no gun in hand"); return 1
        moves = s.get("partmoves", [])
        print("\n--- the app's pull of a part, spoken to the running game (%s, %s) ---" % (info["name"], s["gunname"]))
        H.check(len(moves) >= 1, "the gun has rows with a move: %s" % ", ".join("%s (%s)" % (m["row"], m["move"]) for m in moves), s.get("partmoves"))
        steps = s.get("steps", 60)
        for m in moves:
            row, move = m["row"], m["move"]
            at = {}
            worst_off = 0.0
            said_off = False
            beyond = 0.0
            for step in (0, steps // 2, steps, 0):
                w.say.update(puppet=True, zone=row, lg=True, move=move, step=step)
                want = step / float(steps)
                t = H.until(data, lambda t: t.get("zone") == row and t.get("move") == move and abs(t.get("part", {}).get("p", -1) - want) < 0.02 and (step == 0 or t["part"].get("by") == "app"), wait=4)
                time.sleep(0.6)
                t = H.state(data) or t
                p = t.get("part", {})
                if step:
                    H.check(abs(p.get("p", -1) - want) < 0.02 and p.get("by") == "app", "'%s', the slider at %d of %d: the game says its part %s is pulled %.2f by the app" % (row, step, steps, p.get("joint"), p.get("p", -1)), p)
                else:
                    H.check(abs(p.get("p", -1)) < 0.02, "'%s', the slider at 0: the part %s is home" % (row, p.get("joint")), p)
                if "gun_w" in t:
                    at.setdefault(step, in_gun(t, row))
                off = t.get("held_off_cm")
                if off is not None and not t.get("right_not_placed"):
                    reach = t.get("held_reach") or [0, 0]       # a game may say it: over 1 = the hold is beyond that arm as the player stands
                    for i in range(2):
                        if off[i] >= 0 and reach[i] > 1.0:
                            beyond = max(beyond, reach[i])
                        elif off[i] >= 0:
                            said_off = True
                            worst_off = max(worst_off, off[i])
            if steps in at and 0 in at:
                d = [(at[steps][i] - at[0][i]) * 100 for i in range(3)]
                h = [(at[steps // 2][i] - at[0][i]) * 100 for i in range(3)]
                far = math.sqrt(sum(x * x for x in d))
                print("      (the row's zone at the full pull: %.1f cm from home = %.1f left / %.1f up / %.1f forward in the gun's axes; half way %.1f cm%s)" % (
                    far, d[0], d[1], d[2], math.sqrt(sum(x * x for x in h)), "" if far > 0.3 else ": the row does not ride this pull (a part that turns about its own middle, or one the game does not move)"))
            if said_off:
                H.check(worst_off <= HELD_OFF_MAX_CM, "'%s': the held hand stayed on its hold the whole way (%.1f cm off at the most)" % (row, worst_off), worst_off)
            elif beyond:
                print("      ('%s': the hold is %.2f arm lengths from that shoulder, beyond the arm as the player stands now: the hand's place is not judged here)" % (row, beyond))
            else:
                print("      ('%s': the game does not place a hand on this row, or does not say how far off it is)" % row)
        w.say.update(puppet=False, zone="", lg=False, move="", step=0)
        t = H.until(data, lambda t: not t.get("puppet") and t.get("part", {}).get("by") != "app" and abs(t.get("part", {}).get("p", 0)) < 0.02)
        H.check(not t.get("puppet") and t.get("part", {}).get("by") != "app" and abs(t.get("part", {}).get("p", 0)) < 0.02, "let go: no part is pulled by the app any more", t.get("part"))
    finally:
        w.say.update(puppet=False, zone="", lg=False, move="", step=0)
        time.sleep(0.8)
        w.on = False
    print("\n%d PASS, %d FAIL" % (sum(H.results), len(H.results) - sum(H.results)))
    return 0 if all(H.results) else 1


if __name__ == "__main__":
    sys.exit(main())
