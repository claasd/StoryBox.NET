# Hardware test checklist

First test of StoryBox on a real Raspberry Pi 4. Everything below was implemented without access to the
hardware; the marked points are known risks.

Keep a live log open during the test:

```bash
journalctl -u storybox -f
```

## Installation

- [ ] Install script runs without errors (`curl ... | sudo bash`)
- [ ] After a reboot `/dev/spidev0.0` exists
- [ ] `systemctl status storybox` is *active (running)*
- [ ] Web UI reachable via `http://<hostname>.local` and via the IP address
- [ ] *Hardware* page: status of RFID, encoder and buttons is green

## Audio (libvlc, USB audio)

- [ ] **Risk:** libvlc is found (`libvlc-dev` provides `libvlc.so`) – log line `libvlc 3.x initialized`
- [ ] *Audio output* lists the USB device; selecting it moves the sound to the USB device
- [ ] ALSA level of the USB device set to 100 % (`alsamixer`)
- [ ] Playback of a real MP3, volume slider and encoder change the volume
- [ ] Track change at the end of a track works without a gap or crash
- [ ] A broken/non-audio `.mp3` is skipped (no crash)

## RFID (MFRC522)

- [ ] Placing a known card starts playback within ~1 s
- [ ] **Risk:** a card lying on the reader stays detected for several minutes
      (no pause/resume flicker in the log – antenna reset per poll)
- [ ] Removing the card pauses within ~1 s and saves the position
- [ ] Placing the same card again resumes with the configured rewind
- [ ] Placing another card switches the audiobook (position of the first one is kept)
- [ ] An unknown card appears on the *Cards* page and can be assigned; it starts playing immediately

## Buttons

- [ ] **Risk:** click triggers the click action exactly once (debouncing)
- [ ] **Risk:** long press triggers when the hold time is reached, while still holding;
      releasing afterwards does not trigger a click
- [ ] Changing pins/actions on the *Hardware* page takes effect without restart
- [ ] Live test on the *Hardware* page shows every press

## Rotary encoder

- [ ] **Risk:** one detent = one volume step (if two steps per detent: report)
- [ ] Direction correct (otherwise swap pin A/B in the web UI)
- [ ] Fast turning does not skip or reverse

## Service and robustness

- [ ] `sudo systemctl restart storybox` while playing: position saved, playback resumes after placing the card
- [ ] **Risk:** service stops within a few seconds (no hang in `LibVLC.Dispose()`)
- [ ] Pull the power plug while playing, boot again: database intact, position at most
      *save interval* (default 30 s) behind
- [ ] Reboot: service starts automatically
- [ ] Update by running the install command again; `--rollback` restores the previous version
- [ ] Memory usage after an hour of playback (`systemctl status storybox` → *Memory*)

## Upload

- [ ] Upload of several MP3 files from a phone, progress shown, files appear in the track list
- [ ] Upload of a large file (> 100 MB)
