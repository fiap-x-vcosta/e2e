#!/usr/bin/env python3
"""Proxy na frente do fake-gcs: encaminha requests e publica OBJECT_FINALIZE no Pub/Sub emulator."""

from __future__ import annotations

import base64
import http.client
import json
import os
import re
import urllib.error
import urllib.parse
import urllib.request
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

UPSTREAM = os.environ.get("FAKE_GCS_UPSTREAM", "http://fake-gcs:4443").rstrip("/")
PUBSUB_HOST = os.environ.get("PUBSUB_EMULATOR_HOST", "pubsub:8085")
PROJECT_ID = os.environ.get("PUBSUB_PROJECT_ID", "fiap-x-vcosta")
TOPIC_ID = os.environ.get("FINALIZE_TOPIC_ID", "upload-originais-object-finalize")
ORIGINAIS_BUCKET = os.environ.get("ORIGINAIS_BUCKET", "fiap-x-upload-originais")
CORS_ORIGIN = os.environ.get("CORS_ORIGIN", "*")
LISTEN_PORT = int(os.environ.get("LISTEN_PORT", "4444"))
CHUNK_SIZE = 64 * 1024

ALLOWED_PREFIXES = (
    "/storage/v1/",
    "/upload/storage/v1/",
)
# Path GCS JSON API: segmentos + query string típica (uploadType, name, alt, …).
_SAFE_PATH_RE = re.compile(r"^/[A-Za-z0-9/_\-.%~]+(\?[A-Za-z0-9&_=\-.%~]*)?$")


def publish_finalize(bucket: str, name: str, size: int, content_type: str) -> None:
    payload = {
        "kind": "storage#object",
        "name": name,
        "bucket": bucket,
        "contentType": content_type or "application/octet-stream",
        "size": str(size),
    }
    body = json.dumps(
        {
            "messages": [
                {
                    "data": base64.b64encode(json.dumps(payload).encode("utf-8")).decode(
                        "ascii"
                    )
                }
            ]
        }
    ).encode("utf-8")
    # Emulador Pub/Sub local só fala HTTP.
    url = f"http://{PUBSUB_HOST}/v1/projects/{PROJECT_ID}/topics/{TOPIC_ID}:publish"  # NOSONAR python:S5332
    req = urllib.request.Request(
        url, data=body, method="POST", headers={"Content-Type": "application/json"}
    )
    with urllib.request.urlopen(req, timeout=10) as resp:  # NOSONAR python:S5332
        resp.read()


def is_safe_path(path: str) -> bool:
    if not path or ".." in path or path.startswith("//"):
        return False
    if not _SAFE_PATH_RE.fullmatch(path):
        return False
    parsed = urllib.parse.urlparse(path)
    if parsed.scheme or parsed.netloc:
        return False
    return any(parsed.path.startswith(prefix) for prefix in ALLOWED_PREFIXES)


def build_upstream_parts(path: str) -> tuple[str, int, str] | None:
    """Host/port/path upstream a partir de UPSTREAM fixo + path validado."""
    if not is_safe_path(path):
        return None
    parsed = urllib.parse.urlsplit(path)
    base = urllib.parse.urlsplit(UPSTREAM)
    if not base.hostname:
        return None
    port = base.port or (443 if base.scheme == "https" else 80)
    target = urllib.parse.urlunsplit(("", "", parsed.path, parsed.query, ""))
    return base.hostname, port, target or "/"


def extract_object(path: str, query: str) -> tuple[str, str] | None:
    parsed_qs = urllib.parse.parse_qs(query)
    # /upload/storage/v1/b/{bucket}/o?uploadType=media&name=...
    if "/upload/storage/v1/b/" in path and path.rstrip("/").endswith("/o"):
        parts = path.split("/")
        try:
            b_idx = parts.index("b")
            bucket = parts[b_idx + 1]
        except (ValueError, IndexError):
            return None
        name = parsed_qs.get("name", [None])[0]
        if bucket and name:
            return bucket, urllib.parse.unquote(name)
        return None

    # /storage/v1/b/{bucket}/o/{object}
    if "/storage/v1/b/" in path and "/o/" in path:
        parts = path.split("/")
        try:
            b_idx = parts.index("b")
            o_idx = parts.index("o")
            bucket = parts[b_idx + 1]
            name = "/".join(parts[o_idx + 1 :])
            name = urllib.parse.unquote(name)
            if bucket and name:
                return bucket, name
        except (ValueError, IndexError):
            return None
    return None


class Handler(BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"

    def log_message(self, fmt: str, *args) -> None:
        print(f"gcs-finalize-proxy: {self.address_string()} - {fmt % args}")

    def _cors(self) -> None:
        self.send_header("Access-Control-Allow-Origin", CORS_ORIGIN)
        self.send_header("Access-Control-Allow-Methods", "GET, HEAD, PUT, POST, OPTIONS")
        self.send_header(
            "Access-Control-Allow-Headers",
            "Content-Type, Content-Length, x-goog-content-length-range, Authorization",
        )
        self.send_header("Access-Control-Max-Age", "3600")

    def do_OPTIONS(self) -> None:
        self.send_response(204)
        self._cors()
        self.end_headers()

    def do_GET(self) -> None:
        self._proxy()

    def do_HEAD(self) -> None:
        self._proxy()

    def do_POST(self) -> None:
        self._proxy()

    def do_PUT(self) -> None:
        self._proxy()

    def _drain(self, remaining: int) -> None:
        while remaining > 0:
            chunk = self.rfile.read(min(CHUNK_SIZE, remaining))
            if not chunk:
                break
            remaining -= len(chunk)

    def _reject(self, status: int, message: str, *, close: bool = False) -> None:
        body = message.encode("utf-8")
        self.send_response(status)
        self._cors()
        self.send_header("Content-Type", "text/plain; charset=utf-8")
        self.send_header("Content-Length", str(len(body)))
        if close:
            self.send_header("Connection", "close")
            self.close_connection = True
        self.end_headers()
        if self.command != "HEAD":
            self.wfile.write(body)

    def _proxy(self) -> None:
        length = int(self.headers.get("Content-Length", "0") or "0")
        path = self.path
        upstream = build_upstream_parts(path)
        if upstream is None:
            self._drain(length)
            self._reject(400, "path not allowed", close=True)
            return

        host, port, target = upstream
        parsed = urllib.parse.urlparse(path)
        object_info = extract_object(parsed.path, parsed.query)

        method = self.command
        # fake-gcs espera POST em uploadType=media; o browser envia PUT (paridade GCS V4).
        if method == "PUT" and "uploadType=media" in (parsed.query or ""):
            method = "POST"

        headers = {
            k: v
            for k, v in self.headers.items()
            if k.lower()
            not in {
                "host",
                "transfer-encoding",
                "connection",
                "x-goog-content-length-range",
            }
        }

        unread = length
        try:
            conn = http.client.HTTPConnection(host, port, timeout=300)
            conn.putrequest(method, target, skip_host=False, skip_accept_encoding=True)
            for key, value in headers.items():
                if key.lower() == "content-length":
                    continue
                conn.putheader(key, value)
            if length > 0:
                conn.putheader("Content-Length", str(length))
            conn.endheaders()

            while unread > 0:
                chunk = self.rfile.read(min(CHUNK_SIZE, unread))
                if not chunk:
                    break
                conn.send(chunk)
                unread -= len(chunk)

            resp = conn.getresponse()
            resp_body = resp.read()
            status = resp.status
            resp_headers = {k: v for k, v in resp.getheaders()}
            conn.close()
        except (TimeoutError, OSError, http.client.HTTPException) as err:
            print(f"gcs-finalize-proxy: upstream error: {err}")
            self._drain(unread)
            self._reject(502, "storage upstream unreachable", close=True)
            return

        self.send_response(status)
        # CORS só do proxy: fake-gcs manda Allow-Credentials + Origin * (inválido no browser).
        self._cors()
        hop_by_hop = {
            "transfer-encoding",
            "connection",
            "content-length",
            "access-control-allow-origin",
            "access-control-allow-methods",
            "access-control-allow-headers",
            "access-control-allow-credentials",
            "access-control-expose-headers",
            "access-control-max-age",
        }
        for k, v in resp_headers.items():
            if k.lower() in hop_by_hop:
                continue
            self.send_header(k, v)
        self.send_header("Content-Length", str(len(resp_body)))
        self.end_headers()
        if self.command != "HEAD":
            self.wfile.write(resp_body)

        if (
            200 <= status < 300
            and method in {"PUT", "POST"}
            and object_info is not None
            and object_info[0] == ORIGINAIS_BUCKET
        ):
            bucket, name = object_info
            try:
                publish_finalize(
                    bucket,
                    name,
                    length,
                    self.headers.get("Content-Type", "application/octet-stream"),
                )
                print(f"gcs-finalize-proxy: published finalize for {bucket}/{name}")
            except Exception as exc:  # noqa: BLE001 — log and keep response
                print(f"gcs-finalize-proxy: failed to publish finalize: {exc}")


def main() -> None:
    # Compose local: fake-gcs e o browser falam HTTP nesta porta.
    server = ThreadingHTTPServer(("0.0.0.0", LISTEN_PORT), Handler)  # NOSONAR python:S5332
    print(
        f"gcs-finalize-proxy listening on :{LISTEN_PORT} → {UPSTREAM}; "
        f"finalize topic={TOPIC_ID}"
    )
    server.serve_forever()  # NOSONAR python:S5332 — HTTP só no compose local


if __name__ == "__main__":
    main()
