# StoryBox.NET

An RFID-controlled audiobook player for the Raspberry Pi, written entirely in .NET.

Place a card on the box and its audiobook starts playing. Remove the card and playback pauses, the
position is saved. Place it again and the story continues where it stopped. Inspired by the
[Phoniebox](https://phoniebox.de) project, but implemented as a single .NET application.

> **Status:** Tested on a Raspberry Pi 4 (2 GB, Raspberry Pi OS Lite 64-bit / Debian 13) with MFRC522,
> push buttons, rotary encoder and a USB soundbar – see the [hardware test checklist](docs/hardware-test.md).

## Features

- **One card per audiobook** – every RFID card is assigned to an audiobook folder.
- **Resume** – removing the card pauses and saves the position; placing it again resumes with a short
  rewind (configurable). Finished audiobooks start from the beginning.
- **Buttons (optional)** – any number of GPIO buttons, or none at all: a box with only cards and the rotary
  encoder works as well. Each button has a click and a long-press action (e.g. ±30 s, play/pause,
  next/previous track, restart audiobook), debounced in software.
- **Rotary encoder** for the volume, with configurable minimum, maximum and step size.
- **Audio output** – selectable output device (e.g. USB soundbar); the hardware volume of the sound card is
  set to 100 % automatically, so the volume is only controlled by StoryBox.
- **Mobile-friendly web UI** (Blazor Server + MudBlazor, dark mode, installable as PWA),
  available in **English and German** (*Settings* → *Language*, applies to all devices)
  - player with progress, controls and volume
  - assign cards to audiobooks (the last scanned card is shown live)
  - create, rename, reset and delete audiobooks, **upload MP3 files** with progress
  - hardware configuration (pins, button actions, audio output device) with a live input test
  - settings: language, app name (shown in the app bar and on the home screen), volume limits, resume
    rewind; restart StoryBox from the web UI
- **Startup jingle** – a short sound when the box is ready, cards are read only afterwards; choose one of
  nine jingles or switch it off in *Settings* → *Playback*.
- **Status LED (optional)** – lights while StoryBox is running; GPIO selectable on the *Hardware* page.
- **Robust** – commands from all inputs go through one ordered queue; a failing hardware component
  does not stop the others; the position is saved periodically and on shutdown.

## Hardware

| Component | Notes |
|---|---|
| Raspberry Pi 4 | Raspberry Pi OS Lite (64 bit) |
| MFRC522 RFID reader | 13.56 MHz, SPI |
| USB audio adapter / USB speaker | the Pi 4's 3.5 mm jack also works |
| Push buttons (optional) | any number or none; connected to GND, internal pull-ups are used |
| Rotary encoder (e.g. KY-040) | optional push button can be used as an additional button |
| RFID cards / tags | ISO 14443A (MIFARE) |

### Default wiring

All pins can be changed in the web UI (*Hardware*), except the SPI pins of the RFID reader. Buttons can be
added or removed there as well.

| Device | Signal | GPIO (BCM) | Header pin |
|---|---|---|---|
| MFRC522 | SDA (CS) | GPIO8 (CE0) | 24 |
| | SCK | GPIO11 | 23 |
| | MOSI | GPIO10 | 19 |
| | MISO | GPIO9 | 21 |
| | RST | GPIO25 | 22 |
| | 3.3 V / GND | – | 1 / 6 |
| Button "Back" (−30 s) | – | GPIO5 | 29 |
| Button "Forward" (+30 s) | – | GPIO6 | 31 |
| Rotary encoder | CLK (A) | GPIO17 | 11 |
| | DT (B) | GPIO27 | 13 |
| | + / GND | 3.3 V / – | 17 / 9 |
| Status LED (optional) | GPIO → resistor (330 Ω–1 kΩ) → LED → GND | none, select in the web UI | – |

The status LED lights while StoryBox is running (from the start of the startup jingle). For a power LED, connect
an LED with resistor between 3.3 V and GND – it stays on after a shutdown as long as the power supply is
plugged in.

Buttons connect the GPIO to GND. If the encoder turns the wrong way, use *Swap A/B* on the *Hardware* page
and save.

## Deployment on the Raspberry Pi

### 1. Prepare the SD card

Use the [Raspberry Pi Imager](https://www.raspberrypi.com/software/) to write
**Raspberry Pi OS Lite (64-bit)**. In the Imager settings set a hostname (e.g. `storybox` – any name
works, the web UI is then available at `http://<hostname>.local`), a user, your WLAN and enable SSH.

Then bring the system up to date:

```bash
sudo apt update && sudo apt full-upgrade -y && sudo reboot
```

### 2. Install

Log in via SSH and run:

```bash
curl -fsSL https://raw.githubusercontent.com/claasd/StoryBox.NET/main/deploy/install.sh | sudo bash
```

Prefer to look at the script first? Download it, read it, then run it:

```bash
curl -fsSLO https://raw.githubusercontent.com/claasd/StoryBox.NET/main/deploy/install.sh
less install.sh
sudo bash install.sh
```

The script

- installs libvlc (`libvlc-dev`, `vlc-plugin-base`) and the ALSA tools,
- enables SPI (a reboot may be required for the RFID reader – the script tells you),
- creates the system user `storybox` (groups `gpio`, `spi`, `audio`),
- downloads the latest release, verifies its checksum and installs it to `/opt/storybox`,
- installs and starts the systemd service `storybox` (web UI on port 80).

Data – database and audiobooks – is stored in `/var/lib/storybox` and is never touched by the script.

Options (`... | sudo bash -s -- <options>` or `sudo bash install.sh <options>`):

| Option | Description |
|---|---|
| `--version v1.2.3` | install a specific release |
| `--archive FILE` | install from a local `storybox-linux-arm64.tar.gz` |
| `--rollback` | switch back to the previously installed version (`/opt/storybox.old`) |

### 3. Set up

1. Open `http://<hostname>.local` (or the IP address shown by the script).
2. *Settings* → *General*: choose the language and, if you like, the app name.
3. *Hardware* → *Audio output*: select the USB audio device – recommended is the entry
   *"…, Hardware device with all software conversions"* (`plughw`). Apply and restart StoryBox
   (*Settings* → *General* → *Restart StoryBox*); a changed output device takes effect after a restart.
   The hardware volume of the sound card is set to 100 % automatically.
4. *Hardware*: check that RFID, rotary encoder and buttons are green; adjust pins and button actions if
   needed (the live test shows every press).
5. *Audiobooks* → *New*, upload MP3 files, then place a card and assign it under *Cards*.

### Update

Run the install command again – it replaces the app, keeps the previous version for `--rollback` and
leaves all data untouched.

**From the web UI:** *Settings* → *General* shows when a newer release is available (checked on GitHub;
without internet nothing is shown). *Update* installs it and restarts StoryBox. If StoryBox does not start
with the new version, the previous one is restored automatically; the log is in
`/var/log/storybox-update.log`.

The web UI only writes the requested version to `/var/lib/storybox/update-request`; the systemd units
`storybox-update.path` / `storybox-update.service` then run `deploy/update.sh` as root, which calls
`install.sh --app-only` (official GitHub releases only, checksum verified). These units are installed by
`install.sh`; older installations need the install command once to enable updates from the web UI.

### Troubleshooting

```bash
systemctl status storybox     # service state and memory usage
journalctl -u storybox -f     # live log
aplay -L                      # ALSA devices
ls /dev/spidev0.0             # SPI enabled?
pinctrl get 5,6               # level and pull of the button pins (ip pu | hi = released)
```

If the volume is still too low, check the level of the sound card with `alsamixer` (F6 → select the
device) and save it with `sudo alsactl store`.

`.local` names work on Windows, macOS, iOS and most Linux systems; on some Android devices use the
IP address instead.

If the box is connected to the WLAN but not reachable (ping reports "destination host unreachable",
SSH times out), WLAN power saving is the likely cause: the WLAN chip of the Raspberry Pi then misses
incoming requests. Disable it per WLAN connection (`nmcli connection show` lists the names):

```bash
iw wlan0 get power_save                                             # "on" = power saving active
sudo nmcli connection modify <connection> 802-11-wireless.powersave 2
sudo nmcli connection up <connection>
```

## Architecture

```
StoryBox.Core       Domain model, command queue, playback state machine, settings, services
StoryBox.Data       SQLite via Dapper, embedded SQL migrations (PRAGMA user_version)
StoryBox.Playback   LibVLCSharp player, ALSA mixer (+ simulated player for development)
StoryBox.Hardware   MFRC522, GPIO buttons, rotary encoder (+ fakes for development)
StoryBox.NET        ASP.NET Core host, Blazor Server web UI, upload endpoint
StoryBox.Tests      xUnit tests
```

- All inputs (RFID, buttons, encoder, web UI, player events) are translated into commands and written
  into a `Channel<T>`. A single consumer processes them in order, so there are no race conditions in
  the playback logic.
- Audiobooks are folders below the library path; every folder contains the MP3 files of one
  audiobook (sorted naturally, e.g. `2.mp3` before `10.mp3`). The position is stored per audiobook
  as file name + offset.
- Settings are stored as key-value pairs; new settings only need a definition in code.
- Texts are in resource files (`*.resx`, English and German).

## Development

Requirements: [.NET 10 SDK](https://dotnet.microsoft.com/download). No Raspberry Pi is needed –
RFID reader, buttons and encoder are simulated.

```bash
dotnet run --project StoryBox.NET --launch-profile http
```

Open <http://localhost:5206>. In the development environment the hardware is simulated; the simulator
is shown at the bottom of the *Hardware* page (place/remove a card, press buttons, turn the encoder).
Audiobooks are stored in `StoryBox.NET/data/audiobooks`, the database in `StoryBox.NET/data`.

In Rider / Visual Studio use the launch profile **`http`** (it sets `ASPNETCORE_ENVIRONMENT=Development`).

By default the development environment also uses a simulated player. To hear real audio on Windows
(libvlc is included for Windows builds), set `Playback:Simulate` to `false`, e.g. via the environment
variable `Playback__Simulate=false`.

Run the tests:

```bash
dotnet test
```

### Remote debugging with Rider

`deploy/debug.ps1` builds a debug version for linux-arm64, copies it to the Pi via SSH and runs it in the
foreground with the production data and debug logging. The service is stopped meanwhile and started again
after `Ctrl+C`.

```powershell
./deploy/debug.ps1 -HostName <hostname>.local -User <ssh-user>     # -SkipBuild reuses the last build
```

Then in Rider: *Run* → *Attach to Remote Process* → SSH connection `<ssh-user>@<hostname>.local` →
process `StoryBox.NET`. The debug instance listens on port 5000. Requirements: SSH access (key recommended),
the SSH user may use `sudo` and is member of the groups `gpio`, `spi` and `audio` (the default user created
by the Raspberry Pi Imager is).

### Building the package yourself

```bash
dotnet publish StoryBox.NET -p:PublishProfile=linux-arm64
```

The output is written to `StoryBox.NET/bin/publish/linux-arm64` (same settings as the release
workflow: self-contained, ReadyToRun, linux-arm64).

## Configuration

`appsettings.json` / `appsettings.{Environment}.json` or environment variables (`Section__Key`):

| Key | Default | Description |
|---|---|---|
| `Database:Path` | `data/storybox.db` | SQLite file (relative to the application folder) |
| `Library:Path` | `data/audiobooks` | Folder with one sub folder per audiobook |
| `Library:MaxUploadMb` | `1024` | Maximum size of an uploaded file |
| `Playback:Simulate` | `false` | Use the simulated player instead of VLC |
| `Playback:AudioOutput` | – | VLC audio output module, e.g. `alsa` |
| `Playback:AudioDevice` | – | ALSA device used until one is selected in the web UI, e.g. `plughw:CARD=Device,DEV=0` |
| `Playback:ExtraVlcOptions` | – | Additional libvlc options |
| `Playback:VlcLog` | `false` | Forward libvlc errors to the log (crashes on Linux ARM64, Windows only) |
| `Hardware:UseFakes` | `false` | Use simulated hardware |

Everything else (language, app name, volume limits, resume rewind, pins, button actions, audio output
device) is configured in the web UI and stored in the database.

## Releases

Releases are built by GitHub Actions (`.github/workflows/release.yml`) when a version tag is pushed:

```bash
git tag v1.0.0
git push origin v1.0.0
```

The release contains `storybox-linux-arm64.tar.gz` and its SHA-256 checksum. Tags with a suffix
(e.g. `v1.1.0-beta.1`) are published as pre-release. Every push and pull request to `main` is built
and tested by `.github/workflows/ci.yml`.

## Security

The web UI has **no authentication**. Run StoryBox only in a trusted home network and do not expose it
to the internet.

## Third-party components

| Component | License |
|---|---|
| [LibVLCSharp](https://code.videolan.org/videolan/LibVLCSharp) / libvlc | LGPL-2.1 (libvlc is loaded as a separate shared library) |
| [MudBlazor](https://mudblazor.com) | MIT |
| [Dapper](https://github.com/DapperLib/Dapper) | Apache-2.0 |
| [Microsoft.Data.Sqlite](https://github.com/dotnet/efcore) / SQLite | MIT / Public Domain |
| [.NET IoT Libraries](https://github.com/dotnet/iot) (System.Device.Gpio, Iot.Device.Bindings) | MIT |

Windows builds include the libvlc binaries from the `VideoLAN.LibVLC.Windows` package (LGPL/GPL);
they are only used for development. On the Raspberry Pi the system's libvlc is used.

## License

[MIT](LICENSE) © 2026 Claas Diederichs
