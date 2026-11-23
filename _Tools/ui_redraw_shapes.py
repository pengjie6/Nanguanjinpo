# -*- coding: utf-8 -*-
"""
用代码重绘几何类 UI（零成本）

只处理"形状即设计"的元素：胶囊按钮、圆角底板、底栏。
不碰带装饰的插画面板、图标、背景 —— 那些重绘必然丢细节。

输出：与元素原始尺寸完全一致、带抗锯齿和透明通道的 PNG。
风格：奶油马卡龙 —— 柔和渐变 + 干净高光 + 细描边，不使用任何 AI 生成。
"""
import os
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

SS = 4  # 超采样倍数


def _vgrad(w, h, top, bot):
    t = np.linspace(0, 1, h, dtype=np.float32)[:, None]
    cols = np.array(top, np.float32)[None, :] * (1 - t) + np.array(bot, np.float32)[None, :] * t
    arr = np.repeat(cols[:, None, :], w, axis=1).astype(np.uint8)
    return Image.fromarray(arr, "RGB")


def _mask(w, h, r):
    m = Image.new("L", (w, h), 0)
    ImageDraw.Draw(m).rounded_rectangle([0, 0, w - 1, h - 1], radius=r, fill=255)
    return m


def jelly_button(w, h, top, bot, edge, radius=None, gloss=True):
    """
    top/bot: 主渐变起止色 (r,g,b)
    edge:    描边色
    radius:  圆角，None = 胶囊
    """
    W, H = w * SS, h * SS
    r = int(H / 2) if radius is None else int(radius * SS)
    border = max(2, int(2.6 * SS))

    out = np.zeros((H, W, 3), np.float32)
    alpha = np.zeros((H, W), np.float32)

    m_out = np.array(_mask(W, H, r), np.float32) / 255.0
    ri = max(1, r - border)
    m_in_img = Image.new("L", (W, H), 0)
    ImageDraw.Draw(m_in_img).rounded_rectangle(
        [border, border, W - 1 - border, H - 1 - border], radius=ri, fill=255)
    m_in = np.array(m_in_img, np.float32) / 255.0

    # 渐变主体
    grad = np.array(_vgrad(W, H, top, bot), np.float32)
    out += grad * m_in[..., None]
    # 描边
    out += np.array(edge, np.float32)[None, None, :] * (m_out - m_in)[..., None]
    alpha += m_out

    if gloss:
        yy = np.linspace(0, 1, H, dtype=np.float32)[:, None]

        # 1) 上部整体柔光（很轻，避免冲淡颜色）
        band = np.clip(1.0 - yy / 0.40, 0, 1) ** 1.6 * 0.13
        out = out * (1 - (band * m_in)[..., None] * 0.5) + 255.0 * (band * m_in)[..., None] * 0.5
        out = np.clip(out, 0, 255)

        # 2) 左上椭圆高光（小而集中）
        gl = Image.new("L", (W, H), 0)
        d = ImageDraw.Draw(gl)
        cx, cy = int(W * 0.195), int(H * 0.205)
        rx, ry = int(W * 0.082), int(H * 0.105)
        d.ellipse([cx - rx, cy - ry, cx + rx, cy + ry], fill=225)
        gl = gl.filter(ImageFilter.GaussianBlur(radius=1.3 * SS))
        g = np.array(gl, np.float32) / 255.0 * m_in
        out = out * (1 - g[..., None] * 0.75) + 255.0 * (g[..., None] * 0.75)

        # 3) 底部内阴影（克制）
        shade = np.clip((yy - 0.76) / 0.24, 0, 1) ** 1.4 * 0.24
        out = out * (1 - (shade * m_in)[..., None] * 0.45) + \
              np.array([10, 58, 8], np.float32)[None, None, :] * (shade * m_in)[..., None] * 0.45

    out = np.clip(out, 0, 255).astype(np.uint8)
    img = Image.fromarray(out, "RGB").convert("RGBA").resize((w, h), Image.LANCZOS)
    a = Image.fromarray((np.clip(alpha, 0, 1) * 255).astype(np.uint8), "L").resize((w, h), Image.LANCZOS)
    img.putalpha(a)
    return img


def rounded_panel(w, h, fill, edge, radius=22, shadow=True):
    W, H = w * SS, h * SS
    r = radius * SS
    border = max(2, int(2.2 * SS))

    m_out = np.array(_mask(W, H, r), np.float32) / 255.0
    inner = Image.new("L", (W, H), 0)
    ImageDraw.Draw(inner).rounded_rectangle(
        [border, border, W - 1 - border, H - 1 - border], radius=max(1, r - border), fill=255)
    m_in = np.array(inner, np.float32) / 255.0

    out = np.array(fill, np.float32)[None, None, :] * m_in[..., None]
    out += np.array(edge, np.float32)[None, None, :] * (m_out - m_in)[..., None]

    if shadow:
        yy = np.linspace(0, 1, H, dtype=np.float32)[:, None]
        s = np.clip((yy - 0.75) / 0.25, 0, 1) ** 1.2 * 0.22
        out = out * (1 - (s * m_in)[..., None] * 0.6)

    out = np.clip(out, 0, 255).astype(np.uint8)
    img = Image.fromarray(out, "RGB").convert("RGBA").resize((w, h), Image.LANCZOS)
    a = Image.fromarray((m_out * 255).astype(np.uint8), "L").resize((w, h), Image.LANCZOS)
    img.putalpha(a)
    return img


# ------------------------------------------------------------ 调色板
GREEN = dict(top=(74, 224, 58), bot=(14, 160, 16), edge=(10, 110, 12))
BLUE = dict(top=(122, 156, 234), bot=(70, 102, 202), edge=(42, 66, 140))
YELLOW = dict(top=(252, 218, 102), bot=(214, 158, 38), edge=(150, 102, 26))
RED = dict(top=(246, 118, 110), bot=(198, 54, 54), edge=(138, 34, 34))


def main():
    outdir = sys.argv[1]
    os.makedirs(outdir, exist_ok=True)
    jobs = [
        ("btn_green", GREEN, 217, 94),
        ("btn_blue", BLUE, 110, 110),
        ("btn_yellow", YELLOW, 116, 116),
        ("btn_red", RED, 217, 94),
    ]
    for name, pal, w, h in jobs:
        rad = None if w / h > 1.8 else 26
        im = jelly_button(w, h, pal["top"], pal["bot"], pal["edge"], radius=rad)
        im.save(os.path.join(outdir, name + ".png"))
        print("OK", name, im.size)

    # 底栏（长条，圆角小）
    bar = rounded_panel(720, 131, (252, 236, 208), (206, 168, 122), radius=18)
    bar.save(os.path.join(outdir, "p_bottom.png"))
    print("OK p_bottom", bar.size)


if __name__ == "__main__":
    main()
