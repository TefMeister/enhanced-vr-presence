"""look_window.py -- a picture of the real window on the pretend game, taken without bringing anything forward.

    python tools/look_window.py <work folder> <out.png> [--row] [--width N]
                                [--shape capsule|taper|star|two] [--anim] [--offset] [--pick N] [--work-anim] [--view N] [--turn N]

--shape writes the slide row's nodes into the stand-in zones.json first (capsule: two linked; taper: thick to thin; star: a
middle and six tips; two: two balls not linked); --anim gives it an animation zone, --offset moves the row 3 cm off its part;
--pick N presses NODE > N times; --work-anim presses SHAPE; --view N presses the picture's VIEW N times, --turn N its turn
button. With --row the shape's picture is also saved by itself, twice the size, as <out>-picture.png, and what it says it drew
is printed.

Starts the pretend game (announced as a game of its own) and the window through its test hook, as tools/half_test.py part C
does, optionally opens the slide's row, asks Windows to paint the window into a picture (PrintWindow), saves it and closes
both. For a look at a layout change before a person is asked to look. Nothing outside <work folder> is touched.
"""
import ctypes, json, os, shutil, struct, subprocess, sys, time, zlib

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import evptest as T

u, g = ctypes.windll.user32, ctypes.windll.gdi32


def grab(hwnd, path, crop=None, times=1):
    class RECT(ctypes.Structure):
        _fields_ = [("l", ctypes.c_long), ("t", ctypes.c_long), ("r", ctypes.c_long), ("b", ctypes.c_long)]
    r = RECT(); u.GetWindowRect(hwnd, ctypes.byref(r))
    w, h = r.r - r.l, r.b - r.t
    dc = u.GetWindowDC(hwnd); mem = g.CreateCompatibleDC(dc); bmp = g.CreateCompatibleBitmap(dc, w, h)
    g.SelectObject(mem, bmp)
    u.PrintWindow(hwnd, mem, 2)
    class BMI(ctypes.Structure):
        _fields_ = [("size", ctypes.c_uint32), ("w", ctypes.c_int32), ("h", ctypes.c_int32), ("planes", ctypes.c_uint16), ("bits", ctypes.c_uint16),
                    ("comp", ctypes.c_uint32), ("img", ctypes.c_uint32), ("x", ctypes.c_int32), ("y", ctypes.c_int32), ("used", ctypes.c_uint32), ("imp", ctypes.c_uint32)]
    bi = BMI(ctypes.sizeof(BMI), w, -h, 1, 32, 0, 0, 0, 0, 0, 0)
    buf = ctypes.create_string_buffer(w * h * 4)
    g.GetDIBits(mem, bmp, 0, h, buf, ctypes.byref(bi), 0)
    g.DeleteObject(bmp); g.DeleteDC(mem); u.ReleaseDC(hwnd, dc)
    raw = bytearray()
    row = w * 4
    x0, y0, x1, y1 = 0, 0, w, h
    if crop:                                   # crop = x y w h in the window's CLIENT area
        class PT(ctypes.Structure):
            _fields_ = [("x", ctypes.c_long), ("y", ctypes.c_long)]
        pt = PT(0, 0); u.ClientToScreen(hwnd, ctypes.byref(pt))
        x0, y0 = max(0, pt.x - r.l + crop[0]), max(0, pt.y - r.t + crop[1])
        x1, y1 = min(w, x0 + crop[2]), min(h, y0 + crop[3])
    data = buf.raw
    for y in range(y0, y1):
        line = data[y * row + x0 * 4:y * row + x1 * 4]
        out = bytearray()
        for i in range(0, len(line), 4):
            out += bytes((line[i + 2], line[i + 1], line[i])) * times
        for _ in range(times):
            raw.append(0)
            raw += out
    w, h = (x1 - x0) * times, (y1 - y0) * times
    def chunk(kind, data):
        c = kind + data
        return struct.pack(">I", len(data)) + c + struct.pack(">I", zlib.crc32(c) & 0xffffffff)
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(bytes(raw), 6)) + chunk(b"IEND", b""))
    return w, h


def main():
    work, out = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
    base = os.path.join(work, "look")
    shutil.rmtree(base, ignore_errors=True)
    data, games, setups = os.path.join(base, "my game", "evp"), os.path.join(base, "games"), os.path.join(base, "docs", "setups")
    for d in (data, games, setups, os.path.join(base, "sim")): os.makedirs(d)
    cmd = os.path.join(base, "puppet_cmd.json")
    with open(cmd, "w") as f: json.dump({"right": [0.2, 1.4, -0.4, 0, 0], "left": [-0.2, 1.2, -0.3, 0, 0], "lstick": [0, 0], "stop": 0}, f)
    exe = os.path.join(HERE, "..", "build", "gamehalf", "pretend_game.exe")
    shape = sys.argv[sys.argv.index("--shape") + 1] if "--shape" in sys.argv else None
    rowz = {}
    if shape == "capsule": rowz.update(nodes=[dict(x=0, y=0, z=-0.06, r=0.025), dict(x=0, y=0, z=0.06, r=0.025)], links=[[0, 1]])
    if shape == "taper": rowz.update(nodes=[dict(x=0, y=0, z=-0.06, r=0.04), dict(x=0, y=0, z=0.07, r=0.012)], links=[[0, 1]])
    if shape == "two": rowz.update(nodes=[dict(x=0, y=0, z=-0.05, r=0.03), dict(x=0, y=0.02, z=0.06, r=0.02)], links=[])
    if shape == "star":
        tips = [(0.08, 0, 0), (-0.08, 0, 0), (0, 0.08, 0), (0, -0.08, 0), (0, 0, 0.08), (0, 0, -0.08)]
        rowz.update(nodes=[dict(x=0, y=0, z=0, r=0.03)] + [dict(x=a, y=b, z=c, r=0.012) for a, b, c in tips], links=[[0, i] for i in range(1, 7)])
    if "--anim" in sys.argv: rowz.update(anim=[dict(x=0, y=0, z=0, r=0.12)], anim_links=[])
    if "--offset" in sys.argv: rowz.update(x=0.0, y=0.03, z=0.0)
    if rowz:
        with open(os.path.join(data, "zones.json"), "w") as f: json.dump({"3046": {"part": rowz}}, f)
    game = subprocess.Popen([exe, data], stdout=subprocess.DEVNULL, env=dict(os.environ, EVP_GAMES_DIR=games))
    app = T.App(os.path.join(base, "hook"))
    try:
        app.start(os.path.abspath(os.path.join(HERE, "..", "dist", "EnhancedVRPresence.exe")), game=data, setups=setups,
                  env={"EVP_SIM_DIR": os.path.join(base, "sim"), "PUPPET_CMD": cmd, "EVP_GAMES_DIR": games})
        time.sleep(2.5)
        if "--width" in sys.argv: app.size(int(sys.argv[sys.argv.index("--width") + 1]), 900); time.sleep(0.8)
        if "--row" in sys.argv:
            app.tab(0); time.sleep(0.4)
            app.click(T.one(app.dump(), kind="button", has="slide, right")); time.sleep(0.8)
            def times(flag): return int(sys.argv[sys.argv.index(flag) + 1]) if flag in sys.argv else 0
            def press(words):
                app.click(T.one(app.dump(), kind="button", text=words)); time.sleep(0.4)
            if "--work-anim" in sys.argv: press("Shape: Grip Zone")
            for _ in range(times("--pick")): press("Node \u25b6")
            for _ in range(times("--view")): press("View")
            for _ in range(times("--turn")): press("\u25b6")
            time.sleep(0.5)
        print("saved", out, grab(app.window(), out))
        pics = [c for c in app.dump() if c["kind"] == "ZonePicture" and c["shown"]]
        if pics:
            c = pics[0]
            print("the picture says:", c["tag"])
            print("the window's client width:", max(k["x"] + k["w"] for k in app.dump() if k["shown"]), " the picture at", (c["x"], c["y"], c["w"], c["h"]))
            print("saved", out[:-4] + "-picture.png", grab(app.window(), out[:-4] + "-picture.png", crop=(c["x"], c["y"], c["w"], c["h"]), times=2))
    finally:
        try: app.stop()
        except Exception as e: print("close:", e)
        time.sleep(2.4)
        open(os.path.join(data, "stop"), "w").close()
        try: game.wait(5)
        except subprocess.TimeoutExpired: game.kill()


if __name__ == "__main__":
    main()
