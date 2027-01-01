"""live_turn.py <game id> [<row> ...] [--turn tx ty tz] [--keep] -- where a HELD hand points, row by row, on a RUNNING game.

The game must be up on the shared half with a gun in hand and say its drawn left hand's axes in the state
("lhand_fingers", "lhand_palm": unit, in the gun's own axes, +x the gun's left, y up, z forward; Silent Hill 2 from b262).
For each row of the gun in hand (or the ones named) the test speaks the app's HAND ON and prints, as plain words and
numbers: where the fingers point, where the palm faces, how far the hand ended from the hold.
--turn tx ty tz   the row's turn is first written to zones.json for this gun, as the app's three sliders do (the file's own
                  numbers: degrees about the gun's x y z). zones.json is put back as it was afterwards, unless --keep.
For setting a game part's first numbers per row by measurement, and for proving what the sliders do. 2027-01-01.
Read this header; do not run it with --help."""
import json, os, shutil, sys, time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import half_test as H
import live_test as L

WORDS = [("left", "right"), ("up", "down"), ("forward", "back")]


def words(v):
    """a unit direction in the gun's axes, said by its biggest parts"""
    parts = sorted(((abs(x), WORDS[i][0 if x >= 0 else 1]) for i, x in enumerate(v)), reverse=True)
    return " + ".join("%s %.2f" % (w, a) for a, w in parts if a >= 0.25) or "nowhere"


def main():
    args = sys.argv[1:]
    if not args:
        print(__doc__); return 2
    keep = "--keep" in args
    if keep: args.remove("--keep")
    turn = None
    if "--turn" in args:
        i = args.index("--turn")
        turn = [float(x) for x in args[i + 1:i + 4]]
        del args[i:i + 4]
    info = L.announced(args[0])
    data = info["folder"]
    zfile, zback = os.path.join(data, "zones.json"), os.path.join(data, "zones.json.live-turn-before")
    had = os.path.exists(zfile)
    w = H.Words(data)
    w.start()
    try:
        s = H.until(data, lambda s: s.get("half") == 2 and s.get("gun") and time.time() - os.path.getmtime(os.path.join(data, "evp_state.json")) < 1.0, wait=8)
        if not s or not s.get("gun"):
            print("no answer from the game, or no gun in hand"); return 1
        rows = args[1:] or [z["id"] for z in s["zones"]]
        print("%s, gun %s (%s); rows: %s" % (info["name"], s["gun"], s["gunname"], ", ".join(z["id"] for z in s["zones"])))
        if turn is not None:
            if had: shutil.copyfile(zfile, zback)
            all_ = json.load(open(zfile, encoding="utf-8")) if had else {}
            for row in rows:
                all_.setdefault(str(s["gun"]), {}).setdefault(row, {}).update(tx=turn[0], ty=turn[1], tz=turn[2])
            with open(zfile, "w", encoding="utf-8") as f: json.dump(all_, f)
            H.until(data, lambda t: all(z.get("turn") == turn for z in t["zones"] if z["id"] in rows), wait=4)
        for row in rows:
            w.say.update(puppet=True, zone=row, lg=True, move="", step=0)
            t = H.until(data, lambda t: t.get("puppet") and t.get("zone") == row and t.get("held_off_cm", [-1, -1])[0] >= 0, wait=4)
            time.sleep(1.0)
            t = H.state(data) or t
            z = next((z for z in t["zones"] if z["id"] == row), {})
            if t.get("held_off_cm", [-1, -1])[0] < 0 or "lhand_palm" not in t:
                print("  %-8s not held by the left hand (spot %r%s)" % (row, t.get("lspot"), ", the right hand is not placed" if t.get("right_not_placed") else ""))
                continue
            print("  %-8s turn %s  fingers %-34s palm %-34s %.1f cm off   fingers %s palm %s" % (row, z.get("turn"), words(t["lhand_fingers"]), words(t["lhand_palm"]),
                  t["held_off_cm"][0], t["lhand_fingers"], t["lhand_palm"]))
            w.say.update(puppet=False, zone="", lg=False)
            time.sleep(0.8)
    finally:
        w.say.update(puppet=False, zone="", lg=False)
        time.sleep(0.7)
        w.on = False
        if turn is not None and not keep:
            if had: shutil.move(zback, zfile)
            elif os.path.exists(zfile): os.remove(zfile)
    return 0


if __name__ == "__main__":
    sys.exit(main())
