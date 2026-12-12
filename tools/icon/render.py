# Renders the Sufler app icon (speech bubble with typed text, caret and a ghosted suggestion).
# Requirements: pip install cairocffi pillow. Usage: python make_ico.py <out.ico> <out.png>
import math
import sys
import cairocffi as cairo
from PIL import Image, ImageFilter

VIOLET = (139/255, 123/255, 255/255)
MIDBLUE = (79/255, 107/255, 245/255)
BLUE = (37/255, 92/255, 230/255)
GOLD_TOP = (255/255, 222/255, 130/255)
GOLD_BOTTOM = (255/255, 176/255, 0/255)

# Geometry in a 256x256 design space.
FULL = dict(
    body=(20, 36, 216, 160, 44),
    tail=[(64, 176), (116, 192), (46, 234)],
    tail_curves=True,
    typed=(52, 104, 60, 24, 12),
    caret=(122, 72, 14, 88, 7),
    ghost=(148, 104, 58, 24, 12),
)

# Hand-tuned pixel geometry for small sizes (x, y, w, h, r) in pixels of that size.
SMALL = {
    16: dict(body=(0.5, 1.5, 15, 11, 3.5), tail=[(3, 11), (7.5, 12.4), (1.2, 15.4)], tail_curves=False,
             typed=(3, 6, 3, 2, 1), caret=(7, 3.5, 2, 7, 1), ghost=(10, 6, 3, 2, 1)),
    20: dict(body=(0.5, 1.5, 19, 14, 4.5), tail=[(4, 14), (9, 15.4), (1.5, 19.4)], tail_curves=False,
             typed=(4, 7.5, 4, 2.5, 1.25), caret=(9, 4, 2, 9.5, 1), ghost=(12.5, 7.5, 4, 2.5, 1.25)),
    24: dict(body=(1, 2, 22, 16, 5), tail=[(5, 17), (11, 18.6), (2, 23)], tail_curves=False,
             typed=(5, 9, 5, 3, 1.5), caret=(11, 5, 2, 11, 1), ghost=(15, 9, 5, 3, 1.5)),
}


def rounded_rect(ctx, x, y, w, h, r):
    ctx.new_sub_path()
    ctx.arc(x + w - r, y + r, r, -math.pi / 2, 0)
    ctx.arc(x + w - r, y + h - r, r, 0, math.pi / 2)
    ctx.arc(x + r, y + h - r, r, math.pi / 2, math.pi)
    ctx.arc(x + r, y + r, r, math.pi, 3 * math.pi / 2)
    ctx.close_path()


def bubble_path(ctx, g):
    rounded_rect(ctx, *g["body"])
    a, b, tip = g["tail"]
    ctx.new_sub_path()
    ctx.move_to(*a)
    if g["tail_curves"]:
        ctx.line_to(*b)
        k = g.get("curve_scale", 1.0)
        ctx.curve_to(b[0] - 18 * k, b[1] + 26 * k, tip[0] + 30 * k, tip[1] - 2 * k, tip[0], tip[1])
        ctx.curve_to(tip[0] + 12 * k, tip[1] - 14 * k, a[0] + 2 * k, a[1] + 30 * k, a[0], a[1])
    else:
        ctx.line_to(*b)
        ctx.line_to(*tip)
    ctx.close_path()


def draw(size, g, scale, shadow):
    surface = cairo.ImageSurface(cairo.FORMAT_ARGB32, size, size)
    ctx = cairo.Context(surface)
    ctx.scale(scale, scale)
    x, y, w, h, r = g["body"]
    gradient = cairo.LinearGradient(x, y, x + w * 0.8, y + h * 1.25)
    gradient.add_color_stop_rgb(0, *VIOLET)
    gradient.add_color_stop_rgb(0.55, *MIDBLUE)
    gradient.add_color_stop_rgb(1, *BLUE)
    bubble_path(ctx, g)
    ctx.set_source(gradient)
    ctx.fill()
    if shadow:
        # Soft top light, Fluent-style.
        bubble_path(ctx, g)
        ctx.clip()
        light = cairo.LinearGradient(0, y, 0, y + h * 0.6)
        light.add_color_stop_rgba(0, 1, 1, 1, 0.22)
        light.add_color_stop_rgba(1, 1, 1, 1, 0)
        ctx.set_source(light)
        ctx.paint()
        ctx.reset_clip()
    rounded_rect(ctx, *g["typed"])
    ctx.set_source_rgba(1, 1, 1, 1)
    ctx.fill()
    rounded_rect(ctx, *g["ghost"])
    ctx.set_source_rgba(1, 1, 1, 0.42)
    ctx.fill()
    cx, cy, cw, ch, cr = g["caret"]
    gold = cairo.LinearGradient(0, cy, 0, cy + ch)
    gold.add_color_stop_rgb(0, *GOLD_TOP)
    gold.add_color_stop_rgb(1, *GOLD_BOTTOM)
    rounded_rect(ctx, cx, cy, cw, ch, cr)
    ctx.set_source(gold)
    ctx.fill()
    surface.flush()
    image = Image.frombuffer("RGBA", (size, size), bytes(surface.get_data()), "raw", "BGRa", 0, 1)
    if shadow:
        mask_surface = cairo.ImageSurface(cairo.FORMAT_ARGB32, size, size)
        mctx = cairo.Context(mask_surface)
        mctx.scale(scale, scale)
        bubble_path(mctx, g)
        mctx.set_source_rgba(0.08, 0.06, 0.3, 1)
        mctx.fill()
        mask_surface.flush()
        mask = Image.frombuffer("RGBA", (size, size), bytes(mask_surface.get_data()), "raw", "BGRa", 0, 1)
        alpha = mask.getchannel("A").point(lambda v: int(v * 0.32))
        blur = max(1.0, size * 7 / 256)
        offset = max(1, round(size * 7 / 256))
        shadow_layer = Image.new("RGBA", (size, size), (20, 15, 76, 0))
        shadow_layer.putalpha(alpha)
        shadow_layer = shadow_layer.filter(ImageFilter.GaussianBlur(blur))
        shifted = Image.new("RGBA", (size, size), (0, 0, 0, 0))
        shifted.paste(shadow_layer, (0, offset))
        image = Image.alpha_composite(shifted, image)
    return image


def snap_rect(rect, k, min_width=0):
    x, y, w, h, r = rect
    x0, y0 = round(x * k), round(y * k)
    x1, y1 = round((x + w) * k), round((y + h) * k)
    if x1 - x0 < min_width:
        x1 = x0 + min_width
    return (x0, y0, x1 - x0, y1 - y0, min(r * k, (x1 - x0) / 2, (y1 - y0) / 2))


def snapped(size):
    k = size / 256
    g = dict(FULL)
    g["body"] = snap_rect(FULL["body"], k)
    g["typed"] = snap_rect(FULL["typed"], k)
    g["ghost"] = snap_rect(FULL["ghost"], k)
    g["caret"] = snap_rect(FULL["caret"], k, min_width=2)
    g["tail"] = [(px * k, py * k) for px, py in FULL["tail"]]
    g["curve_scale"] = k
    return g


def render(size):
    if size in SMALL:
        return draw(size, SMALL[size], 1.0, shadow=False)
    if size <= 64:
        return draw(size, snapped(size), 1.0, shadow=size >= 40)
    return draw(size, FULL, size / 256, shadow=True)


if __name__ == "__main__":
    out = sys.argv[1]
    for s in [16, 20, 24, 32, 40, 48, 64, 256, 512]:
        render(s).save(f"{out}/icon_{s}.png")
