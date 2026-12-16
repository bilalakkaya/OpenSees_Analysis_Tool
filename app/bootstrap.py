"""First-party bootstrap. No third-party engine binaries are shipped."""
from contextlib import contextmanager
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import shutil
import ssl
import subprocess
import sys
import tempfile
from urllib.parse import urlparse
import urllib.request
import uuid
import zipfile

ROOT=Path(__file__).resolve().parent
VERSION="3.7.1.2"
WHEELS=[["openseespy-3.7.1.2-py3-none-any.whl","https://files.pythonhosted.org/packages/21/5f/f18204abfd86bab27afe9a6cce547d2bc2f9730b76dd8edfd2e3c8fe7ecc/openseespy-3.7.1.2-py3-none-any.whl","1f16bc7466c252e432ac2ca69f4e9ca08f6c053e8b977157c6dccba3dfa19e65"],["openseespywin-3.7.1.2-py3-none-any.whl","https://files.pythonhosted.org/packages/52/b1/956bfd5466699d28f815d2374c960e488cef6c4b62ce4861a9716b033d80/openseespywin-3.7.1.2-py3-none-any.whl","c8de3e119a621ccdc6801d4ec7f0cf8efa926940f8d12f05d192a5b56e131aa0"]]
MAX=32 << 20
class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self,*args,**kwargs):return None

def digest(p):
    h=hashlib.sha256()
    with p.open("rb") as f:
        for b in iter(lambda:f.read(1 << 16),b""):h.update(b)
    return h.hexdigest()

def entries(base):
    seen=set(); total=0
    for name,url,h in WHEELS:
        wheel=base/"wheels"/name
        if not wheel.is_file() or wheel.stat().st_size>MAX or digest(wheel)!=h:
            raise ValueError("Pinned engine wheel missing or SHA-256 invalid.")
        with zipfile.ZipFile(wheel) as z:
            for i in z.infolist():
                n=PurePosixPath(i.filename)
                roots=("openseespy","openseespywin","openseespy-"+VERSION+".dist-info","openseespywin-"+VERSION+".dist-info")
                if not n.parts or n.parts[0] not in roots or any(x in (".","..") or "\\" in x or ":" in x for x in n.parts):
                    raise ValueError("Unexpected wheel member.")
                if i.is_dir():continue
                suffix=str(n).casefold()
                if suffix in seen or (i.external_attr >> 16) & 0o170000 == 0o120000:
                    raise ValueError("Duplicate or symbolic wheel entry.")
                seen.add(suffix);total+=i.file_size
                if total>MAX*4:raise ValueError("Wheel expansion exceeds limit.")
                yield n,z.read(i)
def check(cache):
    site=cache/"site"
    expected=set()
    for n,data in entries(cache):
        target=site.joinpath(*n.parts)
        if not target.is_file() or target.read_bytes()!=data:raise ValueError("Installed engine files differ from pinned wheel.")
        expected.add(str(n).casefold())
    actual={p.relative_to(site).as_posix().casefold() for p in site.rglob("*") if p.is_file()}
    if actual!=expected:raise ValueError("Unexpected installed engine files; repair required.")
    if "openseespywin/opensees.pyd" not in actual:
        raise ValueError("Expected Windows engine missing.")
    return site
def fetch(dest,name,url,sha):
    u=urlparse(url)
    if u.scheme!="https" or u.netloc!="files.pythonhosted.org" or not u.path.endswith("/"+name):
        raise ValueError("Unexpected PyPI artifact URL.")
    if os.getenv("OPENSEES_TOOL_DENY_NETWORK")=="1":raise ValueError("Network downloads disabled for this run.")
    opener=urllib.request.build_opener(NoRedirect(),urllib.request.HTTPSHandler(context=ssl.create_default_context()))
    with opener.open(url,timeout=18) as r,dest.open("xb") as out:
        count=0
        for b in iter(lambda:r.read(65536),b""):
            count+=len(b)
            if count>MAX:raise ValueError("Download exceeds expected maximum.")
            out.write(b)
    if digest(dest)!=sha:raise ValueError("Downloaded engine wheel SHA-256 mismatch.")
def setup(cache):
    cache.parent.mkdir(parents=True,exist_ok=True)
    lock=cache.parent/(cache.name+".lock")
    with lock.open("x"):pass
    try:
        # A concurrent launcher may have completed before this lock was acquired.
        try:return check(cache)
        except (ValueError,OSError,zipfile.BadZipFile):pass
        with tempfile.TemporaryDirectory(prefix="engine-staging-",dir=cache.parent) as td:
            tmp=Path(td)
            d=tmp/"wheels";d.mkdir()
            for name,url,h in WHEELS:fetch(d/name,name,url,h)
            site=tmp/"site";site.mkdir()
            for n,b in entries(tmp):
                p=site.joinpath(*n.parts);p.parent.mkdir(parents=True,exist_ok=True);p.write_bytes(b)
            check(tmp)
            if cache.exists():cache.rename(cache.with_name(cache.name+"-discarded-"+uuid.uuid4().hex[:8]))
            tmp.rename(cache)
        return check(cache)
    finally:lock.unlink(missing_ok=True)

def main():
    if len(sys.argv)<3:raise ValueError("Missing bootstrap mode/cache.")
    cmd,cache=sys.argv[1],Path(sys.argv[2]).resolve()
    if cmd=="check":check(cache);return
    if cmd=="install":setup(cache);return
    site=check(cache)
    sys.dont_write_bytecode=True
    sys.path[:0]=[str(ROOT),str(site)]
    sys.argv=[sys.argv[0],*sys.argv[3:]]
    if cmd=="server":
        import server
        server.main()
    elif cmd=="batch":
        import batch
        batch.main()
    else:raise ValueError("Unknown bootstrap mode.")
if __name__=="__main__":
    try:main()
    except Exception as exc:
        print(str(exc),file=sys.stderr)
        sys.exit(2)
