# Test phone

Python scripts that act like the Android app, so you can test the PC side without a phone.
They send the same JSON messages as the app (see [docs/PROTOCOL.md](../../docs/PROTOCOL.md)).

## Requirements

- Python 3.10 or newer
- The `websockets` library: `pip install websockets`
- The FarNDone desktop app running: `cd desktop && dotnet run --project FarNDone.Desktop`

## The scripts, in order

| Script | What it checks | Needs pairing |
|---|---|---|
| `security_check.py` | A stranger is refused: commands before pairing, bad JSON, wrong code, unknown token, messages over 4 KB, binary messages, web browsers, other addresses | No |
| `pair.py --code 123456` | First pairing: sends the code, waits for you to click **Allow**, saves the token | — |
| `control_check.py` | Latency, volume, mute, mouse, message order. Everything is put back at the end | Yes |
| `remote.py` | A remote control in the terminal: `move 100 0`, `slide next`, `media volUp`... | Yes |

```bash
cd tools/test-phone
python3 security_check.py
python3 pair.py --code 482913        # the code shown in the PC window, then click Allow
python3 control_check.py
python3 remote.py
```

From another computer on the same Wi-Fi, add `--host 192.168.1.20` (the address shown in the PC window).

## Options

- `security_check.py --lockout` also sends 5 wrong codes to check the lock. Pairing is then blocked for 1 minute.
- `control_check.py --keys` also presses Right then Left arrow and scrolls. Focus a presentation or a safe window first.
- `control_check.py --text hello` also types text. Focus a text editor first. It assumes a US QWERTY layout.

## Good to know

- The token is a password for your PC. It is saved in `~/.config/farndone-test-phone/token.json`,
  outside the repository, and only your user can read it.
- Each run of `security_check.py` uses 1 of the 5 allowed wrong codes. After a successful pairing the count starts again.
- Clicking **Remove** in the PC window disconnects the script and its token stops working: run `pair.py` again.
- Every script ends with `N passed, N failed` and exits with code 1 if something failed.