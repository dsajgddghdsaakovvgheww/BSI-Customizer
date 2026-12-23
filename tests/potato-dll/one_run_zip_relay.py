"""Short-lived, one-use relay for the explicitly authorized Actions probe.

The random route key is supplied in a mode-0600 file outside Git. The server
serves only the hash-pinned ZIP, once, and never logs its URL or response body.
"""
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
import hashlib
import hmac
import sys
import threading
import time

ARCHIVE = Path(__file__).resolve().parents[2] / "potato.zip"
KEY_FILE = Path(sys.argv[1])
EXPECTED_BYTES = 1_277_966
EXPECTED_SHA256 = "347bd3e2878623c096de2641be29908e046b37596db343e291fb8b39ef184e2e"
KEY = KEY_FILE.read_text(encoding="ascii").strip()
DATA = ARCHIVE.read_bytes()
if (len(KEY) < 40 or len(DATA) != EXPECTED_BYTES
        or hashlib.sha256(DATA).hexdigest() != EXPECTED_SHA256):
    raise SystemExit("relay refuses an unexpected key or archive")
ROUTE = ("/potato/" + KEY).encode("ascii")
STARTED = time.monotonic()
lock = threading.Lock()
served = False
inflight = False


class Handler(BaseHTTPRequestHandler):
    server_version = "OneRunZipRelay/1"
    protocol_version = "HTTP/1.1"

    def log_message(self, fmt, *args):
        pass

    def do_GET(self):
        global served, inflight
        if time.monotonic() - STARTED > 900:
            self.send_error(410)
            return
        if not hmac.compare_digest(self.path.encode("utf-8", "ignore"), ROUTE):
            self.send_error(404)
            return
        with lock:
            if served or inflight:
                self.send_error(410)
                return
            inflight = True
        try:
            self.send_response(200)
            self.send_header("Content-Type", "application/zip")
            self.send_header("Content-Length", str(len(DATA)))
            self.send_header("Cache-Control", "no-store, no-cache, max-age=0")
            self.send_header("Pragma", "no-cache")
            self.send_header("X-Content-Type-Options", "nosniff")
            self.send_header("Connection", "close")
            self.end_headers()
            self.wfile.write(DATA)
            self.wfile.flush()
            with lock:
                served = True
            print("One-use transfer completed; exact archive bytes/hash were preverified", flush=True)
        except (BrokenPipeError, ConnectionResetError, TimeoutError):
            with lock:
                inflight = False
            print("Transfer connection ended before completion; payload not logged", flush=True)
        finally:
            self.close_connection = True


server = ThreadingHTTPServer(("0.0.0.0", 18765), Handler)
server.daemon_threads = True
print("One-run ZIP relay ready; archive preverified; no route key logged", flush=True)
server.serve_forever()
