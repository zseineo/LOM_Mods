"""檢查 audit.tsv（原始 → 網頁寫法）：漏出的旗標代號、內部符號、重複字、正反寫反。
用法：python -I audit_check.py <audit.tsv> [每類最多列幾筆，預設 6]
"""
import sys, re, collections
sys.stdout.reconfigure(encoding="utf-8")
path = sys.argv[1] if len(sys.argv) > 1 else "audit.tsv"
rows = [l.split("\t") for l in open(path, encoding="utf-8").read().splitlines() if l.count("\t") >= 3]
CHECKS = [
    ("漏出旗標代號", r"旗標 [A-Za-z0-9_]+|\b[A-Z]\d{4,5}\b|Facility_|Meeting_Option"),
    ("記錄／劇情記錄", r"記錄 |劇情記錄"),
    ("內部符號", r"·|_|∈|\bundefined\b|\bNaN\b|\bnull\b|\[object"),
    ("空括號", r"（）|\(\)|「」"),
    ("重複字", r"時 時|先前先前|的的|沒有沒有|或 或|、、|→ →"),
    ("雙層引號", r"「「[^」]*」」"),
    ("要從特定", r"要從特定的前段劇情進來"),
    ("一定成立／不會成立", r"一定成立|實際上不會成立|（這段劇情裡一定成立）"),
    ("經過某段劇情", r"經過某段劇情"),
    ("原文沒翻", None),
]
hits = collections.defaultdict(list)
for kind, raw, out, where in rows:
    for name, pat in CHECKS:
        if pat and re.search(pat, out):
            hits[name].append((kind, raw, out, where))
    # 原始有比較、網頁寫法和原始一樣（完全沒翻）
    if re.search(r"[=≠<>≤≥]", raw) and out.replace(" ", "") == raw.replace(" ", "") and "旗標" in raw:
        hits["原文沒翻"].append((kind, raw, out, where))
    # 正反：單一旗標 = 1 卻寫成「沒有」；= 0 卻寫成肯定
    m = re.fullmatch(r"旗標 ([A-Za-z0-9_]+) (=|≠) ([01])", raw)
    if m:
        yes = (m.group(2) == "=") == (m.group(3) == "1")
        neg = re.search(r"沒有|不是|還沒|未|不在|沒和|沒選過|沒取得|都還沒", out)
        if yes and neg and not re.search(r"不在|還活著", out):
            hits["正反可疑（要成立卻寫成否定）"].append((kind, raw, out, where))
        if not yes and not neg and not re.search(r"在唐門|還活著|一定成立|不會成立", out):
            hits["正反可疑（要不成立卻寫成肯定）"].append((kind, raw, out, where))
print(len(rows), "rows")
for name in [c[0] for c in CHECKS] + ["正反可疑（要成立卻寫成否定）", "正反可疑（要不成立卻寫成肯定）"]:
    lst = hits.get(name, [])
    if not lst:
        continue
    print(f"\n## {name}：{len(lst)}")
    for kind, raw, out, where in lst[:int(sys.argv[2]) if len(sys.argv) > 2 else 6]:
        print(f"  [{kind}] {raw[:150]}\n      => {out[:200]}")
