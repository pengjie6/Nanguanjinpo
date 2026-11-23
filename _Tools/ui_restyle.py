# -*- coding: utf-8 -*-
"""
UI 统一调色板重绘（零成本方案）

原理：把每张图转到 HSV，按色相分桶映射到统一的"奶油甜品店"色板，
保留原图的 V（明度）结构 —— 也就是说高光还在原来的位置、阴影还在原来的位置、
轮廓和透明通道一模一样，只是颜色换了一套。

输出尺寸、文件格式、alpha 通道完全不变，替换后 prefab 引用不会断。
"""
import os
import sys
import numpy as np
from PIL import Image

# ---------------------------------------------------------------- 目标色板
# 每个桶: (目标色相 0-255, 饱和度系数, 明度系数, 饱和度加成)
# 色相 0-255 对应 0-360 度，即 *360/255
BUCKETS = [
    # name,      h_lo, h_hi,  target_h, s_mul, v_mul, s_add
    ("red",        0,   12,      6,     0.94,  1.00,   0),
    ("red2",     243,  256,      6,     0.94,  1.00,   0),
    ("orange",    12,   26,     18,     0.92,  1.00,   0),
    ("yellow",    26,   46,     35,     0.95,  1.00,   0),
    ("yellowgr",  46,   72,     48,     0.88,  1.00,   0),
    ("green",     72,  112,     82,     0.94,  1.01,   0),
    ("teal",     112,  142,    130,     0.74,  1.00,   0),
    ("blue",     142,  178,    150,     0.90,  1.00,   0),
    ("purple",   178,  208,    190,     0.72,  1.00,   0),
    ("magenta",  208,  243,    226,     0.76,  1.00,   0),
]

# 中性/低饱和区域 —— 统一成奶油白
NEUTRAL_S_THRESHOLD = 30          # HSV 里 S 的 0-255 尺度
NEUTRAL_TARGET_H = 32
NEUTRAL_S_MUL = 0.80
NEUTRAL_S_ADD = 9
NEUTRAL_V_MUL = 1.000

# 暗部（描边/阴影）—— 统一成暖棕，避免纯黑
DARK_V_THRESHOLD = 56
DARK_TARGET_H = 20
DARK_S_ADD = 8
DARK_S_MUL = 0.88


def _build_lut():
    """构建 256 项色相 -> (target_h, s_mul, v_mul, s_add) 的查找表"""
    h_t = np.zeros(256, dtype=np.float32)
    s_m = np.ones(256, dtype=np.float32)
    v_m = np.ones(256, dtype=np.float32)
    s_a = np.zeros(256, dtype=np.float32)
    for _name, lo, hi, th, sm, vm, sa in BUCKETS:
        h_t[lo:hi] = th
        s_m[lo:hi] = sm
        v_m[lo:hi] = vm
        s_a[lo:hi] = sa
    return h_t, s_m, v_m, s_a


H_T, S_M, V_M, S_A = _build_lut()


def restyle_image(im: Image.Image, strength: float = 1.0) -> Image.Image:
    """
    对单张 RGBA 图做统一调色。
    strength: 0 = 原图，1 = 完全套用色板。用于控制改动幅度。
    """
    im = im.convert("RGBA")
    alpha = im.getchannel("A")
    rgb = im.convert("RGB")
    hsv = np.array(rgb.convert("HSV"), dtype=np.float32)      # (H,S,V) in 0..255
    h = hsv[:, :, 0]
    s = hsv[:, :, 1]
    v = hsv[:, :, 2]

    hi = np.clip(h, 0, 255).astype(np.uint8)
    t_h = H_T[hi]
    s_mul = S_M[hi]
    v_mul = V_M[hi]
    s_add = S_A[hi]

    # ---- 中性色（低饱和）：走奶油白 ----
    neutral = s < NEUTRAL_S_THRESHOLD
    t_h = np.where(neutral, NEUTRAL_TARGET_H, t_h)
    s_mul = np.where(neutral, NEUTRAL_S_MUL, s_mul)
    s_add = np.where(neutral, NEUTRAL_S_ADD, s_add)
    v_mul = np.where(neutral, NEUTRAL_V_MUL, v_mul)

    # ---- 暗部（描边/阴影）：走暖棕，避免死黑 ----
    dark = v < DARK_V_THRESHOLD
    t_h = np.where(dark, DARK_TARGET_H, t_h)
    s_add = np.where(dark, s_add + DARK_S_ADD, s_add)
    s_mul = np.where(dark, s_mul * DARK_S_MUL, s_mul)

    new_h = t_h * strength + h * (1.0 - strength)
    new_s = np.clip(s * (s_mul * strength + (1 - strength)) + s_add * strength, 0, 255)
    new_v = np.clip(v * (v_mul * strength + (1 - strength)), 0, 255)

    out_hsv = np.stack([new_h, new_s, new_v], axis=-1).astype(np.uint8)
    out = Image.fromarray(out_hsv, mode="HSV").convert("RGB").convert("RGBA")
    out.putalpha(alpha)          # alpha 一个像素都不改
    return out


def _cover(im: Image.Image, tw: int, th: int) -> Image.Image:
    sw, sh = im.size
    scale = max(tw / sw, th / sh)
    nw, nh = max(1, int(sw * scale + 0.5)), max(1, int(sh * scale + 0.5))
    im = im.resize((nw, nh), Image.LANCZOS)
    l, t = (nw - tw) // 2, (nh - th) // 2
    return im.crop((l, t, l + tw, t + th))


def make_compare(orig: Image.Image, new: Image.Image, out_path: str, height: int = 300):
    """左右对比图，棋盘底以便看清透明区域"""
    def fit(im):
        r = height / im.height
        return im.resize((max(1, int(im.width * r)), height), Image.LANCZOS)

    a, b = fit(orig.convert("RGBA")), fit(new.convert("RGBA"))
    gap = 14
    canvas = Image.new("RGBA", (a.width + b.width + gap, height), (255, 255, 255, 255))
    # 棋盘格
    cell = 12
    for y in range(0, canvas.height, cell):
        for x in range(0, canvas.width, cell):
            if ((x // cell) + (y // cell)) % 2 == 0:
                canvas.paste((228, 228, 228, 255), (x, y, min(x + cell, canvas.width), min(y + cell, canvas.height)))
    canvas.paste(a, (0, 0), a)
    canvas.paste(b, (a.width + gap, 0), b)
    canvas.convert("RGB").save(out_path, quality=95)


# ---------------------------------------------------------------- 命令行
if __name__ == "__main__":
    # 用法: python ui_restyle.py <outdir> <file1> [file2 ...]
    outdir = sys.argv[1]
    files = sys.argv[2:]
    os.makedirs(outdir, exist_ok=True)
    for p in files:
        orig = Image.open(p).convert("RGBA")
        new = restyle_image(orig, 1.0)
        tag = os.path.splitext(os.path.basename(p))[0]
        new.save(os.path.join(outdir, tag + ".png"))
        make_compare(orig, new, os.path.join(outdir, "compare_" + tag + ".png"))
        print("OK", tag, orig.size)
