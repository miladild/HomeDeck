# Using HomeDeck

## Pressing tiles

Tapping a tile on the phone or clicking it in the PC window does the same thing: the action runs on the PC, and every screen updates to the resulting page.

On the phone, the Android Back button does what a Back tile does when you are on a sub-page, and goes back a page. On the home page, or on a page with no Back tile, it works as it always does.

![The HomeDeck window on a PC next to the same deck on a phone](images/hero.png)

The screenshots show the example deck from [`examples/pages.json`](examples/pages.json). A new install starts with a smaller default deck (a Home page with Pages, Settings, Monitor setups, Lock PC and Show desktop tiles), so your first view will look different.

## Editing in the PC app

Click **Edit**, then:

- click a tile to change its title, color (hex, such as `#0078D4`) or kind;
- choose **Configure Action...** to assign an action that takes no parameters: back, save monitor setup, open home, or open monitor setups;
- use **+** above the page list to add a page. A tile that opens it is added to the current page.

Changes are saved at once and sent to connected phones.

The PC editor cannot add or delete individual tiles, cannot delete pages, and cannot move tiles to another position. To do any of those, or to give a tile parameters, edit `pages.json` as described below. Generated pages, such as Monitor setups, cannot be edited at all.

## Hotkey and launch tiles

Actions that need parameters are edited in `%LOCALAPPDATA%\HomeDeck\pages.json`. **Close the PC app before editing**, or it will overwrite your changes. [`examples/pages.json`](examples/pages.json) is a working file to copy from.

A tile looks like this:

```json
{
  "Id": "mute",
  "Column": 1,
  "Row": 1,
  "Title": "Mute",
  "Icon": "🔇",
  "Color": "#605E5C",
  "CurrentStateId": null,
  "States": [],
  "OnPress": [
    { "ActionId": "homedeck.keyboard.hotkey", "Parameters": { "hotkey": "VolumeMute" } }
  ]
}
```

`Id` must be unique on its page. `OnPress` is a list, and its actions run in order.

| ActionId | Parameters | Does |
|---|---|---|
| `homedeck.keyboard.hotkey` | `hotkey` | Sends a key combination |
| `homedeck.shell.launch` | `path`, optional `args` | Starts a program, or opens a file or web address |
| `homedeck.page.open` | `pageId` | Opens a page |
| `homedeck.page.back` | none | Returns to the previous page |
| `homedeck.view.open.home` | none | Returns to the home page |
| `homedeck.view.open.monitorSetups` | none | Opens the monitor setups page |
| `homedeck.display.toggle` | `device` | Turns one monitor on or off, for example `\\.\DISPLAY2` (written `\\\\.\\DISPLAY2` in JSON) |
| `homedeck.display.setup.save` | optional `name` | Saves which monitors are on or off as a new setup |
| `homedeck.display.setup.apply` | `setupId` | Turns monitors on or off to match a saved setup |

A hotkey is zero or more modifiers and one key, joined by `+`, such as `Ctrl+Shift+Esc`.

- Modifiers: `Ctrl`, `Shift`, `Alt`, `Win`
- Keys: `A` to `Z`, `0` to `9`, `F1` to `F12`, `Esc`, `Enter`, `Tab`, `Space`, `Backspace`, `Delete`, `Insert`, `Home`, `End`, `PageUp`, `PageDown`, `Left`, `Right`, `Up`, `Down`
- Media keys: `VolumeUp`, `VolumeDown`, `VolumeMute`, `MediaPlayPause`, `MediaNext`, `MediaPrev`, `MediaStop`

A launch tile runs whatever you put in `path` with your own user rights, from any paired phone. Only add commands you are happy to run that way.

## Monitor setups

![The monitor setups page on the PC and on the phone](images/monitor-setups.png)

The **Monitor setups** tile lists your monitors and saved setups. A star marks the primary monitor. Each monitor is listed once, even when Windows reports it under two names.

- Tap a monitor to turn it on or off.
- Turn on the monitors you want, then tap **Save current setup**.
- Tap a saved setup to apply it.

A saved setup records only which monitors are on or off, plus each monitor's id where Windows gives one, so the setup can still find that monitor if its name changes. It does not store monitor positions, resolution or layout, so applying one does not rearrange your screens.

**⇲ Setups** in the PC app opens a panel where you can also rename and delete saved setups. Its **Save Current** button saves the current monitor state the same way as the phone's **Save current setup**, but it needs a name: type one in the box first, because with the box empty the button does nothing. (The phone saves with a default name when none is given.)

Two rules always apply: the primary monitor is never turned off, and neither is the last active monitor.

### Naming your monitors

There is no editor for monitor names yet. Close the PC app and add names to `monitor-setups.json`, keyed by device name:

```json
{
  "Setups": [],
  "MonitorAliases": {
    "\\\\.\\DISPLAY1": "Main screen",
    "\\\\.\\DISPLAY2": "Side screen"
  }
}
```

If the file already has saved setups, keep them and add only the `MonitorAliases` entries.
