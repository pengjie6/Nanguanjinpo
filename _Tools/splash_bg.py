# -*- coding: utf-8 -*-
"""抖音小游戏启动加载页背景（375x812）

原图是抖音模板自带的粉红同心圆，与当前「深墨蓝 + 霓虹青 + 宝石」主题冲突，
且白字白进度条压在上面对比度很差。这里重绘：
  - 深墨蓝竖向渐变
  - 青色同心弧（保留原图的同心构图，只换配色）
  - 上方居中游戏名「奔赴终点征途」，金色描边
  - 底部 1/4 更暗，保证白色进度条与文字清楚

输出覆盖：
  tt-minigame/tt-minigame/images/background.png        （抖音启动页实际读取）
  Assets/Plugins/ByteGame/.../DefaultTemplate/backgroundportrait.png（重新构建会用它）
"""
import math
import os

from PIL import Image, ImageDraw, ImageFilter, ImageFont

W, H = 375, 812
SS = 3
W2, H2 = W * SS, H * SS

TITLE = "奔赴终点征途"

NAVY_TOP = (14, 23, 40)
NAVY_BOT = (28, 44, 72)
TEAL = (62, 207, 180)
TEAL_D = (32, 140, 124)
GOLD = (255, 205, 92)
GOLD_D = (198, 138, 38)


def lerp(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))


img = Image.new("RGBA", (W2, H2), NAVY_TOP + (255,))
d = ImageDraw.Draw(img)

# ---------------- 竖向渐变 ----------------
for y in range(H2):
    t = y / (H2 - 1)
    # 中间稍亮，底部再压暗（给进度条留干净底）
    k = math.sin(t * math.pi) * 0.55
    c = lerp(NAVY_TOP, NAVY_BOT, min(1.0, k))
    if t > 0.72:
        c = lerp(c, (10, 17, 30), (t - 0.72) / 0.28 * 0.85)
    d.line([(0, y), (W2, y)], fill=c + (255,))

# ---------------- 同心弧（原图构图的换色版） ----------------
arc = Image.new("RGBA", (W2, H2), (0, 0, 0, 0))
ad = ImageDraw.Draw(arc)
cx, cy = W2 * 0.62, H2 * 0.20          # 圆心偏右上，和原粉图一致
for i, r in enumerate(range(int(W2 * 0.35), int(W2 * 2.2), int(W2 * 0.22))):
    alpha = 40 if i % 2 == 0 else 26
    ad.arc([cx - r, cy - r, cx + r, cy + r], 100, 300,
           fill=TEAL + (alpha,), width=int(W2 * 0.055))
arc = arc.filter(ImageFilter.GaussianBlur(W2 * 0.012))
img.alpha_composite(arc)
d = ImageDraw.Draw(img)

# ---------------- 顶部柔光 ----------------
glow = Image.new("RGBA", (W2, H2), (0, 0, 0, 0))
gd = ImageDraw.Draw(glow)
gd.ellipse([-W2 * 0.25, H2 * 0.02, W2 * 1.25, H2 * 0.42], fill=TEAL + (34,))
glow = glow.filter(ImageFilter.GaussianBlur(W2 * 0.10))
img.alpha_composite(glow)
d = ImageDraw.Draw(img)

# ---------------- 装饰宝石（两颗，呼应合成主题） ----------------
def gem(cx, cy, r, outer, light, a=210):
    pts = []
    for i in range(6):
        ang = -math.pi / 2 + 2 * math.pi * i / 6
        pts.append((cx + r * math.cos(ang), cy + r * math.sin(ang)))
    lay = Image.new("RGBA", (W2, H2), (0, 0, 0, 0))
    ld = ImageDraw.Draw(lay)
    ld.polygon(pts, fill=outer + (a,))
    # 上亮下暗
    hi = [(pts[0][0], pts[0][1]), (pts[1][0], pts[1][1]), (cx, cy)]
    ld.polygon(hi, fill=light + (min(255, a + 30),))
    img.alpha_composite(lay)


def sparkle(cx, cy, r, a=180):
    lay = Image.new("RGBA", (W2, H2), (0, 0, 0, 0))
    ld = ImageDraw.Draw(lay)
    ld.polygon([(cx, cy - r), (cx + r * 0.22, cy - r * 0.22), (cx + r, cy),
                (cx + r * 0.22, cy + r * 0.22), (cx, cy + r),
                (cx - r * 0.22, cy + r * 0.22), (cx - r, cy),
                (cx - r * 0.22, cy - r * 0.22)], fill=(255, 255, 255, a))
    img.alpha_composite(lay)


# ---------------- 标题 ----------------
try:
    f_title = ImageFont.truetype("C:/Windows/Fonts/msyhbd.ttc", int(W2 * 0.133))
except Exception:
    f_title = ImageFont.load_default()

ty = H2 * 0.285
tx = W2 / 2

# 描边（先画一圈 GOLD_D，再压白字）
for dx in (-1, 0, 1):
    for dy in (-1, 0, 1):
        if dx == 0 and dy == 0:
            continue
        d.text((tx + dx * W2 * 0.0075, ty + dy * W2 * 0.0075), TITLE,
               font=f_title, fill=GOLD_D + (255,), anchor="mm")
d.text((tx, ty), TITLE, font=f_title, fill=(255, 253, 245, 255), anchor="mm")

# 标题下的小装饰线
line_w = W2 * 0.20
ly = ty + W2 * 0.090
d.rounded_rectangle([tx - line_w, ly, tx + line_w, ly + W2 * 0.008],
                    radius=W2 * 0.004, fill=GOLD + (200,))
d.ellipse([tx - W2 * 0.014, ly - W2 * 0.006, tx + W2 * 0.014, ly + W2 * 0.014],
          fill=TEAL + (230,))

# 两侧宝石 + 星光
gem(W2 * 0.315, H2 * 0.425, W2 * 0.043, TEAL, (150, 245, 228))
gem(W2 * 0.685, H2 * 0.425, W2 * 0.043, GOLD, (255, 236, 170))
gem(W2 * 0.500, H2 * 0.452, W2 * 0.030, (139, 111, 232), (198, 180, 255))
sparkle(W2 * 0.24, H2 * 0.375, W2 * 0.014, 170)
sparkle(W2 * 0.76, H2 * 0.370, W2 * 0.012, 150)
sparkle(W2 * 0.56, H2 * 0.345, W2 * 0.009, 130)

out = img.resize((W, H), Image.LANCZOS)

targets = [
    "tt-minigame/tt-minigame/images/background.png",
    "Assets/Plugins/ByteGame/com.bytedance.starksdk/DefaultTemplate/backgroundportrait.png",
]
for p in targets:
    os.makedirs(os.path.dirname(p), exist_ok=True)
    out.save(p)
    print("saved", p, out.size)
