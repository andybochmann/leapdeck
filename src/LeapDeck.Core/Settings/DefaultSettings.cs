namespace LeapDeck.Core.Settings;

public static class DefaultSettings
{
    public const string Json = """
        {
          // Gesture thresholds. Remove a line to use its default.
          "gestures": {
            "holdToOpenSeconds": 0.5,
            "stillSpeedMmPerSecond": 90,
            "reopenCooldownSeconds": 1.5,
            "handLostSeconds": 0.5,
            "openPalmMaxGrab": 0.3,
            "openPalmMaxPinch": 0.4,
            "palmDownMaxNormalY": -0.6,
            "grabOn": 0.95,
            "fistReleaseGrab": 0.5,
            "pinchOn": 0.8,
            "pinchOff": 0.5,
            "pinchMaxGrab": 0.7,
            "pinchConfirmSeconds": 0.12,
            "reachXmm": 60,
            "reachYmm": 40,
            "smoothing": 0.35,
            "zoneXmm": 160,
            "zoneZmm": 160,
            "zoneMinYmm": 80,
            "zoneMaxYmm": 450,
            "scrollEnabled": true,
            "scrollGain": 10
          },

          // Up to 8 tiles per set. A tile has "keys" or "launch" (with optional "args").
          // Sets are chosen by the foreground app's process name; "default" covers every other app.
          "tileSets": {
            "default": [
              { "label": "Screenshot", "keys": "Win+Shift+S" },
              { "label": "Task view", "keys": "Win+Tab" },
              { "label": "Show desktop", "keys": "Win+D" },
              { "label": "Copy", "keys": "Ctrl+C" },
              { "label": "Paste", "keys": "Ctrl+V" },
              { "label": "Undo", "keys": "Ctrl+Z" },
              { "label": "Previous tab", "keys": "Ctrl+Shift+Tab" },
              { "label": "Next tab", "keys": "Ctrl+Tab" }
            ],
            "chrome.exe": [
              { "label": "Previous tab", "keys": "Ctrl+Shift+Tab" },
              { "label": "Next tab", "keys": "Ctrl+Tab" },
              { "label": "Reopen tab", "keys": "Ctrl+Shift+T" },
              { "label": "Close tab", "keys": "Ctrl+W" },
              { "label": "Back", "keys": "Alt+Left" },
              { "label": "Forward", "keys": "Alt+Right" },
              { "label": "Reload", "keys": "F5" },
              { "label": "Notepad", "launch": "notepad.exe" }
            ],
            "Code.exe": [
              { "label": "Command palette", "keys": "Ctrl+Shift+P" },
              { "label": "Quick open", "keys": "Ctrl+P" },
              { "label": "Toggle sidebar", "keys": "Ctrl+B" },
              { "label": "Save", "keys": "Ctrl+S" },
              { "label": "Undo", "keys": "Ctrl+Z" },
              { "label": "Find", "keys": "Ctrl+F" },
              { "label": "Previous editor", "keys": "Ctrl+PageUp" },
              { "label": "Next editor", "keys": "Ctrl+PageDown" }
            ]
          },

          // Folder that holds LeapC.dll, if Ultraleap is not installed in the usual place.
          "leapSdkPath": null
        }
        """;
}
