"""alone_test.py -- THE APP ALONE (docs/TEST-LIST.md step 2, 2026-12-26): every button pressed, every slider put on both ends
and the middle, every tick box ticked and unticked, on a STAND-IN game folder with a stand-in for the game's part
(evptest.FakeMod). Through the app's test hook only: never the real mouse or keyboard, never the real game's files.
Checksums of the real places before and after prove it.

    python alone_test.py <work folder> [--only <tab numbers, comma apart>]

Writes <work>/alone_log.jsonl (one line per action: what was done, what changed in which file, what changed in the window)
and prints the oddities: a control that changed nothing, a slider that did not keep its value, a failure, a dialog.
"""
import ctypes, json, os, shutil, subprocess, sys, time
import evptest as T

u = ctypes.windll.user32
TABS = ["Grip zones", "Hand poses", "Weapon", "Holsters", "Timings", "Freeze", "Body", "Collision", "Game", "Spheres"]
HOME = os.path.expanduser("~")
REAL = {   # the real places the test must not touch
    "game data": r"C:\Steam\steamapps\common\Resident Evil Village BIOHAZARD VILLAGE\reframework\data",
    "documents": os.path.join(HOME, "Documents", "Enhanced VR Presence"),
    "robot file": os.path.join(HOME, "github-backups", "visceral-re8-vr", "dev-archive", "rebuild2", "tools", "sim", "puppet_cmd.json"),
    "simulator": os.path.join(os.environ.get("LOCALAPPDATA", ""), "OpenXR-Simulator"),
}


def flat(v, pre=""):
    out = {}
    if isinstance(v, dict):
        for k, x in v.items(): out.update(flat(x, pre + "." + str(k) if pre else str(k)))
    elif isinstance(v, list):
        if len(v) <= 8 and all(not isinstance(x, (dict, list)) for x in v): out[pre] = v
        else:
            for i, x in enumerate(v): out.update(flat(x, "%s[%d]" % (pre, i)))
    else: out[pre] = v
    return out


def snap(folder, skip=("evp_state.json", "hook", ".fake", ".evp-new", "evp_start")):
    out = {}
    for root, dirs, files in os.walk(folder):
        if os.path.basename(root) == "hook": dirs[:] = []; continue
        for n in files:
            p = os.path.join(root, n)
            if any(s in p for s in skip): continue
            try:
                with open(p, "rb") as f: b = f.read()
            except OSError: continue
            rel = os.path.relpath(p, folder).replace("\\", "/")
            try: out[rel] = flat(json.loads(b.decode("utf-8")))
            except (ValueError, UnicodeDecodeError): out[rel] = {"(text)": b.decode("utf-8", "replace")[:400]}
    return out


VOLATILE = ("cmd_seq", "fire_seq", ".t", ".n")
def diff(a, b):
    ch = []
    for f in sorted(set(a) | set(b)):
        if f not in a: ch.append("%s: NEW FILE %s" % (f, json.dumps(b[f])[:160])); continue
        if f not in b: ch.append("%s: FILE GONE" % f); continue
        for k in sorted(set(a[f]) | set(b[f])):
            x, y = a[f].get(k, "(none)"), b[f].get(k, "(none)")
            if x != y and not (f.endswith("zones_open.json") and k == "t"): ch.append("%s: %s  %s -> %s" % (f, k, json.dumps(x), json.dumps(y)))
    return ch


def sig(c): return (c["kind"], c["text"], c["x"], c["y"])
def window_state(cs):
    return {(c["kind"], c["uid"], 0, 0): (c["text"], c["shown"], c["enabled"], c["lit"], c.get("value"), c.get("checked")) for c in cs if c["kind"] != "panel"}
def window_diff(a, b, limit=6):
    out = []
    for k in set(a) | set(b):
        if a.get(k) != b.get(k): out.append("%s@%d,%d: %s -> %s" % (k[0], k[1], k[2], a.get(k), b.get(k)))
    return out[:limit], len(out)


def name_of(c, cs):
    """a slider or tick box has no words: its row's label (same panel, same line, nearest on its left), and its tag"""
    best, gap = "", 1e9
    for l in cs:
        if l["kind"] != "label" or l["parent"] != c["parent"] or not l["text"] or not l["shown"]: continue
        if abs((l["y"] + l["h"] / 2) - (c["y"] + c["h"] / 2)) > 16 or l["x"] >= c["x"]: continue
        if c["x"] - l["x"] < gap: best, gap = l["text"], c["x"] - l["x"]
    return (c["tag"] + " " if c["tag"] else "") + best


def dialogs(pid):
    found = []
    EnumProc = ctypes.WINFUNCTYPE(ctypes.c_bool, ctypes.c_void_p, ctypes.c_void_p)
    def cb(h, l):
        p = ctypes.c_ulong(); u.GetWindowThreadProcessId(ctypes.c_void_p(h), ctypes.byref(p))
        if p.value != pid or not u.IsWindowVisible(ctypes.c_void_p(h)): return True
        k = ctypes.create_unicode_buffer(64); u.GetClassNameW(ctypes.c_void_p(h), k, 64)
        n = u.GetWindowTextLengthW(ctypes.c_void_p(h)); b = ctypes.create_unicode_buffer(n + 1); u.GetWindowTextW(ctypes.c_void_p(h), b, n + 1)
        if not b.value.startswith("Enhanced V"): found.append((h, k.value, b.value))
        return True
    u.EnumWindows(EnumProc(cb), 0)
    return found


class Run:
    def __init__(self, work):
        self.work = os.path.abspath(work)
        self.stand = os.path.join(self.work, "alone")
        shutil.rmtree(self.stand, ignore_errors=True)
        self.data = os.path.join(self.stand, "reframework", "data", "visceral_re8")
        os.makedirs(self.data); os.makedirs(os.path.join(self.stand, "sim"))
        with open(os.path.join(self.stand, "re8.exe"), "w") as f: f.write("stand-in")
        self.cmd = os.path.join(self.stand, "puppet_cmd.json")
        with open(self.cmd, "w") as f: json.dump({"right": [0.2, 1.4, -0.4, 0, 0], "left": [-0.2, 1.2, -0.3, 0, 0], "lstick": [0, 0], "stop": 0}, f)
        self.robot = os.path.join(self.stand, "robot_started.txt")     # F-822: what the app would have started, never the real robot hands
        self.mod = T.FakeMod(self.data); self.mod.start()
        self.app = T.App(os.path.join(self.stand, "hook"))
        self.log = open(os.path.join(self.work, "alone_log.jsonl"), "w", encoding="utf-8")
        self.odd = []
        self.count = {"button": 0, "slider": 0, "tick": 0}
        self.swept = set()
        self.before = {k: T.tree_hash(v) for k, v in REAL.items()}

    def start(self):
        exe = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "dist", "EnhancedVRPresence.exe")
        self.app.start(os.path.abspath(exe), game=self.stand, setups=self.stand, env={"EVP_SIM_DIR": os.path.join(self.stand, "sim"), "PUPPET_CMD": self.cmd, "EVP_ROBOT_STANDIN": self.robot})
        time.sleep(1.2)

    def alive(self): return self.app.proc.poll() is None

    def note(self, **kw):
        self.log.write(json.dumps(kw, ensure_ascii=False) + "\n"); self.log.flush()

    def oddity(self, where, what):
        self.odd.append("%s: %s" % (where, what))

    def act(self, where, what, do, settle=0.3):
        """one action: the files and the window before, do it, after; returns (answer, file changes, window changes count)"""
        cs0 = self.app.dump(); f0 = snap(self.stand)
        front0 = u.GetForegroundWindow()
        try: answer = do(cs0)
        except (LookupError, TimeoutError) as e: answer = "could not: %s" % e
        time.sleep(settle)
        front1 = u.GetForegroundWindow()
        if front1 != front0 and front1 == self.app.window(): self.oddity(where, "%s TOOK THE FRONT (the window came forward by itself)" % what)
        opened = dialogs(self.app.proc.pid)
        for h, k, t in opened:
            if k == "#32770": u.PostMessageW(ctypes.c_void_p(h), 0x0111, 2, 0)        # a Windows dialog: Cancel
            elif "Help" not in t: u.PostMessageW(ctypes.c_void_p(h), 0x0010, 0, 0)
        if opened: time.sleep(0.4)
        if not self.alive():
            self.oddity(where, "THE APP ENDED on " + what); self.note(where=where, what=what, answer="APP ENDED"); return "APP ENDED", [], 0, []
        cs1 = self.app.dump(); f1 = snap(self.stand)
        fd = diff(f0, f1); wd, wn = window_diff(window_state(cs0), window_state(cs1))
        self.note(where=where, what=what, answer=answer, files=fd, window=wd, window_changes=wn, dialogs=[(k, t) for h, k, t in opened])
        if "failed" in answer or "could not" in answer: self.oddity(where, "%s -> %s" % (what, answer))
        return answer, fd, wn, opened

    # every shown, enabled control of the window as it stands, once each, by its place
    def sweep(self, where, skip_buttons=(), last=(), kinds=("slider", "tick", "button")):
        cs = self.app.dump()
        todo = [c for c in cs if c["shown"] and c["enabled"] and c["kind"] in kinds and c["w"] > 0]
        order = {"slider": 0, "tick": 1, "button": 2}     # the buttons last: one of them may end what the sliders need
        todo.sort(key=lambda c: (order[c["kind"]], 1 if c["text"] in last else 0))
        for c in todo:
            if c["uid"] in self.swept: continue
            self.swept.add(c["uid"])
            if c["kind"] == "button" and (c["text"] in skip_buttons or c["text"] in TABS): continue
            def find(now, c=c):
                for n in now:
                    if n["uid"] == c["uid"]:
                        if not n["shown"]: raise LookupError("the control is hidden now (%s %r)" % (c["kind"], c["text"]))
                        return n
                raise LookupError("the control is gone (%s %r)" % (c["kind"], c["text"]))
            nm = name_of(c, cs) if c["kind"] != "button" else c["text"]
            if c["kind"] == "slider":
                self.count["slider"] += 1
                seen = False
                for v in (c["lo"], (c["lo"] + c["hi"]) // 2, c["hi"], c["value"]):
                    r = self.act(where, "slider [%s] (%s..%s, %s|%s) -> %s" % (nm, c["lo"], c["hi"], c.get("left", ""), c.get("right", ""), v), lambda now, v=v: self.app.set(find(now), v))
                    if r[0] == "APP ENDED": return False
                    if r[1] or r[2]: seen = True
                    try:
                        got = find(self.app.dump())["value"]
                        if got != v and "grey" not in r[0]: self.oddity(where, "slider [%s] set to %s shows %s" % (nm, v, got))
                    except LookupError: pass
                if not seen: self.oddity(where, "slider [%s] changed NOTHING (no file, nothing in the window)" % nm)
            elif c["kind"] == "tick":
                self.count["tick"] += 1
                for on in (not c["checked"], c["checked"]):
                    r = self.act(where, "tick [%s] -> %s" % (nm, on), lambda now, on=on: self.app.check(find(now), on), settle=0.15)
                    if r[0] == "APP ENDED": return False
            else:
                self.count["button"] += 1
                r = self.act(where, "button [%s]" % nm, lambda now: self.app.click(find(now)))
                if r[0] == "APP ENDED": return False
                if r[0] == "ok" and not r[1] and not r[2] and not r[3]: self.oddity(where, "button [%s] changed NOTHING (no file, nothing in the window, no dialog)" % nm)
                if r[3]: self.oddity(where, "button [%s] opened: %s" % (nm, ", ".join("%s %r" % (k, t) for h, k, t in r[3])))
        return True

    def finish(self):
        try:
            with open(self.cmd) as f: d = json.load(f)
            d["stop"] = 1
            with open(self.cmd, "w") as f: json.dump(d, f)
        except (OSError, ValueError): pass
        closed = self.app.stop() if self.alive() else False
        self.mod.stop()
        time.sleep(0.5)
        after = {k: T.tree_hash(v) for k, v in REAL.items()}
        return closed, after


ENDERS = ("Close", "Hand Free", "Let Go", "Remove", "None Picked", "No Node", "Remove Node", "Reset The Body", "Reset All", "Reset This Kick", "Remove Kick Key", "Remove Key", "Remove Flag")
SKIP = ("Sort Layout", "Save Setup", "Load Setup", "F4 Game Menus", "Hands Up", "Theme", "Help && Info")


def press(r, words, starts=None, has=None, settle=0.5):
    cs = r.app.dump()
    c = T.one(cs, kind="button", text=None if (starts or has) else words, starts=starts, has=has)
    a = r.app.click(c)
    time.sleep(settle)
    return a


def contexts(r):
    """the controls that are grey until something is open: each opened in turn, then swept"""
    def go(name, tab, steps):
        r.app.tab(tab); time.sleep(0.4)
        for st in steps:
            try:
                a = st()
                if a and a != "ok": r.oddity(name, "the set-up step answered: %s" % a)
            except (LookupError, TimeoutError) as e:
                r.oddity(name, "SET-UP FAILED: %s" % e); return True
        return r.sweep(name, skip_buttons=SKIP, last=ENDERS)
    ok = go("A zone row open, HAND ON (a part's move)", 0, [lambda: press(r, None, has="slide, right"), lambda: press(r, "Hand On")])
    ok = ok and go("A2 zone row open, HAND APPROACH", 0, [lambda: press(r, None, has="slide, right"), lambda: press(r, "Hand Approach")])
    ok = ok and go("A3 magazine row open, HAND ON (a hold key)", 0, [lambda: press(r, None, has="magazine   "), lambda: press(r, "Hand On")])
    ok = ok and go("B Magazine insert", 0, [lambda: press(r, "Magazine Insert", settle=1.0)])
    ok = ok and go("C pin MAGAZINE IN HAND", 0, [lambda: press(r, "Let Go", settle=1.0), lambda: press(r, "Magazine In Hand")])
    ok = ok and go("C2 pin SPARE", 0, [lambda: press(r, "Spare")])
    ok = ok and go("E Hand poses, LEFT HAND at a spot", 1, [lambda: press(r, "Auto"), lambda: press(r, None, has="slide, right") if False else "ok", lambda: press(r, "Left Hand")])
    ok = ok and go("E2 Hand poses, RIGHT HAND", 1, [lambda: press(r, "Right Hand")])
    def held():
        r.mod.extra = {}
        return press(r, "Fire", settle=1.2)
    ok = ok and go("F Timings, the shot held", 4, [held])
    ok = ok and go("G Collision, a zone sphere on the left hand", 7, [lambda: press(r, "Add On Left Hand")])
    ok = ok and go("G2 Collision, a gun shape", 7, [lambda: press(r, "Add")])
    ok = ok and go("H Spheres, a sphere made, a node added", 9, [lambda: press(r, "Index Finger"), lambda: press(r, "Create Sphere"), lambda: press(r, "Add Node")])
    ok = ok and go("H2 Spheres, the gun", 9, [lambda: press(r, "Gun"), lambda: press(r, "Create Sphere")])
    ok = ok and go("H3 Spheres, the chest", 9, [lambda: press(r, "Chest"), lambda: press(r, "Create Sphere")])
    ok = ok and go("H4 Spheres, the world", 9, [lambda: press(r, "World"), lambda: press(r, "Create Sphere")])
    return ok


if __name__ == "__main__":
    work = sys.argv[1]
    only = [int(x) for x in sys.argv[sys.argv.index("--only") + 1].split(",")] if "--only" in sys.argv else range(len(TABS))
    r = Run(work); r.start()
    ok = True
    # F-822: whatever ends the sweep (its end, an error, Ctrl+C), the app is closed; stopped from outside, the job the app
    # was started in (evptest.end_with_me) closes it and anything it started
    try:
        for n in only:
            if not ok: break
            r.app.tab(n); time.sleep(0.5)
            ok = r.sweep("tab %d %s" % (n, TABS[n]), skip_buttons=SKIP if "--contexts" in sys.argv else ("Sort Layout",), kinds=("slider", "tick") if "--contexts" in sys.argv else ("slider", "tick", "button"))
        if "--only" not in sys.argv and ok: ok = contexts(r)
    finally:
        closed, after = r.finish()
        if not closed and r.alive(): r.app.proc.kill()
    try:
        with open(r.robot) as f: asked = [l.strip() for l in f if l.strip()]
    except OSError: asked = []
    print("robot hands asked for %d time(s), started 0 (a stand-in: %s)" % (len(asked), ", ".join(sorted(set(asked))) or "never asked"))
    print("pressed: %(button)d buttons, %(slider)d sliders (4 values each), %(tick)d tick boxes" % r.count)
    print("closed by its own close:", closed)
    for k in REAL: print("real %-10s %s" % (k, "UNTOUCHED" if r.before[k] == after[k] else "CHANGED  %s -> %s" % (r.before[k], after[k])))
    print("oddities: %d" % len(r.odd))
    gone = [o for o in r.odd if "could not" in o]
    print("could not act: %d" % len(gone))
    for o in gone[:8]: print("  " + o.encode("ascii", "replace").decode()[:200])
    for o in r.odd:
        if "could not" not in o: print("  " + o.encode("ascii", "replace").decode()[:240])
