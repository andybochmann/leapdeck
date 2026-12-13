using LeapDeck.Core.Settings;

namespace LeapDeck.Core.Tests;

public class SettingsParserTests
{
    private const string OneDefaultTile = """{ "label": "Copy", "keys": "Ctrl+C" }""";

    private static string WithDefaultSet(string tiles, string extra = "") =>
        $$"""{ {{extra}} "tileSets": { "default": [ {{tiles}} ] } }""";

    private static AppSettings ParseOk(string json)
    {
        var result = SettingsParser.Parse(json);
        return Assert.IsType<SettingsResult.Ok>(result).Settings;
    }

    private static string ParseInvalid(string json)
    {
        var result = SettingsParser.Parse(json);
        return Assert.IsType<SettingsResult.Invalid>(result).Error;
    }

    [Fact]
    public void DefaultJson_IsValid()
    {
        var settings = ParseOk(DefaultSettings.Json);
        Assert.Equal(8, settings.TilesFor(null).Count);
    }

    [Fact]
    public void MissingGestures_UsesDefaults()
    {
        var settings = ParseOk(WithDefaultSet(OneDefaultTile));
        Assert.Equal(0.5, settings.Gestures.HoldToOpenSeconds);
    }

    [Fact]
    public void GestureOverride_Applies()
    {
        var settings = ParseOk(WithDefaultSet(OneDefaultTile, """ "gestures": { "reachXmm": 45 }, """));
        Assert.Equal(45, settings.Gestures.ReachXMm);
        Assert.Equal(40, settings.Gestures.ReachYMm);
    }

    [Fact]
    public void Tile_WithKeysAndLaunch_IsInvalid()
    {
        var error = ParseInvalid(WithDefaultSet("""{ "label": "Both", "keys": "Ctrl+C", "launch": "notepad.exe" }"""));
        Assert.Contains("Both", error);
    }

    [Fact]
    public void Tile_WithNeither_IsInvalid()
    {
        var error = ParseInvalid(WithDefaultSet("""{ "label": "Empty" }"""));
        Assert.Contains("Empty", error);
    }

    [Fact]
    public void Tile_UnknownKey_IsInvalid()
    {
        var error = ParseInvalid(WithDefaultSet("""{ "label": "Fruit", "keys": "Ctrl+Banana" }"""));
        Assert.Contains("Fruit", error);
        Assert.Contains("Banana", error);
    }

    [Fact]
    public void MoreThanEightTiles_IsInvalid()
    {
        var nine = string.Join(", ", Enumerable.Repeat(OneDefaultTile, 9));
        var json = $$"""{ "tileSets": { "default": [ {{OneDefaultTile}} ], "chrome.exe": [ {{nine}} ] } }""";
        Assert.Contains("chrome.exe", ParseInvalid(json));
    }

    [Fact]
    public void MissingDefaultSet_IsInvalid()
    {
        var error = ParseInvalid($$"""{ "tileSets": { "chrome.exe": [ {{OneDefaultTile}} ] } }""");
        Assert.Contains("default", error);
    }

    [Fact]
    public void BrokenJson_IsInvalid()
    {
        ParseInvalid("{ \"tileSets\": ");
    }

    [Fact]
    public void CommentsAndTrailingCommas_AreAllowed()
    {
        const string json = """
            {
              // the shortcuts
              "tileSets": {
                "default": [ { "label": "Copy", "keys": "Ctrl+C" }, ],
              },
            }
            """;
        Assert.Single(ParseOk(json).TilesFor(null));
    }

    [Fact]
    public void TilesFor_MatchesProcessCaseInsensitively()
    {
        var settings = ParseOk(DefaultSettings.Json);
        var chrome = settings.TilesFor("Chrome.EXE");
        Assert.Equal(settings.TileSets["chrome.exe"], chrome);
    }

    [Fact]
    public void TilesFor_UnknownOrNullProcess_FallsBackToDefault()
    {
        var settings = ParseOk(DefaultSettings.Json);
        Assert.Equal(settings.TileSets["default"], settings.TilesFor("unknown.exe"));
        Assert.Equal(settings.TileSets["default"], settings.TilesFor(null));
    }

    [Fact]
    public void LaunchTile_KeepsArguments()
    {
        var settings = ParseOk(WithDefaultSet("""{ "label": "Notes", "launch": "notepad.exe", "args": "a.txt" }"""));
        var tile = Assert.Single(settings.TilesFor(null));
        Assert.Equal(new TileAction.Launch("notepad.exe", "a.txt"), tile.Action);
    }
}
