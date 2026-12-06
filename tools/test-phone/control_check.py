"""
Checks that a PAIRED phone really controls the PC (run pair.py first).

    python3 control_check.py              # connection, latency, volume, mouse
    python3 control_check.py --keys       # also slides (Right then Left arrow) and scroll
    python3 control_check.py --text hi    # also types "hi" (put the cursor in a text editor first!)

Everything is undone at the end: the volume and mute come back to where they were,
the mouse draws a small square and comes back, Right arrow is followed by Left arrow.
"""

import asyncio
import time

from common import Report, arguments, connect, load_token, message, receive, send, server_url


async def main() -> None:
    parser = arguments("Check that a paired phone controls the mouse, keys and volume.")
    parser.add_argument("--keys", action="store_true",
                        help="also press Right/Left arrows and scroll (focus a presentation or a safe window)")
    parser.add_argument("--text", help="also type this text (focus a text editor first)")
    args = parser.parse_args()
    saved = load_token(args.token_file)
    url = server_url(args, saved)
    print(f"Control checks against {url} (paired with \"{saved.get('pc')}\")\n")
    report = Report()

    ws = await connect(url)
    state = {}

    async def ping():
        """Sends a ping and waits for its pong. Messages are handled in order, so when the pong
        arrives, everything sent before it has been done on the PC."""
        await send(ws, message("ping", id=1))
        return await receive(ws) == message("pong", id=1)

    # ----- Connection -----

    async def authenticate():
        await send(ws, message("auth", token=saved["token"], device="Python test phone"))
        answer = await receive(ws)
        if answer.get("t") != "authOk":
            return False, f"{answer}  (removed from the PC? run pair.py again)"
        state.update(await receive(ws))
        return state.get("t") == "state", f'PC "{answer.get("pc")}", volume {state.get("volume")} %'

    async def latency():
        times = []
        for i in range(10):
            start = time.perf_counter()
            await send(ws, message("ping", id=i))
            answer = await receive(ws)
            if answer != message("pong", id=i):
                return False, str(answer)
            times.append((time.perf_counter() - start) * 1000)
        return True, f"average {sum(times) / len(times):.1f} ms, worst {max(times):.1f} ms"

    # ----- Volume (always put back) -----

    async def volume():
        before = state["volume"]
        # Near 100 % we go down first, so "up" is not stuck at the maximum
        first, second = ("volDown", "volUp") if before >= 95 else ("volUp", "volDown")
        await send(ws, message("media", cmd=first))
        changed = (await receive(ws))["volume"]
        await send(ws, message("media", cmd=second))
        after = (await receive(ws))["volume"]
        return changed != before and after == before, f"{before} -> {changed} -> {after}"

    async def mute():
        before = state["muted"]
        await send(ws, message("media", cmd="mute"))
        changed = (await receive(ws))["muted"]
        await send(ws, message("media", cmd="mute"))
        after = (await receive(ws))["muted"]
        return changed != before and after == before, f"muted {before} -> {changed} -> {after}"

    # ----- Mouse -----

    async def mouse_square():
        for dx, dy in [(80, 0), (0, 80), (-80, 0), (0, -80)]:
            await send(ws, message("move", dx=dx, dy=dy))
            await asyncio.sleep(0.25)  # slow enough to see it
        return await ping(), "watch the cursor: it drew a small square"

    async def many_moves_in_order():
        for i in range(200):
            await send(ws, message("move", dx=1 if i % 2 == 0 else -1, dy=0))
        return await ping(), "200 moves, then the ping came back"

    async def bad_message_ignored():
        # A paired phone with a bug must not be disconnected: the message is ignored
        await send(ws, message("move", dx=99999, dy=0))
        return await ping(), "still connected"

    # ----- Optional: keys and text -----

    async def slides_and_scroll():
        for msg in [message("slide", cmd="next"), message("slide", cmd="prev"),
                    message("scroll", dy=-3), message("scroll", dy=3)]:
            await send(ws, msg)
            await asyncio.sleep(0.4)
        return await ping(), "Right arrow, Left arrow, scroll down, scroll up"

    async def type_text():
        await send(ws, message("text", s=args.text))
        return await ping(), f'typed "{args.text}" (US keyboard layout)'

    await report.run("connects with the saved token", authenticate)
    if state:
        await report.run("ping / latency", latency)
        await report.run("volume up and down (put back)", volume)
        await report.run("mute on and off (put back)", mute)
        await report.run("mouse moves", mouse_square)
        await report.run("many messages, handled in order", many_moves_in_order)
        await report.run("a bad message does not disconnect a paired phone", bad_message_ignored)
        if args.keys:
            await report.run("slides and scroll", slides_and_scroll)
        if args.text:
            await report.run("text typing", type_text)

    await ws.close()
    report.finish()


if __name__ == "__main__":
    asyncio.run(main())
