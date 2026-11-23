# -*- coding: utf-8 -*-
"""
商店皮肤横幅 + 金币（代码绘制）

横幅：把某系列的 1~11 级宝石按"中间大、两侧小"的扇形堆叠，还原原图的全家福构图。
金币：金色圆币 + 内环 + 中心宝石菱形 + 高光。
"""
import os
import sys
import math
from PIL import Image, ImageDraw

SS = 4
INK = (28, 34, 52)
GOLD = ((150, 102, 20), (214, 158, 34), (248, 206, 92), (255, 238, 170), (255, 252, 226))


def make_coin(size=96):
    W = size * SS
    im = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    cx, cy = W / 2, W / 2
    dark, mid, light, pale, hi = GOLD
    lw = max(2, int(2.6 * SS))

    R = W * 0.46
    d.ellipse([cx - R, cy - R, cx + R, cy + R], fill=mid, outline=INK, width=lw)
    # 内环
    R2 = R * 0.76
    d.ellipse([cx - R2, cy - R2, cx + R2, cy + R2], fill=light, outline=dark, width=max(1, int(1.8 * SS)))
    # 中心菱形宝石
    r = R * 0.44
    d.polygon([(cx, cy - r), (cx + r * 0.62, cy), (cx, cy + r), (cx - r * 0.62, cy)],
              fill=pale, outline=dark, width=max(1, int(1.6 * SS)))
    d.polygon([(cx, cy - r), (cx + r * 0.20, cy), (cx, cy + r * 0.10), (cx - r * 0.20, cy)], fill=hi)
    # 左上高光弧
    d.arc([cx - R * 0.86, cy - R * 0.86, cx + R * 0.16, cy + R * 0.16],
          start=185, end=250, fill=hi, width=max(2, int(2.4 * SS)))
    return im.resize((size, size), Image.LANCZOS)


def make_banner(series_dir, out_path, w, h, gray=False):
    """把 11 级宝石按扇形堆叠成横幅"""
    files = []
    for i in range(1, 12):
        for f in os.listdir(series_dir):
            if f.startswith(f"{i}_") and f.endswith(".png"):
                files.append((i, os.path.join(series_dir, f)))
                break

    canvas = Image.new("RGBA", (w * 2, h * 2), (0, 0, 0, 0))
    CW, CH = canvas.size
    cx, cy = CW / 2, CH * 0.60

    # 原图是"紧凑堆叠"：中心一个大的占四成宽，两侧小的紧贴它挤成一堆
    center_s = min(CW * 0.42, CH * 0.92)
    side_s = center_s * 0.54
    step = center_s * 0.198

    slots = [0]
    for k in range(1, 6):
        slots += [-k, k]

    # 从外到内画，中心的压在最后
    for slot in sorted(slots, key=lambda s: -abs(s)):
        k = abs(slot)
        idx = max(1, min(11, 11 - k))
        path = next((p for i, p in files if i == idx), None)
        if not path:
            continue

        if k == 0:
            s, y = center_s, cy
        else:
            s = side_s * (1.06 - (k - 1) * 0.05)
            y = cy - CH * 0.135 * (((k * 2) % 3) - 1)
        x = cx + slot * step

        g = Image.open(path).convert("RGBA")
        s = int(s)
        g = g.resize((s, s), Image.LANCZOS)
        canvas.alpha_composite(g, (int(x - s / 2), int(y - s / 2)))

    if gray:
        r, g2, b, a = canvas.split()
        lg = Image.merge("RGB", (r, g2, b)).convert("L").point(lambda v: min(240, int(v * 0.40 + 78)))
        out = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
        out.paste(Image.merge("RGB", (lg, lg, lg)), (0, 0), a)
        out.putalpha(a)
        canvas = out

    canvas.resize((w, h), Image.LANCZOS).save(out_path)
    return out_path


SHOP_MAP = {
    "Default":     "01_FRUIT",
    "Slice":       "02_Fruit slice",
    "Donut":       "03_Donut",
    "Cookie":      "04_Cookie",
    "Candy":       "05_Candy",
    "Fastfood":    "06_Fastfood",
    "Japanfood":   "07_Japanfood",
    "Chinesefood": "08_Chinese food",
}


def main():
    gem_root, out_root = sys.argv[1], sys.argv[2]
    os.makedirs(out_root, exist_ok=True)

    # 金币
    c = make_coin(96)
    c.save(os.path.join(out_root, "coin.png"))
    print("coin ok")

    # 横幅
    sizes = {
        "Default": (688, 323), "Slice": (698, 315), "Donut": (690, 291),
        "Cookie": (714, 302), "Candy": (702, 300), "Fastfood": (725, 306),
        "Japanfood": (717, 318), "Chinesefood": (707, 295),
    }
    for key, folder in SHOP_MAP.items():
        sd = os.path.join(gem_root, folder)
        if not os.path.isdir(sd):
            print("缺目录", sd); continue
        w, h = sizes[key]
        make_banner(sd, os.path.join(out_root, key + ".png"), w, h, gray=False)
        make_banner(sd, os.path.join(out_root, key + "Gray.png"), w, h, gray=True)
        print("banner", key, w, h)


if __name__ == "__main__":
    main()
