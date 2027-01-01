"""evptest.py -- the every-control test's hands (docs/TEST-LIST.md, 2026-12-26). Drives Enhanced VR Presence through its
own test hook (app/TestHook.cs, the start switch --testhook): no real mouse, no real keyboard, no window brought forward.

    import evptest as T
    app = T.App(hook_folder)                 the hook's folder (ask.txt / done.txt / controls.json live there)
    app.start(exe, game=<folder>, setups=<folder>, env={...})    starts the app quietly with the hook on
    cs = app.dump()                          every control: dicts with id kind text tag shown enabled x y w h lit ...
    app.click(c) / app.set(c, v) / app.check(c, on) / app.key(vk, ctrl) / app.tab(n) / app.size(w, h)
    T.one(cs, kind="button", text="FIRE")    the one shown control with these words (exact, any letter case)
    T.many(cs, kind="slider", shown=True)
    app.stop()                               the window closed by its own close message

    T.FakeMod(data_dir)                      stands in for the game's part on a stand-in folder: keeps evp_state.json fresh
                                             (a LEMI in hand, six zones, a slide that moves) and echoes what evp.json asks
    T.tree_hash(folder)                      one checksum of every file under a folder (to prove a test touched nothing)
"""
import ctypes, hashlib, json, os, subprocess, threading, time

u = ctypes.windll.user32
WM_CLOSE = 0x0010


def tree_hash(folder, skip=()):
    h = hashlib.sha256()
    if not os.path.exists(folder):
        return "absent"
    if os.path.isfile(folder):
        with open(folder, "rb") as f:
            return hashlib.sha256(f.read()).hexdigest()[:16]
    for root, dirs, files in os.walk(folder):
        dirs.sort()
        for name in sorted(files):
            p = os.path.join(root, name)
            if any(s in p for s in skip):
                continue
            h.update(os.path.relpath(p, folder).encode())
            try:
                with open(p, "rb") as f:
                    h.update(f.read())
            except OSError:
                h.update(b"?")
    return h.hexdigest()[:16]


def one(cs, text=None, kind=None, shown=True, starts=None, has=None, nth=0):
    out = many(cs, text=text, kind=kind, shown=shown, starts=starts, has=has)
    if len(out) <= nth:
        raise LookupError("no control: text=%r kind=%r starts=%r has=%r" % (text, kind, starts, has))
    return out[nth]


def many(cs, text=None, kind=None, shown=True, starts=None, has=None, tag=None):
    out = []
    for c in cs:
        if kind and c["kind"] != kind: continue
        if shown is not None and c["shown"] != shown: continue
        t = c["text"].lower()
        if text is not None and t != text.lower(): continue
        if starts is not None and not t.startswith(starts.lower()): continue
        if has is not None and has.lower() not in t: continue
        if tag is not None and c["tag"] != tag: continue
        out.append(c)
    return out


def end_with_me(proc):
    """F-822: the started program and everything IT starts end when this test ends, however it ends (finished, an error,
    stopped from outside): a Windows job that closes its programs when its last handle goes. Returns the job's handle
    (keep it for as long as the program may live), or None where it could not be made."""
    try:
        from ctypes import wintypes
        k = ctypes.WinDLL("kernel32", use_last_error=True)

        class BASIC(ctypes.Structure):
            _fields_ = [("PerProcessUserTimeLimit", ctypes.c_longlong), ("PerJobUserTimeLimit", ctypes.c_longlong), ("LimitFlags", wintypes.DWORD),
                        ("MinimumWorkingSetSize", ctypes.c_size_t), ("MaximumWorkingSetSize", ctypes.c_size_t), ("ActiveProcessLimit", wintypes.DWORD),
                        ("Affinity", ctypes.c_size_t), ("PriorityClass", wintypes.DWORD), ("SchedulingClass", wintypes.DWORD)]

        class IO(ctypes.Structure):
            _fields_ = [(n, ctypes.c_ulonglong) for n in ("a", "b", "c", "d", "e", "f")]

        class EXT(ctypes.Structure):
            _fields_ = [("Basic", BASIC), ("Io", IO), ("ProcessMemoryLimit", ctypes.c_size_t), ("JobMemoryLimit", ctypes.c_size_t),
                        ("PeakProcessMemoryUsed", ctypes.c_size_t), ("PeakJobMemoryUsed", ctypes.c_size_t)]

        k.CreateJobObjectW.restype = wintypes.HANDLE
        k.CreateJobObjectW.argtypes = [ctypes.c_void_p, wintypes.LPCWSTR]
        k.SetInformationJobObject.argtypes = [wintypes.HANDLE, ctypes.c_int, ctypes.c_void_p, wintypes.DWORD]
        k.AssignProcessToJobObject.argtypes = [wintypes.HANDLE, wintypes.HANDLE]
        job = k.CreateJobObjectW(None, None)
        if not job: return None
        info = EXT()
        info.Basic.LimitFlags = 0x2000                   # JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
        if not k.SetInformationJobObject(job, 9, ctypes.byref(info), ctypes.sizeof(info)): return None
        if not k.AssignProcessToJobObject(job, wintypes.HANDLE(int(proc._handle))): return None
        return job
    except Exception:
        return None


class App:
    def __init__(self, hook):
        self.hook = os.path.abspath(hook)
        os.makedirs(self.hook, exist_ok=True)
        self.proc = None
        self.asked = 0

    def start(self, exe, game=None, setups=None, env=None, extra=(), robot=False):
        for n in ("ask.txt", "done.txt", "controls.json"):
            try: os.remove(os.path.join(self.hook, n))
            except OSError: pass
        args = [exe, "--quiet", "--testhook", self.hook]
        if game: args += ["--game", game]
        if setups: args += ["--setups", setups]
        e = dict(os.environ)
        e.update(env or {})
        # F-822: a test never starts the REAL robot hands (the app writes a line into this file instead, app/Input.cs StandIn);
        # a test on a real game that wants the app's own robot start says robot=True
        if not robot: e.setdefault("EVP_ROBOT_STANDIN", os.path.join(self.hook, "robot_standin.txt"))
        else: e.pop("EVP_ROBOT_STANDIN", None)
        self.proc = subprocess.Popen(args + list(extra), env=e)
        self.job = end_with_me(self.proc)
        self.asked = 0
        for _ in range(100):
            try:
                self.dump()
                return self
            except TimeoutError:
                pass
        raise RuntimeError("the app did not answer its test hook")

    def attach(self):
        """an app already running with this hook folder: count what it has answered so far"""
        try:
            with open(os.path.join(self.hook, "done.txt"), encoding="utf-8") as f:
                self.asked = len([l for l in f.read().splitlines() if l.strip()])
        except OSError:
            self.asked = 0
        return self

    def ask(self, *lines, wait=6.0):
        ask = os.path.join(self.hook, "ask.txt")
        t0 = time.time()
        while os.path.exists(ask):                      # the last request not taken yet
            if time.time() - t0 > wait: raise TimeoutError("the app does not take requests")
            time.sleep(0.02)
        done = os.path.join(self.hook, "done.txt")
        try:                                           # counted afresh every time: a late answer never shifts the next one
            with open(done, encoding="utf-8") as f: self.asked = len([l for l in f.read().splitlines() if l.strip()])
        except OSError: self.asked = 0
        want = self.asked + len(lines)
        tmp = ask + ".tmp"
        with open(tmp, "w", encoding="utf-8") as f:
            f.write("\n".join(lines) + "\n")
        os.replace(tmp, ask)
        while time.time() - t0 < wait:
            try:
                with open(done, encoding="utf-8") as f:
                    got = [l for l in f.read().splitlines() if l.strip()]
                if len(got) >= want:
                    self.asked = want
                    return [l.split(" -> ", 1)[1] for l in got[want - len(lines):want]]
            except OSError:
                pass
            time.sleep(0.02)
        raise TimeoutError("no answer to %r" % (lines,))

    def dump(self):
        try: os.remove(os.path.join(self.hook, "controls.json"))
        except OSError: pass
        self.ask("dump", wait=6.0)
        for _ in range(50):
            try:
                with open(os.path.join(self.hook, "controls.json"), encoding="utf-8") as f:
                    return json.load(f)
            except (OSError, ValueError):
                time.sleep(0.02)
        raise RuntimeError("controls.json could not be read")

    def click(self, c): return self.ask("click u%d" % c["uid"])[0]
    def set(self, c, v): return self.ask("set u%d %d" % (c["uid"], int(v)))[0]
    def check(self, c, on): return self.ask("check u%d %d" % (c["uid"], 1 if on else 0))[0]
    def text(self, c, words): return self.ask("text u%d %s" % (c["uid"], words))[0]
    def key(self, vk, ctrl=False): return self.ask("key %d%s" % (vk, " ctrl" if ctrl else ""))[0]
    def tab(self, n): return self.ask("tab %d" % n)[0]
    def size(self, w, h): return self.ask("size %d %d" % (w, h))[0]

    def press(self, words, kind="button", settle=0.25, **kw):
        """dump, click the one shown control with these words, wait, dump again; returns (answer, controls after)"""
        c = one(self.dump(), text=words, kind=kind, **kw)
        r = self.click(c)
        time.sleep(settle)
        return r, self.dump()

    def window(self):
        found = []
        pid = self.proc.pid if self.proc else 0
        EnumProc = ctypes.WINFUNCTYPE(ctypes.c_bool, ctypes.c_void_p, ctypes.c_void_p)
        def cb(h, l):
            p = ctypes.c_ulong()
            u.GetWindowThreadProcessId(ctypes.c_void_p(h), ctypes.byref(p))
            n = u.GetWindowTextLengthW(ctypes.c_void_p(h))
            b = ctypes.create_unicode_buffer(n + 1)
            u.GetWindowTextW(ctypes.c_void_p(h), b, n + 1)
            if b.value.startswith("Enhanced V") and (not pid or p.value == pid) and u.IsWindowVisible(ctypes.c_void_p(h)):
                found.append(h)
            return True
        u.EnumWindows(EnumProc(cb), 0)
        return found[0] if found else 0

    def stop(self, wait=8.0):
        h = self.window()
        if h: u.PostMessageW(ctypes.c_void_p(h), WM_CLOSE, 0, 0)
        if self.proc:
            try: self.proc.wait(wait)
            except subprocess.TimeoutExpired:
                return False
        return True


# ---- a stand-in for the game's part -----------------------------------------------------------------------------------
class FakeMod(threading.Thread):
    """keeps <data>/evp_state.json fresh four times a second, as the mod does, and echoes evp.json's asks into it"""
    ZONES = [("mag", [0.02, 1.18, -0.42], 0.12), ("well", [0.02, 1.16, -0.42], 0.16), ("part", [0.02, 1.30, -0.50], 0.14),
             ("slide-left", [0.06, 1.30, -0.50], 0.10), ("grip", [0.02, 1.26, -0.60], 0.10), ("mag-hc", [0.02, 1.17, -0.42], 0.12)]

    def __init__(self, data, gun=3046, gunname="LEMI"):
        super().__init__(daemon=True)
        self.data, self.gun, self.gunname = data, gun, gunname
        self.on = True
        self.extra = {}
        self.seen = {}                                   # evp.json as last read
        os.makedirs(data, exist_ok=True)

    def state(self):
        e = self.seen
        zone = e.get("zone", "") or ""
        s = {
            "gun": self.gun, "gunname": self.gunname, "puppet": bool(e.get("puppet")), "fly": bool(e.get("fly")), "hands": True, "lg": bool(e.get("lg")),
            "step": e.get("step", 0), "steps": 60, "mag": 2 if e.get("move") == "mag-insert" else 0, "dock": 4 if zone else 0, "zone": zone,
            "gun_w": [0.02, 1.30, -0.45, 0, 0, 0, 1], "lhand_w": [-0.15, 1.25, -0.30, 0, 0, 0, 1], "rhand_w": [0.02, 1.25, -0.40, 0, 0, 0, 1],
            "cam_w": [0, 1.7, 0, 0, 0, 0, 1], "hmd_room": [0, 1.7, 0, 0, 0, 0, 1], "mag_w": [0.02, 1.2, -0.42, 0, 0, 0, 1],
            "lspot": "magazine" if zone.startswith("mag") else "slide" if zone == "part" else "", "rspot": "grip", "lpose": "", "rpose": "",
            "lj": [0.0] * 45, "rj": [0.0] * 45,
            "fire": {"state": "held" if e.get("fire") else "idle", "clip": 1, "frames": 42, "frame": e.get("fire_frame", 0), "body": "1 2 8 9 10"},
            "part": {"joint": "Slide", "ok": True, "p": (e.get("step", 0) / 60.0) if str(e.get("move", "")).startswith("slide") else 0, "by": "app" if e.get("move") else "none"},
            "partmoves": [{"row": "part", "move": "slide-rack", "title": "Slide rack"}, {"row": "slide-left", "move": "slide-rack", "title": "Slide rack"}],
            "zones": [{"id": i, "w": w, "r": r, "fitted": True} for i, w, r in self.ZONES],
            "magtune": {"gun": str(self.gun), "file": True, "fade": 1.0, "hold": [0, 0, 0], "spare": [0, 0, 0]},
            "handzones": {"n": 0, "sel": -1, "sel_ok": False}, "gunshapes": {"gun": "lemi", "joints": "Slide Magazine", "n": 0, "sel": -1, "sel_ok": False},
        }
        s.update(self.extra)
        return s

    def run(self):
        path, ask = os.path.join(self.data, "evp_state.json"), os.path.join(self.data, "evp.json")
        while self.on:
            try:
                with open(ask, encoding="utf-8") as f:
                    self.seen = json.load(f)
            except (OSError, ValueError):
                pass
            tmp = path + ".fake"
            try:
                with open(tmp, "w", encoding="utf-8") as f:
                    json.dump(self.state(), f)
                os.replace(tmp, path)
            except OSError:
                pass
            time.sleep(0.25)

    def stop(self):
        self.on = False
