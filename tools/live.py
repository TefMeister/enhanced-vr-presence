"""live.py -- the every-control test against the running game (docs/TEST-LIST.md step 3, 2026-12-26): small helpers.

    import live as L
    s = L.state()                    the mod's evp_state.json, fresh (waits for a new write)
    L.settle(key_fn)                 the average of a few fresh readings of key_fn(state) (a list of numbers)
    L.axes(s)                        the player's own right / up / ahead in the world (from the gun's line and the hands), unit vectors
    L.gun_axes(s)                    the gun's own left (+x), up (+y), muzzle (+z) in the world
    L.along(v, axis)                 v . axis
    L.rot(q, v), L.qmul, L.qinv      quaternions as the state file has them (x y z w)
    L.log_since(mark) / L.log_mark() the REFramework log's new lines with "visceral-re8"
Everything here only READS the game's files. The app is driven through evptest (its test hook).
"""
import json, math, os, time

GAME = r"C:\Steam\steamapps\common\Resident Evil Village BIOHAZARD VILLAGE"
DATA = os.path.join(GAME, "reframework", "data", "visceral_re8")
STATE = os.path.join(DATA, "evp_state.json")
LOG = os.path.join(GAME, "re2_framework_log.txt")


def read(path=STATE, tries=40):
    for _ in range(tries):
        try:
            with open(path, encoding="utf-8") as f:
                return json.load(f)
        except (OSError, ValueError):
            time.sleep(0.02)
    raise RuntimeError("could not read " + path)


def state(fresh=True, wait=3.0):
    """the state file after its NEXT write (so a change made just now is in it)"""
    if not fresh: return read()
    try: t0 = os.path.getmtime(STATE)
    except OSError: t0 = 0
    end = time.time() + wait
    while time.time() < end:
        try:
            if os.path.getmtime(STATE) != t0:
                time.sleep(0.03)
                return read()
        except OSError: pass
        time.sleep(0.02)
    raise RuntimeError("the state file is not being written (the game is not in play, or the app is not there)")


def settle(fn, n=3, skip=2):
    """skip a couple of writes (the change lands), then the mean of n fresh readings of fn(state)"""
    for _ in range(skip): state()
    rows = [fn(state()) for _ in range(n)]
    return [sum(r[i] for r in rows) / len(rows) for i in range(len(rows[0]))]


def sub(a, b): return [a[i] - b[i] for i in range(3)]
def add(a, b): return [a[i] + b[i] for i in range(3)]
def mul(a, k): return [a[i] * k for i in range(3)]
def dot(a, b): return sum(a[i] * b[i] for i in range(3))
def cross(a, b): return [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]]
def norm(a): return math.sqrt(dot(a, a))
def unit(a):
    n = norm(a)
    return [x / n for x in a] if n > 1e-12 else [0.0, 0.0, 0.0]
def along(v, axis): return dot(v, axis)


def rot(q, v):
    x, y, z, w = q
    t = [2 * (y * v[2] - z * v[1]), 2 * (z * v[0] - x * v[2]), 2 * (x * v[1] - y * v[0])]
    return [v[0] + w * t[0] + (y * t[2] - z * t[1]), v[1] + w * t[1] + (z * t[0] - x * t[2]), v[2] + w * t[2] + (x * t[1] - y * t[0])]
def qinv(q): return [-q[0], -q[1], -q[2], q[3]]
def qmul(a, b):
    ax, ay, az, aw = a; bx, by, bz, bw = b
    return [aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx, aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz]
def angle_deg(q):
    w = max(-1.0, min(1.0, abs(q[3])))
    return math.degrees(2 * math.acos(w))


def gun_axes(s):
    q = s["gun_w"][3:7]
    return {"left": rot(q, [1, 0, 0]), "up": rot(q, [0, 1, 0]), "muzzle": rot(q, [0, 0, 1])}


def axes(s):
    """the PLAYER's right, up and ahead in the world: up is the world's, ahead is the view's line made level, right from the
    two (checked against the hands: the right hand must be to the right of the left one)"""
    up = [0.0, 1.0, 0.0]
    q = s["cam_w"][3:7]
    ahead = rot(q, [0, 0, -1])                      # the camera looks down its own -z (RE Engine)
    ahead = unit([ahead[0], 0.0, ahead[2]])
    right = unit(cross(ahead, up))
    return {"right": right, "up": up, "ahead": ahead}


def log_mark():
    try: return os.path.getsize(LOG)
    except OSError: return 0
def log_since(mark, has="visceral-re8"):
    try:
        with open(LOG, "rb") as f:
            f.seek(mark)
            text = f.read().decode("utf-8", "replace")
    except OSError: return []
    return [l.strip() for l in text.splitlines() if has in l]
