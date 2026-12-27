"""把算命仙網頁包成測試頁：逐一點開所有分頁，標題寫出每頁字數與 JS 錯誤。
用法：python -I smoke_page.py <網頁> <輸出的測試頁>（由 audit.sh 呼叫）
"""
import sys

s = open(sys.argv[1], encoding="utf-8").read()
head = '<script>window.__e=[];addEventListener("error",e=>__e.push(e.message))</script>'
test = """<script>setTimeout(function () {
  var r = [];
  try {
    document.querySelectorAll('.tabs button').forEach(function (b) { b.click(); r.push(b.id + ':' + document.body.innerText.length); });
  } catch (e) { __e.push('THROW ' + e.message); }
  document.title = 'SMOKE ' + r.join(' ') + ' errors=' + JSON.stringify(window.__e);
}, 3000);</script>"""
i = s.rindex("</body>")
open(sys.argv[2], "w", encoding="utf-8").write(head + s[:i] + test + s[i:])
