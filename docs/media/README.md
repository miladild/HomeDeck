# Documentation media

The GIFs and the demo video in the docs are recorded from the real apps by scripts, not by hand, so they can be redone after the UI changes.

| File | Used in | What it shows |
|---|---|---|
| `setup-get-and-run.gif` | [Setup guide](../setup.md), steps 2 and 3 | `git clone`, then `dotnet run` for the PC app |
| `setup-build-phone-app.gif` | [Setup guide](../setup.md), step 4 | Building the Android app and installing it with `adb` |
| `setup-pair-phone.gif` | [Setup guide](../setup.md), step 5 | Tapping Connect, clicking Pair phone and typing the code |
| `setup-add-button.gif` | [Usage guide](../usage.md) | Adding a button in the PC editor and seeing it on the phone |
| `demo.mp4` | [README](../../README.md) | The whole walk-through in about a minute, with captions and no sound |

## How they were made

1. **Terminal GIFs** use [VHS](https://github.com/charmbracelet/vhs). A `.tape` file types the commands into a real PowerShell and waits for the real output (`source/*.tape`). Long waits are sped up when the video is assembled.
2. **App recordings** run `source/take.ps1`. It starts the PC app with `HOMEDECK_DATA_DIR` pointing at a throw-away folder, records the PC window with `ffmpeg` (`gfxcapture`) and the phone emulator with `adb shell screenrecord`, and drives both with UI Automation and `adb input`. The script only presses navigation tiles, never an action that changes the PC.
3. **Assembly** is `source/compose.py`: it puts the two recordings side by side, adds captions, hides anything machine-specific and writes the MP4 and the GIFs (two-pass palette, 12 fps, 960 px wide).

## Privacy

The recordings are public, so before they are committed:

- the LAN address of the recording PC is covered with the example address `ws://192.168.1.20:8910/`,
- the emulator's `10.0.2.2` address is replaced the same way,
- terminals run in a short neutral path (`H:\`), with no user name,
- the emulator status bar is set to a fixed clock, full signal and no notifications.

Every GIF and some frames of the video were looked at before publishing.

## Redoing a recording

Needs `ffmpeg`, `vhs` (plus `ttyd`), Python with Pillow, an Android emulator with the client installed, and a built PC app. Create a scratch drive for the terminal scenes (`subst H: <empty folder>`), then run `take.ps1` and `compose.py` as shown at the top of each file.
