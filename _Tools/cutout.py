# -*- coding: utf-8 -*-
"""
纯 numpy 前景分割抠图（不依赖 opencv / scipy）

适用场景：AI 生成图里，物体是有饱和度的彩色，而背景是白/浅灰/浅蓝的
"卡片式底板"。这类图用"抠背景"的思路会失败（因为底板本身就是个色块），
正确做法是**直接找前景**：

1. HSV 里按饱和度 / 明度圈出"有颜色或很暗"的像素作为前景种子
2. 从画布边缘 flood fill "非前景"区域，没被填到的空洞 = 物体内部的高光，补成前景
3. 只保留最大连通域，扔掉散落的杂点
4. alpha 羽化 + 轻微腐蚀，去白边
"""
import numpy as np
from PIL import Image, ImageFilter
from collections import deque


def _bfs(mask, starts):
    """在 mask==1 的区域里从 starts 开始做连通扩展，返回访问图"""
    h, w = mask.shape
    vis = np.zeros((h, w), np.uint8)
    q = deque()
    for y, x in starts:
        if 0 <= y < h and 0 <= x < w and mask[y, x] and not vis[y, x]:
            vis[y, x] = 1
            q.append((y, x))
    while q:
        y, x = q.popleft()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ny, nx = y + dy, x + dx
            if 0 <= ny < h and 0 <= nx < w and mask[ny, nx] and not vis[ny, nx]:
                vis[ny, nx] = 1
                q.append((ny, nx))
    return vis


def cutout_foreground(im: Image.Image, s_thresh: int = 46, v_thresh: int = 62,
                      keep_largest: bool = True, shrink: int = 1) -> Image.Image:
    """
    s_thresh: 饱和度阈值（0-255），低于它且不够暗的像素视作背景
    v_thresh: 明度阈值，低于它视作前景（深色描边/阴影）
    """
    rgb = im.convert("RGB")
    w, h = rgb.size
    hsv = np.array(rgb.convert("HSV"), dtype=np.int16)
    S = hsv[:, :, 1]
    V = hsv[:, :, 2]

    fg = ((S >= s_thresh) | (V <= v_thresh)).astype(np.uint8)
    # 边缘 2px 一律不算前景（避免把画布边当物体）
    fg[:2, :] = 0
    fg[-2:, :] = 0
    fg[:, :2] = 0
    fg[:, -2:] = 0

    if fg.sum() < 32:
        # 前景太少，判定失败，返回原图（上层会兜底）
        return im.convert("RGBA")

    # ---- 只保留最大连通域 ----
    if keep_largest:
        vis_all = np.zeros((h, w), np.uint8)
        best = None
        best_n = 0
        for y in range(0, h, 3):
            for x in range(0, w, 3):
                if fg[y, x] and not vis_all[y, x]:
                    v = _bfs(fg, [(y, x)])
                    n = int(v.sum())
                    vis_all |= v
                    if n > best_n:
                        best_n, best = n, v
        if best is not None:
            fg = best

    # ---- 填洞：从边缘 flood fill 非前景，剩下的空洞补成前景 ----
    inv = (1 - fg).astype(np.uint8)
    edges = []
    for x in range(w):
        edges += [(0, x), (h - 1, x)]
    for y in range(h):
        edges += [(y, 0), (y, w - 1)]
    outside = _bfs(inv, edges)
    holes = ((inv == 1) & (outside == 0)).astype(np.uint8)
    fg = np.clip(fg + holes, 0, 1).astype(np.uint8)

    alpha = (fg * 255).astype(np.uint8)
    a_img = Image.fromarray(alpha, "L")
    a_img = a_img.filter(ImageFilter.GaussianBlur(0.9))     # 羽化

    if shrink > 0:
        for _ in range(shrink):
            a_img = a_img.filter(ImageFilter.MinFilter(3))

    out = np.array(rgb.convert("RGBA"))
    out[:, :, 3] = np.array(a_img)
    return Image.fromarray(out, "RGBA")


def fit(im: Image.Image, w: int, h: int, pad_ratio: float = 0.0) -> Image.Image:
    im = im.convert("RGBA")
    bbox = im.getbbox()
    if bbox:
        im = im.crop(bbox)
    tw, th = (int(w * (1 - pad_ratio * 2)), int(h * (1 - pad_ratio * 2))) if pad_ratio > 0 else (w, h)
    s = min(tw / im.width, th / im.height)
    nw, nh = max(1, int(im.width * s)), max(1, int(im.height * s))
    im = im.resize((nw, nh), Image.LANCZOS)
    canvas = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    canvas.paste(im, ((w - nw) // 2, (h - nh) // 2), im)
    return canvas


if __name__ == "__main__":
    import sys
    src, dst, W, H = sys.argv[1], sys.argv[2], int(sys.argv[3]), int(sys.argv[4])
    im = Image.open(src)
    cut = cutout_foreground(im)
    fit(cut, W, H, 0.04).save(dst)
    print("OK", dst)
