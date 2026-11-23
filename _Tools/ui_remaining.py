# -*- coding: utf-8 -*-
"""
剩余旧 UI 贴图重绘（纯代码，零成本零水印）
统一新主题：深墨蓝 #1A2842 + 霓虹青 #3ECFB4 + 宝石紫 #8B6FE8 + 暖金 #F4C456

用法：
    python _Tools/ui_remaining.py            # 输出到 _Backup/ui_remain
    python _Tools/ui_remaining.py 输出目录
"""
import math
import os
import sys
from PIL import Image, ImageDraw, ImageFilter

SS = 3                      # 超采样倍数

INK = (30, 44, 70, 255)
NAVY = (26, 40, 66, 255)
NAVY2 = (38, 56, 88, 255)
NAVY3 = (52, 72, 108, 255)
TEAL = (62, 207, 180, 255)
TEAL_D = (32, 148, 128, 255)
TEAL_L = (168, 244, 226, 255)
PURP = (139, 111, 232, 255)
PURP_D = (98, 74, 182, 255)
GOLD = (244, 196, 86, 255)
GOLD_L = (255, 228, 148, 255)
GOLD_D = (188, 136, 30, 255)
WHITE = (255, 255, 255, 255)
CREAM = (255, 249, 238, 255)
RED = (228, 88, 76, 255)
RED_D = (176, 52, 46, 255)
CLEAR = (0, 0, 0, 0)


# ------------------------------------------------------------------ 基础工具
def canvas(w, h):
    W, H = int(w * SS), int(h * SS)
    im = Image.new("RGBA", (W, H), CLEAR)
    return im, ImageDraw.Draw(im), W, H


def done(im, w, h):
    return im.resize((int(w), int(h)), Image.LANCZOS)


def lw(px):
    return max(1, int(px * SS))


def rr(d, box, r, fill=None, outline=None, width=0):
    x0, y0, x1, y1 = box
    d.rounded_rectangle([x0, y0, x1, y1], radius=r, fill=fill, outline=outline, width=width)


def vgrad(w, h, top, bottom):
    """竖直渐变图"""
    img = Image.new("RGBA", (w, h), CLEAR)
    d = ImageDraw.Draw(img)
    for y in range(h):
        t = y / max(1, h - 1)
        c = tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3)) + (255,)
        d.line([(0, y), (w, y)], fill=c)
    return img


def fill_with(mask_box_size, painter, gradient):
    """用 painter 画出的形状当遮罩，把渐变贴进去"""
    W, H = mask_box_size
    mask = Image.new("L", (W, H), 0)
    md = ImageDraw.Draw(mask)
    painter(md)
    out = Image.new("RGBA", (W, H), CLEAR)
    out.paste(gradient, (0, 0), mask)
    return out


def bez(p0, p1, p2, n=24):
    """二次贝塞尔采样点"""
    out = []
    for i in range(n + 1):
        t = i / n
        x = (1 - t) ** 2 * p0[0] + 2 * (1 - t) * t * p1[0] + t ** 2 * p2[0]
        y = (1 - t) ** 2 * p0[1] + 2 * (1 - t) * t * p1[1] + t ** 2 * p2[1]
        out.append((x, y))
    return out


def poly(d, pts, fill=None, outline=None, width=0):
    d.polygon([tuple(p) for p in pts], fill=fill, outline=outline, width=width)


def star_pts(cx, cy, r_out, r_in, n=5, rot=-math.pi / 2):
    pts = []
    for i in range(n * 2):
        r = r_out if i % 2 == 0 else r_in
        a = rot + i * math.pi / n
        pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


def sparkle(d, cx, cy, r, color=WHITE):
    pts = []
    for i in range(8):
        a = i * math.pi / 4
        rr_ = r if i % 2 == 0 else r * 0.32
        pts.append((cx + rr_ * math.cos(a), cy + rr_ * math.sin(a)))
    d.polygon(pts, fill=color)


def gem(d, cx, cy, r, outer=PURP, light=TEAL_L, dark=PURP_D, sides=6, rot=-math.pi / 2):
    """小宝石：外轮廓 + 亮面 + 台面"""
    pts = [(cx + r * math.cos(rot + 2 * math.pi * i / sides),
            cy + r * math.sin(rot + 2 * math.pi * i / sides)) for i in range(sides)]
    d.polygon(pts, fill=outer, outline=INK, width=lw(1.6))
    inner = [(cx + r * 0.62 * math.cos(rot + 2 * math.pi * i / sides),
              cy + r * 0.62 * math.sin(rot + 2 * math.pi * i / sides)) for i in range(sides)]
    d.polygon(inner, fill=light)
    hi = [(cx - r * 0.22, cy - r * 0.30), (cx + r * 0.06, cy - r * 0.42), (cx - r * 0.05, cy + r * 0.10)]
    d.polygon(hi, fill=WHITE if light != WHITE else dark)


# ------------------------------------------------------------------ 抽奖轮盘
def s_spin(w=523, h=520):
    im, d, W, H = canvas(w, h)
    cx, cy, R = W / 2, H / 2, min(W, H) * 0.47
    # 外圈金环
    d.ellipse([cx - R, cy - R, cx + R, cy + R], fill=GOLD, outline=INK, width=lw(3))
    d.ellipse([cx - R * 0.955, cy - R * 0.955, cx + R * 0.955, cy + R * 0.955],
              fill=NAVY, outline=INK, width=lw(2))
    # 8 个扇区（浅色，保证上面叠的深色数字看得清）
    n = 8
    for i in range(n):
        a0 = -90 + i * 360 / n
        a1 = a0 + 360 / n
        col = (255, 249, 236, 255) if i % 2 == 0 else (200, 240, 228, 255)
        d.pieslice([cx - R * 0.93, cy - R * 0.93, cx + R * 0.93, cy + R * 0.93],
                   a0, a1, fill=col, outline=TEAL_L, width=lw(1.5))
    # 细金线分隔
    for i in range(n):
        a = math.radians(-90 + i * 360 / n)
        d.line([(cx, cy), (cx + R * 0.93 * math.cos(a), cy + R * 0.93 * math.sin(a))],
               fill=GOLD_D, width=lw(1.2))
    d.ellipse([cx - R * 0.93, cy - R * 0.93, cx + R * 0.93, cy + R * 0.93], outline=TEAL, width=lw(2.4))
    # 高光
    d.arc([cx - R * 0.86, cy - R * 0.86, cx + R * 0.86, cy + R * 0.86], 200, 260, fill=WHITE, width=lw(3))
    return done(im, w, h)


def s_spin_s(w=146, h=146):
    im, d, W, H = canvas(w, h)
    cx, cy, R = W / 2, H / 2, min(W, H) * 0.46
    d.ellipse([cx - R, cy - R, cx + R, cy + R], fill=NAVY, outline=INK, width=lw(2.4))
    d.ellipse([cx - R * 0.78, cy - R * 0.78, cx + R * 0.78, cy + R * 0.78], fill=TEAL_D)
    gem(d, cx, cy, R * 0.52, outer=PURP, light=PURP_D)
    return done(im, w, h)


def s_de(w=653, h=681):
    """轮盘底座：原来是木座 + 一堆水果，这里换成霓虹托架 + 宝石"""
    im, d, W, H = canvas(w, h)
    cx = W / 2
    top = H * 0.56
    bot = H * 1.02
    half_w = W * 0.45
    # 主体（上窄下宽的梯形）
    poly(d, [(cx - half_w * 0.72, top), (cx + half_w * 0.72, top),
             (cx + half_w, bot), (cx - half_w, bot)],
         fill=NAVY2, outline=INK, width=lw(3.4))
    # 内部面板
    poly(d, [(cx - half_w * 0.62, top + H * 0.05), (cx + half_w * 0.62, top + H * 0.05),
             (cx + half_w * 0.86, bot - H * 0.08), (cx - half_w * 0.86, bot - H * 0.08)],
         fill=NAVY3)
    # 金顶条
    d.rounded_rectangle([cx - half_w * 0.80, top - H * 0.018, cx + half_w * 0.80, top + H * 0.052],
                        radius=H * 0.032, fill=GOLD, outline=INK, width=lw(2.4))
    # 青色腰带
    d.rounded_rectangle([cx - half_w * 0.90, bot - H * 0.115, cx + half_w * 0.90, bot - H * 0.060],
                        radius=H * 0.028, fill=TEAL)
    # 底座前沿宝石
    for fx, c1, c2 in ((-0.30, GOLD, GOLD_D), (0.0, PURP, PURP_D), (0.30, TEAL, TEAL_D)):
        gem(d, cx + W * fx, top + H * 0.012, W * 0.062, outer=c1, light=c2)
    return done(im, w, h)


def s_arrow(w=104, h=98):
    im, d, W, H = canvas(w, h)
    cx = W / 2
    pts = [(cx, H * 0.94), (W * 0.06, H * 0.30), (W * 0.26, H * 0.30),
           (W * 0.26, H * 0.08), (W * 0.74, H * 0.08), (W * 0.74, H * 0.30), (W * 0.94, H * 0.30)]
    poly(d, pts, fill=GOLD, outline=INK, width=lw(3))
    poly(d, [(cx, H * 0.80), (W * 0.20, H * 0.38), (W * 0.36, H * 0.38), (W * 0.36, H * 0.18),
             (W * 0.64, H * 0.18), (W * 0.64, H * 0.38), (W * 0.80, H * 0.38)],
         fill=GOLD_L)
    d.ellipse([cx - W * 0.08, H * 0.34, cx + W * 0.08, H * 0.50], fill=PURP, outline=INK, width=lw(2))
    return done(im, w, h)


# ------------------------------------------------------------------ 奖池堆
def s_jackpot(w=884, h=472):
    """每日礼物的“一堆奖励”：宝石堆 + 宝箱"""
    im, d, W, H = canvas(w, h)
    mid_y = H * 0.62

    # 后排宝石（箱子后面探出来）
    back = [(-0.30, -0.14, 0.070, TEAL, TEAL_D), (-0.16, -0.22, 0.076, PURP, PURP_D),
            (-0.02, -0.25, 0.080, GOLD, GOLD_D), (0.13, -0.21, 0.076, RED, RED_D),
            (0.27, -0.13, 0.070, TEAL, TEAL_D)]
    for fx, fy, r, c1, c2 in back:
        gem(d, W * (0.5 + fx), mid_y - H * fy, W * r, outer=c1, light=c2, sides=6)

    # 宝箱（居中、够大）
    bw, bh = W * 0.26, H * 0.52
    bx, by = W * 0.5, mid_y + H * 0.08
    d.rounded_rectangle([bx - bw / 2, by - bh, bx + bw / 2, by],
                        radius=bw * 0.07, fill=NAVY, outline=INK, width=lw(3.4))
    d.rounded_rectangle([bx - bw / 2, by - bh, bx + bw / 2, by - bh * 0.56],
                        radius=bw * 0.07, fill=TEAL_D, outline=INK, width=lw(3.4))
    d.rounded_rectangle([bx - bw / 2 + W * 0.012, by - bh + H * 0.03, bx + bw / 2 - W * 0.012, by - bh * 0.62],
                        radius=bw * 0.05, fill=TEAL)
    # 金带 + 锁
    for fx in (-0.30, 0.30):
        d.rectangle([bx + bw * fx - W * 0.011, by - bh, bx + bw * fx + W * 0.011, by],
                    fill=GOLD, outline=INK, width=lw(2))
    d.rounded_rectangle([bx - W * 0.030, by - bh * 0.46, bx + W * 0.030, by - bh * 0.20],
                        radius=W * 0.010, fill=GOLD, outline=INK, width=lw(2.4))
    d.ellipse([bx - W * 0.010, by - bh * 0.38, bx + W * 0.010, by - bh * 0.30], fill=INK)

    # 前排宝石
    front = [(-0.235, 0.02, 0.062, GOLD, GOLD_D), (-0.135, 0.06, 0.066, PURP, PURP_D),
             (-0.045, 0.03, 0.070, TEAL, TEAL_D), (0.050, 0.07, 0.066, RED, RED_D),
             (0.140, 0.03, 0.062, PURP, PURP_D), (0.235, -0.02, 0.058, GOLD, GOLD_D)]
    for fx, fy, r, c1, c2 in front:
        gem(d, W * (0.5 + fx), mid_y + H * fy + H * 0.24, W * r, outer=c1, light=c2, sides=6)

    sparkle(d, W * 0.34, H * 0.34, W * 0.017)
    sparkle(d, W * 0.66, H * 0.30, W * 0.014)
    sparkle(d, W * 0.50, H * 0.24, W * 0.012)
    return done(im, w, h)


# ------------------------------------------------------------------ 木棚 / 宝箱
def s_maiche(w=521, h=121):
    """商店顶部雨棚：深蓝底 + 青白相间条纹 + 波浪下沿"""
    im, d, W, H = canvas(w, h)
    top = H * 0.14
    body_bot = H * 0.62
    n = 7
    sw = W / n
    # 底板
    d.rounded_rectangle([0, top, W, body_bot], radius=W * 0.015, fill=NAVY, outline=INK, width=lw(2.6))
    for i in range(n):
        x0 = i * sw
        col = TEAL if i % 2 == 0 else WHITE
        d.rectangle([x0 + W * 0.004, top + H * 0.03, x0 + sw - W * 0.004, body_bot - H * 0.02], fill=col)
    # 波浪下沿
    for i in range(n):
        cx = i * sw + sw / 2
        col = TEAL if i % 2 == 0 else WHITE
        d.chord([cx - sw / 2, body_bot - H * 0.16, cx + sw / 2, body_bot + H * 0.20], 0, 180,
                fill=col, outline=INK, width=lw(2.0))
    d.rounded_rectangle([0, top, W, body_bot], radius=W * 0.015, outline=INK, width=lw(2.6))
    # 顶杆
    d.rounded_rectangle([W * 0.015, H * 0.02, W * 0.985, H * 0.17], radius=H * 0.075,
                        fill=GOLD, outline=INK, width=lw(2.2))
    d.rounded_rectangle([W * 0.03, H * 0.05, W * 0.97, H * 0.10], radius=H * 0.03, fill=GOLD_L)
    return done(im, w, h)


def s_pool(w=720, h=716):
    """箱子皮肤：宝箱（原来被误换成一块深色）"""
    im, d, W, H = canvas(w, h)
    cx = W / 2
    bw, bh = W * 0.72, H * 0.56
    top = H * 0.26
    # 箱盖
    d.rounded_rectangle([cx - bw / 2, top, cx + bw / 2, top + bh * 0.52],
                        radius=bw * 0.10, fill=TEAL_D, outline=INK, width=lw(4))
    d.rounded_rectangle([cx - bw / 2 + W * 0.02, top + H * 0.03, cx + bw / 2 - W * 0.02, top + bh * 0.34],
                        radius=bw * 0.08, fill=TEAL)
    # 箱体
    d.rounded_rectangle([cx - bw / 2, top + bh * 0.44, cx + bw / 2, top + bh],
                        radius=bw * 0.07, fill=NAVY, outline=INK, width=lw(4))
    d.rounded_rectangle([cx - bw / 2 + W * 0.02, top + bh * 0.49, cx + bw / 2 - W * 0.02, top + bh * 0.94],
                        radius=bw * 0.06, fill=NAVY2)
    # 金带
    for fx in (-0.28, 0.28):
        d.rectangle([cx + bw * fx - W * 0.028, top, cx + bw * fx + W * 0.028, top + bh],
                    fill=GOLD, outline=INK, width=lw(2.4))
    # 锁
    d.rounded_rectangle([cx - W * 0.085, top + bh * 0.38, cx + W * 0.085, top + bh * 0.66],
                        radius=W * 0.03, fill=GOLD, outline=INK, width=lw(3))
    d.ellipse([cx - W * 0.03, top + bh * 0.44, cx + W * 0.03, top + bh * 0.55], fill=INK)
    # 盖子上的宝石
    gem(d, cx, top + H * 0.10, W * 0.085, outer=PURP, light=PURP_D, sides=6)
    sparkle(d, cx - W * 0.20, top + H * 0.09, W * 0.022)
    sparkle(d, cx + W * 0.21, top + H * 0.13, W * 0.017)
    return done(im, w, h)


# ------------------------------------------------------------------ 金币
def s_coin(w=96, h=96):
    im, d, W, H = canvas(w, h)
    cx, cy, R = W / 2, H / 2, min(W, H) * 0.46
    d.ellipse([cx - R, cy - R, cx + R, cy + R], fill=GOLD_D, outline=INK, width=lw(2.4))
    d.ellipse([cx - R * 0.86, cy - R * 0.86, cx + R * 0.86, cy + R * 0.86], fill=GOLD)
    d.ellipse([cx - R * 0.66, cy - R * 0.66, cx + R * 0.66, cy + R * 0.66], fill=GOLD_L)
    gem(d, cx, cy, R * 0.40, outer=WHITE, light=TEAL_L, dark=CLEAR, sides=4, rot=0)
    d.arc([cx - R * 0.90, cy - R * 0.90, cx + R * 0.90, cy + R * 0.90], 195, 255, fill=WHITE, width=lw(2.6))
    return done(im, w, h)


# ------------------------------------------------------------------ 按钮
def s_btn_home(w=116, h=116):
    im, d, W, H = canvas(w, h)
    r = W * 0.20
    d.rounded_rectangle([W * 0.05, H * 0.05, W * 0.95, H * 0.95], radius=r, fill=TEAL_D, outline=INK, width=lw(3))
    d.rounded_rectangle([W * 0.10, H * 0.10, W * 0.90, H * 0.86], radius=r * 0.85, fill=TEAL)
    # 房子
    cx, cy = W / 2, H * 0.52
    poly(d, [(cx, cy - H * 0.20), (cx + W * 0.20, cy + H * 0.02), (cx - W * 0.20, cy + H * 0.02)], fill=WHITE)
    d.rectangle([cx - W * 0.13, cy + H * 0.02, cx + W * 0.13, cy + H * 0.20], fill=WHITE)
    d.rectangle([cx - W * 0.05, cy + H * 0.08, cx + W * 0.05, cy + H * 0.20], fill=TEAL_D)
    return done(im, w, h)


def s_btn_rank(w=116, h=116):
    im, d, W, H = canvas(w, h)
    r = W * 0.20
    d.rounded_rectangle([W * 0.05, H * 0.05, W * 0.95, H * 0.95], radius=r, fill=GOLD_D, outline=INK, width=lw(3))
    d.rounded_rectangle([W * 0.10, H * 0.10, W * 0.90, H * 0.86], radius=r * 0.85, fill=GOLD)
    _trophy(d, W / 2, H * 0.50, W * 0.28, WHITE, (228, 248, 242, 255), INK)
    return done(im, w, h)


def s_btn_quit(w=100, h=105):
    im, d, W, H = canvas(w, h)
    cx, cy, R = W / 2, H / 2, min(W, H) * 0.44
    d.ellipse([cx - R, cy - R, cx + R, cy + R], fill=RED_D, outline=INK, width=lw(3))
    d.ellipse([cx - R * 0.84, cy - R * 0.84, cx + R * 0.84, cy + R * 0.84], fill=RED)
    k = R * 0.36
    d.line([(cx - k, cy - k), (cx + k, cy + k)], fill=WHITE, width=lw(6))
    d.line([(cx - k, cy + k), (cx + k, cy - k)], fill=WHITE, width=lw(6))
    return done(im, w, h)


def _trophy(d, cx, cy, R, body=GOLD, cup=GOLD_L, out=None):
    """奖杯：半圆杯身 + 双耳 + 杯柱 + 底座"""
    top = cy - R * 1.05
    bot = cy + R * 0.30
    # 杯身（上宽下窄）
    poly(d, [(cx - R, top + R * 0.30), (cx + R, top + R * 0.30),
             (cx + R * 0.52, bot), (cx - R * 0.52, bot)],
         fill=body, outline=out or INK, width=lw(2.2))
    d.pieslice([cx - R, top + R * 0.02, cx + R, top + R * 0.58], 180, 360, fill=body)
    # 杯口
    d.ellipse([cx - R * 0.94, top + R * 0.10, cx + R * 0.94, top + R * 0.40], fill=cup)
    # 双耳
    d.arc([cx - R * 1.42, top + R * 0.22, cx - R * 0.66, top + R * 1.05], 90, 270, fill=body, width=lw(4))
    d.arc([cx + R * 0.66, top + R * 0.22, cx + R * 1.42, top + R * 1.05], -90, 90, fill=body, width=lw(4))
    # 杯柱
    d.rectangle([cx - R * 0.20, bot, cx + R * 0.20, bot + R * 0.34], fill=body,
                outline=out, width=lw(2) if out else 0)
    # 底座
    d.rounded_rectangle([cx - R * 0.66, bot + R * 0.30, cx + R * 0.66, bot + R * 0.56],
                        radius=R * 0.10, fill=body, outline=out or INK, width=lw(2))


def s_trophy_choose(w=116, h=110):
    im, d, W, H = canvas(w, h)
    _trophy(d, W / 2, H * 0.50, W * 0.30)
    star_pts_c = star_pts(W * 0.50, H * 0.30, W * 0.09, W * 0.038)
    d.polygon(star_pts_c, fill=WHITE)
    return done(im, w, h)


# ------------------------------------------------------------------ 底部导航图标
def _icon_house(d, cx, cy, R, body=WHITE, accent=TEAL_D):
    poly(d, [(cx, cy - R * 0.95), (cx + R * 1.05, cy - R * 0.05), (cx - R * 1.05, cy - R * 0.05)], fill=body)
    d.rectangle([cx - R * 0.68, cy - R * 0.10, cx + R * 0.68, cy + R * 0.85], fill=body)
    d.rectangle([cx - R * 0.22, cy + R * 0.24, cx + R * 0.22, cy + R * 0.85], fill=accent)


def s_icon_home(w=109, h=106, bg=TEAL):
    im, d, W, H = canvas(w, h)
    _icon_house(d, W / 2, H * 0.52, W * 0.34, WHITE, TEAL_D if bg == TEAL else GOLD_D)
    return done(im, w, h)


def s_icon_home_choose(w=119, h=116):
    im, d, W, H = canvas(w, h)
    cx, cy = W / 2, H * 0.52
    d.ellipse([cx - W * 0.42, cy - W * 0.42, cx + W * 0.42, cy + W * 0.42], fill=(62, 207, 180, 70))
    _icon_house(d, cx, cy, W * 0.34, WHITE, TEAL_D)
    d.ellipse([cx - W * 0.47, cy - W * 0.47, cx + W * 0.47, cy + W * 0.47], outline=TEAL, width=lw(2.4))
    return done(im, w, h)


def s_icon_shop(w=93, h=100):
    im, d, W, H = canvas(w, h)
    d.rounded_rectangle([W * 0.12, H * 0.30, W * 0.88, H * 0.92], radius=W * 0.14, fill=TEAL, outline=INK, width=lw(2.6))
    d.rounded_rectangle([W * 0.22, H * 0.38, W * 0.78, H * 0.84], radius=W * 0.10, fill=TEAL_D)
    d.arc([W * 0.32, H * 0.10, W * 0.68, H * 0.46], 180, 360, fill=INK, width=lw(3))
    gem(d, W * 0.50, H * 0.60, W * 0.17, outer=GOLD, light=GOLD_D, sides=6)
    return done(im, w, h)


def _hanger(d, cx, cy, R, body=WHITE, accent=PURP_D, thick=5):
    """衣架：挂钩 + 三角架 + 横杆（用粗线段画，形状最稳）"""
    w = lw(thick)
    # 挂钩
    d.arc([cx - R * 0.22, cy - R * 1.34, cx + R * 0.22, cy - R * 0.90], 200, 380, fill=body, width=w)
    # 三角架
    d.line([(cx, cy - R * 0.58), (cx + R * 1.02, cy + R * 0.34), (cx - R * 1.02, cy + R * 0.34),
            (cx, cy - R * 0.58)], fill=body, width=w, joint="curve")
    # 横杆
    d.line([(cx - R * 1.10, cy + R * 0.44), (cx + R * 1.10, cy + R * 0.44)], fill=accent, width=w)


def s_icon_skin(w=134, h=93):
    im, d, W, H = canvas(w, h)
    _hanger(d, W / 2, H * 0.60, W * 0.22, WHITE, PURP_D)
    return done(im, w, h)


def s_icon_skin_choose(w=144, h=103):
    im, d, W, H = canvas(w, h)
    cx, cy = W / 2, H * 0.52
    d.rounded_rectangle([W * 0.06, H * 0.14, W * 0.94, H * 0.90], radius=W * 0.12,
                        fill=(139, 111, 232, 60), outline=PURP, width=lw(2.4))
    _hanger(d, cx, cy + H * 0.06, W * 0.21, WHITE, PURP_D)
    return done(im, w, h)


def s_icon_trophy(w=108, h=102):
    im, d, W, H = canvas(w, h)
    _trophy(d, W / 2, H * 0.46, W * 0.30)
    return done(im, w, h)


def s_icon_setting(w=72, h=72):
    return s_gear(w, h, TEAL)


def s_gear(w, h, color=WHITE, teeth=8, hole=None):
    im, d, W, H = canvas(w, h)
    cx, cy = W / 2, H / 2
    R = min(W, H) * 0.46
    for i in range(teeth):
        a = i * 2 * math.pi / teeth
        x, y = cx + R * 0.82 * math.cos(a), cy + R * 0.82 * math.sin(a)
        d.rounded_rectangle([x - R * 0.16, y - R * 0.16, x + R * 0.16, y + R * 0.16],
                            radius=R * 0.05, fill=color)
    d.ellipse([cx - R * 0.82, cy - R * 0.82, cx + R * 0.82, cy + R * 0.82], fill=color)
    d.ellipse([cx - R * 0.34, cy - R * 0.34, cx + R * 0.34, cy + R * 0.34],
              fill=hole if hole else NAVY)
    return done(im, w, h)


def s_icon_dailygift(w=160, h=138):
    im, d, W, H = canvas(w, h)
    d.rounded_rectangle([W * 0.10, H * 0.22, W * 0.90, H * 0.92], radius=W * 0.12,
                        fill=WHITE, outline=INK, width=lw(2.6))
    d.rounded_rectangle([W * 0.10, H * 0.22, W * 0.90, H * 0.42], radius=W * 0.12, fill=TEAL)
    d.rectangle([W * 0.10, H * 0.34, W * 0.90, H * 0.42], fill=TEAL)
    d.arc([W * 0.26, H * 0.04, W * 0.46, H * 0.28], 180, 360, fill=INK, width=lw(4))
    d.arc([W * 0.54, H * 0.04, W * 0.74, H * 0.28], 180, 360, fill=INK, width=lw(4))
    # 勾
    d.line([(W * 0.34, H * 0.66), (W * 0.46, H * 0.78), (W * 0.68, H * 0.54)],
           fill=TEAL_D, width=lw(9), joint="curve")
    return done(im, w, h)


def s_icon_all(w=62, h=55):
    im, d, W, H = canvas(w, h)
    for i, y in enumerate((0.22, 0.50, 0.78)):
        d.rounded_rectangle([W * 0.10, H * y - H * 0.07, W * 0.90, H * y + H * 0.07],
                            radius=H * 0.07, fill=WHITE, outline=INK, width=lw(2))
    return done(im, w, h)


def s_icon_rate(w=67, h=66):
    im, d, W, H = canvas(w, h)
    pts = star_pts(W / 2, H * 0.52, W * 0.44, W * 0.19)
    d.polygon(pts, fill=GOLD, outline=INK, width=lw(2.4))
    d.polygon(star_pts(W / 2, H * 0.52, W * 0.28, W * 0.12), fill=GOLD_L)
    return done(im, w, h)


def s_icon_skin_small(w=64, h=64):
    im, d, W, H = canvas(w, h)
    _hanger(d, W / 2, H * 0.58, W * 0.24, GOLD, GOLD_D, thick=4)
    return done(im, w, h)


# ------------------------------------------------------------------ 设置小图标（线面结合）
def s_line_home(w=80, h=72):
    im, d, W, H = canvas(w, h)
    cx, cy = W / 2, H * 0.54
    d.line([(W * 0.10, H * 0.50), (cx, H * 0.14), (W * 0.90, H * 0.50)], fill=INK, width=lw(5), joint="curve")
    d.rectangle([W * 0.20, H * 0.48, W * 0.80, H * 0.86], outline=INK, width=lw(5))
    d.rectangle([cx - W * 0.10, H * 0.62, cx + W * 0.10, H * 0.86], fill=TEAL)
    return done(im, w, h)


def s_line_music(w=81, h=80, off=False):
    im, d, W, H = canvas(w, h)
    d.line([(W * 0.34, H * 0.70), (W * 0.34, H * 0.22), (W * 0.78, H * 0.14), (W * 0.78, H * 0.62)],
           fill=INK, width=lw(5), joint="curve")
    d.ellipse([W * 0.16, H * 0.62, W * 0.40, H * 0.84], fill=INK)
    d.ellipse([W * 0.60, H * 0.54, W * 0.84, H * 0.76], fill=TEAL)
    if off:
        d.line([(W * 0.10, H * 0.90), (W * 0.90, H * 0.10)], fill=RED, width=lw(6))
    return done(im, w, h)


def s_line_play(w=56, h=74):
    im, d, W, H = canvas(w, h)
    poly(d, [(W * 0.16, H * 0.10), (W * 0.88, H * 0.50), (W * 0.16, H * 0.90)], fill=TEAL, outline=INK, width=lw(3))
    return done(im, w, h)


def s_line_reset(w=74, h=84):
    im, d, W, H = canvas(w, h)
    cx, cy, R = W / 2, H * 0.54, W * 0.36
    d.arc([cx - R, cy - R, cx + R, cy + R], 40, 330, fill=INK, width=lw(6))
    a = math.radians(30)
    tipx, tipy = cx + R * math.cos(a), cy + R * math.sin(a)
    poly(d, [(tipx - W * 0.10, tipy - H * 0.12), (tipx + W * 0.12, tipy - H * 0.04),
             (tipx - W * 0.04, tipy + H * 0.14)], fill=TEAL, outline=INK, width=lw(2))
    return done(im, w, h)


def s_line_sound(w=88, h=81):
    im, d, W, H = canvas(w, h)
    poly(d, [(W * 0.10, H * 0.38), (W * 0.30, H * 0.38), (W * 0.50, H * 0.18),
             (W * 0.50, H * 0.82), (W * 0.30, H * 0.62), (W * 0.10, H * 0.62)],
         fill=INK)
    for i, r in enumerate((0.16, 0.28)):
        d.arc([W * 0.50 - W * r, H * 0.50 - H * r, W * 0.50 + W * r, H * 0.50 + H * r],
              -50, 50, fill=TEAL, width=lw(5))
    return done(im, w, h)


def s_line_mute(w=71, h=65):
    im, d, W, H = canvas(w, h)
    poly(d, [(W * 0.08, H * 0.38), (W * 0.28, H * 0.38), (W * 0.48, H * 0.18),
             (W * 0.48, H * 0.82), (W * 0.28, H * 0.62), (W * 0.08, H * 0.62)], fill=INK)
    d.line([(W * 0.60, H * 0.36), (W * 0.90, H * 0.66)], fill=RED, width=lw(5))
    d.line([(W * 0.90, H * 0.36), (W * 0.60, H * 0.66)], fill=RED, width=lw(5))
    return done(im, w, h)


def s_line_vibration(w=85, h=86):
    im, d, W, H = canvas(w, h)
    d.rounded_rectangle([W * 0.26, H * 0.10, W * 0.74, H * 0.90], radius=W * 0.10,
                        fill=TEAL, outline=INK, width=lw(4))
    d.rounded_rectangle([W * 0.33, H * 0.22, W * 0.67, H * 0.74], radius=W * 0.05, fill=WHITE)
    d.ellipse([W * 0.46, H * 0.78, W * 0.54, H * 0.86], fill=INK)
    for x, a0, a1 in ((W * 0.12, 120, 240), (W * 0.88, -60, 60)):
        d.arc([x - W * 0.10, H * 0.32, x + W * 0.10, H * 0.68], a0, a1, fill=INK, width=lw(4))
    return done(im, w, h)


def s_line_language(w=152, h=115):
    from PIL import ImageFont
    im, d, W, H = canvas(w, h)
    # 左侧白气泡：写「文」
    d.rounded_rectangle([W * 0.04, H * 0.08, W * 0.60, H * 0.58], radius=W * 0.10,
                        fill=WHITE, outline=INK, width=lw(3))
    d.polygon([(W * 0.16, H * 0.56), (W * 0.32, H * 0.56), (W * 0.18, H * 0.74)],
              fill=WHITE, outline=INK, width=lw(3))
    try:
        f = ImageFont.truetype("C:/Windows/Fonts/msyhbd.ttc", int(H * 0.34))
    except Exception:
        f = None
    if f:
        d.text((W * 0.32, H * 0.32), "文", font=f, fill=NAVY, anchor="mm")
    # 右侧青气泡：写「A」
    d.rounded_rectangle([W * 0.40, H * 0.38, W * 0.96, H * 0.92], radius=W * 0.10,
                        fill=TEAL, outline=INK, width=lw(3))
    d.polygon([(W * 0.82, H * 0.90), (W * 0.94, H * 0.90), (W * 0.96, H * 1.0)],
              fill=TEAL, outline=INK, width=lw(3))
    if f:
        d.text((W * 0.68, H * 0.64), "A", font=f, fill=WHITE, anchor="mm")
    return done(im, w, h)


def s_line_arrow(w=35, h=27):
    im, d, W, H = canvas(w, h)
    d.line([(W * 0.12, H * 0.28), (W * 0.50, H * 0.70), (W * 0.88, H * 0.28)],
           fill=INK, width=lw(4), joint="curve")
    return done(im, w, h)


# ------------------------------------------------------------------ 道具
def s_item_hammer(w=94, h=112):
    im, d, W, H = canvas(w, h)
    # 手柄
    d.rounded_rectangle([W * 0.42, H * 0.30, W * 0.58, H * 0.93], radius=W * 0.07,
                        fill=GOLD, outline=INK, width=lw(2.4))
    d.rounded_rectangle([W * 0.46, H * 0.34, W * 0.51, H * 0.88], radius=W * 0.03, fill=GOLD_L)
    # 锤头
    d.rounded_rectangle([W * 0.08, H * 0.10, W * 0.92, H * 0.38], radius=W * 0.09,
                        fill=TEAL_D, outline=INK, width=lw(2.6))
    d.rounded_rectangle([W * 0.14, H * 0.14, W * 0.86, H * 0.28], radius=W * 0.06, fill=TEAL)
    d.rounded_rectangle([W * 0.16, H * 0.16, W * 0.44, H * 0.21], radius=W * 0.025, fill=TEAL_L)
    # 头中央宝石
    gem(d, W * 0.50, H * 0.245, W * 0.105, outer=NAVY, light=TEAL_D, sides=6)
    return done(im, w, h)


def s_item_swap(w=98, h=104):
    """交换箭头：两条反向弧 + 大箭头"""
    im, d, W, H = canvas(w, h)
    cx, cy, R = W / 2, H * 0.50, W * 0.31
    lwv = lw(9)
    # 上弧（青，顺时针）
    d.arc([cx - R, cy - R, cx + R, cy + R], 170, 350, fill=TEAL, width=lwv)
    # 下弧（紫，逆时针）
    d.arc([cx - R, cy - R, cx + R, cy + R], -10, 170, fill=PURP, width=lwv)
    # 箭头（右上指向下）
    a = math.radians(-10)
    hx, hy = cx + R * math.cos(a), cy + R * math.sin(a)
    poly(d, [(hx + W * 0.02, hy + H * 0.15), (hx - W * 0.11, hy - H * 0.02),
             (hx + W * 0.12, hy - H * 0.02)], fill=PURP, outline=INK, width=lw(1.6))
    # 箭头（左下指向上）
    a = math.radians(170)
    hx, hy = cx + R * math.cos(a), cy + R * math.sin(a)
    poly(d, [(hx - W * 0.02, hy - H * 0.15), (hx + W * 0.11, hy + H * 0.02),
             (hx - W * 0.12, hy + H * 0.02)], fill=TEAL, outline=INK, width=lw(1.6))
    # 中心宝石
    gem(d, cx, cy, W * 0.145, outer=GOLD, light=GOLD_D, sides=6)
    return done(im, w, h)


def s_item_shake(w=118, h=106):
    im, d, W, H = canvas(w, h)
    d.rounded_rectangle([W * 0.22, H * 0.30, W * 0.78, H * 0.90], radius=W * 0.08,
                        fill=NAVY2, outline=INK, width=lw(3))
    d.rounded_rectangle([W * 0.22, H * 0.30, W * 0.78, H * 0.48], radius=W * 0.08, fill=TEAL)
    gem(d, W * 0.50, H * 0.64, W * 0.13, outer=PURP, light=PURP_D, sides=6)
    # 动感线
    for i, y in enumerate((0.24, 0.44, 0.66)):
        d.line([(W * 0.06, H * y), (W * 0.16, H * y)], fill=TEAL, width=lw(4))
        d.line([(W * 0.84, H * y), (W * 0.94, H * y)], fill=TEAL, width=lw(4))
    return done(im, w, h)


def s_loadbar(w=217, h=94, plain=False):
    im, d, W, H = canvas(w, h)
    r = H * 0.46
    rr(d, [W * 0.03, H * 0.14, W * 0.97, H * 0.86], r, fill=TEAL_D, outline=INK, width=lw(3))
    rr(d, [W * 0.09, H * 0.22, W * 0.91, H * 0.70], r * 0.8, fill=TEAL)
    rr(d, [W * 0.14, H * 0.28, W * 0.86, H * 0.40], r * 0.5, fill=(255, 255, 255, 90))
    return done(im, w, h)


def s_tick(w=94, h=94):
    im, d, W, H = canvas(w, h)
    cx, cy, R = W / 2, H / 2, min(W, H) * 0.44
    d.ellipse([cx - R, cy - R, cx + R, cy + R], fill=TEAL_D, outline=INK, width=lw(3))
    d.ellipse([cx - R * 0.84, cy - R * 0.84, cx + R * 0.84, cy + R * 0.84], fill=TEAL)
    d.line([(cx - R * 0.44, cy + R * 0.02), (cx - R * 0.08, cy + R * 0.38), (cx + R * 0.46, cy - R * 0.34)],
           fill=WHITE, width=lw(9), joint="curve")
    return done(im, w, h)


def s_check(w=38, h=30):
    im, d, W, H = canvas(w, h)
    d.line([(W * 0.08, H * 0.52), (W * 0.38, H * 0.84), (W * 0.92, H * 0.18)],
           fill=TEAL_D, width=lw(7), joint="curve")
    return done(im, w, h)


def s_ad(w=64, h=57):
    im, d, W, H = canvas(w, h)
    rr(d, [W * 0.06, H * 0.14, W * 0.94, H * 0.86], W * 0.16, fill=NAVY, outline=INK, width=lw(2.4))
    try:
        from PIL import ImageFont
        f = ImageFont.truetype("C:/Windows/Fonts/arialbd.ttf", int(H * 0.46))
        d.text((W * 0.5, H * 0.52), "AD", font=f, fill=TEAL, anchor="mm")
    except Exception:
        d.rectangle([W * 0.30, H * 0.34, W * 0.70, H * 0.66], fill=TEAL)
    return done(im, w, h)


def s_noti(w=34, h=34):
    im, d, W, H = canvas(w, h)
    cx, cy, R = W / 2, H / 2, min(W, H) * 0.40
    d.ellipse([cx - R, cy - R, cx + R, cy + R], fill=GOLD, outline=WHITE, width=lw(2))
    d.ellipse([cx - R * 0.36, cy - R * 0.42, cx + R * 0.22, cy + R * 0.10], fill=WHITE)
    return done(im, w, h)


def s_vong_lv(w=171, h=180):
    im, d, W, H = canvas(w, h)
    cx, cy, R = W / 2, H / 2, min(W, H) * 0.38
    d.arc([cx - R, cy - R, cx + R, cy + R], 120, 400, fill=TEAL, width=lw(10))
    a = math.radians(-30)
    tx, ty = cx + R * math.cos(a), cy + R * math.sin(a)
    poly(d, [(tx + W * 0.09, ty + H * 0.02), (tx - W * 0.02, ty - H * 0.07),
             (tx - W * 0.02, ty + H * 0.11)], fill=GOLD, outline=INK, width=lw(2))
    gem(d, cx, cy, W * 0.12, outer=PURP, light=PURP_D, sides=6)
    return done(im, w, h)


# ------------------------------------------------------------------ 爪子（游戏核心）
def s_caygap(w=153, h=158):
    """爪子上半部分：横梁 + 中心球 + 两条上爪臂"""
    im, d, W, H = canvas(w, h)
    d.rounded_rectangle([W * 0.06, H * 0.03, W * 0.94, H * 0.22], radius=W * 0.10,
                        fill=NAVY3, outline=INK, width=lw(2.4))
    d.rounded_rectangle([W * 0.14, H * 0.07, W * 0.86, H * 0.15], radius=W * 0.05, fill=TEAL)
    d.ellipse([W * 0.38, H * 0.18, W * 0.62, H * 0.42], fill=GOLD, outline=INK, width=lw(2.4))
    d.ellipse([W * 0.44, H * 0.23, W * 0.52, H * 0.31], fill=WHITE)
    for sgn in (-1, 1):
        path = bez((W * 0.5 + sgn * W * 0.04, H * 0.36),
                   (W * 0.5 + sgn * W * 0.30, H * 0.62),
                   (W * 0.5 + sgn * W * 0.10, H * 0.94))
        d.line(path, fill=INK, width=lw(16), joint="curve")
        d.line(path, fill=TEAL, width=lw(11), joint="curve")
        d.line(path[:6], fill=TEAL_L, width=lw(4), joint="curve")
    return done(im, w, h)


def s_body(w=104, h=83):
    im, d, W, H = canvas(w, h)
    d.rounded_rectangle([W * 0.04, H * 0.10, W * 0.96, H * 0.90], radius=W * 0.24,
                        fill=NAVY3, outline=INK, width=lw(2.6))
    d.rounded_rectangle([W * 0.18, H * 0.24, W * 0.82, H * 0.76], radius=W * 0.20, fill=NAVY)
    d.ellipse([W * 0.34, H * 0.30, W * 0.66, H * 0.70], fill=GOLD, outline=INK, width=lw(2))
    return done(im, w, h)


def s_grab(w=78, h=106, flip=False):
    """单条爪指：平滑弯钩"""
    im, d, W, H = canvas(w, h)
    path = bez((W * 0.74, H * 0.08), (W * 0.16, H * 0.42), (W * 0.52, H * 0.94))
    d.line(path, fill=INK, width=lw(18), joint="curve")
    d.line(path, fill=TEAL, width=lw(12), joint="curve")
    d.line(path[:8], fill=TEAL_L, width=lw(4), joint="curve")
    d.ellipse([path[0][0] - W * 0.09, path[0][1] - W * 0.09,
               path[0][0] + W * 0.09, path[0][1] + W * 0.09], fill=TEAL_D)
    if flip:
        im = im.transpose(Image.FLIP_LEFT_RIGHT)
    return done(im, w, h)


def s_target(w=232, h=235):
    im, d, W, H = canvas(w, h)
    cx, cy = W / 2, H / 2
    R = min(W, H) * 0.46
    for i, r in enumerate((1.0, 0.66, 0.32)):
        d.ellipse([cx - R * r, cy - R * r, cx + R * r, cy + R * r],
                  outline=TEAL if i % 2 == 0 else WHITE, width=lw(9))
    d.ellipse([cx - R * 0.13, cy - R * 0.13, cx + R * 0.13, cy + R * 0.13], fill=PURP, outline=WHITE, width=lw(3))
    return done(im, w, h)


# ------------------------------------------------------------------ 输出表
BASE = "Assets/Resources/Sprites/UI_FoodMerge/"
OUT = [
    ("10_spin/spin.png", s_spin),
    ("10_spin/spin_s.png", s_spin_s),
    ("10_spin/de.png", s_de),
    ("10_spin/arrow.png", s_arrow),
    ("11_shop/coin.png", s_coin),
    ("12_Rank(menu)/coin.png", s_coin),
    ("7_menu/coin.png", s_coin),
    ("12_Rank(menu)/icon_trophy_choose.png", s_trophy_choose),
    ("3_lose/btn_home.png", s_btn_home),
    ("3_lose/btn_rank.png", s_btn_rank),
    ("2_revive/btn_quit.png", s_btn_quit),
    ("2_revive/icon_Ad.png", s_ad),
    ("2_revive/Loadbar.png", s_loadbar),
    ("2_revive/Loadbar 1.png", s_loadbar),
    ("7_menu/icon_home.png", s_icon_home),
    ("7_menu/icon_home_choose.png", s_icon_home_choose),
    ("7_menu/icon_shop.png", s_icon_shop),
    ("7_menu/icon_skin.png", s_icon_skin),
    ("7_menu/icon_trophy.png", s_icon_trophy),
    ("7_menu/icon_setting.png", s_icon_setting),
    ("7_menu/icon_dailygift.png", s_icon_dailygift),
    ("1_gameplay/icon_all.png", s_icon_all),
    ("1_gameplay/icon_rate.png", s_icon_rate),
    ("1_gameplay/icon_skin.png", s_icon_skin_small),
    ("1_gameplay/icon_setting.png", s_icon_setting),
    ("9_skin/icon_skin_choose.png", s_icon_skin_choose),
    ("9_skin/icon_check.png", s_check),
    ("8_dailygift/tick.png", s_tick),
    ("9_skin/maiche.png", s_maiche),
    ("1_gameplay/pool_default.png", s_pool),
    ("1_gameplay/item_Burst.png", s_item_hammer),
    ("1_gameplay/item_change.png", s_item_swap),
    ("1_gameplay/item_shake.png", s_item_shake),
    ("1_gameplay/noti.png", s_noti),
    ("1_gameplay/vong_lv.png", s_vong_lv),
    ("1_gameplay/caygap.png", s_caygap),
    ("5_setting/icon_arrow.png", s_line_arrow),
    ("5_setting/icon_home.png", s_line_home),
    ("5_setting/icon_language.png", s_line_language),
    ("5_setting/icon_music.png", s_line_music),
    ("5_setting/icon_music_off.png", lambda w, h: s_line_music(w, h, off=True)),
    ("5_setting/icon_play.png", s_line_play),
    ("5_setting/icon_reset.png", s_line_reset),
    ("5_setting/icon_sound.png", s_line_sound),
    ("5_setting/icon_vibration.png", s_line_vibration),
    ("5_setting/icon_volume_mute.png", s_line_mute),
]

SPRITES = [
    ("Assets/Resources/Sprites/jackpot.png", s_jackpot),
    ("Assets/Resources/Sprites/body.png", s_body),
    ("Assets/Resources/Sprites/grab_left.png", lambda w, h: s_grab(w, h, flip=True)),
    ("Assets/Resources/Sprites/grab_right.png", s_grab),
    ("Assets/Resources/Sprites/icons8-target-60.png", s_target),
]


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else "_Backup/ui_remain"
    n = 0
    for rel, fn in OUT:
        src = BASE + rel
        w, h = Image.open(src).size
        d = os.path.join(out, rel)
        os.makedirs(os.path.dirname(d), exist_ok=True)
        fn(w, h).save(d)
        n += 1
    for rel, fn in SPRITES:
        w, h = Image.open(rel).size
        d = os.path.join(out, os.path.basename(rel))
        fn(w, h).save(d)
        n += 1
    print(f"生成 {n} 张 -> {out}")


if __name__ == "__main__":
    main()
