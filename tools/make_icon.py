"""make_icon.py -- Enhanced Virtual Presence's icon.
2026-12-06 (Tefa: "where is the app actually located? i don't see a shortcut on the desktop"): first drawn here, green on black.
2026-12-18 (Tefa: "EVP logo needs to be the icon for the app i think and not in the app window at all"): the icon is now
Tefa's EVP logo (docs/evp-logo.png), trimmed and centred on a square see-through canvas, as wide as the square allows.
2026-12-21 (Tefa): the logo as sent, black square kept ("the icon is badly cut out" when the black was taken out), with
rounded corners like the other app icons ("please round the corners of black").
    python tools/make_icon.py      writes app/evp.ico and app/evp.png (build.bat puts the icon into the program and beside it)
"""
import os
import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LOGO = os.path.join(HERE, "docs", "evp-logo.png")
S = 256
MARGIN = 4          # px of the 256 square left clear round the logo
CORNER = 0.18       # corner radius, as a share of the logo's width


def icon():
    logo = Image.open(LOGO).convert("RGBA")
    box = logo.getchannel("A").getbbox()
    if box: logo = logo.crop(box)
    room = S - 2 * MARGIN
    k = min(room / logo.width, room / logo.height)
    logo = logo.resize((max(1, round(logo.width * k)), max(1, round(logo.height * k))), Image.LANCZOS)
    big = Image.new("L", (logo.width * 4, logo.height * 4), 0)          # drawn 4x and shrunk: smooth corner edges
    ImageDraw.Draw(big).rounded_rectangle((0, 0, big.width - 1, big.height - 1), radius=round(big.width * CORNER), fill=255)
    round_mask = big.resize(logo.size, Image.LANCZOS)
    logo.putalpha(Image.fromarray(np.minimum(np.asarray(logo.getchannel("A")), np.asarray(round_mask))))
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    im.paste(logo, ((S - logo.width) // 2, (S - logo.height) // 2), logo)
    return im


if __name__ == "__main__":
    out = os.path.join(HERE, "app", "evp.ico")
    im = icon()
    im.save(out, sizes=[(256, 256), (128, 128), (64, 64), (48, 48), (32, 32), (16, 16)])
    im.save(os.path.join(HERE, "app", "evp.png"))
    print("written", out)
