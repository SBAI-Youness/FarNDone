"""
Checks the PC's protections WITHOUT pairing: a stranger on the network must not get in.

    python3 security_check.py                    # PC = this computer
    python3 security_check.py --host 192.168.1.20
    python3 security_check.py --lockout          # also test the 5-wrong-codes lock (then wait 1 minute)

Nothing moves on the PC: every check expects to be refused.
Note: the "wrong code" check uses 1 of the 5 allowed wrong attempts.
"""

import asyncio
import urllib.error
import urllib.request

from websockets.exceptions import InvalidStatus

from common import Report, arguments, closed_by_server, connect, message, receive, send, server_url

MAX_MESSAGE_BYTES = 4096
WRONG_CODE = "000000"  # (1 chance in a million to be the real code)


async def main() -> None:
    parser = arguments("Check that the PC refuses everything from an unpaired phone.")
    parser.add_argument("--lockout", action="store_true",
                        help="also send 5 wrong codes and check the lock (pairing is then blocked for 1 minute)")
    args = parser.parse_args()
    url = server_url(args)
    print(f"Security checks against {url}\n")
    report = Report()

    # ----- The door is there -----

    async def server_reachable():
        ws = await connect(url)
        await ws.close()
        return True, ""

    async def ping_before_auth():
        async with await connect(url) as ws:
            await send(ws, message("ping", id=7))
            answer = await receive(ws)
            return answer == message("pong", id=7), str(answer)

    # ----- Before pairing, anything else closes the connection -----

    def closes_after(raw_text: str):
        async def check():
            async with await connect(url) as ws:
                await ws.send(raw_text)
                return await closed_by_server(ws), ""
        return check

    async def bad_token():
        async with await connect(url) as ws:
            await send(ws, message("auth", token="a" * 64, device="Security check"))
            answer = await receive(ws)
            closed = await closed_by_server(ws)
            return answer == message("authFail", reason="badToken") and closed, str(answer)

    async def wrong_code():
        async with await connect(url) as ws:
            await send(ws, message("auth", code=WRONG_CODE, device="Security check"))
            answer = await receive(ws)
            closed = await closed_by_server(ws)
            return answer.get("t") == "authFail" and closed, str(answer)

    # ----- Size and format limits -----

    async def too_big():
        async with await connect(url) as ws:
            await ws.send("x" * (MAX_MESSAGE_BYTES + 1))
            return await closed_by_server(ws), f"{MAX_MESSAGE_BYTES + 1} bytes"

    async def exactly_4kb():
        async with await connect(url) as ws:
            ping = '{"v":1,"t":"ping","id":9}'
            await ws.send(ping + " " * (MAX_MESSAGE_BYTES - len(ping)))
            answer = await receive(ws)
            return answer == message("pong", id=9), f"{MAX_MESSAGE_BYTES} bytes"

    async def binary_message():
        async with await connect(url) as ws:
            await ws.send(b"\x01\x02\x03")
            return await closed_by_server(ws), ""

    # ----- Who may even connect -----

    async def browser_refused():
        try:
            ws = await connect(url, additional_headers={"Origin": "http://some-website.example"})
            await ws.close()
            return False, "a web page was able to connect"
        except InvalidStatus as error:
            return error.response.status_code == 403, f"HTTP {error.response.status_code}"

    async def wrong_path_refused():
        try:
            ws = await connect(url.removesuffix("/ws") + "/admin")
            await ws.close()
            return False, "/admin accepted a connection"
        except InvalidStatus as error:
            return error.response.status_code == 404, f"HTTP {error.response.status_code}"

    async def plain_http_refused():
        http_url = url.replace("ws://", "http://")
        try:
            await asyncio.to_thread(urllib.request.urlopen, http_url, timeout=5)
            return False, "a normal web request was accepted"
        except urllib.error.HTTPError as error:
            return error.code == 400, f"HTTP {error.code}"

    await report.run("PC answers on " + url, server_reachable)
    await report.run("ping is answered before pairing", ping_before_auth)
    await report.run("a command before pairing closes the connection", closes_after('{"v":1,"t":"move","dx":50,"dy":50}'))
    await report.run("a key before pairing closes the connection", closes_after('{"v":1,"t":"key","code":"Enter","down":true}'))
    await report.run("text that is not JSON closes the connection", closes_after("hello"))
    await report.run("an unknown message type closes the connection", closes_after('{"v":1,"t":"shutdown"}'))
    await report.run("protocol version 2 closes the connection", closes_after('{"v":2,"t":"ping","id":1}'))
    await report.run("a token that is too short closes the connection",
                     closes_after('{"v":1,"t":"auth","token":"short","device":"x"}'))
    await report.run("an unknown token gets authFail badToken, then closes", bad_token)
    await report.run("a wrong code gets authFail, then closes", wrong_code)
    await report.run("a message bigger than 4 KB closes the connection", too_big)
    await report.run("a message of exactly 4 KB is accepted", exactly_4kb)
    await report.run("a binary message closes the connection", binary_message)
    await report.run("a web browser (Origin header) is refused", browser_refused)
    await report.run("another address (/admin) is refused", wrong_path_refused)
    await report.run("a normal web request (not WebSocket) is refused", plain_http_refused)

    if args.lockout:
        async def lockout():
            reasons = []
            for _ in range(6):
                async with await connect(url) as ws:
                    await send(ws, message("auth", code=WRONG_CODE, device="Security check"))
                    reasons.append((await receive(ws)).get("reason"))
            # The earlier "wrong code" check already used 1 attempt, so the lock may start earlier:
            # what matters is that the last attempts are refused with tooManyAttempts
            return reasons[-1] == "tooManyAttempts" and reasons[-2] == "tooManyAttempts", ", ".join(reasons)

        await report.run("after 5 wrong codes, pairing is locked", lockout)
        print("\n  Pairing is now locked for 1 minute (that is the protection working).")

    report.finish()


if __name__ == "__main__":
    asyncio.run(main())
