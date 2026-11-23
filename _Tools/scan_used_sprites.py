# -*- coding: utf-8 -*-
"""
扫描项目，找出"真正被引用"的图片。

三个来源：
1. prefab / unity / asset / controller / mat 里的 guid 引用
2. 代码里按名字取图（SpriteLibControl.GetSpriteByName / Resources.Load）
3. 配置表里的 spriteName 字段（DailyRewardConfig、ShopConfig 等）

排除：AdSDK 目录、Spine、编辑器工具目录
输出：used_sprites.json + 控制台统计
"""
import os
import re
import json
import collections

ROOT = "Assets"
EXCLUDE_DIRS = [
    "AdSDK", "Spine", "Spine Examples", "OPS", "DOTween", "ByteGame",
    "AdvancedPlayerPrefsWindow", "Plugins/Editor", "Editor",
]

GUID_RE = re.compile(r"guid:\s*([0-9a-f]{32})")
SPRITENAME_RE = re.compile(r"spriteName:\s*([A-Za-z0-9_\-]+)")
LOAD_RE = re.compile(r'Resources\.Load(?:<[^>]+>)?\(\s*"([^"]+)"')
BYNAME_RE = re.compile(r'GetSpriteByName\(\s*"([^"]+)"')


def excluded(path):
    p = path.replace("\\", "/")
    return any(d in p for d in EXCLUDE_DIRS)


def collect_meta():
    """guid -> 资源路径（只收图片）"""
    g2p = {}
    for dp, dns, fns in os.walk(ROOT):
        if excluded(dp):
            continue
        for f in fns:
            if not f.endswith(".meta"):
                continue
            asset = os.path.join(dp, f[:-5])
            if not asset.lower().endswith((".png", ".jpg", ".jpeg", ".tga")):
                continue
            try:
                with open(os.path.join(dp, f), encoding="utf-8", errors="ignore") as fh:
                    head = fh.read(400)
            except Exception:
                continue
            m = GUID_RE.search(head)
            if m:
                g2p[m.group(1)] = asset.replace("\\", "/")
    return g2p


def collect_refs():
    """guid -> 引用次数，以及引用它的文件列表"""
    ref = collections.Counter()
    ref_by = collections.defaultdict(list)
    exts = (".prefab", ".unity", ".asset", ".controller", ".mat", ".playable")
    for dp, dns, fns in os.walk(ROOT):
        if excluded(dp):
            continue
        for f in fns:
            if not f.lower().endswith(exts):
                continue
            p = os.path.join(dp, f)
            try:
                with open(p, encoding="utf-8", errors="ignore") as fh:
                    txt = fh.read()
            except Exception:
                continue
            for g in set(GUID_RE.findall(txt)):
                ref[g] += 1
                ref_by[g].append(p.replace("\\", "/"))
    return ref, ref_by


def collect_names():
    """代码/配置里按名字引用的 sprite 名"""
    names = collections.Counter()
    for dp, dns, fns in os.walk(ROOT):
        if excluded(dp):
            continue
        for f in fns:
            p = os.path.join(dp, f)
            try:
                if f.endswith(".cs"):
                    with open(p, encoding="utf-8", errors="ignore") as fh:
                        txt = fh.read()
                    for m in LOAD_RE.findall(txt) + BYNAME_RE.findall(txt):
                        names[os.path.basename(m)] += 1
                elif f.endswith((".asset", ".csv", ".json")):
                    with open(p, encoding="utf-8", errors="ignore") as fh:
                        txt = fh.read()
                    for m in SPRITENAME_RE.findall(txt):
                        names[m] += 1
            except Exception:
                continue
    return names


def main():
    g2p = collect_meta()
    ref, ref_by = collect_refs()
    names = collect_names()

    print(f"图片资源总数（meta 里可解析）: {len(g2p)}")

    used_by_guid = {}
    for g, cnt in ref.items():
        if g in g2p:
            used_by_guid[g2p[g]] = (cnt, ref_by[g])

    print(f"被 prefab/场景直接引用的图片: {len(used_by_guid)}")

    # 按名字引用的
    name_hits = collections.defaultdict(list)
    for p in g2p.values():
        base = os.path.splitext(os.path.basename(p))[0]
        if base in names:
            name_hits[p] = names[base]

    print(f"被代码/配置按名字引用的图片: {len(name_hits)}")

    all_used = sorted(set(used_by_guid) | set(name_hits))
    by_dir = collections.Counter(os.path.dirname(p) for p in all_used)

    print(f"\n合计使用中: {len(all_used)} 张\n")
    print("按目录:")
    for d, c in by_dir.most_common():
        print(f"  {c:4d}  {d}")

    out = []
    for p in all_used:
        out.append({
            "path": p,
            "guid_refs": used_by_guid.get(p, (0, []))[0],
            "name_refs": name_hits.get(p, 0),
            "referenced_by": used_by_guid.get(p, (0, []))[1][:5],
        })
    with open("_Tools/used_sprites.json", "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, indent=1)
    print("\n清单已写入 _Tools/used_sprites.json")


if __name__ == "__main__":
    main()
