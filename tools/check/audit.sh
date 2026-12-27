#!/usr/bin/env bash
# 算命仙網頁檢查：用無頭 Chrome 開網頁，(1) 逐一點開分頁看有沒有 JS 錯誤 (2) 列出每個條件的寫法並找可疑的。
# 用法：bash tools/check/audit.sh [網頁，預設 preview/flowchart_preview.html]
# 結果在 preview/check/：audit.tsv（原始 → 寫法）、audit.txt（可疑清單）、tmpl.json（依樣式分組）
# 改規則前先跑一次、把 audit.txt 另存，改完再跑一次用 diff 比。
set -e
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
HERE="$ROOT/tools/check"
OUT="$ROOT/preview/check"
PAGE="${1:-$ROOT/preview/flowchart_preview.html}"
CHROME="${CHROME:-/c/Program Files/Google/Chrome/Application/chrome.exe}"
mkdir -p "$OUT"
rm -f "$OUT"/{audit,smoke}.dom "$OUT"/audit.{tsv,txt}

dump() { # 名稱：開 <名稱>.html，結果存 <名稱>.dom
  timeout 180 "$CHROME" --headless=new --disable-gpu --user-data-dir="$(cygpath -w "$OUT/chrome_$1")" \
    --virtual-time-budget=60000 --dump-dom "file:///$(cygpath -m "$OUT/$1.html")" > "$OUT/$1.dom" 2> /dev/null
}
python -I "$HERE/smoke_page.py" "$PAGE" "$OUT/smoke.html"
python -I "$HERE/audit_page.py" "$PAGE" "$OUT/audit.html"
dump smoke & p1=$!
dump audit & p2=$!
wait $p1; wait $p2

python -I - "$OUT" <<'EOF'
import html, re, sys
sys.stdout.reconfigure(encoding="utf-8")
out = sys.argv[1]
smoke = re.search(r"<title>(SMOKE[^<]*)", open(out + "/smoke.dom", encoding="utf-8").read())
print(html.unescape(smoke.group(1)) if smoke else "SMOKE 沒跑完")
dom = open(out + "/audit.dom", encoding="utf-8").read()
title = re.search(r"<title>([^<]*)", dom).group(1)
m = re.search(r'<pre id="testout">(.*?)</pre>', dom, re.S)
if title.startswith("ERR") or not m:
    sys.exit("稽核頁失敗：" + title)
open(out + "/audit.tsv", "w", encoding="utf-8").write(html.unescape(m.group(1)))
sys.exit(0 if smoke and smoke.group(1).endswith("errors=[]") else "網頁有 JS 錯誤")
EOF
python -I "$HERE/audit_check.py" "$OUT/audit.tsv" 400 > "$OUT/audit.txt"
python -I "$HERE/audit_tmpl.py" "$OUT/audit.tsv" "$OUT/tmpl.json"
grep '^##' "$OUT/audit.txt" || echo "沒有可疑的寫法"
