"""make_icon.py -- Enhanced VR Presence's icon (2026-12-06, Tefa: "where is the app actually located? i don't see a shortcut on
the desktop"): our own drawing in the app's terminal look, green on black: a hand on a slider, "EVP" under it.
    python tools/make_icon.py      writes app/evp.ico (build.bat puts it into the program and beside it)
"""
import os
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
S = 256
BACK, INK, DIM, EDGE = (3, 9, 4, 255), (96, 255, 128, 255), (46, 160, 74, 255), (36, 130, 60, 255)

def icon():
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    d.rounded_rectangle([10, 10, S - 10, S - 10], 46, fill=BACK, outline=EDGE, width=8)
    d.line([48, 104, S - 48, 104], fill=DIM, width=10)                        # the slider's track
    for x in (78, 128, 178): d.polygon([(x - 9, 72), (x + 9, 72), (x, 86)], fill=INK)   # key marks
    d.ellipse([112, 88, 144, 120], fill=INK)                                  # the thumb
    try: f = ImageFont.truetype("consolab.ttf", 78)
    except OSError: f = ImageFont.load_default()
    w = d.textlength("EVP", font=f)
    d.text(((S - w) / 2, 140), "EVP", font=f, fill=INK)
    return im

if __name__ == "__main__":
    out = os.path.join(HERE, "app", "evp.ico")
    icon().save(out, sizes=[(256, 256), (128, 128), (64, 64), (48, 48), (32, 32), (16, 16)])
    icon().save(os.path.join(HERE, "app", "evp.png"))
    print("written", out)
