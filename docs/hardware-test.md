# Hardware test checklist

Test of StoryBox on a real Raspberry Pi 4 (4 GB, Raspberry Pi OS Lite 64-bit / Debian 13, MFRC522, push buttons,
rotary encoder, USB soundbar). **All points passed on 2026-11-30 (release v0.2.2).** The points marked as risk were
found and fixed during the test:

- libvlc log callback crashed the process on Linux ARM64 → opt-in (`Playback:VlcLog`)
- sound lost after a track change → ALSA device passed as libvlc option, libvlc instance never recreated
- buttons fired on press and lost long presses (bouncing) → own debouncing instead of `GpioButton`
- crash on shutdown → stop of hardware and saving the position no longer depend on the host's shutdown token

Use this checklist again after larger changes.

Keep a live log open during the test:

```bash
journalctl -u storybox -f
```

## Installation

- [x] Install script runs without errors (`curl ... | sudo bash`)
- [x] After a reboot `/dev/spidev0.0` exists
- [x] `systemctl status storybox` is *active (running)*
- [x] Web UI reachable via `http://<hostname>.local` and via the IP address
- [x] *Hardware* page: status of RFID, encoder and buttons is green

## Audio (libvlc, USB audio)

- [x] **Risk:** libvlc is found (`libvlc-dev` provides `libvlc.so`) – log line `libvlc 3.x initialized`
- [x] *Audio output* lists the USB device; selecting it moves the sound to the USB device
- [x] ALSA level of the USB device set to 100 % (`alsamixer`)
- [x] Playback of a real MP3, volume slider and encoder change the volume
- [x] Track change at the end of a track works without a gap or crash
- [x] A broken/non-audio `.mp3` is skipped (no crash)

## RFID (MFRC522)

- [x] Placing a known card starts playback within ~1 s
- [x] **Risk:** a card lying on the reader stays detected for several minutes
      (no pause/resume flicker in the log – antenna reset per poll)
- [x] Removing the card pauses within ~1 s and saves the position
- [x] Placing the same card again resumes with the configured rewind
- [x] Placing another card switches the audiobook (position of the first one is kept)
- [x] An unknown card appears on the *Cards* page and can be assigned; it starts playing immediately

## Buttons

- [x] **Risk:** click triggers the click action exactly once (debouncing)
- [x] **Risk:** long press triggers when the hold time is reached, while still holding;
      releasing afterwards does not trigger a click
- [x] Changing pins/actions on the *Hardware* page takes effect without restart
- [x] Live test on the *Hardware* page shows every press

## Rotary encoder

- [x] **Risk:** one detent = one volume step (if two steps per detent: report)
- [x] Direction correct (otherwise swap pin A/B in the web UI)
- [x] Fast turning does not skip or reverse

## Service and robustness

- [x] `sudo systemctl restart storybox` while playing: position saved, playback resumes after placing the card
- [x] **Risk:** service stops within a few seconds (no hang in `LibVLC.Dispose()`)
- [x] Pull the power plug while playing, boot again: database intact, position at most
      *save interval* (default 30 s) behind
- [x] Reboot: service starts automatically
- [x] Update by running the install command again; `--rollback` restores the previous version
- [x] Memory usage after an hour of playback (`systemctl status storybox` → *Memory*)

## Upload

- [x] Upload of several MP3 files from a phone, progress shown, files appear in the track list
- [x] Upload of a large file (> 100 MB)
