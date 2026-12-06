"""
Shared helpers for the FarNDone test scripts.

Every script plays the role of the Android phone: it connects to the PC with a WebSocket
and sends the same JSON messages the app will send (docs/PROTOCOL.md).
"""

import argparse
import asyncio
import json
import os
import pathlib
import sys

try:
    import websockets
except ImportError:
    sys.exit("The 'websockets' library is missing. Install it with:  pip install websockets")

DEFAULT_PORT = 8765
TIMEOUT = 5  # seconds to wait for an answer from the PC

# The token is a password for your PC: kept outside the repo, readable only by you
TOKEN_FILE = pathlib.Path.home() / ".config" / "farndone-test-phone" / "token.json"


def arguments(description: str) -> argparse.ArgumentParser:
    """The options every script has: where the PC is, and where the token is saved."""
    parser = argparse.ArgumentParser(description=description)
    parser.add_argument("--host", help="PC address, like 192.168.1.20 (default: this PC, or the one you paired with)")
    parser.add_argument("--port", type=int, help=f"default: {DEFAULT_PORT}")
    parser.add_argument("--token-file", type=pathlib.Path, default=TOKEN_FILE, help=f"default: {TOKEN_FILE}")
    return parser


def server_url(args, saved: dict | None = None) -> str:
    saved = saved or {}
    host = args.host or saved.get("host") or "127.0.0.1"
    port = args.port or saved.get("port") or DEFAULT_PORT
    return f"ws://{host}:{port}/ws"


def message(type_: str, **fields) -> dict:
    """Builds a protocol message: always "v": 1 and "t"."""
    return {"v": 1, "t": type_, **fields}


async def connect(url: str, **options):
    return await websockets.connect(url, open_timeout=TIMEOUT, **options)


async def send(ws, msg: dict) -> None:
    await ws.send(json.dumps(msg))


async def receive(ws, timeout: float = TIMEOUT) -> dict:
    """Waits for the next message from the PC and returns it as a dict."""
    return json.loads(await asyncio.wait_for(ws.recv(), timeout))


async def closed_by_server(ws, timeout: float = TIMEOUT) -> bool:
    """True if the PC closes the connection within `timeout` seconds (messages before are skipped)."""
    try:
        while True:
            await asyncio.wait_for(ws.recv(), timeout)
    except websockets.ConnectionClosed:
        return True
    except asyncio.TimeoutError:
        return False


def save_token(path: pathlib.Path, url: str, token: str, pc: str) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    host, port = url.removeprefix("ws://").removesuffix("/ws").rsplit(":", 1)
    # 0o600 = only your user can read or write this file
    fd = os.open(path, os.O_WRONLY | os.O_CREAT | os.O_TRUNC, 0o600)
    with os.fdopen(fd, "w") as file:
        json.dump({"host": host, "port": int(port), "token": token, "pc": pc}, file)


def load_token(path: pathlib.Path) -> dict:
    if not path.exists():
        sys.exit(f"No saved token ({path}). Pair first:  python3 pair.py --code <code shown on the PC>")
    return json.loads(path.read_text())


class Report:
    """Prints PASS / FAIL lines and a summary. The script exits with 1 if something failed."""

    def __init__(self) -> None:
        self.passed = 0
        self.failed = 0

    async def run(self, name: str, check) -> None:
        """Runs one check. A check returns (ok, detail); an unexpected error counts as FAIL."""
        try:
            ok, detail = await check()
        except Exception as error:  # noqa: BLE001 - any error is a failed check, with its reason
            ok, detail = False, f"{type(error).__name__}: {error}"
        print(f"  {'PASS' if ok else 'FAIL'}  {name}" + (f"  ({detail})" if detail else ""))
        if ok:
            self.passed += 1
        else:
            self.failed += 1

    def finish(self) -> None:
        print(f"\n{self.passed} passed, {self.failed} failed")
        sys.exit(1 if self.failed else 0)
