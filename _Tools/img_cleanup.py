# -*- coding: utf-8 -*-
"""
生成图后处理：去水印 + 白底抠图 + 尺寸归一

去水印原理：
Pollinations 免费层的水印固定在右下角（半透明白字 + 深色描边）。
对纯色/浅色底的图，直接取水印矩形左侧一竖条的中位色填充，肉眼不可见。
对渐变小图，取左侧中位色填充也足够（缩小后完全看不出）。

抠图原理：
图标类要求纯白背景。从画布四边 flood fill，把接近纯白的连通区域设为透明，
物体内部的白色（眼睛高光等）不会被误伤，因为它不和边缘连通。
"""
import os
import sys
import numpy as np
from PIL import Image, ImageFilter
from collections import deque

# 水印矩形（相对比例，从右下角起算）
WM_X0 = 0.635
WM_Y0 = 0.940


def remove_watermark(im: Image.Image, pad: int = 2) -> Image.Image:
    """擦掉右下角水印"""
    im = im.convert("RGB")
    w, h = im.size
    x0 = max(0, int(w * WM_X0) - pad)
    y0 = max(0, int(h * WM_Y0) - pad)

    arr = np.array(im)
    # 取水印区左侧 5px 竖条作为参考色（避开文字本身）
    ref_x0 = max(0, x0 - 6)
    ref_x1 = max(1, x0 - 1)
    ref = arr[y0:, ref_x0:ref_x1, :].reshape(-1, 3)
    if ref.size == 0:
        return im
    fill = np.median(ref, axis=0).astype(np.uint8)

    arr[y0:, x0:, :] = fill
    return Image.fromarray(arr, "RGB")


def white_to_alpha(im: Image.Image, tol: int = 46, shrink: int = 2) -> Image.Image:
    """
    背景转透明。不再假设底色是纯白 —— 先采样四角的实际颜色作为背景基准，
    这样浅灰、浅蓝、浅暖等"AI 自作主张的底色"也能正确扣掉。

    tol: 与采样背景色的允许偏差（0-255）
    shrink: alpha 腐蚀像素数，吃掉残留的边缘光圈
    """
    rgb = np.array(im.convert("RGB"), dtype=np.int16)
    h, w, _ = rgb.shape
    k = max(4, min(24, min(h, w) // 12))

    corners = [
        rgb[:k, :k].reshape(-1, 3),
        rgb[:k, -k:].reshape(-1, 3),
        rgb[-k:, :k].reshape(-1, 3),
        rgb[-k:, -k:].reshape(-1, 3),
    ]
    bg_colors = np.stack([np.median(c, axis=0) for c in corners])   # (4,3)

    # 到"最近的那个角颜色"的距离，容忍渐变底
    diff = np.abs(rgb[:, :, None, :] - bg_colors[None, None, :, :]).max(axis=3)  # (h,w,4)
    dist = diff.min(axis=2)
    near_bg = (dist <= tol).astype(np.uint8)

    visited = np.zeros((h, w), np.uint8)
    q = deque()
    for x in range(w):
        for y in (0, h - 1):
            if near_bg[y, x] and not visited[y, x]:
                visited[y, x] = 1
                q.append((y, x))
    for y in range(h):
        for x in (0, w - 1):
            if near_bg[y, x] and not visited[y, x]:
                visited[y, x] = 1
                q.append((y, x))

    while q:
        y, x = q.popleft()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ny, nx = y + dy, x + dx
            if 0 <= ny < h and 0 <= nx < w and not visited[ny, nx] and near_bg[ny, nx]:
                visited[ny, nx] = 1
                q.append((ny, nx))

    out = np.array(im.convert("RGBA"))
    alpha = np.where(visited == 1, 0, out[:, :, 3]).astype(np.uint8)

    if shrink > 0:
        a_img = Image.fromarray(alpha, "L")
        for _ in range(shrink):
            a_img = a_img.filter(ImageFilter.MinFilter(3))
        a_img = a_img.filter(ImageFilter.GaussianBlur(0.6))
        alpha = np.array(a_img)

    out[:, :, 3] = alpha
    return Image.fromarray(out, "RGBA")


def fit(im: Image.Image, w: int, h: int, pad_ratio: float = 0.0) -> Image.Image:
    """等比缩放并居中，保持透明"""
    im = im.convert("RGBA")
    if pad_ratio > 0:
        tw, th = int(w * (1 - pad_ratio * 2)), int(h * (1 - pad_ratio * 2))
    else:
        tw, th = w, h
    s = min(tw / im.width, th / im.height)
    nw, nh = max(1, int(im.width * s)), max(1, int(im.height * s))
    im = im.resize((nw, nh), Image.LANCZOS)
    canvas = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    canvas.paste(im, ((w - nw) // 2, (h - nh) // 2), im)
    return canvas


if __name__ == "__main__":
    # 用法: python img_cleanup.py <in> <out> <w> <h> [alpha|noalpha] [pad]
    inp, outp = sys.argv[1], sys.argv[2]
    w, h = int(sys.argv[3]), int(sys.argv[4])
    do_alpha = (len(sys.argv) < 6) or (sys.argv[5] != "noalpha")
    pad = float(sys.argv[6]) if len(sys.argv) > 6 else 0.0

    im = Image.open(inp)
    im = remove_watermark(im)
    if do_alpha:
        im = white_to_alpha(im, tol=20)
        im = fit(im, w, h, pad)
    else:
        im = im.convert("RGBA").resize((w, h), Image.LANCZOS)
    im.save(outp)
    print("OK", outp, im.size, "alpha=", do_alpha)
