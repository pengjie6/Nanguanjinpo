# -*- coding: utf-8 -*-
"""
批量生成 UI 图（Pollinations.ai，免费、无需 key）

特点：
- 串行排队，自动遵守 45 秒/张的免费限速
- 断点续传：已存在的文件直接跳过
- 失败自动重试，遇到 402 自动等待
- 结果按 <name>.png 落到 outdir，尺寸与 Unity 里原图一致
"""
import os
import sys
import io
import json
import time
import zlib
import urllib.parse
import urllib.request
import urllib.error

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from img_cleanup import remove_watermark, white_to_alpha, fit

BASE = "https://image.pollinations.ai/prompt/"
UA = {"User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64)"}

# 插画/图标类：扁平 2D，与原项目 3D 果冻木纹风格彻底区分
STYLE_ICON = (", flat 2d vector illustration, cute kawaii mobile game icon, clean thin dark outline, "
              "simple flat solid colors with cel shading, absolutely no glossy highlight, no 3d render, "
              "no wood texture, no gradient background, no drop shadow, no ground shadow, "
              "single object floating and centered, on plain solid pure white background, "
              "no text, no letters, no watermark, high quality")

# 背景类：同样扁平，但不需要"孤立白底"
STYLE_BG = (", flat 2d vector illustration, casual mobile game background, soft pastel palette of mint green "
            "cream white and coral, thin clean dark outline, simple flat colors, no glossy highlight, "
            "no 3d render, no wood texture, large clean empty space, no characters, no text, high quality")

WAIT = 46          # 免费限速 45 秒/张，留 1 秒余量
MAX_TRIES = 4


def fetch_one(name, prompt, w, h, outdir, model="flux", transparent=False, style=None, negative=None):
    final = os.path.join(outdir, name + ".png")
    if os.path.exists(final) and os.path.getsize(final) > 2000:
        print(f"[skip] {name}", flush=True)
        return True

    # 放大生成：水印在放大图上擦掉，再缩到目标尺寸，痕迹不可见
    scale = max(1.0, 512.0 / max(w, h))
    gen_w, gen_h = int(round(w * scale)), int(round(h * scale))

    suffix = style if style else STYLE_ICON
    q = urllib.parse.quote(prompt + suffix, safe="")
    # 用稳定哈希做 seed，保证同一张图重复跑结果一致（断点重试不会变形）
    seed_val = zlib.crc32(name.encode("utf-8")) % 99991
    params = f"?width={gen_w}&height={gen_h}&nologo=true&model={model}&seed={seed_val}"
    if negative:
        params += "&negative_prompt=" + urllib.parse.quote(negative, safe="")
    url = BASE + q + params

    for attempt in range(MAX_TRIES):
        try:
            req = urllib.request.Request(url, headers=UA)
            with urllib.request.urlopen(req, timeout=90) as r:
                data = r.read()
            try:
                im = Image.open(io.BytesIO(data))
                im.load()
            except Exception:
                print(f"[bad ] {name} 非图片 {len(data)}B {data[:100]}", flush=True)
                time.sleep(WAIT)
                continue
            if im.width < 64:
                print(f"[bad ] {name} 尺寸异常 {im.size}", flush=True)
                time.sleep(WAIT)
                continue

            im = remove_watermark(im.convert("RGB"))
            if transparent:
                im = white_to_alpha(im, tol=42, shrink=2)
                im = fit(im, w, h, 0.05)
            else:
                im = im.convert("RGBA").resize((w, h), Image.LANCZOS)
            im.save(final, "PNG")
            print(f"[ok  ] {name} {w}x{h} (gen {gen_w}x{gen_h})", flush=True)
            return True
        except urllib.error.HTTPError as e:
            body = e.read()[:180].decode("utf-8", "replace")
            print(f"[http] {name} {e.code} {body}", flush=True)
            if e.code == 402:
                time.sleep(WAIT)
            else:
                time.sleep(8)
        except Exception as e:
            print(f"[err ] {name} {e}", flush=True)
            time.sleep(10)
    print(f"[FAIL] {name}", flush=True)
    return False


def main():
    list_path = sys.argv[1]
    outdir = sys.argv[2]
    os.makedirs(outdir, exist_ok=True)
    with open(list_path, encoding="utf-8") as f:
        jobs = json.load(f)

    total = len(jobs)
    ok = 0
    for i, j in enumerate(jobs, 1):
        print(f"--- {i}/{total} {j['name']}", flush=True)
        if fetch_one(j["name"], j["prompt"], j["w"], j["h"], outdir,
                     model=j.get("model", "flux"), transparent=j.get("transparent", True),
                     style=STYLE_BG if j.get("style") == "bg" else None,
                     negative=j.get("negative")):
            ok += 1
        if i < total:
            time.sleep(WAIT)
    print(f"=== 完成 {ok}/{total} -> {outdir}", flush=True)


if __name__ == "__main__":
    main()
