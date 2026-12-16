import argparse
import json
import threading
import webbrowser
from http.server import BaseHTTPRequestHandler, HTTPServer
from pathlib import Path

from engine import solve_model
from modelio import default, resolve

ROOT=Path(__file__).resolve().parent
MODEL=default()

def page(data):
    return (ROOT/'ui.html').read_text(encoding='utf-8').replace('__MODEL__',json.dumps(data,ensure_ascii=False,allow_nan=False).replace('<','\\u003c'))

def main():
    p=argparse.ArgumentParser(description='OpenSees Analysis Tool (yalnızca yerel erişim)')
    p.add_argument('--port',type=int,default=8765)
    p.add_argument('--open',action='store_true')
    p.add_argument('--export-preview',action='store_true')
    a=p.parse_args()
    initial=solve_model(resolve(MODEL)); initial['source']=MODEL
    html=page(initial)
    if a.export_preview:
        dest=ROOT/'Onizleme.html'
        dest.write_text(html,encoding='utf-8')
        print('Önizleme:',dest)
        return
    host='127.0.0.1'
    allowed={f'{host}:{a.port}',f'localhost:{a.port}'}
    class Handler(BaseHTTPRequestHandler):
        def send(self,status,body,mime):
            b=body.encode('utf-8')
            self.send_response(status)
            self.send_header('Content-Type',mime+'; charset=utf-8')
            self.send_header('X-Content-Type-Options','nosniff')
            self.send_header('Cache-Control','no-store')
            self.send_header('Content-Length',str(len(b)))
            self.end_headers()
            self.wfile.write(b)
        def origin_ok(self):
            return self.headers.get('Host') in allowed and self.headers.get('Origin','') in ('',*(f'http://{x}' for x in allowed))
        def do_GET(self):
            if not self.origin_ok(): self.send_error(403); return
            if self.path != '/': self.send_error(404); return
            self.send(200,html,'text/html')
        def do_POST(self):
            if not self.origin_ok(): self.send_error(403); return
            if self.path != '/api/solve': self.send_error(404); return
            if self.headers.get_content_type()!='application/json': self.send_error(415); return
            try:
                n=int(self.headers.get('Content-Length','0'))
                if not 0<n<=524288: self.send_error(413); return
                payload=json.loads(self.rfile.read(n))
                if not isinstance(payload,dict): raise ValueError('JSON nesnesi gerekli.')
                model=payload.get('model',MODEL)
                factors=payload.get('factors',{}) if 'model' in payload else payload
                data=solve_model(resolve(model),factors); data['source']=model
                self.send(200,json.dumps(data,allow_nan=False),'application/json')
            except (ValueError,TypeError,RuntimeError,KeyError,AttributeError,OverflowError) as e:
                self.send(400,json.dumps({'error':str(e)},ensure_ascii=False),'application/json')
    server=HTTPServer((host,a.port),Handler)
    url=f'http://{host}:{a.port}/'
    print('OpenSees Analysis Tool:',url,flush=True)
    if a.open: threading.Timer(.4,webbrowser.open,args=(url,)).start()
    try: server.serve_forever()
    except KeyboardInterrupt: pass
    finally: server.server_close()

if __name__=='__main__': main()
