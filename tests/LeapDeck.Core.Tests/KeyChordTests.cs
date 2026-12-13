using LeapDeck.Core.Overlay;
using LeapDeck.Core.Settings;

namespace LeapDeck.Core.Tests;

public class KeyChordTests
{
    [Fact]
    public void Parses_CtrlShiftT()
    {
        var chord = KeyChord.TryParse("Ctrl+Shift+T", out var error);
        Assert.Null(error);
        Assert.Equal([0x11, 0x10, 0x54], chord!.VirtualKeys);
    }

    [Fact]
    public void Parses_WinTab_CaseInsensitive()
    {
        var chord = KeyChord.TryParse("win+TAB", out _);
        Assert.Equal([0x5B, 0x09], chord!.VirtualKeys);
    }

    [Fact]
    public void Parses_MediaKey()
    {
        var chord = KeyChord.TryParse("MediaPlayPause", out _);
        Assert.Equal([0xB3], chord!.VirtualKeys);
    }

    [Theory]
    [InlineData(MediaCommand.Previous, "MediaPrevious")]
    [InlineData(MediaCommand.PlayPause, "MediaPlayPause")]
    [InlineData(MediaCommand.Next, "MediaNext")]
    public void ForMedia_SendsTheNamedMediaKey(MediaCommand command, string keyName)
    {
        Assert.Equal(KeyChord.TryParse(keyName, out _)!.VirtualKeys, KeyChord.ForMedia(command).VirtualKeys);
    }

    [Fact]
    public void Rejects_UnknownKey()
    {
        var chord = KeyChord.TryParse("Ctrl+Banana", out var error);
        Assert.Null(chord);
        Assert.Contains("Banana", error);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Ctrl+")]
    public void Rejects_Empty(string text)
    {
        var chord = KeyChord.TryParse(text, out var error);
        Assert.Null(chord);
        Assert.False(string.IsNullOrEmpty(error));
    }
}
