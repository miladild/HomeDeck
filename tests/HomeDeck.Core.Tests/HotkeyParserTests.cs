using HomeDeck.Core.Devices.Input;

namespace HomeDeck.Core.Tests;

public class HotkeyParserTests
{
    [Fact]
    public void Parses_single_main_key()
    {
        var (modifiers, mainKey) = HotkeyParser.Parse("F5");
        Assert.Empty(modifiers);
        Assert.Equal(VirtualKey.F5, mainKey);
    }

    [Fact]
    public void Parses_ctrl_shift_letter()
    {
        var (modifiers, mainKey) = HotkeyParser.Parse("Ctrl+Shift+M");
        Assert.Equal(new[] { VirtualKey.Control, VirtualKey.Shift }, modifiers);
        Assert.Equal(VirtualKey.M, mainKey);
    }

    [Fact]
    public void Parses_win_l()
    {
        var (modifiers, mainKey) = HotkeyParser.Parse("Win+L");
        Assert.Single(modifiers, VirtualKey.LWin);
        Assert.Equal(VirtualKey.L, mainKey);
    }

    [Fact]
    public void Is_case_insensitive()
    {
        var (_, mainKey) = HotkeyParser.Parse("ctrl+ALT+space");
        Assert.Equal(VirtualKey.Space, mainKey);
    }

    [Fact]
    public void Throws_on_unknown_token()
    {
        Assert.Throws<FormatException>(() => HotkeyParser.Parse("Ctrl+UnknownThing"));
    }

    [Theory]
    [InlineData("Ctrl+10")]
    [InlineData("Ctrl+-1")]
    [InlineData("Ctrl+999")]
    [InlineData("Ctrl+65")]
    [InlineData("Ctrl+A,B")]
    public void Throws_on_numeric_or_undefined_token(string hotkey)
    {
        Assert.Throws<FormatException>(() => HotkeyParser.Parse(hotkey));
    }

    [Theory]
    [InlineData("Ctrl+A+B")]
    [InlineData("F5+Enter")]
    public void Throws_on_second_main_key(string hotkey)
    {
        Assert.Throws<FormatException>(() => HotkeyParser.Parse(hotkey));
    }

    [Fact]
    public void Parses_key_by_enum_name()
    {
        var (_, mainKey) = HotkeyParser.Parse("mediaplaypause");
        Assert.Equal(VirtualKey.MediaPlayPause, mainKey);
    }
}
