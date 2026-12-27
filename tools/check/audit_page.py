"""把算命仙網頁會用到的每個條件輸出成「原始 → 網頁寫法」，給 audit_check.py 檢查寫法。
用法：python -I audit_page.py <網頁> <輸出的測試頁>（由 audit.sh 呼叫）
"""
import sys

s = open(sys.argv[1], encoding="utf-8").read()
hook = "\n  layout();\n"
assert s.count(hook) == 1, "flowchart_template.html 最後的 layout() 改過位置，掛鉤要跟著改"
# 把網頁內部的函式掛出來，每個條件標籤用第一次出現的事件／劇本當上下文，印出「原始 → 網頁寫法」
s = s.replace(hook, "\n  window.__dbg = {plainCondHtml, pathHtml, reasonHtml, branchLabel, byId, scriptOwner, G};\n  layout();\n", 1)
test = r"""<script>window.addEventListener('error',e=>document.title='ERR '+e.message);window.addEventListener('load',()=>setTimeout(()=>{
const D=window.__dbg, G=D.G;
const T=h=>{const d=document.createElement('div');d.innerHTML=h;return d.textContent.replace(/\s+/g,' ').trim();};
const seen=new Set(), out=[];
const put=(kind,raw,html,where)=>{const k=kind+'\u0001'+raw; if(seen.has(k)) return; seen.add(k); out.push([kind,raw,T(html),where].join('\t'));};
const evOf=id=>id?D.byId.get(id.toLowerCase()):null;
try{
for(const e of G.events){ if(e.quiet) continue;
  for(const c of e.conds) put('cond',c,D.plainCondHtml(c,e),e.id);
  for(const key of ['via','activate']) for(const r of e[key]||[]) for(const x of r) for(const l of x.path||[]) if(!x.hub) put('route',l,D.pathHtml([l],e,x.from),e.id);
  for(const sc of e.scripts){ const walk=items=>{for(const it of items||[]){ if(it.t!=='branch') continue; for(const b of it.branches){ put('branch:'+it.kind,b.label,D.branchLabel(it.kind,b.label,e,sc),sc); walk(b.items);} }}; walk((G.scripts[sc]||{}).items); }
}
for(const u of G.unread){ const ctx=evOf(u.ev);
  for(const r of u.routes||[]) for(const x of r) for(const l of x.path||[]) if(!x.hub) put('route',l,D.pathHtml([l],ctx,x.from),u.s);
  for(const r of u.reasons||[]) put('reason:'+r.kind,r.label,D.reasonHtml({...r,path:[],lines:0},ctx,u.s),u.s);
  const rw=n=>{for(const s of n.sub||[]) for(const b of s.br){ if(!b.x&&!b.n){const kind=s.v?'variant':s.kind; put('reason:'+kind,b.d||b.l,D.reasonHtml({kind,label:b.d||b.l,path:[],lines:0,heroines:[]},ctx,u.s),u.s);} rw(b);} };
  if(u.rt) rw(u.rt);
  { const rw2=n=>{for(const s of n.sub||[]) for(const b of s.br){ if(!b.x&&!b.n&&/(^|[ （])旗標 (A|B|C|TC)\d|Talk_Option/.test(b.l)){const kind=s.v?'variant':s.kind; const o=T(D.reasonHtml({kind,label:b.d||b.l,path:[],lines:0,heroines:[]},ctx,u.s)); out.push(['ps:'+kind,b.l,o,u.s].join('\t'));} rw2(b);} }; if(u.rt) rw2(u.rt); }
}
}catch(err){document.title='ERR '+err.message;}
const text=out.join('\n');
document.querySelectorAll('script,style').forEach(x=>x.remove());document.body.innerHTML='';
const p=document.createElement('pre');p.id='testout';p.textContent=text;document.body.appendChild(p)},3000))</script></body>"""
s = s.replace("</body>", test)
open(sys.argv[2], "w", encoding="utf-8").write(s)
