#!/usr/bin/env python3
"""Serve the Gothic 3 environment catalog locally (needed for the 3D viewer)."""
from __future__ import annotations

import http.server
import os
import socket
import socketserver
import threading
import webbrowser
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
os.chdir(ROOT)
PORT = 8765
URL = f"http://127.0.0.1:{PORT}/Catalog/index.html"


class Handler(http.server.SimpleHTTPRequestHandler):
    def log_message(self, fmt, *args):
        pass


def open_browser() -> None:
    try:
        webbrowser.open(URL)
    except Exception:
        pass


if __name__ == "__main__":
    socketserver.TCPServer.allow_reuse_address = True
    try:
        server = socketserver.TCPServer(("127.0.0.1", PORT), Handler)
    except OSError:
        print(f"Port {PORT} is busy; opening existing catalog at {URL}")
        open_browser()
        raise SystemExit(0)

    print(f"Gothic 3 environment catalog: {URL}")
    print("Keep this window open while viewing the catalog. Ctrl+C to stop.")
    threading.Timer(0.8, open_browser).start()
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        print("\nStopped.")
    finally:
        server.server_close()
