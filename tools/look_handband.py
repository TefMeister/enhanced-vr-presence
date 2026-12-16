"""look_handband.py -- a look-test of the hand band (RE8-154) with NO game: a stand-in game folder, a stand-in state file
rewritten five times a second, the app started quiet with its saves sent to the test folder (--setups), its buttons
pressed by messages only (never the real mouse or keyboard, never brought to the front). Takes pictures and prints what
tracks.json holds after a slider was moved.

    python look_handband.py <test folder> <evpdrive.py's folder> [part]

"part" = a part's move (the LEMI's slide row) instead of the magazine's.
"""
import ctypes, json, os, subprocess, sys, threading, time
from ctypes import wintypes

test, sim = os.path.abspath(sys.argv[1]), sys.argv[2]
part = len(sys.argv) > 3 and sys.argv[3] == "part"
sys.path.insert(0, sim)
import evpdrive as E

here = os.path.dirname(os.path.abspath(__file__))
exe = os.path.join(here, "..", "dist", "EnhancedVRPresence.exe")
game = os.path.join(test, "game")
data = os.path.join(game, "reframework", "data", "visceral_re8")
os.makedirs(data, exist_ok=True)
open(os.path.join(game, "re8.exe"), "w").write("stand-in")
for f in ("evp.json", "tracks.json", "evp_state.json", "zones_open.json"):
    try: os.remove(os.path.join(data, f))
    except OSError: pass

stop = False
def state():
    while not stop:
        s = {"gun": 3046, "gunname": "LEMI", "puppet": True, "hands": True, "mag": 2, "lspot": "slide" if part else "magazine in hand",
             "zone": "part" if part else "",
             "zones": [{"id": "part", "w": [0, 1.4, 0.3], "r": 0.06, "fitted": True}],
             "part": {"ok": True, "joint": "Slide", "p": 0.0, "by": "app"},
             "partmoves": [{"row": "part", "move": "rack", "title": "Slide rack", "steps": 60}]}
        tmp = os.path.join(data, "evp_state.json.tmp")
        open(tmp, "w").write(json.dumps(s))
        try: os.replace(tmp, os.path.join(data, "evp_state.json"))
        except OSError: pass          # the app was reading it: the next write is 0.2 s away
        time.sleep(0.2)
threading.Thread(target=state, daemon=True).start()

if E.window():
    print("the app is already open: close it first (this test starts its own copy)"); sys.exit(1)
p = subprocess.Popen([exe, "--game", game, "--quiet", "--setups", test])
for _ in range(50):
    time.sleep(0.2)
    if E.window(): break
time.sleep(1.5)
u = ctypes.windll.user32
def sliders():   # the band's six: the only wordless controls about 196 wide and 44 tall (more with the screen's scaling)
    out = []
    for h, cls, text in E.controls():
        r = wintypes.RECT(); u.GetWindowRect(h, ctypes.byref(r))
        w, ht = r.right - r.left, r.bottom - r.top
        if ht and abs(w / ht - 196 / 44) < 0.03 and text == "" and u.IsWindowVisible(h): out.append((r.top, r.left, h))
    return [h for _, _, h in sorted(out)]
def press(h, part_of_width):          # 0 = the left end, 1 = the right end
    r = wintypes.RECT(); u.GetWindowRect(h, ctypes.byref(r))
    lp = (((r.bottom - r.top) // 2) << 16) | int((r.right - r.left) * part_of_width)
    u.PostMessageW(h, 0x0201, 1, lp); time.sleep(0.05); u.PostMessageW(h, 0x0202, 0, lp); time.sleep(0.5)

try:
    E.shot(os.path.join(test, "1-nothing-held.png"))
    if part:
        E.click("Grip zones"); time.sleep(0.6)
        row = [t for _, _, t in E.controls() if t.lower().startswith("slide") or "slide, right" in t.lower()]
        print("zone rows:", row[:4])
        E.click(row[0]); time.sleep(0.8)
        E.click("HAND ON"); time.sleep(1.0)
    else:
        E.click("Magazine insert"); time.sleep(1.0)
    for _ in range(10): E.click("step on"); time.sleep(0.05)
    time.sleep(0.6)
    E.shot(os.path.join(test, "2-on-frame-10.png"))
    s = sliders()
    if len(s) != 6:
        for h, cls, text in E.controls():
            r = wintypes.RECT(); u.GetWindowRect(h, ctypes.byref(r))
            if text == "" and u.IsWindowVisible(h): print("  wordless", cls[:30], r.right - r.left, r.bottom - r.top)
    print("sliders found:", len(s))
    if len(s) == 6:
        press(s[1], 0.75)                     # down / up, right of the middle
        if part: press(s[5], 0.4)             # roll, left of the middle
        time.sleep(0.8)
    E.shot(os.path.join(test, "3-after-a-slider.png"))
    try: print("tracks.json:", open(os.path.join(data, "tracks.json")).read())
    except OSError as e: print("no tracks.json:", e)
except Exception as e:
    print("STOPPED:", e)
stop = True
u.PostMessageW(E.window(), 0x0010, 0, 0)
try: p.wait(8)
except subprocess.TimeoutExpired: p.kill()
print("saves written under the test folder:", os.path.isdir(os.path.join(test, "setups")))
