"""live_weapon.py -- the Weapon tab and the hand band's weapon target against the running game (TEST-LIST EVP-T-233..239,
114..119): each slider put on a value, the gun's place and turn read from the mod's state before and after, and the move
judged in the PLAYER's own right / up / ahead: right must be right, up must be up, bigger bigger.

    python live_weapon.py <hook folder> [band]
The app must be running with --testhook <hook folder>, the game in play with a gun in hand, the robot holding it still.
"""
import json, math, os, sys, time
import evptest as T, live as L

ROWS = [  # name, slider's right word, value in the slider's own units (tenths), what must happen
    ("aim down/up", "UP", 100, "muzzle_up", 10.0),
    ("aim left/right", "RIGHT", 100, "muzzle_right", 10.0),
    ("roll left/right", "RIGHT", 100, "top_right", 10.0),
    ("move back/forward", "FORWARD", 30, "pos_muzzle", 3.0),
    ("move down/up", "UP", 30, "pos_up", 3.0),
    ("move left/right", "RIGHT", 30, "pos_right", 3.0),
]


def pose(s):
    g = s["gun_w"]; h = s["rhand_w"]
    return list(g[:7]) + list(h[:7])


def measure(app, slider, value, base=None):
    """put the slider on value; returns the gun's pose (7) + right hand's (7), settled"""
    app.set(slider, value)
    return L.settle(pose, n=4, skip=3)


def judge(kind, p0, p1, s):
    a = L.axes(s)
    q0, q1 = p0[3:7], p1[3:7]
    n = math.sqrt(sum(x * x for x in q0)); q0 = [x / n for x in q0]
    n = math.sqrt(sum(x * x for x in q1)); q1 = [x / n for x in q1]
    # the gun's own axes before, in the world
    left0, up0, muz0 = L.rot(q0, [1, 0, 0]), L.rot(q0, [0, 1, 0]), L.rot(q0, [0, 0, 1])
    muz1, up1 = L.rot(q1, [0, 0, 1]), L.rot(q1, [0, 1, 0])
    dq = L.qmul(q1, L.qinv(q0))
    turned = L.angle_deg(dq)
    # the hand's own move is taken off (the robot wobbles 2 mm)
    dp = L.sub(L.sub(p1[:3], p0[:3]), L.sub(p1[7:10], p0[7:10]))
    right0 = L.mul(left0, -1)                       # the gun's own right
    out = {"turned_deg": round(turned, 2), "moved_mm": [round(L.along(dp, right0) * 1000, 1), round(L.along(dp, up0) * 1000, 1), round(L.along(dp, muz0) * 1000, 1)]}
    if kind == "muzzle_up": out["got"] = round(math.degrees(math.asin(max(-1, min(1, L.along(muz1, up0))))), 2)
    elif kind == "muzzle_right": out["got"] = round(math.degrees(math.asin(max(-1, min(1, L.along(muz1, right0))))), 2)
    elif kind == "top_right": out["got"] = round(math.degrees(math.asin(max(-1, min(1, L.along(up1, right0))))), 2)
    elif kind == "pos_muzzle": out["got"] = round(L.along(dp, muz0) * 100, 2)
    elif kind == "pos_up": out["got"] = round(L.along(dp, up0) * 100, 2)
    elif kind == "pos_right": out["got"] = round(L.along(dp, right0) * 100, 2)
    out["gun_right_vs_player_right"] = round(L.along(right0, a["right"]), 2)
    return out


if __name__ == "__main__":
    app = T.App(sys.argv[1]).attach()
    app.tab(2); time.sleep(0.6)
    cs = app.dump()
    sliders = sorted([c for c in T.many(cs, kind="slider") if c.get("right") in ("UP", "RIGHT", "FORWARD", "BIGGER") and c["hi"] in (450, 100, 500)], key=lambda c: c["y"])
    sliders = [c for c in sliders if c["w"] > 600]
    print("weapon sliders found:", [(c.get("left"), c.get("right"), c["lo"], c["hi"], c["value"]) for c in sliders])
    was = [c["value"] for c in sliders]
    s = L.state()
    print("gun", s["gunname"], "| zones.json aim before:", json.dumps(L.read(os.path.join(L.DATA, "zones.json")).get(str(s["gun"]), {}).get("aim")))
    for i, (name, word, val, kind, want) in enumerate(ROWS):
        c = sliders[i]
        assert c.get("right") == word, (name, c.get("right"))
        p0 = measure(app, c, 0)
        s0 = L.state()
        pp = measure(app, c, val)
        rp = judge(kind, p0, pp, s0)
        pm = measure(app, c, -val)
        rm = judge(kind, p0, pm, s0)
        measure(app, c, was[i])
        ok = abs(rp["got"] - want) < max(0.6, 0.15 * want) and abs(rm["got"] + want) < max(0.6, 0.15 * want)
        print("%-18s +%s -> %+.2f   -%s -> %+.2f   (want %+.1f / %+.1f)   turned %.1f / %.1f deg, moved(mm R,U,F) %s / %s   %s" % (
            name, val / 10.0, rp["got"], val / 10.0, rm["got"], want, -want, rp["turned_deg"], rm["turned_deg"], rp["moved_mm"], rm["moved_mm"], "PASS" if ok else "FAIL"))
    print("gun's right against the player's right:", rp["gun_right_vs_player_right"])
    print("zones.json aim after:", json.dumps(L.read(os.path.join(L.DATA, "zones.json")).get(str(s["gun"]), {}).get("aim")))
