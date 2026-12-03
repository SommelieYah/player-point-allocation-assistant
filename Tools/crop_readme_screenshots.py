"""Crops and compresses the raw README frames into Docs/images/ (needs Pillow: pip install pillow).

Run after the opt-in screenshot test (see Docs/DEVELOPERS.md, "README screenshots"):
    python3 Tools/crop_readme_screenshots.py [raw_dir]      (default raw_dir: /tmp/readme_shots)
Crop boxes are (left, top, right, bottom) in pixels of the 1600x900 main window /
760x900 settings / 1440x1000 role editor frames captured by ReadmeScreenshots.cs.
"""
import os
import sys

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(os.path.dirname(HERE), "Docs", "images")
RAW = sys.argv[1] if len(sys.argv) > 1 else "/tmp/readme_shots"

JOBS = [
    # output name,          raw frame,              crop box (None = whole frame)
    ("main-window.png",      "main.png",             None),
    ("overview-panel.png",   "main.png",             (1196, 96, 1600, 860)),
    ("boosters-tab.png",     "boosters.png",         (1196, 96, 1600, 860)),
    ("filters-rules.png",    "filters.png",          (130, 0, 1200, 470)),
    ("first23-editor.png",   "first23.png",          None),
    ("settings-window.png",  "settings.png",         (0, 238, 760, 535)),
    ("roles-window.png",     "role_editor_forced.png", None),
    ("role-editor-forced.png", "role_editor_forced.png", (272, 745, 1020, 895)),
    ("role-editor-body-profiles.png", "role_editor_body.png", (272, 350, 1020, 1000)),
    ("display-window.png",   "display.png",          None),
    ("welcome-panel.png",    "welcome.png",          (360, 265, 968, 687)),
]


def main():
    os.makedirs(OUT, exist_ok=True)
    total = 0
    for name, raw, box in JOBS:
        src = os.path.join(RAW, raw)
        im = Image.open(src).convert("RGB")
        if box:
            im = im.crop(box)
        # UI screenshots: 256-colour palette keeps text crisp and files small
        im = im.quantize(colors=256, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
        dst = os.path.join(OUT, name)
        im.save(dst, optimize=True)
        size = os.path.getsize(dst)
        total += size
        print(f"{name:34s} {im.size[0]}x{im.size[1]}  {size/1024:6.1f} KB")
    print(f"total {total/1024:.1f} KB")


if __name__ == "__main__":
    main()
