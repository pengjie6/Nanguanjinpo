# -*- coding: utf-8 -*-
"""
宝石图标生成器 v2（纯代码绘制，零成本、零水印、完美透明）

v2 相对 v1 的变化：
1) 8 个色系重新拉开色相/明度距离（紫 / 红 / 绿 / 暖白 / 蓝 / 深钢 / 金 / 洋红），
   在 90px 的小尺寸下也能一眼分清；
2) 同一色系内部按等级做「浓淡递进」（1 级最亮最淡 → 11 级最浓最深，色相轻微偏移），
   避免一整片棋盘全是同一种紫；
3) 形状方案完全不变，1~11 级仍严格由小到大。
"""
import colorsys
import math
import os
import sys
from PIL import Image, ImageDraw, ImageFilter

SS = 4
INK = (28, 34, 52)

# ------------------------------------------------------------------ 色系
# key: (基准色相, 饱和度, 明度, 暗面明度倍数, 暗面饱和度倍数)
# 8 个色系在色相环上尽量等距，并故意把「明度」也拉开（珍珠最亮、陨石最暗），
# 这样即便在小图标尺寸下也不会糊成一片。
FAMILIES = {
    "amethyst": (268, 0.64, 0.88, 0.52, 1.00),   # 紫水晶：正紫
    "ruby":     (356, 0.90, 0.92, 0.50, 1.00),   # 红宝石：正红
    "emerald":  (148, 0.80, 0.78, 0.50, 1.00),   # 祖母绿：翠绿
    "pearl":    ( 40, 0.14, 1.00, 0.74, 0.55),   # 珍珠：暖白高亮
    "sapphire": (210, 0.84, 0.90, 0.52, 1.00),   # 蓝宝石：正蓝
    "meteor":   (228, 0.34, 0.46, 0.74, 0.90),   # 陨石：深钢蓝（刻意压最暗）
    "gold":     ( 44, 0.90, 0.98, 0.60, 0.90),   # 黄金：暖金（暗面走棕，避免发橄榄绿）
    "magenta":  (312, 0.82, 0.98, 0.50, 1.00),   # 品红：玫红偏紫，与正红拉开
}

# 等级递进：1 级最亮最淡，11 级最浓最深（只动明度/饱和度，不动色相，避免色系串味）
LEVEL_VAL_TOP = 1.04
LEVEL_VAL_BOTTOM = 0.90


def _clamp(x, lo=0.0, hi=1.0):
    return max(lo, min(hi, x))


def hsv(h, s, v):
    r, g, b = colorsys.hsv_to_rgb((h % 360) / 360.0, _clamp(s), _clamp(v))
    return (int(r * 255 + 0.5), int(g * 255 + 0.5), int(b * 255 + 0.5))


def palette_for(key, level):
    """按系列 + 等级产出 (暗, 中, 亮, 台面, 高光) 五色"""
    h, s, v, dark_v, dark_s = FAMILIES[key]
    t = (_clamp(level, 1, 11) - 1) / 10.0          # 0 → 1

    ss = _clamp(s * (0.86 + 0.26 * t))
    vv = _clamp(v * (LEVEL_VAL_TOP + (LEVEL_VAL_BOTTOM - LEVEL_VAL_TOP) * t))

    dark = hsv(h - 7, ss * dark_s, vv * dark_v)     # 暗面偏暖一步：金色=棕、红色=酒红
    mid = hsv(h, ss, vv)
    light = hsv(h + 6, ss * 0.94, vv * 1.22)
    table = hsv(h, ss * 0.28, vv * 1.58)
    hi = hsv(h, ss * 0.08, vv * 1.95)
    return (dark, mid, light, table, hi)


GOLD_PAL = palette_for("gold", 6)


def _poly(cx, cy, r, n, rot=0.0):
    return [(cx + r * math.cos(rot + 2 * math.pi * i / n),
             cy + r * math.sin(rot + 2 * math.pi * i / n)) for i in range(n)]


def _scale_pts(pts, cx, cy, k):
    return [(cx + (x - cx) * k, cy + (y - cy) * k) for x, y in pts]


def draw_faceted_gem(size, pal, sides=8, rot=-math.pi / 2, sparkle=False):
    """标准切割宝石：外轮廓 + 台面 + 放射分面"""
    W = size * SS
    im = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    cx = cy = W / 2
    R = W * 0.40

    dark, mid, light, table_c, hi = pal
    outer = _poly(cx, cy, R, sides, rot)
    inner = _poly(cx, cy, R * table_ratio(sides), sides, rot)

    # 外轮廓底色
    d.polygon(outer, fill=mid, outline=INK, width=max(2, int(2.4 * SS)))

    # 放射分面：交替明暗
    for i in range(sides):
        j = (i + 1) % sides
        tri = [inner[i], inner[j], outer[j], outer[i]]
        c = dark if i % 2 else light
        d.polygon(tri, fill=c)

    # 台面
    d.polygon(inner, fill=table_c, outline=INK, width=max(2, int(2.0 * SS)))

    # 台面上的高光三角
    m = 0.34
    h1 = (cx - R * 0.60 * m, cy - R * 0.60 * m * 1.2)
    h2 = (cx + R * 0.60 * 0.12, cy - R * 0.60 * 0.72)
    h3 = (cx - R * 0.60 * 0.72, cy + R * 0.60 * 0.06)
    d.polygon([h1, h2, h3], fill=hi)

    if sparkle:
        _draw_sparkle(d, cx - R * 0.62, cy - R * 0.66, R * 0.18, hi)
        _draw_sparkle(d, cx + R * 0.70, cy + R * 0.52, R * 0.12, hi)

    return im.resize((size, size), Image.LANCZOS)


def table_ratio(sides):
    return 0.60


def _draw_sparkle(d, x, y, r, color):
    """四角星光芒"""
    pts = []
    for i in range(8):
        a = i * math.pi / 4
        rr = r if i % 2 == 0 else r * 0.34
        pts.append((x + rr * math.cos(a), y + rr * math.sin(a)))
    d.polygon(pts, fill=color)


def draw_shards(size, pal, n=4):
    """碎屑：低等级 1~2 级用的散落小块"""
    W = size * SS
    im = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    cx, cy = W / 2, W / 2
    dark, mid, light, table_c, hi = pal

    spots = [(-0.22, 0.10, 0.20), (0.10, -0.05, 0.26), (0.26, 0.20, 0.16), (-0.02, 0.26, 0.14)]
    for i in range(min(n, len(spots))):
        ox, oy, s = spots[i]
        x, y = cx + W * ox, cy + W * oy
        r = W * s
        pts = _poly(x, y, r, 5, rot=0.4 + i)
        d.polygon(pts, fill=mid, outline=INK, width=max(2, int(2.2 * SS)))
        inner = _scale_pts(pts, x, y, 0.55)
        d.polygon(inner, fill=light)
    return im.resize((size, size), Image.LANCZOS)


def draw_oval_gem(size, pal, sparkle=False):
    """椭圆/水滴切割"""
    W = size * SS
    im = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    cx, cy = W / 2, W / 2
    dark, mid, light, table_c, hi = pal
    rx, ry = W * 0.34, W * 0.42

    d.ellipse([cx - rx, cy - ry, cx + rx, cy + ry], fill=mid, outline=INK, width=max(2, int(2.4 * SS)))
    # 内圈台面
    d.ellipse([cx - rx * 0.60, cy - ry * 0.62, cx + rx * 0.60, cy + ry * 0.62],
              fill=table_c, outline=INK, width=max(1, int(1.6 * SS)))
    # 分面线
    for a in (0.35, 0.85, 1.35):
        d.line([(cx - rx * 0.60 * math.cos(a), cy - ry * 0.62 * math.sin(a)),
                (cx - rx * math.cos(a * 1.2), cy - ry * math.sin(a * 1.2))],
               fill=dark, width=max(1, int(1.4 * SS)))
    # 高光
    d.ellipse([cx - rx * 0.42, cy - ry * 0.50, cx - rx * 0.02, cy - ry * 0.20], fill=hi)
    if sparkle:
        _draw_sparkle(d, cx + rx * 0.72, cy - ry * 0.62, W * 0.06, hi)
    return im.resize((size, size), Image.LANCZOS)


def _draw_crown(d, cx, cy, R, sides):
    """金色底托：宝石背后一圈金框"""
    gold = GOLD_PAL
    outer = _poly(cx, cy, R, sides, -math.pi / 2)
    d.polygon(outer, fill=gold[2], outline=INK, width=max(2, int(2.4 * SS)))
    inner = _poly(cx, cy, R * 0.90, sides, -math.pi / 2)
    d.polygon(inner, fill=gold[1])


def _glow(size_img, color, radius):
    """外发光"""
    glow = Image.new("RGBA", size_img.size, (0, 0, 0, 0))
    a = size_img.getchannel("A").filter(ImageFilter.GaussianBlur(radius))
    solid = Image.new("RGBA", size_img.size, color + (255,))
    solid.putalpha(a.point(lambda v: int(v * 0.55)))
    glow.alpha_composite(solid)
    glow.alpha_composite(size_img)
    return glow


def _scale_gem(im, k, size):
    """把宝石缩到 k 倍并居中贴回原画布，保证尺寸单调递增"""
    if k >= 0.999:
        return im
    s2 = max(1, int(size * k))
    small = im.resize((s2, s2), Image.LANCZOS)
    canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    canvas.paste(small, ((size - s2) // 2, (size - s2) // 2), small)
    return canvas


# 11 级 → 形状方案（严格从小到大，符合合成玩法直觉）
def make_gem(family, level, size=222):
    pal = palette_for(family, level)
    if level == 1:
        return _scale_gem(draw_shards(size, pal, 4), 0.72, size)
    if level == 2:
        return draw_shards(size, pal, 6)
    if level == 3:
        return _scale_gem(draw_oval_gem(size, pal), 0.74, size)
    if level == 4:
        return _scale_gem(draw_faceted_gem(size, pal, sides=6), 0.76, size)
    if level == 5:
        return _scale_gem(draw_faceted_gem(size, pal, sides=8), 0.84, size)
    if level == 6:
        return draw_faceted_gem(size, pal, sides=6)
    if level == 7:
        return draw_faceted_gem(size, pal, sides=8)
    if level == 8:
        return draw_faceted_gem(size, pal, sides=10)
    if level == 9:
        return draw_faceted_gem(size, pal, sides=12)
    if level == 10:
        return _crown_gem(size, pal, sides=10, sparkle=False)
    if level == 11:
        return _crown_gem(size, pal, sides=12, sparkle=True)
    return draw_faceted_gem(size, pal, sides=8)


def _crown_gem(size, pal, sides=10, sparkle=False):
    W = size * SS
    im = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    if sparkle:
        im = _glow(im, pal[3], W * 0.06)
    d = ImageDraw.Draw(im)
    cx = cy = W / 2
    _draw_crown(d, cx, cy, W * 0.435, sides)
    body = draw_faceted_gem(size, pal, sides=sides, sparkle=sparkle)
    small = body.resize((int(W * 0.92), int(W * 0.92)), Image.LANCZOS)
    im.alpha_composite(small, (int(W * 0.04), int(W * 0.04)))
    return im.resize((size, size), Image.LANCZOS)


def to_gray(im):
    """未解锁灰态：降饱和 + 提亮（保持锁定态的统一观感）"""
    im = im.convert("RGBA")
    r, g, b, a = im.split()
    gray = Image.merge("RGB", (r, g, b)).convert("L")
    gray = gray.point(lambda v: min(240, int(v * 0.40 + 72)))
    out = Image.new("RGBA", im.size, (0, 0, 0, 0))
    out.paste(Image.merge("RGB", (gray, gray, gray)), (0, 0), a)
    out.putalpha(a)
    return out


# 系列目录 -> (配色, 文件名模板, 灰图文件名)
SERIES = [
    ("01_FRUIT",         "amethyst", "{i}_Fruit",         None),
    ("02_Fruit slice",   "ruby",     "{i}_Slice",         None),
    ("03_Donut",         "emerald",  "{i}_Donut",         None),
    ("04_Cookie",        "pearl",    "{i}_Cookie",        "CookieGray"),
    ("05_Candy",         "sapphire", "{i}_Candy",         "CandyGray"),
    ("06_Fastfood",      "meteor",   "{i}_Fastfood",      "FastfoodGray"),
    ("07_Japanfood",     "gold",     "{i}_Japanfood",     "JapanfoodGray"),
    ("08_Chinese food",  "magenta",  "{i}_Chinese food",  "ChinesefoodGray"),
]


def build_all(outdir=".", size=222):
    total = 0
    for folder, fam, tpl, gray_name in SERIES:
        d = os.path.join(outdir, folder)
        os.makedirs(d, exist_ok=True)
        for i in range(1, 12):
            g = make_gem(fam, i, size)
            g.save(os.path.join(d, tpl.format(i=i) + ".png"))
            total += 1
        if gray_name:
            to_gray(make_gem(fam, 11, size)).save(os.path.join(d, gray_name + ".png"))
            total += 1
    print(f"共生成 {total} 张 -> {outdir}")


if __name__ == "__main__":
    if len(sys.argv) > 1 and sys.argv[1] == "--all":
        build_all(sys.argv[2] if len(sys.argv) > 2 else "_Backup/gem_all")
    else:
        outdir = sys.argv[1] if len(sys.argv) > 1 else "_Backup/gemtest"
        os.makedirs(outdir, exist_ok=True)
        tests = [
            ("t1_shards",   make_gem("amethyst", 1)),
            ("t2_shards6",  make_gem("amethyst", 2)),
            ("t3_oval",     make_gem("ruby", 3)),
            ("t4_twin",     make_gem("emerald", 4)),
            ("t5_crystal",  make_gem("sapphire", 5)),
            ("t6_crystal3", make_gem("emerald", 7)),
            ("t7_facet8",   make_gem("sapphire", 8)),
            ("t8_crown10",  make_gem("gold", 10)),
            ("t9_legend11", make_gem("magenta", 11)),
        ]
        for n, im in tests:
            im.save(os.path.join(outdir, n + ".png"))
        print("生成", len(tests), "张 ->", outdir)
