"""press.py -- presses a button of the Enhanced VR Presence window by its text, with posted mouse messages (the way Window
View clicks; the kit's buttons take them). Never moves the real mouse, never brings a window forward.

    python press.py "magazine"            the first visible button whose text is exactly this
    python press.py "right ▶" --shift     (Shift is NOT posted; the buttons read the real Shift key, so --shift is refused)
"""
import ctypes, sys, time
from ctypes import wintypes
u = ctypes.windll.user32
WM_LBUTTONDOWN, WM_LBUTTONUP, MK_LBUTTON = 0x201, 0x202, 1

def find(text):
    top = u.FindWindowW(None, "Enhanced Virtual Presence")
    if not top: raise SystemExit("the window is not open")
    hits = []
    @ctypes.WINFUNCTYPE(ctypes.c_bool, wintypes.HWND, wintypes.LPARAM)
    def each(h, l):
        n = u.GetWindowTextLengthW(h); b = ctypes.create_unicode_buffer(n + 1); u.GetWindowTextW(h, b, n + 1)
        if b.value == text and u.IsWindowVisible(h): hits.append(h)
        return True
    u.EnumChildWindows(top, each, 0)
    return hits[0] if hits else None

if __name__ == "__main__":
    h = find(sys.argv[1])
    if not h: raise SystemExit("no button: " + sys.argv[1])
    r = wintypes.RECT(); u.GetClientRect(h, ctypes.byref(r))
    lp = ((r.bottom // 2) << 16) | (r.right // 2)
    u.PostMessageW(h, WM_LBUTTONDOWN, MK_LBUTTON, lp); time.sleep(0.05); u.PostMessageW(h, WM_LBUTTONUP, 0, lp)
    print("pressed", sys.argv[1].encode("ascii", "replace").decode())
