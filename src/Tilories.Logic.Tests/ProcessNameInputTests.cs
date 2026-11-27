using Tilories.Logic;
using Xunit;

namespace Tilories.Logic.Tests;

public class ProcessNameInputTests
{
    [Theory]
    [InlineData("Chrome", "chrome.exe")]
    [InlineData("  NOTEPAD.EXE ", "notepad.exe")]
    [InlineData("a.exe", "a.exe")]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    [InlineData(".exe", null)]
    public void Normalize(string? input, string? expected) =>
        Assert.Equal(expected, ProcessNameInput.Normalize(input));

    [Theory]
    [InlineData("", true, null)]
    [InlineData(" 300 ", true, 300)]
    [InlineData("abc", false, null)]
    [InlineData("-5", false, null)]
    public void TryParseDelay(string text, bool ok, int? expected)
    {
        Assert.Equal(ok, ProcessNameInput.TryParseDelay(text, out var v));
        Assert.Equal(expected, v);
    }
}
