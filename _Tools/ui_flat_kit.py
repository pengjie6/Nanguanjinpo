# -*- coding: utf-8 -*-
"""
扁平风格 UI 生成器（零成本，纯代码绘制）

设计语言（与原来的木质 + 果冻高光 + 3D 厚涂彻底区分）：
- 纯色块，无渐变、无镜面高光、无纹理
- 细描边（深青色）
- 大圆角
- 按钮底部有一条深色"厚度带"（扁平设计里替代立体投影的做法）
- 面板带极轻的柔和外部投影

输出尺寸与元素原始尺寸一致，带抗锯齿与透明通道。
"""
import os
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

SS = 4

# ---------------------------------------------------------------- 色板（宝石主题）
# 注意：面板保持浅色。游戏里的 Text 是深色字，面板改深色会导致文字全部看不清。
INK = (24, 38, 66)            # 深墨蓝，统一描边
MINT = (62, 207, 180)         # 霓虹青（主色）
MINT_D = (38, 160, 138)
CORAL = (240, 101, 95)        # 珊瑚红（危险/关闭）
CORAL_D = (196, 68, 64)
CREAM = (250, 252, 255)       # 冷调奶白
PAPER = (255, 255, 255)       # 面板纯白
PALE_BLUE = (139, 111, 232)   # 宝石紫（次级按钮）
PALE_BLUE_D = (107, 79, 196)
YELLOW = (245, 196, 73)       # 金币金
YELLOW_D = (214, 158, 31)
ACCENT = (62, 207, 180)       # 顶部高光条颜色


def _round_mask(w, h, r):
    m = Image.new("L", (w, h), 0)
    ImageDraw.Draw(m).rounded_rectangle([0, 0, w - 1, h - 1], radius=r, fill=255)
    return m


def flat_button(w, h, fill, depth, radius=None, border=3):
    """扁平按钮：纯色 + 底部厚度带 + 细描边"""
    W, H = w * SS, h * SS
    r = int(H / 2) if radius is None else int(radius * SS)
    b = max(2, int(border * SS))

    m_out = np.array(_round_mask(W, H, r), np.float32) / 255.0
    inner = Image.new("L", (W, H), 0)
    ImageDraw.Draw(inner).rounded_rectangle(
        [b, b, W - 1 - b, H - 1 - b], radius=max(1, r - b), fill=255)
    m_in = np.array(inner, np.float32) / 255.0

    out = np.array(fill, np.float32)[None, None, :] * m_in[..., None]

    # 底部厚度带：从 78% 高度开始填充深色
    yy = np.linspace(0, 1, H, dtype=np.float32)[:, None]
    band = (yy > 0.80).astype(np.float32)
    band = np.clip((yy - 0.80) / 0.045, 0, 1)          # 边缘柔和过渡
    out = out * (1 - (band * m_in)[..., None]) + \
          np.array(depth, np.float32)[None, None, :] * (band * m_in)[..., None]

    # 描边
    out = out * (1 - ((m_out - m_in) > 0)[..., None] * 0) + \
          np.array(INK, np.float32)[None, None, :] * (m_out - m_in)[..., None]

    out = np.clip(out, 0, 255).astype(np.uint8)
    img = Image.fromarray(out, "RGB").convert("RGBA").resize((w, h), Image.LANCZOS)
    a = Image.fromarray((m_out * 255).astype(np.uint8), "L").resize((w, h), Image.LANCZOS)
    img.putalpha(a)
    return img


def flat_panel(w, h, fill=(251, 253, 255), radius=26, border=3, shadow=True, accent=True):
    """
    扁平面板：极浅冷白底 + 深墨蓝描边 + 一圈霓虹青内镶边（宝石感）+ 柔和外投影。
    内镶边距外框 5px，绝对不会碰到内容区的标题和按钮。
    """
    W, H = w * SS, h * SS
    r = int(radius * SS)
    b = max(2, int(border * SS))
    inset = b + int(5.0 * SS)

    m_out = np.array(_round_mask(W, H, r), np.float32) / 255.0

    def inner_mask(pad, rad):
        m = Image.new("L", (W, H), 0)
        ImageDraw.Draw(m).rounded_rectangle(
            [pad, pad, W - 1 - pad, H - 1 - pad], radius=max(1, rad), fill=255)
        return np.array(m, np.float32) / 255.0

    m_in = inner_mask(b, r - b)
    m_ac = inner_mask(inset, max(1, r - inset))

    out = np.array(fill, np.float32)[None, None, :] * m_in[..., None]

    # 外描边：深墨蓝
    out += np.array(INK, np.float32)[None, None, :] * (m_out - m_in)[..., None]

    # 内镶边：霓虹青细线（半透明，像宝石边框）
    if accent:
        ring = (m_in - m_ac)[..., None] * 0.62
        out = out * (1 - ring) + np.array(ACCENT, np.float32)[None, None, :] * ring

    out = np.clip(out, 0, 255).astype(np.uint8)
    img = Image.fromarray(out, "RGB").convert("RGBA").resize((w, h), Image.LANCZOS)
    a = Image.fromarray((m_out * 255).astype(np.uint8), "L").resize((w, h), Image.LANCZOS)
    img.putalpha(a)

    if shadow:
        sh = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        d = ImageDraw.Draw(sh)
        d.rounded_rectangle([2, 4, w - 3, h - 1], radius=radius, fill=(47, 93, 80, 40))
        sh = sh.filter(ImageFilter.GaussianBlur(4))
        base = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        base.alpha_composite(sh)
        base.alpha_composite(img)
        return base
    return img


def flat_bar(w, h, fill=CREAM, radius=18, border=3):
    return flat_panel(w, h, fill=fill, radius=radius, border=border, shadow=True)


if __name__ == "__main__":
    outdir = sys.argv[1]
    os.makedirs(outdir, exist_ok=True)

    jobs = [
        # name,                  fn, (w,h), color
        ("btn_green_217x94",     "btn", (217, 94), (MINT, MINT_D)),
        ("btn_blue_110x110",     "btn", (110, 110), (PALE_BLUE, PALE_BLUE_D)),
        ("btn_coral_217x94",     "btn", (217, 94), (CORAL, CORAL_D)),
        ("btn_yellow_116x116",   "btn", (116, 116), (YELLOW, YELLOW_D)),
        ("btn_green_173x116",    "btn", (173, 116), (MINT, MINT_D)),
        ("btn_green_151x61",     "btn", (151, 61), (MINT, MINT_D)),
        ("btn_blue_L_281x92",    "btn", (281, 92), (PALE_BLUE, PALE_BLUE_D)),
        ("btn_white_118x122",    "btn", (118, 122), (PAPER, (226, 220, 208))),
        ("popup_648x915",        "panel", (648, 915), None),
        ("popup_664x942",        "panel", (664, 942), None),
        ("popup_664x1028",       "panel", (664, 1028), None),
        ("p_bottom_720x131",     "bar", (720, 131), None),
        ("p_rank_user_556x150",  "bar", (556, 150), None),
        ("p_coin_224x81",        "bar", (224, 81), None),
        ("p_language_381x97",    "bar", (381, 97), None),
        ("p_item_142x142",       "panel", (142, 142), None),
        ("p_shop_s_185x254",     "panel", (185, 254), None),
        ("paper_188x174",        "panel", (188, 174), None),
        ("paper_L_542x174",      "bar", (542, 174), None),
    ]

    for name, kind, size, col in jobs:
        w, h = size
        if kind == "btn":
            im = flat_button(w, h, col[0], col[1],
                             radius=None if w / h > 1.7 else 24)
        elif kind == "bar":
            im = flat_bar(w, h)
        else:
            im = flat_panel(w, h)
        im.save(os.path.join(outdir, name + ".png"))
        print("OK", name, size)
