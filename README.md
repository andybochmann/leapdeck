# LeapDeck

LeapDeck is a small Windows tray app for the Leap Motion Controller. Hold an
open hand still over the sensor and a panel appears at the bottom of the
screen. Point at a control and pinch to use it. With the panel closed, make a
fist and move it up or down to scroll.

![The LeapDeck panel](docs/overlay.png)

The panel has four parts:

- **Media:** previous, play/pause and next. They send the media keys, so they
  control whichever player Windows routes media keys to.
- **Volume:** pinch the bar and move your hand sideways to set the master volume.
- **Tiles:** up to 8 shortcuts. A tile sends a key combination or opens a
  program, file or URL. The tiles can differ per app.
- **Windows:** up to 8 open windows, most recent first. Pinch one to bring it
  to the front.

The panel never takes keyboard focus, so shortcuts go to the app you are using.

LeapDeck is a personal project. It is not affiliated with or endorsed by
Ultraleap.

## Status

This is a young project. It has been used on one setup: Windows 11, an
original Leap Motion Controller, and Ultraleap Hyperion 6.2.

- **Tried by hand and working:** hand tracking, opening the panel, pointing,
  pressing tiles, bringing a window to the front.
- **Built, but only lightly tried:** the volume bar,
  switching windows from the panel, fist scrolling, reloading settings while
  running, reconnecting after the tracking service or the device goes away,
  and "Start with Windows".
- **Not tried:** the media buttons since they switched to media keys,
  Windows 10, and newer Ultraleap cameras.

Expect to tune the gesture settings to your hand and desk.

## Requirements

- An original Leap Motion Controller or a newer Ultraleap hand-tracking camera.
- Ultraleap's hand-tracking software, installed and running. LeapDeck was
  built with Hyperion 6.2. LeapDeck loads `LeapC.dll` from
  `%ProgramFiles%\Ultraleap\LeapSDK\lib\x64\`. The repository contains no
  Ultraleap files.
- Windows 11 or Windows 10, x64, with the .NET 10 Desktop Runtime. Windows 10
  is limited to the versions .NET 10 supports; see Microsoft's
  [list of supported Windows versions](https://learn.microsoft.com/dotnet/core/install/windows#supported-versions).
- To build it yourself (not needed for the download): the .NET 10 SDK. A newer SDK alone is not enough, because
  `global.json` pins the build to .NET 10.

## Download

Get `LeapDeck-<version>-win-x64.zip` from the
[Releases page](https://github.com/andybochmann/leapdeck/releases), unzip it
anywhere, and run `LeapDeck.exe`. The exe is about 330 KB. It needs the
[.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0);
if it is missing, Windows says so on the first start and offers the download.
It also needs Ultraleap's hand-tracking software (see Requirements).

The exe is not code-signed, so Windows SmartScreen shows "Windows protected
your PC" the first time. Choose **More info**, then **Run anyway**. If you
would rather not run an unsigned download, build it yourself as described
below.

If you turn on "Start with Windows" and later move the folder, turn it on
again from the new location.

## Build and run

```
dotnet build -warnaserror
dotnet test
dotnet run --project src/LeapDeck.App
```

To get the same single exe as the release:

```
dotnet publish src/LeapDeck.App -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none
```

The app is `src/LeapDeck.App/bin/Release/net10.0-windows/win-x64/publish/LeapDeck.App.exe`.
It needs the .NET 10 Desktop Runtime. Only one copy runs at a time; a second
start exits at once.

The tray menu has Pause/Resume, Edit settings, Start with Windows, Open log
and Exit. The tray icon is green while tracking, grey while paused and amber
while the tracking service is not connected.

### Check modes

These modes need no hand over the sensor:

| Command | What it does |
|---|---|
| `dotnet run --project src/LeapDeck.App -- --demo` | Shows the panel with sample data, moves the pointer over it for 6 seconds, and prints `focus kept: True` if the panel did not take focus. It sends nothing. |
| `dotnet run --project src/LeapDeck.App -- --demo --screenshot docs/overlay.png` | The same, and saves an image of the panel first. |
| `dotnet run --project src/LeapDeck.App -- --probe` | Prints hand data for 15 seconds, then the frame rate. Add `--sdk-path <folder>` to load `LeapC.dll` from another folder. |
| `dotnet run --project src/LeapDeck.App -- --check-platform` | Prints the volume, the foreground app, the open windows and the autostart state. |

## Gestures

| Gesture | Result |
|---|---|
| Open hand, palm down, held still for half a second | Opens the panel. Where your hand is becomes the panel centre. |
| Move the open hand | Moves the pointer ring. |
| Pinch thumb and index finger | Presses what the pointer is on. On the volume bar, keep pinching and move sideways. |
| Fist | Closes the panel. |
| Take the hand away | Closes the panel after half a second. |
| Fist moving up or down, panel closed | Scrolls the window under the mouse. Fist up moves the page up, as if you drag it. |

After the panel closes it cannot reopen for 1.5 seconds, and the fist that
closed it must open before it can scroll.

Only a hand in a box above the sensor counts: at most 160 mm to each side and
to the front or back, and 80 to 450 mm high. The tracker sometimes reports a
"hand" far off to the side; the box stops that from scrolling.

## Settings

Settings live in `%APPDATA%\LeapDeck\settings.json`. The first start writes a
default file. LeapDeck reloads the file when you save it. If the file is not
valid, LeapDeck keeps the last good settings and shows a notification with the
error. Comments (`//`) and trailing commas are allowed.

```json
{
  "gestures": { "holdToOpenSeconds": 0.5, "scrollGain": 10 },
  "tileSets": {
    "default": [
      { "label": "Screenshot", "keys": "Win+Shift+S" },
      { "label": "Notepad", "launch": "notepad.exe" }
    ],
    "chrome.exe": [
      { "label": "Reopen tab", "keys": "Ctrl+Shift+T" },
      { "label": "Notes", "launch": "notepad.exe", "args": "notes.txt" }
    ]
  },
  "leapSdkPath": null
}
```

### Tiles

`tileSets` maps a process file name, such as `chrome.exe`, to a list of up to
8 tiles. The set is chosen by the app in the foreground when the panel opens.
Names match without regard to case. A `default` set is required; it covers
every other app.

Each tile has a `label` and exactly one action:

- `keys`: a key combination, names joined by `+`, for example `Ctrl+Shift+T`.
- `launch`: a program, file or URL, with optional `args`.

Key names, without regard to case:

- Modifiers: `Ctrl`, `Shift`, `Alt`, `Win`
- Letters and digits: `A` to `Z`, `0` to `9`
- Function keys: `F1` to `F24`
- Others: `Tab`, `Enter`, `Esc`, `Space`, `Backspace`, `Delete`, `Insert`,
  `Home`, `End`, `PageUp`, `PageDown`, `Left`, `Right`, `Up`, `Down`,
  `PrintScreen`, `Plus`, `Minus`, `Comma`, `Period`
- Media: `MediaPlayPause`, `MediaNext`, `MediaPrevious`, `VolumeMute`,
  `VolumeUp`, `VolumeDown`

### Gesture settings

Every setting is optional. Distances are millimetres from the sensor centre.

| Setting | Default | Meaning |
|---|---|---|
| `holdToOpenSeconds` | 0.5 | How long an open hand must stay still to open the panel. |
| `stillSpeedMmPerSecond` | 90 | Below this hand speed, the hand counts as still. |
| `reopenCooldownSeconds` | 1.5 | After the panel closes, it cannot reopen for this long. |
| `handLostSeconds` | 0.5 | The panel closes when no hand is seen for this long. |
| `openPalmMaxGrab` | 0.3 | Highest grab strength that still counts as an open hand. |
| `openPalmMaxPinch` | 0.4 | Highest pinch strength that still counts as an open hand. |
| `palmDownMaxNormalY` | -0.6 | The palm must face down at least this much (-1 is straight down). |
| `grabOn` | 0.95 | Grab strength above this is a fist. |
| `fistReleaseGrab` | 0.5 | A fist that closed the panel must open below this before it can scroll. |
| `pinchOn` | 0.8 | Pinch strength above this starts a pinch. |
| `pinchOff` | 0.5 | Pinch strength below this ends a pinch. |
| `pinchMaxGrab` | 0.7 | A pinch only counts while grab strength is below this, so a fist is not a pinch. |
| `pinchConfirmSeconds` | 0.12 | A pinch must last this long before it presses. |
| `reachXmm` | 60 | Hand travel sideways from the opening spot to the panel's side edge. |
| `reachYmm` | 40 | Hand travel up or down from the opening spot to the panel's top or bottom edge. |
| `smoothing` | 0.35 | 0 to 1. Higher follows the hand faster but shakes more. |
| `zoneXmm` | 160 | How far to each side a hand may be and still count. |
| `zoneZmm` | 160 | How far to the front or back a hand may be and still count. |
| `zoneMinYmm` | 80 | Lowest hand height that counts. |
| `zoneMaxYmm` | 450 | Highest hand height that counts. |
| `scrollEnabled` | true | Set to false to turn off fist scrolling. |
| `scrollGain` | 10 | Wheel units per millimetre of fist travel. 120 is one wheel notch. |

`leapSdkPath` is the folder that holds `LeapC.dll`, if Ultraleap's software is
not installed in the usual place. A change to it applies at the next start.

## Log

LeapDeck writes panel events (opened, closed, pinch, tile, window) and errors
to `%LOCALAPPDATA%\LeapDeck\leapdeck.log`. The file is replaced at each start.
Pointer moves and scrolling are not logged.

## Known gaps

- Windows that run as administrator, such as an elevated terminal, do not
  receive LeapDeck's key presses or scrolling, because LeapDeck runs without
  admin rights.
- The panel always shows on the primary monitor.
- Hands outside the box above the sensor are ignored, including real ones.
- There is no settings screen; edit the JSON file.

## Troubleshooting

**The tray icon is amber ("Not connected").** LeapDeck cannot reach the
tracking service. Check that Ultraleap's tracking software is installed and
its service is running, and that the sensor is plugged in. LeapDeck retries
every 3 seconds, so it connects by itself once the service is up. If the
software is installed in another folder, set `leapSdkPath`. Run `--probe` to
see the connection state and live hand data.

**The panel opens by accident.** Raise `holdToOpenSeconds` or lower
`stillSpeedMmPerSecond`.

**The pointer is hard to control.** Raise `reachXmm` and `reachYmm` for a
slower pointer, or lower `smoothing` for a steadier one.

## License

MIT. See [LICENSE](LICENSE).
