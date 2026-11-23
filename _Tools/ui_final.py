# -*- coding: utf-8 -*-
"""
宝石主题 UI 皮肤生成（代码绘制，零成本）

覆盖：按钮、面板、底栏、卡片、纯色底板、背景。
不处理：带具体图标的按钮（btn_home/btn_rank 等）和 icon_* 系列 —— 那些单独用图标绘制器。

所有输出尺寸与原图完全一致，文件名对应，替换后 prefab 引用不断。
"""
import os
import sys
import math
import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ui_flat_kit import (flat_button, flat_panel, flat_bar,
                         INK, MINT, MINT_D, CORAL, CORAL_D, CREAM, PAPER,
                         PALE_BLUE, PALE_BLUE_D, YELLOW, YELLOW_D, ACCENT)

SS = 4

# 背景用的深色主题
BG_TOP = (18, 28, 54)        # 深夜蓝
BG_BOT = (24, 62, 74)        # 深青
BG_STAR = (140, 210, 230)


# ------------------------------------------------------------------ 背景
def make_bg(w, h, top=BG_TOP, bot=BG_BOT, stars=True, panel=False, seed=7):
    """竖直渐变背景 + 细微星点 + 可选中央面板"""
    W, H = w, h
    t = np.linspace(0, 1, H, dtype=np.float32)[:, None]
    cols = np.array(top, np.float32)[None, :] * (1 - t) + np.array(bot, np.float32)[None, :] * t
    arr = np.repeat(cols[:, None, :], W, axis=1).astype(np.uint8)
    im = Image.fromarray(arr, "RGB").convert("RGBA")
    d = ImageDraw.Draw(im)

    if stars:
        rng = np.random.RandomState(seed)
        n = max(24, (w * h) // 22000)
        for _ in range(n):
            x = rng.randint(0, w)
            y = rng.randint(0, int(h * 0.78))
            r = rng.choice([1, 1, 1, 2, 2, 3])
            a = int(rng.uniform(40, 130))
            d.ellipse([x - r, y - r, x + r, y + r], fill=BG_STAR + (a,))

    if panel:
        pw, ph = int(w * 0.82), int(h * 0.66)
        px, py = (w - pw) // 2, int(h * 0.16)
        d.rounded_rectangle([px, py, px + pw, py + ph], radius=int(w * 0.05),
                            fill=(247, 251, 255, 255), outline=INK + (255,),
                            width=max(2, int(w * 0.006)))
        d.rounded_rectangle([px + int(w * 0.015), py + int(w * 0.015),
                             px + pw - int(w * 0.015), py + ph - int(w * 0.015)],
                            radius=int(w * 0.04), outline=ACCENT + (255,),
                            width=max(2, int(w * 0.004)))
    return im


# ------------------------------------------------------------------ 进度条
def make_loadbar(w, h, ratio_color=MINT, back=(226, 236, 245)):
    """加载/进度条底槽"""
    return flat_button(w, h, back, (206, 218, 232), radius=None, border=3)


# ------------------------------------------------------------------ 清单
BTN = [
    # (相对路径, 宽, 高, 颜色对)
    ("7_menu/btn_green.png",              217, 94,  (MINT, MINT_D)),
    ("2_revive/btn_green.png",            217, 94,  (MINT, MINT_D)),
    ("8_dailygift/btn_green.png",         217, 94,  (MINT, MINT_D)),
    ("7_menu/btn_blue_s.png",             110, 110, (PALE_BLUE, PALE_BLUE_D)),
    ("12_Rank(menu)/btn_blue_s.png",      110, 110, (PALE_BLUE, PALE_BLUE_D)),
    ("11_shop/btn_blue_s.png",            110, 110, (PALE_BLUE, PALE_BLUE_D)),
    ("1_gameplay/btn_blue_c.png",         110, 110, (PALE_BLUE, PALE_BLUE_D)),
    ("9_skin/btn_blue_s.png",             149, 59,  (PALE_BLUE, PALE_BLUE_D)),
    ("5_setting/btn_green_S.png",         173, 116, (MINT, MINT_D)),
    ("3_lose/btn_reset.png",              173, 116, (MINT, MINT_D)),
    ("5_setting/btn_red_S.png",           116, 116, (CORAL, CORAL_D)),
    ("2_revive/btn_red.png",              217, 94,  (CORAL, CORAL_D)),
    ("5_setting/btn_yellow_s.png",        116, 116, (YELLOW, YELLOW_D)),
    ("9_skin/btn_yellow_s.png",           149, 59,  (YELLOW, YELLOW_D)),
    ("5_setting/btn_white.png",           118, 122, (PAPER, (222, 228, 238))),
    ("11_shop/btn_green_shop.png",        151, 61,  (MINT, MINT_D)),
    ("9_skin/btn_green_ads.png",          151, 61,  (MINT, MINT_D)),
    ("8_dailygift/btn_blue_L.png",        281, 92,  (PALE_BLUE, PALE_BLUE_D)),
    ("7_menu/btn_.png",                   45, 45,   (MINT, MINT_D)),
    ("11_shop/btn_.png",                  45, 45,   (MINT, MINT_D)),
    ("12_Rank(menu)/btn_.png",            45, 45,   (MINT, MINT_D)),
]

PANEL = [
    ("5_setting/popup_boardwood.png",     648, 915),
    ("2_revive/popup_boardwood.png",      664, 942),
    ("3_lose/popup_boardwood_L.png",      664, 1028),
    ("8_dailygift/popup_boardwood.png",   663, 1029),
    ("9_skin/p_boardwood_skin.png",       539, 318),
    ("9_skin/p_BG.png",                   654, 641),
    ("9_skin/p_skin.png",                 654, 641),
    ("12_Rank(menu)/p_rank_L.png",        654, 795),
    ("11_shop/p_shop_s.png",              185, 254),
    ("11_shop/p_removeADS.png",           570, 174),
    ("12_Rank(menu)/p_rank_choose.png",   185, 95),
    ("7_menu/choose.png",                 199, 131),
    ("11_shop/choose.png",                170, 131),
    ("8_dailygift/popup_paper.png",       188, 174),
    ("8_dailygift/popup_paper_take.png",  152, 65),
    ("9_skin/p_skin_white.png",           183, 252),
    ("9_skin/p_skin_yellow.png",          183, 252),
    ("9_skin/landscape.png",              183, 252),
    ("9_skin/p_unchoose__skin.png",       253, 166),
    ("1_gameplay/p_next.png",             164, 169),
    ("1_gameplay/p_item.png",             142, 142),
    ("1_gameplay/p_allsetting.png",       102, 385),
]

BAR = [
    ("7_menu/p_bottom.png",               720, 131),
    ("12_Rank(menu)/p_rank_user.png",     556, 150),
    ("12_Rank(menu)/p_rank_user_yel.png", 556, 150),
    ("11_shop/p_coin.png",                224, 81),
    ("7_menu/p_coin.png",                 224, 81),
    ("5_setting/p_language.png",          381, 97),
    ("8_dailygift/popup_paper_L.png",     542, 174),
    ("9_skin/p_skin_ngang.png",           556, 150),
]

BACKDROP = [
    ("1_gameplay/BG_default.png",         720, 1280, False),
    ("9_skin/BG_skin.png",                720, 1280, True),
    ("10_spin/BG_shop.png",               720, 1280, True),
    ("11_shop/BG_shop.png",               720, 1278, True),
    ("1_gameplay/pool_default.png",       720, 716,  False),
    ("1_gameplay/line.png",               724, 1280, False),
]


def main():
    out = sys.argv[1]
    root = os.path.join(out, "UI_FoodMerge")
    n = 0

    for rel, w, h, pal in BTN:
        im = flat_button(w, h, pal[0], pal[1], radius=None if w / h > 1.7 else 24)
        p = os.path.join(root, rel)
        os.makedirs(os.path.dirname(p), exist_ok=True)
        im.save(p); n += 1

    for rel, w, h in PANEL:
        im = flat_panel(w, h)
        p = os.path.join(root, rel)
        os.makedirs(os.path.dirname(p), exist_ok=True)
        im.save(p); n += 1
        if rel.endswith("popup_paper.png"):
            # 灰态版本
            g = gray_ver(im)
            g.save(p.replace("popup_paper.png", "popup_paper_grey.png")); n += 1

    for rel, w, h in BAR:
        im = flat_bar(w, h)
        p = os.path.join(root, rel)
        os.makedirs(os.path.dirname(p), exist_ok=True)
        im.save(p); n += 1
        if rel.endswith("popup_paper_L.png"):
            gray_ver(im).save(p.replace("popup_paper_L.png", "popup_paper_L_grey.png")); n += 1

    for rel, w, h, has_panel in BACKDROP:
        im = make_bg(w, h, panel=has_panel)
        p = os.path.join(root, rel)
        os.makedirs(os.path.dirname(p), exist_ok=True)
        im.save(p); n += 1

    # 皮肤格子的灰态
    src = os.path.join(root, "9_skin/p_skin_white.png")
    if os.path.exists(src):
        gray_ver(Image.open(src)).save(os.path.join(root, "9_skin/p_skin_grey.png")); n += 1

    print(f"共生成 {n} 张 UI -> {root}")


def gray_ver(im):
    im = im.convert("RGBA")
    r, g, b, a = im.split()
    gray = Image.merge("RGB", (r, g, b)).convert("L").point(lambda v: min(240, int(v * 0.42 + 78)))
    out = Image.new("RGBA", im.size, (0, 0, 0, 0))
    out.paste(Image.merge("RGB", (gray, gray, gray)), (0, 0), a)
    out.putalpha(a)
    return out


if __name__ == "__main__":
    main()
