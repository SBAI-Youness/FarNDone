"""
A remote control in the terminal: type commands, the PC does them (run pair.py first).

    python3 remote.py

Examples once connected:
    move 100 0          slide next          media volUp         key Escape
    click left          click left 2        scroll -3           text hello
    down left / up left (hold and release a button, for drag and drop)
    ping                raw {"v":1,"t":"ping","id":5}           help   quit
"""

import asyncio
import json
import time

import websockets

from common import arguments, connect, load_token, message, receive, send, server_url

HELP = """Commands:
  move DX DY                     move the mouse (-1000..1000)
  click [left|right|middle] [N]  click (N = 1 or 2)
  down BUTTON / up BUTTON        hold / release a mouse button
  scroll N                       scroll (positive = up, -100..100)
  key NAME [down|up]             ArrowRight ArrowLeft ArrowUp ArrowDown Escape F5 Space Enter Backspace Tab b
  slide next|prev|start|end|black
  media volUp|volDown|mute|playPause|next|prev
  text SOME TEXT                 type text (US keyboard layout)
  ping                           measure the delay
  raw JSON                       send any JSON as it is (to test the PC's checks)
  help, quit"""


def number(text: str) -> int:
    try:
        return int(text)
    except ValueError:
        raise ValueError(f"'{text}' is not a whole number") from None


def to_messages(line: str) -> list[dict | str]:
    """Turns a typed command into protocol messages. Raises ValueError if the command is wrong."""
    word, _, rest = line.strip().partition(" ")
    parts = rest.split()
    match word:
        case "move":
            return [message("move", dx=number(parts[0]), dy=number(parts[1]))]
        case "click":
            button = parts[0] if parts else "left"
            count = number(parts[1]) if len(parts) > 1 else 1
            return [message("click", btn=button, n=count)]
        case "down" | "up":
            return [message("btn", btn=parts[0], down=word == "down")]
        case "scroll":
            return [message("scroll", dy=number(parts[0]))]
        case "key":
            if len(parts) > 1:
                return [message("key", code=parts[0], down=parts[1] == "down")]
            return [message("key", code=parts[0], down=True), message("key", code=parts[0], down=False)]
        case "slide":
            return [message("slide", cmd=parts[0])]
        case "media":
            return [message("media", cmd=parts[0])]
        case "text":
            return [message("text", s=rest)]
        case "ping":
            return [message("ping", id=int(time.time() * 1000) % 2_000_000_000)]
        case "raw":
            return [rest]  # sent exactly as typed
    raise ValueError("unknown command, type 'help'")


async def main() -> None:
    args = arguments("Control the PC from the terminal, like the phone would.").parse_args()
    saved = load_token(args.token_file)
    url = server_url(args, saved)

    async with await connect(url) as ws:
        await send(ws, message("auth", token=saved["token"], device="Python remote"))
        answer = await receive(ws)
        if answer.get("t") != "authOk":
            print(f"Refused: {answer}  (removed from the PC? run pair.py again)")
            return
        print(f'Connected to "{answer["pc"]}". Type "help" for the commands.')

        async def print_incoming():
            """Shows what the PC sends, while you type."""
            try:
                async for raw in ws:
                    msg = json.loads(raw)
                    if msg.get("t") == "pong":
                        delay = (time.time() * 1000) % 2_000_000_000 - msg["id"]
                        print(f"\n  <- pong ({delay:.0f} ms)")
                    else:
                        print(f"\n  <- {raw}")
            except websockets.ConnectionClosed:
                print("\n  The PC closed the connection (Remove clicked, or the app was closed).")

        listener = asyncio.create_task(print_incoming())
        while not listener.done():
            # input() blocks: it runs in a thread so incoming messages can still be printed
            line = await asyncio.to_thread(input, "> ")
            if line.strip() in ("quit", "exit"):
                break
            if line.strip() in ("help", ""):
                print(HELP)
                continue
            try:
                for msg in to_messages(line):
                    await ws.send(msg if isinstance(msg, str) else json.dumps(msg))
            except ValueError as error:
                print(f"  ? {error}")
            except IndexError:
                print("  ? a value is missing, type 'help'")
            except websockets.ConnectionClosed:
                break
        listener.cancel()


if __name__ == "__main__":
    asyncio.run(main())
