"""look_window.py -- a picture of the real window on the pretend game, taken without bringing anything forward.

    python tools/look_window.py <work folder> <out.png> [--row] [--width N]

Starts the pretend game (announced as a game of its own) and the window through its test hook, as tools/half_test.py part C
does, optionally opens the slide's row, asks Windows to paint the window into a picture (PrintWindow), saves it and closes
both. For a look at a layout change before a person is asked to look. Nothing outside <work folder> is touched.
"""
import ctypes, json, os, shutil, struct, subprocess, sys, time, zlib

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import evptest as T

u, g = ctypes.windll.user32, ctypes.windll.gdi32


def grab(hwnd, path):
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
    for y in range(h):
        line = buf.raw[y * row:(y + 1) * row]
        raw.append(0)
        raw += bytes(b for i in range(0, row, 4) for b in (line[i + 2], line[i + 1], line[i]))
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
        print("saved", out, grab(app.window(), out))
    finally:
        try: app.stop()
        except Exception as e: print("close:", e)
        time.sleep(2.4)
        open(os.path.join(data, "stop"), "w").close()
        try: game.wait(5)
        except subprocess.TimeoutExpired: game.kill()


if __name__ == "__main__":
    main()
