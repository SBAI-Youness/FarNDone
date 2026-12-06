"""
Pairs this script with the PC, like the phone does the first time.

    python3 pair.py --code 482913
    python3 pair.py --code 482913 --host 192.168.1.20 --device "My laptop"

1. Sends the 6-digit code shown on the PC window
2. The PC shows "Allow ...?": click Allow
3. The token the PC sends is saved (outside the repo) for control_check.py and remote.py
"""

import asyncio
import sys

from common import arguments, connect, message, receive, save_token, send, server_url


async def main() -> None:
    parser = arguments("Pair with the PC using the 6-digit code shown in its window.")
    parser.add_argument("--code", help="the 6-digit code shown on the PC (asked if missing)")
    parser.add_argument("--device", default="Python test phone", help="the name shown on the PC")
    parser.add_argument("--wait", type=int, default=60, help="seconds to wait for Allow (default 60)")
    args = parser.parse_args()

    code = args.code or input("Code shown on the PC: ").strip()
    url = server_url(args)
    print(f"Connecting to {url} ...")

    async with await connect(url) as ws:
        await send(ws, message("auth", code=code, device=args.device))
        answer = await receive(ws)
        if answer.get("t") == "authFail":
            sys.exit(f"Refused: {answer.get('reason')}  (badCode = wrong code, expired = take the new code, "
                     "tooManyAttempts = wait 1 minute)")
        if answer.get("t") != "pairRequest":
            sys.exit(f"Unexpected answer: {answer}")

        print(f'The PC asks: Allow "{args.device}"?  -> click Allow in the window (waiting {args.wait} s)')
        try:
            answer = await receive(ws, timeout=args.wait)
        except asyncio.TimeoutError:
            sys.exit("Nobody clicked Allow or Deny in time.")

        if answer.get("t") == "authFail":
            sys.exit(f"Refused: {answer.get('reason')}")
        if answer.get("t") != "paired":
            sys.exit(f"Unexpected answer: {answer}")

        save_token(args.token_file, url, answer["token"], answer["pc"])
        state = await receive(ws)
        print(f'Paired with "{answer["pc"]}". Volume {state.get("volume")} %, muted: {state.get("muted")}')
        print(f"Token saved in {args.token_file} (only your user can read it).")
        print("Next:  python3 control_check.py   or   python3 remote.py")


if __name__ == "__main__":
    asyncio.run(main())
