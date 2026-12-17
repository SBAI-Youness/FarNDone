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

### Build a version that runs without installing .NET

```bash
cd desktop
dotnet publish FarNDone.Desktop -c Release -r linux-x64 --self-contained -o publish/linux
```

Copy the whole `publish/linux` folder to the other PC and start it there:

```bash
./FarNDone.Desktop        # "Permission denied"? Run: chmod +x FarNDone.Desktop
```

That PC still needs steps 1 and 2 (`/dev/uinput` and the firewall).
For a PC with an ARM processor, replace `linux-x64` with `linux-arm64`.

---

## Desktop on Windows

Tested on Windows 10 (64-bit). No special permission is needed for the mouse and keyboard.

### 1. Run the app

```powershell
cd desktop
dotnet run --project FarNDone.Desktop
```

### 2. Allow it in the firewall

The first time, Windows asks whether FarNDone can use the network. Tick your type of network (usually **Private**) and click **Allow access**. Without this, the phone can't reach the PC.

### Build a version that runs without installing .NET

This also works from Linux:

```bash
cd desktop
dotnet publish FarNDone.Desktop -c Release -r win-x64 --self-contained -o publish/windows
```

Copy the whole `publish/windows` folder to the Windows PC and open `FarNDone.Desktop.exe`.

> Windows doesn't let a normal app control programs running as administrator,
> the "Do you want to allow this app…" screen or the lock screen. The cursor may stop responding there.

---

## Desktop in a virtual machine

FarNDone can run inside a Windows or Linux VM. The phone then controls **the VM**, not the PC it runs on.

First set up the app **inside the VM**, following [Desktop on Windows](#desktop-on-windows) or
[Desktop on Linux](#desktop-on-linux), including the firewall step.
The standalone version is handy here: copy the folder into the VM, with no .NET to install.

Then the phone has to reach the VM. By default a VM uses **NAT**: its address (like `192.168.232.138`
or `10.0.2.15`) only exists inside your PC, so the phone says "Cannot reach your PC". Choose one solution:

| Solution | Needs | Good for |
|---|---|---|
| **A. Bridged network** | A normal Wi-Fi or a network cable | Using the QR code, like on a real PC |
| **B. USB cable** | The phone plugged in, with USB debugging on | Hotspots and school networks, where bridged mode often fails |

### A. Bridged network

The VM gets its own address on your network, like a separate PC.

1. Change the network mode:
   - **VMware:** **VM → Settings → Network Adapter → Bridged**. Also tick **Replicate physical network connection state**.
   - **VirtualBox:** **Settings → Network → Attached to: Bridged Adapter**, then choose your Wi-Fi or Ethernet card.
2. Restart FarNDone in the VM, so it shows its new address. It should look like the phone's address, for example both start with `192.168.1.`.
3. Put the phone on the same network and scan the QR code.

> **Windows VM:** Windows sees a new network, often as **Public**, so the firewall may block the phone again.
> Open **Settings → Network & Internet → Ethernet**, click the network and choose **Private**. Then check that
> FarNDone is ticked for **Private** in **Allow an app through Windows Firewall**.

If the address doesn't change or the phone still can't connect, the network probably blocks bridged mode. Use the USB cable.

### B. USB cable

The phone sends its messages through the cable to your PC, and your PC passes them on to the VM:

```
phone (127.0.0.1:8765) ── USB ──► your PC (127.0.0.1:18765) ──► VM (port 8765)
```

Run these commands on **your PC, not in the VM**. The phone must be listed by `adb devices`
(see [Turn on USB debugging](#1-turn-on-usb-debugging)).

**1. Your PC → the VM**

- **VMware**, on a Linux PC: install `socat`, then run this with the address shown in the VM's FarNDone window. Leave it open.

  ```bash
  socat TCP-LISTEN:18765,bind=127.0.0.1,fork,reuseaddr TCP:<vm-address>:8765
  ```

- **VirtualBox** with NAT: `socat` isn't needed. Open **Settings → Network → Port Forwarding** and add a rule:
  protocol `TCP`, host IP `127.0.0.1`, host port `18765`, guest port `8765`. Leave the guest IP empty.

**2. The phone → your PC**

```bash
adb reverse tcp:8765 tcp:18765
```

Run it again each time you unplug the phone.

**3. Connect.** On the phone, tap **Scan QR code**, then **Enter code manually**. The QR code doesn't work here,
because it contains the VM's own address. Type:

- Address: **`127.0.0.1`**
- Port: `8765`
- Code: the one shown in the VM's FarNDone window

When you're done, remove the tunnel with `adb reverse --remove tcp:8765` and stop `socat` with `Ctrl+C`.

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

The app asks for each permission when it needs it:

- **Camera**, to scan the QR code. You can refuse and type the code instead.
- **Notifications**, on Android 13 and newer, to show that the phone is connected. You can refuse: the remote still works.
- **Local network**, on Android 17 and newer, to reach the PC over Wi-Fi. The phone can't connect without it.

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
| The phone can't reach FarNDone in a virtual machine | The VM uses NAT. See [Desktop in a virtual machine](#desktop-in-a-virtual-machine). |
| Linux: connected, but the cursor doesn't move | `/dev/uinput` permission: the PC window shows a yellow bar saying so. Redo Linux step 1 and log out and back in. |
| Linux: text typed from the phone comes out wrong (`a` becomes `q`) | Text typing assumes a US QWERTY keyboard layout for now. Slides, arrows and media keys work on every layout. |
| Windows: the cursor doesn't move over one program | That program is running as administrator. Restart it normally. |
| "Wrong code" or "Code expired" | Use the code currently shown on the PC. It changes every 2 minutes. |
| "Too many attempts" | Wait 1 minute after 5 wrong codes. |
| `INSTALL_FAILED_USER_RESTRICTED` | Xiaomi phone: turn on **Install via USB** and tap **Install** on the popup. |
| `adb devices` shows nothing | Try another cable and check that USB debugging is on. |
| `adb devices` shows `unauthorized` | Accept the popup on the phone. |