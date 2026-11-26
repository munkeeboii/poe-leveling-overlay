# PoE Leveling Overlay

A tiny always-on-top panel for **Path of Exile** that shows the leveling steps for the act you're in. Cross steps off with one key as you play, without alt-tabbing to a guide.

[![Support on Ko-fi](https://ko-fi.com/img/githubbutton_sm.svg)](https://ko-fi.com/munkeeboii)

![The overlay showing Act 2, with two steps crossed off and the current step highlighted](poeLevelingOverlay/docs/screenshot.png)

## Features

- **One act at a time** – only the steps for your current act, 7 lines by default, moving to the next act automatically when you finish one.
- **One key to cross off, one to go back** – `+` and `-` by default.
- **Stays out of the way** – mouse clicks pass straight through to the game, and the panel never takes keyboard focus.
- **Short, arrow-style steps** – `zone → what to do → where next`, with zones, bosses, people to talk to, quest items, waypoints and trials each in their own colour.
- **Every passive point quest included** – all 22 quests that award passive skill points (24 points with all bandits killed) are in the route and marked `+1 passive point`, along with the Labyrinth trials.
- **Yours to adjust** – move it, fade it, and change the font, text size, width, rows shown and every hotkey from the cog on the panel. Changes apply instantly.
- **First-run tour** – a one-minute walkthrough that points at each part of the panel.
- **Small and portable** – a single ~90 KB exe. Nothing to install; progress and settings are saved next to it.

## Download

1. Download [`PoeLevelingOverlay.exe`](poeLevelingOverlay/PoeLevelingOverlay.exe?raw=true) and put it in a folder of its own.
2. In Path of Exile, set **Options → Graphics → Windowed Fullscreen**. Overlays can't draw over exclusive Fullscreen.
3. Run the exe. The tour starts the first time.

Requires Windows 10 or 11. Because the exe isn't code-signed, Windows may show a "Windows protected your PC" prompt the first time: choose **More info → Run anyway**, or [build it yourself](#build-from-source).

## Hotkeys

| Key | Action |
|---|---|
| `+` (numpad `+` or the `=` key) | Cross off the highlighted step and move to the next |
| `-` (numpad `-` or the `-` key) | Go back one step |
| `Ctrl+Alt+M` | Unlock the panel to drag it; press again to lock |
| `Ctrl+Alt+Up` / `Down` | More / less opaque |
| `Ctrl+Alt+Right` / `Left` | Next / previous act |
| `Ctrl+Alt+H` | Hide / show |

All of these can be changed: click the cog in the panel's top-right corner. `+` and `-` only respond while Path of Exile is the active window.

Starting a new character? Right-click the tray icon → **Reset all progress**.

The full guide is in [HOW-TO-USE.txt](poeLevelingOverlay/HOW-TO-USE.txt).

## Editing the steps

Put a copy of [`guide.txt`](poeLevelingOverlay/guide.txt) next to the exe and edit it: one step per line, `[Act 3]` starts a new act. The overlay uses that file instead of its built-in copy the next time it starts.

## Build from source

No SDK or Visual Studio needed. The build uses the C# compiler that ships with Windows:

```
poeLevelingOverlay\build.cmd
```

The source is plain C# / WinForms in [`poeLevelingOverlay/src`](poeLevelingOverlay/src).

## What it does and doesn't do

The overlay draws a panel on your screen and listens for its own hotkeys. It does not read the game's memory or files, and it never sends key presses or clicks to the game.

## Support

The overlay is free. If it saved you some time on league start and you'd like to say thanks:

[![Support on Ko-fi](https://ko-fi.com/img/githubbutton_sm.svg)](https://ko-fi.com/munkeeboii)

## Credits

- The route was put together from community leveling routes, mainly [exile-leveling](https://github.com/HeartofPhos/exile-leveling) and PoE Vault's [quick reference leveling guide](https://www.poe-vault.com/guides/quick-reference-leveling-guide-for-path-of-exile), cross-checked against each other and written out in our own short arrow form.
- This is a fan-made tool and is not affiliated with or endorsed by Grinding Gear Games.
