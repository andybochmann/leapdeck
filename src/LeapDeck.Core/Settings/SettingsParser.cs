using System.Text.Json;
using LeapDeck.Core.Gestures;

namespace LeapDeck.Core.Settings;

public abstract record SettingsResult
{
    private SettingsResult() { }

    public sealed record Ok(AppSettings Settings) : SettingsResult;
    public sealed record Invalid(string Error) : SettingsResult;
}

public static class SettingsParser
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private sealed record SettingsFile(GestureSettings? Gestures,
                                       Dictionary<string, List<TileFile?>?>? TileSets,
                                       string? LeapSdkPath);

    private sealed record TileFile(string? Label, string? Keys, string? Launch, string? Args);

    public static SettingsResult Parse(string json)
    {
        SettingsFile? file;
        try
        {
            file = JsonSerializer.Deserialize<SettingsFile>(json, Options);
        }
        catch (JsonException ex)
        {
            return new SettingsResult.Invalid($"The settings file is not valid JSON: {ex.Message}");
        }
        if (file?.TileSets is null)
            return new SettingsResult.Invalid("The settings file has no \"tileSets\".");
        return ParseTileSets(file.TileSets) switch
        {
            (null, var sets) => new SettingsResult.Ok(new AppSettings(file.Gestures ?? new GestureSettings(), sets, file.LeapSdkPath)),
            (var error, _) => new SettingsResult.Invalid(error),
        };
    }

    private static (string? Error, IReadOnlyDictionary<string, IReadOnlyList<TileDefinition>> Sets) ParseTileSets(
        Dictionary<string, List<TileFile?>?> files)
    {
        if (!files.Keys.Any(name => string.Equals(name, AppSettings.DefaultSetName, StringComparison.OrdinalIgnoreCase)))
            return ($"There is no \"{AppSettings.DefaultSetName}\" tile set.", Empty);
        var sets = new Dictionary<string, IReadOnlyList<TileDefinition>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, tiles) in files)
        {
            var (error, parsed) = ParseTileSet(name, tiles ?? []);
            if (error is not null)
                return (error, Empty);
            if (!sets.TryAdd(name, parsed))
                return ($"The tile set \"{name}\" appears twice.", Empty);
        }
        return (null, sets);
    }

    private static (string? Error, IReadOnlyList<TileDefinition> Tiles) ParseTileSet(string setName, List<TileFile?> files)
    {
        if (files.Count > AppSettings.MaxTilesPerSet)
            return ($"The tile set \"{setName}\" has {files.Count} tiles; the most is {AppSettings.MaxTilesPerSet}.", []);
        var tiles = new List<TileDefinition>();
        foreach (var file in files)
        {
            var (error, tile) = ParseTile(setName, file);
            if (tile is null)
                return (error, []);
            tiles.Add(tile);
        }
        return (null, tiles);
    }

    private static (string? Error, TileDefinition? Tile) ParseTile(string setName, TileFile? file)
    {
        if (string.IsNullOrWhiteSpace(file?.Label))
            return ($"A tile in the set \"{setName}\" has no label.", null);
        var where = $"The tile \"{file.Label}\" in the set \"{setName}\"";
        return (file.Keys, file.Launch) switch
        {
            (not null, not null) => ($"{where} has both \"keys\" and \"launch\"; use one.", null),
            (null, null) => ($"{where} needs \"keys\" or \"launch\".", null),
            (null, var launch) => (null, new TileDefinition(file.Label, new TileAction.Launch(launch, file.Args))),
            (var keys, _) => KeyChord.TryParse(keys, out var error) is { } chord
                ? (null, new TileDefinition(file.Label, new TileAction.Keys(chord)))
                : ($"{where}: {error}", null),
        };
    }

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<TileDefinition>> Empty =
        new Dictionary<string, IReadOnlyList<TileDefinition>>();
}
