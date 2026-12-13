using LeapDeck.Core.Overlay;

namespace LeapDeck.Core.Settings;

public sealed record KeyChord(IReadOnlyList<ushort> VirtualKeys)
{
    private static readonly HashSet<ushort> Modifiers = [0x11, 0x10, 0x12, 0x5B];

    private static readonly Dictionary<string, ushort> Names = BuildNames();

    /// <summary>Parses names joined by "+", such as "Ctrl+Shift+T". Modifiers come first in the result.</summary>
    public static KeyChord? TryParse(string text, out string? error)
    {
        var keys = new List<ushort>();
        foreach (var part in text.Split('+'))
        {
            var name = part.Trim();
            if (name.Length == 0)
            {
                error = $"The key combination \"{text}\" has an empty key name.";
                return null;
            }
            if (!Names.TryGetValue(name, out var key))
            {
                error = $"Unknown key \"{name}\" in \"{text}\".";
                return null;
            }
            keys.Add(key);
        }
        error = null;
        return new KeyChord([.. keys.OrderBy(k => Modifiers.Contains(k) ? 0 : 1)]);
    }

    public static KeyChord ForMedia(MediaCommand command) => new([Names[command switch
    {
        MediaCommand.Previous => "MediaPrevious",
        MediaCommand.Next => "MediaNext",
        _ => "MediaPlayPause",
    }]]);

    private static Dictionary<string, ushort> BuildNames()
    {
        var names = new Dictionary<string, ushort>(StringComparer.OrdinalIgnoreCase)
        {
            ["Ctrl"] = 0x11, ["Shift"] = 0x10, ["Alt"] = 0x12, ["Win"] = 0x5B,
            ["Tab"] = 0x09, ["Enter"] = 0x0D, ["Esc"] = 0x1B, ["Space"] = 0x20,
            ["Backspace"] = 0x08, ["Delete"] = 0x2E, ["Insert"] = 0x2D,
            ["Home"] = 0x24, ["End"] = 0x23, ["PageUp"] = 0x21, ["PageDown"] = 0x22,
            ["Left"] = 0x25, ["Up"] = 0x26, ["Right"] = 0x27, ["Down"] = 0x28,
            ["PrintScreen"] = 0x2C, ["Plus"] = 0xBB, ["Minus"] = 0xBD, ["Comma"] = 0xBC, ["Period"] = 0xBE,
            ["MediaPlayPause"] = 0xB3, ["MediaNext"] = 0xB0, ["MediaPrevious"] = 0xB1,
            ["VolumeMute"] = 0xAD, ["VolumeDown"] = 0xAE, ["VolumeUp"] = 0xAF,
        };
        for (var c = 'A'; c <= 'Z'; c++)
            names[c.ToString()] = c;
        for (var c = '0'; c <= '9'; c++)
            names[c.ToString()] = c;
        for (var n = 1; n <= 24; n++)
            names[$"F{n}"] = (ushort)(0x70 + n - 1);
        return names;
    }
}
