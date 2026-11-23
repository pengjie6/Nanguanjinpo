# -*- coding: utf-8 -*-
"""
生成 88 条宝石图标提示词（8 类 × 11 级）

新主题：宝石矿物（替代原来的水果/甜甜圈/饼干/糖果/快餐/日料/中餐）
文件名保持 1_Fruit ~ 11_Fruit、1_Slice ~ 11_Slice 等原样不变，
只替换图片内容，所以 prefab 引用、代码、存档完全不受影响。
"""
import json
import os

# 8 个系列：新主题的宝石家族
GROUPS = [
    ("01_FRUIT",        "gem_amethyst", "purple amethyst crystal",       "violet purple and lilac"),
    ("02_Fruit slice",  "gem_cut",      "faceted cut gemstone",          "sparkling magenta and violet"),
    ("03_Donut",        "gem_mineral",  "raw mineral crystal formation", "teal and turquoise"),
    ("04_Cookie",       "gem_pearl",    "pearl resting in an open shell", "creamy white with soft pink iridescence"),
    ("05_Candy",        "gem_star",     "glowing star crystal shard",    "bright cyan blue"),
    ("06_Fastfood",     "gem_meteor",   "meteorite space stone",         "charcoal gray with purple glow"),
    ("07_Japanfood",    "gem_rune",     "carved rune stone talisman",    "deep indigo with gold runes"),
    ("08_Chinese food", "gem_rainbow",  "rainbow prism crystal",         "full spectrum rainbow colors"),
]

# 11 级递进：从碎屑到传说宝石
LEVELS = [
    "a tiny scattered pile of small shards",
    "one small rough uncut stone",
    "one small tumbled polished stone",
    "one twin double crystal formation",
    "one medium pointed crystal standing up",
    "one medium round faceted gemstone",
    "one large multi-pointed crystal cluster",
    "one large oval faceted gemstone",
    "one very large brilliant sparkle gem",
    "one huge ornate gem set in a small gold crown",
    "one legendary giant glowing gem surrounded by tiny sparkles",
]

NEG = ("multiple separate items, many objects, duplicate copies, grid, collage, "
       "collection, set, pattern, tiling, text, letters, watermark")


def build():
    jobs = []
    for folder, key, gem, color in GROUPS:
        for i, lvl in enumerate(LEVELS, start=1):
            name = f"{key}_{i:02d}"
            prompt = (f"exactly one single {gem}, {lvl}, "
                      f"color palette {color}, cute stylized game icon")
            jobs.append({
                "name": name,
                "prompt": prompt,
                "w": 222,
                "h": 222,
                "negative": NEG,
                "folder": folder,
                "src_name": f"{i}_Fruit" if folder == "01_FRUIT" else None,
            })
    return jobs


def main():
    jobs = build()
    with open("_Tools/gem_prompts.json", "w", encoding="utf-8") as f:
        json.dump(jobs, f, ensure_ascii=False, indent=1)
    print(f"已生成 {len(jobs)} 条宝石提示词 -> _Tools/gem_prompts.json")
    for j in jobs[:3]:
        print("  样例:", j["name"], "|", j["prompt"][:90])


if __name__ == "__main__":
    main()
