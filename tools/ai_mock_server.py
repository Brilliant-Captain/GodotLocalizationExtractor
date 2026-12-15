"""Local-only deterministic provider fixture for desktop integration checks."""
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import argparse, json
from pathlib import Path
class Handler(BaseHTTPRequestHandler):
    def log_message(self, *args): pass
    def do_GET(self):
        self.respond({"data":[{"id":"mock-model","context_length":32768,"max_output_tokens":8192}]})
    def respond(self, value):
        body=json.dumps(value,ensure_ascii=False).encode()
        self.send_response(200);self.send_header("Content-Type","application/json");self.send_header("Content-Length",str(len(body)));self.end_headers();self.wfile.write(body)
    def do_POST(self):
        body=json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        raw=body["messages"][-1]["content"]
        try: rows=json.loads(raw)
        except (ValueError,TypeError):
            self.respond({"choices":[{"message":{"content":'{"ok":"OK"}'},"finish_reason":"stop"}]});return
        result={}
        for key,row in rows.items():
            text=row.get("existing") or row.get("source","") if isinstance(row,dict) else row
            result[key]=text.replace("Hello","你好").replace("Sword","剑").replace("HP","生命")
        self.respond({"choices":[{"message":{"content":json.dumps(result,ensure_ascii=False)},"finish_reason":"stop"}],"usage":{"prompt_tokens":120,"completion_tokens":30}})
if __name__=="__main__":
    parser=argparse.ArgumentParser();parser.add_argument("--ready",required=True);args=parser.parse_args()
    server=ThreadingHTTPServer(("127.0.0.1",0),Handler)
    Path(args.ready).write_text(json.dumps({"url":f"http://127.0.0.1:{server.server_port}/v1"}),encoding="utf-8")
    server.serve_forever()
