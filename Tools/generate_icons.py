"""Generates the flat, transparent UI PNG icons used by ARPartyGame.

Run from the project root:  python Tools/generate_icons.py
Outputs to Assets/_Game/UI/ (lobby/game icons) and Assets/_Game/UI/RCSprint (HUD art).

Everything is drawn at 4x and downsampled with LANCZOS so the icons stay crisp and
anti-aliased at the 26px / 60px sizes the UI actually renders them at.
"""
import math
import os
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
UI = os.path.join(ROOT, "Assets", "_Game", "UI")
HUD = os.path.join(UI, "RCSprint")
os.makedirs(HUD, exist_ok=True)

S = 4  # supersample factor


def canvas(size):
    return Image.new("RGBA", (size * S, size * S), (0, 0, 0, 0))


def save(img, path, size):
    img = img.resize((size, size), Image.LANCZOS)
    img.save(path)
    print("wrote", os.path.relpath(path, ROOT), img.size)


def rr(draw, box, radius, fill=None, outline=None, width=0):
    draw.rounded_rectangle([c * S for c in box], radius=radius * S, fill=fill, outline=outline, width=int(width * S))


def ell(draw, box, fill=None, outline=None, width=0):
    draw.ellipse([c * S for c in box], fill=fill, outline=outline, width=int(width * S))


def poly(draw, pts, fill):
    draw.polygon([(x * S, y * S) for x, y in pts], fill=fill)


# --------------------------------------------------------------------------- RC car
def rc_car():
    size = 96
    img = canvas(size)
    d = ImageDraw.Draw(img)
    # wheels (behind body)
    for x0 in (10, 66):
        rr(d, (x0, 20, x0 + 20, 42), 7, fill=(38, 51, 77, 255))
        rr(d, (x0, 56, x0 + 20, 78), 7, fill=(38, 51, 77, 255))
        rr(d, (x0 + 5, 26, x0 + 15, 36), 4, fill=(56, 189, 248, 255))
        rr(d, (x0 + 5, 62, x0 + 15, 72), 4, fill=(56, 189, 248, 255))
    # body
    rr(d, (20, 8, 76, 88), 18, fill=(249, 115, 22, 255))
    rr(d, (24, 12, 72, 84), 14, fill=(253, 145, 60, 255))
    # windscreen + rear window (cyan glass)
    poly(d, [(30, 34), (66, 34), (60, 22), (36, 22)], (56, 189, 248, 255))
    poly(d, [(31, 62), (65, 62), (60, 76), (36, 76)], (56, 189, 248, 255))
    # racing stripe
    rr(d, (45, 36, 51, 60), 3, fill=(11, 17, 32, 255))
    # headlights
    rr(d, (28, 12, 40, 17), 2, fill=(248, 250, 252, 255))
    rr(d, (56, 12, 68, 17), 2, fill=(248, 250, 252, 255))
    save(img, os.path.join(UI, "icon_rc_car.png"), size)


# --------------------------------------------------------------------------- share glyph
def share_icon():
    size = 96
    img = canvas(size)
    d = ImageDraw.Draw(img)
    col = (148, 163, 184, 255)
    w = 7
    r = 11
    nodes = [(24, 48), (68, 24), (68, 72)]
    for i, j in ((0, 1), (0, 2)):
        x0, y0 = nodes[i]
        x1, y1 = nodes[j]
        d.line([x0 * S, y0 * S, x1 * S, y1 * S], fill=col, width=w * S)
    for x, y in nodes:
        ell(d, (x - r, y - r, x + r, y + r), fill=col)
    save(img, os.path.join(UI, "icon_share.png"), size)


# --------------------------------------------------------------------------- HUD glyphs (white, tinted in USS)
def hud_glyph(name, draw_fn):
    size = 96
    img = canvas(size)
    d = ImageDraw.Draw(img)
    draw_fn(d, (248, 250, 252, 255))
    save(img, os.path.join(HUD, name), size)


def back_arrow(d, col):
    d.line([72 * S, 48 * S, 30 * S, 48 * S], fill=col, width=10 * S)
    poly(d, [(44, 24), (44, 72), (18, 48)], col)


def reset_arrow(d, col):
    r = 28
    cx = cy = 48
    box = (cx - r, cy - r, cx + r, cy + r)
    d.arc([c * S for c in box], start=-60, end=250, fill=col, width=10 * S)
    # arrow head at the arc start (top right)
    ang = math.radians(-60)
    px = cx + r * math.cos(ang)
    py = cy + r * math.sin(ang)
    poly(d, [(px + 14, py - 12), (px + 14, py + 14), (px - 10, py + 1)], col)


def camera(d, col):
    rr(d, (12, 30, 84, 78), 12, fill=col)
    rr(d, (34, 18, 62, 34), 6, fill=col)
    ell(d, (32, 40, 64, 72), fill=(11, 17, 32, 255))
    ell(d, (40, 48, 56, 64), fill=col)


def speedo(d, col):
    r = 34
    cx = cy = 48
    box = (cx - r, cy - r, cx + r, cy + r)
    d.arc([c * S for c in box], start=150, end=390, fill=col, width=9 * S)
    # needle
    d.line([cx * S, cy * S, (cx + 20) * S, (cy - 18) * S], fill=col, width=8 * S)
    ell(d, (cx - 7, cy - 7, cx + 7, cy + 7), fill=col)


# --------------------------------------------------------------------------- HUD steering wheel / pedals
def rc_wheel():
    size = 256
    img = Image.new("RGBA", (size * S, size * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    cx = cy = size / 2

    def ring(radius, width, color, start=0, end=360):
        box = [(cx - radius) * S, (cy - radius) * S, (cx + radius) * S, (cy + radius) * S]
        if end - start >= 360:
            d.ellipse(box, outline=color, width=int(width * S))
        else:
            d.arc(box, start=start, end=end, fill=color, width=int(width * S))

    # outer cyan rim
    ring(120, 7, (56, 189, 248, 255))
    # dark rim
    ring(104, 22, (38, 51, 77, 255))
    ring(104, 8, (56, 70, 96, 255))
    # spokes at 90 (left), 210, 330 degrees
    for ang in (180, 315, 45):
        a = math.radians(ang)
        x = cx + 84 * math.cos(a)
        y = cy + 84 * math.sin(a)
        d.line([cx * S, cy * S, x * S, y * S], fill=(38, 51, 77, 255), width=26 * S)
    # hub
    ell(d, (cx - 40, cy - 40, cx + 40, cy + 40), fill=(38, 51, 77, 255))
    ell(d, (cx - 30, cy - 30, cx + 30, cy + 30), fill=(26, 35, 54, 255))
    ell(d, (cx - 12, cy - 12, cx + 12, cy + 12), fill=(56, 189, 248, 255))
    img = img.resize((size, size), Image.LANCZOS)
    img.save(os.path.join(HUD, "rc_wheel.png"))
    print("wrote", os.path.relpath(os.path.join(HUD, "rc_wheel.png"), ROOT), img.size)


def rc_pedal(name, base, light, dark):
    w, h = 128, 192
    img = Image.new("RGBA", (w * S, h * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # outer shell
    d.rounded_rectangle([6 * S, 6 * S, (w - 6) * S, (h - 6) * S], radius=30 * S, fill=dark)
    d.rounded_rectangle([12 * S, 12 * S, (w - 12) * S, (h - 12) * S], radius=24 * S, fill=base)
    d.rounded_rectangle([12 * S, 12 * S, (w - 12) * S, 34 * S], radius=24 * S, fill=light)
    # grip slots
    for i in range(4):
        y = 58 + i * 30
        d.rounded_rectangle([26 * S, y * S, (w - 26) * S, (y + 12) * S], radius=6 * S, fill=dark)
    img = img.resize((w, h), Image.LANCZOS)
    img.save(os.path.join(HUD, name))
    print("wrote", os.path.relpath(os.path.join(HUD, name), ROOT), img.size)


# --------------------------------------------------------------------------- pencil (edit name)
def edit_icon():
    size = 96
    img = canvas(size)
    d = ImageDraw.Draw(img)
    col = (255, 255, 255, 255)
    # Pencil drawn along a diagonal from the lower-left graphite tip to the upper-right eraser.
    dvec = (0.7071, -0.7071)
    pvec = (0.7071, 0.7071)
    tip = (12.0, 84.0)
    half_w = 10.5

    def pt(along, side):
        return (tip[0] + dvec[0] * along + pvec[0] * side,
                tip[1] + dvec[1] * along + pvec[1] * side)

    # Graphite point
    poly(d, [tip, pt(21, half_w), pt(21, -half_w)], col)
    # Barrel
    poly(d, [pt(21, half_w), pt(71, half_w), pt(71, -half_w), pt(21, -half_w)], col)
    # Ferrule gap (transparent cut) separates the barrel from the eraser.
    # Eraser cap
    poly(d, [pt(75, half_w), pt(89, half_w), pt(89, -half_w), pt(75, -half_w)], col)
    # Small highlight cut along the barrel centre to read as a pencil facet.
    # (Draw a thin transparent diagonal line down the middle of the barrel.)
    d.line([pt(30, 0)[0] * S, pt(30, 0)[1] * S, pt(64, 0)[0] * S, pt(64, 0)[1] * S],
           fill=(0, 0, 0, 0), width=int(2.2 * S))
    save(img, os.path.join(UI, "icon_edit.png"), size)


def target_glyph(d, col):
    # Concentric target used for "recalibrate placement".
    d.ellipse([16 * S, 16 * S, 80 * S, 80 * S], outline=col, width=9 * S)
    d.ellipse([34 * S, 34 * S, 62 * S, 62 * S], fill=col)
    d.line([48 * S, 4 * S, 48 * S, 24 * S], fill=col, width=9 * S)
    d.line([48 * S, 72 * S, 48 * S, 92 * S], fill=col, width=9 * S)
    d.line([4 * S, 48 * S, 24 * S, 48 * S], fill=col, width=9 * S)
    d.line([72 * S, 48 * S, 92 * S, 48 * S], fill=col, width=9 * S)


def menu_glyph(d, col):
    # Three rounded bars for the pause / options menu.
    for y in (24, 43, 62):
        d.rounded_rectangle([16 * S, y * S, 80 * S, (y + 10) * S], radius=5 * S, fill=col)


def main():
    edit_icon()
    rc_car()
    share_icon()
    hud_glyph("icon_back.png", back_arrow)
    hud_glyph("icon_reset.png", reset_arrow)
    hud_glyph("icon_camera.png", camera)
    hud_glyph("icon_speed.png", speedo)
    hud_glyph("icon_target.png", target_glyph)
    hud_glyph("icon_menu.png", menu_glyph)
    rc_wheel()
    rc_pedal("rc_pedal_gas.png", (249, 115, 22, 255), (251, 146, 60, 255), (124, 45, 18, 255))
    rc_pedal("rc_pedal_brake.png", (148, 163, 184, 255), (203, 213, 225, 255), (51, 65, 85, 255))


if __name__ == "__main__":
    main()
