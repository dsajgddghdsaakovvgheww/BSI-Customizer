"""Fetch the exact workspace ZIP from a one-use, short-lived Actions relay."""
import hashlib
import os
from pathlib import Path
import re
import socket
import ssl
import sys
import urllib.error
import urllib.parse
import urllib.request

EXPECTED_BYTES = 1_277_966
EXPECTED_SHA256 = "347bd3e2878623c096de2641be29908e046b37596db343e291fb8b39ef184e2e"
HOST = re.compile(r"\A[0-9]+-[a-z0-9-]+\.e2b\.app\Z")
PATH = re.compile(r"\A/potato/[A-Za-z0-9_-]{40,}\Z")


class TransferFailure(Exception):
    def __init__(self, code: str):
        super().__init__(code)
        self.code = code


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


def fetch(url: str, output: Path) -> None:
    parsed = urllib.parse.urlsplit(url)
    if (parsed.scheme != "https" or not parsed.hostname or not HOST.fullmatch(parsed.hostname)
            or parsed.port is not None or parsed.username is not None or parsed.password is not None
            or parsed.query or parsed.fragment or not PATH.fullmatch(parsed.path)):
        raise TransferFailure("URL_POLICY")
    opener = urllib.request.build_opener(NoRedirect())
    request = urllib.request.Request(url, headers={
        "Accept": "application/zip",
        "Cache-Control": "no-store",
        "User-Agent": "BSI-exact-Potato-WGL-probe/1",
    })
    digest = hashlib.sha256()
    total = 0
    try:
        with opener.open(request, timeout=45) as response:
            if response.status != 200 or response.geturl() != url:
                raise TransferFailure("HTTP_RESPONSE")
            length = response.headers.get("Content-Length")
            if length is None or int(length) != EXPECTED_BYTES:
                raise TransferFailure("CONTENT_LENGTH")
            with output.open("xb") as target:
                while True:
                    chunk = response.read(64 * 1024)
                    if not chunk:
                        break
                    total += len(chunk)
                    if total > EXPECTED_BYTES:
                        raise TransferFailure("OVERSIZE")
                    digest.update(chunk)
                    target.write(chunk)
        if total != EXPECTED_BYTES or digest.hexdigest() != EXPECTED_SHA256:
            raise TransferFailure("HASH_OR_SIZE")
    except urllib.error.HTTPError as exc:
        output.unlink(missing_ok=True)
        raise TransferFailure(f"HTTP_{exc.code}") from None
    except urllib.error.URLError as exc:
        output.unlink(missing_ok=True)
        reason = exc.reason
        if isinstance(reason, socket.gaierror):
            code = "DNS"
        elif isinstance(reason, ssl.SSLError):
            code = "TLS"
        elif isinstance(reason, (TimeoutError, socket.timeout)):
            code = "TIMEOUT"
        elif isinstance(reason, ConnectionRefusedError):
            code = "CONNECT_REFUSED"
        else:
            code = "CONNECT_" + type(reason).__name__
        raise TransferFailure(code) from None
    except TransferFailure:
        output.unlink(missing_ok=True)
        raise
    except OSError:
        output.unlink(missing_ok=True)
        raise TransferFailure("LOCAL_IO") from None


def main() -> int:
    url = os.environ.get("POTATO_ZIP_TRANSFER_URL", "")
    # Treat this dispatch input as a short-lived bearer capability. Mask it
    # before any network operation or other output; never print the URL.
    if url:
        print("::add-mask::" + url)
    if not url:
        print("::error title=Exact ZIP relay::MISSING_URL")
        return 2
    output = Path(sys.argv[1])
    try:
        fetch(url, output)
    except TransferFailure as exc:
        print(f"::error title=Exact ZIP relay::{exc.code}")
        print("FAIL: exact ZIP transfer/hash verification failed; URL suppressed", file=sys.stderr)
        return 1
    except Exception:
        print("::error title=Exact ZIP relay::UNEXPECTED_FAILURE")
        print("FAIL: exact ZIP transfer/hash verification failed; URL suppressed", file=sys.stderr)
        return 1
    print("PASS: exact ZIP size and SHA-256 verified; payload not logged")
    return 0


if __name__ == "__main__":
    if len(sys.argv) != 2:
        print("usage: fetch_local_zip.py OUTPUT_PATH", file=sys.stderr)
        raise SystemExit(2)
    raise SystemExit(main())
