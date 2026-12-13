# LeapDeck: a gesture overlay for the Leap Motion Controller

> **Design record.** This document was written with an AI coding assistant before the
> app was built, and is kept to show how the project was designed. The app has since
> been implemented. Notes about commits and "the owner" describe the working process
> at the time. For how to use LeapDeck, read the README.

Date: 2026-12-13. Status: implemented.
"LeapDeck" is a working name (builder's call, easy to change).

## Intent

The owner has an original Leap Motion Controller (USB `f182:0003`, firmware
1.7.0) and wants to find out whether it can be useful on a normal work day.
A throwaway prototype (`spike/leap_overlay.py`) proved four interactions on
this exact device with Ultraleap Hyperion 6.2.0:

- an overlay that opens when an open palm is held still over the device,
- pointing at a tile and pinching to press it,
- pinching and dragging a volume slider,
- scrolling by moving a fist up and down.

This project turns that into a small Windows app that is always running, so
the owner can live with it and learn what is worth keeping. It is a personal
tool for one person on one PC.

## Goals

1. An always-running tray app. It starts with Windows (switchable), can be
   paused, and recovers by itself when the tracking service or the device
   appears late or disappears.
2. One overlay panel with four widgets, in three rows:
   - top: a **media bar** (what is playing, previous, play/pause, next) and
     a **master volume slider**;
   - middle: a **tile grid** of shortcuts;
   - bottom: a **window switcher** showing open windows.
3. **Tiles come from a settings file.** Each tile has a label and an action.
4. **Tiles per app.** The tile set depends on the app that was in the
   foreground when the overlay opened. A default set covers every other app.
5. **Hand scrolling** when the overlay is closed, as in the prototype.
6. The gesture thresholds are settings, because they need tuning by feel.

## Non-goals (first version)

- Replacing the mouse pointer.
- A settings screen. Settings are a JSON file opened from the tray menu.
- Per-app volume, screen brightness, meeting controls.
- Two-handed gestures, or different gestures per widget.
- An installer. The app runs from its publish folder.
- Tracking without Ultraleap's service (the open-source stacks do not stream
  on Windows today).
- Choosing a monitor. The overlay shows on the primary monitor.

## Anti-goals

These would make it a failure even if everything "works":

- **The overlay takes keyboard focus.** Shortcuts must reach the app the
  owner is using, so the overlay window must never activate.
- **It opens by accident often.** Hands cross the device all day. Opening
  needs a deliberate, tunable signal.
- **It gets in the way of normal use.** No startup delay, no pop-ups, no
  noticeable CPU use while no hand is present.

## Constraints

- Windows 11, x64, .NET 10 (installed). C# with nullable reference types.
- UI: WPF.
- Hand data comes from the Ultraleap Tracking Service through `LeapC.dll`,
  installed at `C:\Program Files\Ultraleap\LeapSDK\lib\x64\`. Load the DLL
  from the Ultraleap install folder. Do not copy it into the repository.
- The device delivers about 48 tracking frames per second.
- Measured on this device during the prototype: a pinch reads as pinch
  strength 0.8 to 1.0 with grab strength below 0.6. A fist reads as both
  near 1.0. So a pinch only counts while grab strength is below a limit
  (default 0.7, the prototype's value), and it must last a short time
  before it selects.
- Measured with the prototype running and no hand over the device: the
  service reported a "hand" at about x=350, y=365, z=370 mm (far to the
  side and front), with grab strength 1.00 and confidence 0.3 to 0.4, for
  several seconds. It read as a fist and scrolled the window. So **only
  hands inside an interaction zone above the device count** (default: at
  most 160 mm sideways and front-to-back, 80 to 450 mm up; a setting).
  Hands outside the zone are treated as no hand.
- The owner's standing rules: small focused functions, immutable data, no
  over-engineering, tests first for the logic, ask before committing.

## Approaches

**Built with.** Chosen by the owner: **C# and WPF**.

| Option | Trade-off | Outcome |
|---|---|---|
| C# and WPF | Native tray app, smooth see-through overlay, one exe, a language the owner knows. Needs our own bridge to `LeapC.dll`. | **Chosen** |
| Stay with Python | Least new work, but plain overlay, pinned to Python 3.12 by Ultraleap's prebuilt module, clumsy tray and autostart. | Rejected |
| Web UI in a desktop shell | Easiest to style, but heavier and still needs a native bridge for hand data and key sending. | Rejected |

**Layout.** Chosen by the owner: **one panel** with everything visible.

| Option | Trade-off | Outcome |
|---|---|---|
| One panel, three rows | Fewest steps. Smaller targets. | **Chosen** |
| Pages | Big targets, one more step to change page. | Rejected |
| A gesture per widget | Fastest once learned, more to remember, more misfires. | Rejected |

**Bridge to LeapC (builder's call, made here).** Write a minimal P/Invoke
layer by hand against `LeapC.h`, covering only connection, polling, policy
flags and the start of the hand structure. The header uses `#pragma pack(1)`
and the fields we need (hand type, pinch strength, grab strength, palm
position, velocity and normal) sit at fixed offsets at the start of
`LEAP_HAND`. The alternative, lifting the C# binding out of Ultraleap's
Unity plugin, brings about forty files and Unity leftovers for five fields.

## Design

### Shape

Two projects plus tests:

- **`LeapDeck.Core`**: no WPF, no Win32. Holds the hand frame type, the
  gesture engine, the settings model and its parser. Everything here is
  deterministic and unit tested.
- **`LeapDeck.App`**: the WPF app. Holds the LeapC bridge, the overlay and
  widgets, the tray icon, and thin adapters over Windows (send keys, volume,
  media session, window list, foreground app, autostart).
- **`LeapDeck.Core.Tests`**: xUnit tests for the gesture engine and settings.

Data flows one way:

```
LeapC polling thread -> HandFrame? -> GestureEngine -> GestureEvent
    -> overlay controller (UI thread) -> widgets -> Windows adapters
```

Threading: the polling thread only reads hand frames and posts them to the
UI thread. The gesture engine, the overlay and every Windows adapter call
run on the UI thread, so no state is shared between threads.

Only one copy of the app may run. A second start exits at once, because two
copies would both send keys and scroll.

### Hand frame

One immutable record per tracking frame, or "no hand":
palm position (mm), palm speed (mm/s), palm normal Y, grab strength, pinch
strength, which hand. If two hands are visible, use the first one the
service reports.

### Gesture engine

A state machine with explicit states, ported from the prototype's
`Gestures` class. Time is passed in, so tests control it.

| State | Leaves when |
|---|---|
| Idle | An open, downward palm holds still for the hold time -> Open. A fist appears -> Scrolling. |
| Scrolling | The fist relaxes -> Idle. Emits scroll distance while the fist moves. |
| Open | A fist, or no hand for the lost-hand time -> Idle. A confirmed pinch -> Pinching. |
| Pinching | The pinch releases -> Open. A fist or a lost hand -> Idle. |

After the overlay closes, two guards apply in Idle, as in the prototype: it
cannot reopen until the cooldown time has passed, and a fist that closed the
overlay must relax before it can scroll. Scrolling is otherwise not blocked
by the cooldown.

Besides hand frames, the engine accepts two commands from the app: **close**
(a widget asked to close the overlay, for example after switching windows)
and **reset** (the app was paused). Both return it to Idle.

Events out: opened, pointer moved, pinch started, pinch ended, closed,
scrolled. The pointer is a position from 0 to 1 on each axis. The spot
where the hand opened the overlay maps to the panel centre, and a
configurable reach (default 60 mm sideways, 40 mm up and down) maps to the
panel edges. The pointer is smoothed.

The prototype's self-check cases become the first unit tests: a moving hand
does not open; a still palm opens; a pinch selects; a fist closes and never
selects; a closing fist must relax before it scrolls; a lost hand closes.

### Overlay

A borderless, see-through, always-on-top window on the primary monitor,
bottom centre. It never takes focus and ignores the mouse. It shows a
pointer ring that follows the hand, and highlights what the pointer is over.

Widgets share one small contract: hover, pinch started, pinch moved, pinch
ended. The overlay controller hit-tests the pointer and routes events.

- **Tile grid.** Up to 8 tiles (4 by 2). Pinch presses the tile; it flashes;
  the overlay stays open so a tile can be pressed again.
- **Volume slider.** Pinch on it, drag sideways, release. Master volume.
- **Media bar.** Title and artist from the Windows media session, with
  previous, play/pause and next. Shows "Nothing playing" when idle.
- **Window switcher.** Up to 8 open windows in most-recently-used order,
  each with icon and shortened title, without the window that was active
  when the overlay opened. Pinch brings the window to the front and closes
  the overlay.

### Tiles and settings

Settings live in `%APPDATA%\LeapDeck\settings.json`. First run writes a
default file. The app watches the file and reloads on change. If the file
is invalid, the app keeps the last good settings and shows the error in a
tray notification.

```json
{
  "gestures": {
    "holdToOpenSeconds": 0.5,
    "reachXmm": 60,
    "reachYmm": 40,
    "scrollEnabled": true,
    "scrollGain": 10
  },
  "tileSets": {
    "default": [
      { "label": "Screenshot", "keys": "Win+Shift+S" },
      { "label": "Task view", "keys": "Win+Tab" },
      { "label": "Notepad", "launch": "notepad.exe" }
    ],
    "chrome.exe": [
      { "label": "Next tab", "keys": "Ctrl+Tab" },
      { "label": "Reopen tab", "keys": "Ctrl+Shift+T" }
    ]
  }
}
```

A tile action is exactly one of: `keys` (a key combination) or `launch` (a
program, file or URL, with optional `args`). Tile sets are keyed by process
file name, matched without regard to case. The foreground app is read at
the moment the overlay opens.

All gesture thresholds from the prototype are settings with the prototype's
values as defaults.

### Tray

Tray icon with: Pause or Resume, Edit settings (opens the JSON file in the
default editor), Start with Windows (a per-user registry Run entry), Exit.
The icon shows three states: tracking, paused, not connected. When not
connected, the app retries quietly.

### Errors

- Tracking service or `LeapC.dll` missing: the app still starts, the tray
  shows "not connected", and it retries.
- Invalid settings: keep the last good settings, notify once.
- A tile action that fails (program not found): notify, keep running.

### Log

The app writes gesture events (opened, closed, pinch, tile pressed) and
errors to `%LOCALAPPDATA%\LeapDeck\leapdeck.log`. The file is replaced at
each start, so it cannot grow without limit across days. Scroll movements
and pointer moves are not logged.

## Repository (it will be published on GitHub)

- **Licence: MIT** (builder's call; the owner can change it before the
  first push).
- No Ultraleap files in the repository: no `LeapC.dll`, no `LeapC.h`, no
  copied SDK code. The README tells users to install Ultraleap's tracking
  software. The app finds `LeapC.dll` under
  `%ProgramFiles%\Ultraleap\LeapSDK\lib\x64\`, with an optional
  `leapSdkPath` setting for other install locations.
- No personal data: no user names, machine paths, serial numbers or email
  addresses in code, docs, tests or logs that are committed.
- A README covering: what it is, the hardware and software it needs, how to
  build and run, the gestures, the settings file, the known gaps, and a
  line that the project is not affiliated with Ultraleap.
- `.gitignore` and `.editorconfig` for .NET. Warnings are errors.
- A GitHub Actions workflow that builds and runs the unit tests on Windows.
  The tests need no device.
- The prototype stays in `spike/` and is labelled as a throwaway.

## Known risks

- **Bringing another window to the front.** Windows restricts which process
  may change the foreground window. The overlay never has focus, so the
  window switcher needs the usual workaround, and it must be proven on the
  real desktop early, before the widget is polished.
- **Smaller targets.** One panel has more targets than the prototype. The
  panel size and reach may need tuning with the real hand.
- **Accidental opening over a full day** is unknown until the owner lives
  with it. Thresholds are settings for that reason.
- **Windows running as administrator (accepted gap).** The app runs without
  admin rights, so Windows blocks its key presses and scrolling from
  reaching admin windows such as an elevated terminal. Not solved in the
  first version.
- **Hand-written LeapC layout.** Prove it first: a console probe must print
  palm position, pinch and grab values that behave like the prototype's.

## Left to the builder

- Exact types, names and file layout inside the shape above.
- Visual styling of the overlay (dark, readable, calm; no design system).
- Which small libraries to use for volume, tray and media, after checking
  current documentation. Prefer what .NET and Windows already provide.
- Default tile sets beyond the examples.
- How the "bring to front" workaround is done.

## Verification

- Unit tests for the gesture engine and settings parser.
- A scripted way to show the overlay without a hand, to check that it
  appears, does not take focus, and renders every widget.
- Live checks only the owner can do with a hand: open, point, pinch each
  widget, scroll. The app writes a short log of gesture events and errors
  so a session can be reviewed afterwards.
