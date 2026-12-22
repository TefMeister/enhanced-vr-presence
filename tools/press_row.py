"""press_row.py -- presses the button `text` that sits on the same row as the label `row` in the Enhanced VR Presence
window (for rows of sliders that all have a "+" and a "-"). Posted messages only, as press.py: never the real mouse.

    python press_row.py "left / right" "+" [times]
"""
import ctypes, sys, time
from ctypes import wintypes
u = ctypes.windll.user32
WM_LBUTTONDOWN, WM_LBUTTONUP, MK_LBUTTON = 0x201, 0x202, 1
ROW_SLACK_PX = 14        # a button counts as on the label's row within this many pixels of its top

def controls():
    top = u.FindWindowW(None, "Enhanced Virtual Presence")
    if not top: raise SystemExit("the window is not open")
    out = []
    @ctypes.WINFUNCTYPE(ctypes.c_bool, wintypes.HWND, wintypes.LPARAM)
    def each(h, l):
        n = u.GetWindowTextLengthW(h); b = ctypes.create_unicode_buffer(n + 1); u.GetWindowTextW(h, b, n + 1)
        if u.IsWindowVisible(h):
            r = wintypes.RECT(); u.GetWindowRect(h, ctypes.byref(r)); out.append((h, b.value, r.left, r.top))
        return True
    u.EnumChildWindows(top, each, 0)
    return out

if __name__ == "__main__":
    row, text, times = sys.argv[1], sys.argv[2], int(sys.argv[3]) if len(sys.argv) > 3 else 1
    cs = controls()
    labels = [c for c in cs if c[1] == row]
    if not labels: raise SystemExit("no label: " + row)
    hits = sorted((c for c in cs if c[1] == text and abs(c[3] - labels[0][3]) <= ROW_SLACK_PX), key=lambda c: c[2])
    if not hits: raise SystemExit("no button %r on the row of %r" % (text, row))
    h = hits[0][0]
    r = wintypes.RECT(); u.GetClientRect(h, ctypes.byref(r))
    lp = ((r.bottom // 2) << 16) | (r.right // 2)
    for _ in range(times):
        u.PostMessageW(h, WM_LBUTTONDOWN, MK_LBUTTON, lp); time.sleep(0.05); u.PostMessageW(h, WM_LBUTTONUP, 0, lp); time.sleep(0.15)
    print("pressed", text.encode("ascii", "replace").decode(), "on", row, times, "time(s)")
