"""把 audit.tsv 的條件寫法依樣式分組（數字、名字換掉），每組一例，給人工快速讀過。
用法：python -I audit_tmpl.py <audit.tsv> <輸出 json>
"""
import sys, re, collections, json
sys.stdout.reconfigure(encoding="utf-8")
rows = [l.split("\t") for l in open(sys.argv[1], encoding="utf-8").read().splitlines() if l.count("\t") >= 3]
NAMES = ["小師妹", "葉雲裳", "葉雲舟", "龍湘", "虞小梅", "夏侯蘭", "郁竹", "上官螢", "魏菊", "瑞杏", "瑞笙", "南溪", "孟仙謠", "南宮淺", "南宮深",
         "大師兄", "二師兄", "三師兄", "四師兄", "掌門人", "小梅", "小竹", "小蘭", "小菊", "樊嘯天", "申屠龍", "丁承烈", "解無塵", "福韞", "魏菊"]


def tmpl(t):
    t = re.sub(r"「[^「」]*(「[^「」]*」[^「」]*)*」", "「…」", t)
    for n in NAMES:
        t = t.replace(n, "某人")
    t = re.sub(r"-?\d+", "N", t)
    t = re.sub(r"第N年N月[上中下]旬", "某旬", t)
    return t


# 只看條件類（選項、擲骰、戰鬥這種單純標籤跳過）
groups = collections.defaultdict(list)
for kind, raw, out, where in rows:
    if kind in ("branch:choice", "branch:dice", "branch:battle", "reason:choice", "reason:dice", "reason:battle", "reason:position"):
        continue
    out = re.sub(r"^條件 若 | 時的台詞 N 句$| 時的台詞 0 句$|^若 ", "", out)
    groups[tmpl(out)].append((kind, raw, out))
keys = sorted(groups, key=lambda k: (-len(groups[k]), k))
json.dump([[k, groups[k][0], len(groups[k])] for k in keys], open(sys.argv[2], "w", encoding="utf-8"), ensure_ascii=False)
print(len(rows), "rows,", sum(len(v) for v in groups.values()), "conditions,", len(keys), "templates")
