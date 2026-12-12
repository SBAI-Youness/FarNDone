# FarNDone Setup Guide

This guide takes you from a fresh clone to controlling your PC from your phone.
It takes about 15 minutes the first time. After that, you only need to start the desktop app.

FarNDone has two parts:

- **The desktop app** runs on your PC. It shows a QR code and turns the phone's messages into real mouse and keyboard input.
- **The Android app** runs on your phone. It's the remote control.

Both must be on the **same Wi-Fi network**.

---

## Requirements

| What | Version |
|---|---|
| .NET SDK | 10 |
| Android Studio | Any recent version (it installs the Android SDK and `adb`) |
| Android phone | Android 8.0 or newer, or the Android emulator |

You can check .NET with `dotnet --version`.

`adb` (the tool that talks to your phone) is installed in `~/Android/Sdk/platform-tools/`.
To use it from any terminal, add it to your PATH once:

```bash
echo 'export PATH="$PATH:$HOME/Android/Sdk/platform-tools"' >> ~/.bashrc   # or ~/.zshrc
```

---

## Desktop on Linux

Tested on Fedora and Omarchy. It should also work on other distributions.

### 1. Allow the app to control the mouse and keyboard

FarNDone creates a virtual mouse and keyboard through `/dev/uinput`. By default only `root`
can use it. Without this step the phone connects, but nothing moves on screen.

Run these once, then **log out and log back in**:

```bash
echo 'KERNEL=="uinput", GROUP="input", MODE="0660", OPTIONS+="static_node=uinput"' | sudo tee /etc/udev/rules.d/99-farndone-uinput.rules
sudo usermod -aG input $USER
sudo udevadm control --reload-rules && sudo udevadm trigger
```

> Just want to try it quickly? `sudo setfacl -m u:$USER:rw /dev/uinput` works right away (if it didn't work, try to set your username manually), but only until the next reboot.

### 2. Open the port in the firewall

The phone connects to the PC on port **8765**. If a firewall is on, it blocks this port by default,
and the phone shows "No route to host" or keeps saying "Connecting". The command depends on the firewall your distribution uses.

**firewalld** (Fedora, RHEL, CentOS, openSUSE):

```bash
sudo firewall-cmd --add-port=8765/tcp --permanent
sudo firewall-cmd --reload
```

**ufw** (Ubuntu, Debian, Linux Mint, Omarchy and other Arch-based distributions):

```bash
sudo ufw allow 8765/tcp
sudo ufw status            # "8765/tcp  ALLOW" should be in the list
```

> Not sure which one you have? Run `systemctl is-active firewalld ufw`. The one that says `active` is your firewall.
> If neither is active, there is nothing to open.

### 3. Run the app

```bash
cd desktop
dotnet test                            # optional: runs all tests
dotnet run --project FarNDone.Desktop
```

The window shows a QR code, the PC's address, the port and a 6-digit code.
The code changes every 2 minutes and after each use.

---

## Desktop on Windows

**Not available yet.**

<!-- 
The Windows code is written (mouse and keyboard with `SendInput`, volume with Core Audio),
but it hasn't been tested on a real Windows PC. This section will be completed once it has been.
 -->

---

## Android phone

### 1. Turn on USB debugging

1. Open **Settings → About phone** and tap **Build number** 7 times.
   On Xiaomi, Redmi or POCO phones, tap **OS version** (or **MIUI version**) instead.
2. Go back and open **Developer options**. It's under **Settings → System**,
   or **Settings → Additional settings** on Xiaomi.
3. Turn on **USB debugging**.
4. Plug the phone into the PC. Use a data cable: some cables only charge.
5. Accept the **Allow USB debugging?** popup on the phone.

Check that the PC sees the phone:

```bash
adb devices
```

You should see your phone followed by `device`. If you see `unauthorized`, accept the popup on the phone.

### 2. Extra steps for Xiaomi, Redmi and POCO

These phones block USB installs by default. In **Developer options**:

- Turn on **Install via USB**. It may ask you to sign in to a Mi account.
- Turn on **USB debugging (Security settings)**.

During each install, the phone shows an **Install** popup for about 10 seconds.
Tap it in time, or the install is cancelled.

### 3. Install the app

```bash
cd android
./gradlew installDebug
```

If the USB install still refuses, copy the APK to the phone and open it from the file manager:

```bash
adb push app/build/outputs/apk/debug/app-debug.apk /sdcard/Download/
```

### 4. Permissions

At first launch the app asks for:

- **Camera**, to scan the QR code. You can refuse and type the code instead.
- **Notifications**, to keep the connection alive while the screen is off.
- **Nearby devices**, only if you use Bluetooth.

---

## Using the emulator instead of a phone

Handy for quick checks while coding.

```bash
~/Android/Sdk/emulator/emulator -list-avds     # list your virtual phones
~/Android/Sdk/emulator/emulator -avd <name>    # start one
cd android && ./gradlew installDebug
```

The emulator can't scan the QR code, so tap **Enter code manually** and use:

- Address: **`10.0.2.2`** (the emulator's name for the PC it runs on)
- Port: `8765`
- Code: the one shown in the desktop window

QR scanning, two-finger gestures and the gyroscope pointer only work properly on a real phone.

---

## First connection

1. Start the desktop app.
2. On the phone, tap **Scan QR code** and point it at the desktop window.
3. Click **Allow** on the PC.
4. The phone opens the trackpad and shows the PC's name with the delay in milliseconds.

Next time, just tap the PC in the **Saved PCs** list. No code is needed.

---

## Troubleshooting

| Problem | Solution |
|---|---|
| The phone can't reach the PC | Check both are on the same Wi-Fi and that port 8765 is open. Guest and university networks often block devices from seeing each other. |
| Connected, but the cursor doesn't move | `/dev/uinput` permission: the PC window shows a yellow bar saying so. Redo Linux step 1 and log out and back in. |
| Text typed from the phone comes out wrong (`a` becomes `q`) | Text typing assumes a US QWERTY keyboard layout for now. Slides, arrows and media keys work on every layout. |
| "Wrong code" or "Code expired" | Use the code currently shown on the PC. It changes every 2 minutes. |
| "Too many attempts" | Wait 1 minute after 5 wrong codes. |
| `INSTALL_FAILED_USER_RESTRICTED` | Xiaomi phone: turn on **Install via USB** and tap **Install** on the popup. |
| `adb devices` shows nothing | Try another cable and check that USB debugging is on. |
| `adb devices` shows `unauthorized` | Accept the popup on the phone. |