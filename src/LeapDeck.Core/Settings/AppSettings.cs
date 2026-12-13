using LeapDeck.Core.Gestures;

namespace LeapDeck.Core.Settings;

public abstract record TileAction
{
    private TileAction() { }

    public sealed record Keys(KeyChord Chord) : TileAction;
    public sealed record Launch(string Target, string? Arguments) : TileAction;
}

public sealed record TileDefinition(string Label, TileAction Action);

public sealed record AppSettings(GestureSettings Gestures,
                                 IReadOnlyDictionary<string, IReadOnlyList<TileDefinition>> TileSets,
                                 string? LeapSdkPath)
{
    public const int MaxTilesPerSet = 8;
    public const string DefaultSetName = "default";

    /// <summary>Case-insensitive on the process file name; falls back to "default".</summary>
    public IReadOnlyList<TileDefinition> TilesFor(string? processName)
    {
        var match = TileSets.FirstOrDefault(set => string.Equals(set.Key, processName, StringComparison.OrdinalIgnoreCase));
        return match.Value ?? TileSets.GetValueOrDefault(DefaultSetName) ?? [];
    }
}
