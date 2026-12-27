"""不開遊戲測試算命仙的「連上遊戲」狀態：用存檔資料模擬 Mod 的 /api/*。
用法：
  tools/SaveDump/bin/Release/net48/SaveDump.exe <存檔.dat> --json > preview/check/state.json
  python -I tools/check/mock_server.py preview/check/state.json [Save_universe.json]
然後開 http://127.0.0.1:8650/。沒模擬的 API（地點機率、讀檔、頭像）一律回 {}。
"""
import http.server
import json
import os
import sys
import urllib.parse

PAGE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "preview", "flowchart_preview.html")
STATE = open(sys.argv[1], "rb").read()
KEYS = json.load(open(sys.argv[2], encoding="utf-8"))["ReadStoryData"] if len(sys.argv) > 2 else []


class Handler(http.server.BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def send(self, body, ctype="application/json"):
        self.send_response(200)
        self.send_header("Content-Type", ctype)
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        url = urllib.parse.urlparse(self.path)
        if url.path == "/api/state":
            self.send(STATE)
        elif url.path == "/api/readkeys":
            start = int(urllib.parse.parse_qs(url.query).get("from", ["0"])[0])
            self.send(json.dumps({"count": len(KEYS), "reset": False, "keys": KEYS[start:]}).encode())
        elif url.path.startswith("/api/"):
            self.send(b"{}")
        else:
            self.send(open(PAGE, "rb").read(), "text/html; charset=utf-8")


http.server.ThreadingHTTPServer(("127.0.0.1", 8650), Handler).serve_forever()
