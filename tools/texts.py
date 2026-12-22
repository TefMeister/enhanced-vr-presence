"""texts.py -- prints the texts the Enhanced VR Presence window shows right now (every visible label and button), so a
script can read the status line or a tab's rows without a picture. Reads only: never moves the mouse, never brings a
window forward.

    python texts.py                 every visible text, one a line
    python texts.py "Silent Hill"   only the texts that contain this (any letter case)
"""
import ctypes, sys
from ctypes import wintypes
u = ctypes.windll.user32


def texts():
    top = u.FindWindowW(None, "Enhanced Virtual Presence")
    if not top:
        raise SystemExit("the window is not open")
    out = []

    @ctypes.WINFUNCTYPE(ctypes.c_bool, wintypes.HWND, wintypes.LPARAM)
    def each(h, l):
        n = u.GetWindowTextLengthW(h)
        if n > 0 and u.IsWindowVisible(h):
            b = ctypes.create_unicode_buffer(n + 1)
            u.GetWindowTextW(h, b, n + 1)
            out.append(b.value)
        return True
    u.EnumChildWindows(top, each, 0)
    return out


if __name__ == "__main__":
    want = sys.argv[1].lower() if len(sys.argv) > 1 else ""
    for t in texts():
        if want in t.lower():
            print(t.encode("ascii", "replace").decode())
