using InsomniaWatch.Core.Commands;
using InsomniaWatch.Core.Localization;
using InsomniaWatch.Core.Models;

namespace InsomniaWatch.Tests;

public sealed class PowerCfgCommandBuilderTests
{
    [Fact]
    public void BuildSetOverrideArguments_ProcessWithMultipleFlags_BuildsExpectedList()
    {
        var args = PowerCfgCommandBuilder.BuildSetOverrideArguments(
            PowerCallerType.Process,
            "  chrome.exe ",
            OverrideRequestFlags.Display | OverrideRequestFlags.System);

        Assert.Equal(["/requestsoverride", "PROCESS", "chrome.exe", "DISPLAY", "SYSTEM"], args);
        Assert.Equal("powercfg /requestsoverride PROCESS chrome.exe DISPLAY SYSTEM", PowerCfgCommandBuilder.FormatCommandForDisplay(args));
    }

    [Fact]
    public void BuildSetOverrideArguments_DriverWithSpaces_QuotesTargetInDisplayCommand()
    {
        var args = PowerCfgCommandBuilder.BuildSetOverrideArguments(
            PowerCallerType.Driver,
            "Realtek High Definition Audio",
            OverrideRequestFlags.System | OverrideRequestFlags.AwayMode);

        Assert.Equal(["/requestsoverride", "DRIVER", "Realtek High Definition Audio", "SYSTEM", "AWAYMODE"], args);
        Assert.Equal(
            "powercfg /requestsoverride DRIVER \"Realtek High Definition Audio\" SYSTEM AWAYMODE",
            PowerCfgCommandBuilder.FormatCommandForDisplay(args));
    }

    [Fact]
    public void BuildRemoveOverrideArguments_Service_OmitsRequestFlags()
    {
        var args = PowerCfgCommandBuilder.BuildRemoveOverrideArguments(PowerCallerType.Service, "wuauserv");

        Assert.Equal(["/requestsoverride", "SERVICE", "wuauserv"], args);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("bad\"name.exe")]
    [InlineData("bad\nname.exe")]
    [InlineData("bad\rname.exe")]
    [InlineData("bad\0name.exe")]
    public void BuildSetOverrideArguments_InvalidName_ThrowsArgumentException(string invalidName)
    {
        Assert.Throws<ArgumentException>(() =>
            PowerCfgCommandBuilder.BuildSetOverrideArguments(
                PowerCallerType.Process,
                invalidName,
                OverrideRequestFlags.System));
    }

    [Fact]
    public void BuildSetOverrideArguments_UnknownCallerTypeOrEmptyFlags_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() =>
            PowerCfgCommandBuilder.BuildSetOverrideArguments(
                PowerCallerType.Unknown,
                "app.exe",
                OverrideRequestFlags.System));

        Assert.Throws<ArgumentException>(() =>
            PowerCfgCommandBuilder.BuildSetOverrideArguments(
                PowerCallerType.Process,
                "app.exe",
                OverrideRequestFlags.None));
    }

    [Theory]
    [InlineData(@"My Driver\", "\"My Driver\\\\\"")]
    [InlineData(@"My Driver\\", "\"My Driver\\\\\\\\\"")]
    [InlineData("", "\"\"")]
    [InlineData("a\"b\\c", "\"a\\\"b\\c\"")]
    [InlineData("plain.exe", "plain.exe")]
    public void FormatArgumentsForShellExecute_QuotesBackslashesQuotesAndEmptyArgsCorrectly(string arg, string expectedToken)
    {
        var result = PowerCfgCommandBuilder.FormatArgumentsForShellExecute(["/requestsoverride", "DRIVER", arg, "SYSTEM"]);

        Assert.Equal($"/requestsoverride DRIVER {expectedToken} SYSTEM", result);
    }

    [Theory]
    [InlineData("bad\tname.exe")]
    [InlineData("bad\x01name.exe")]
    [InlineData("bad\x1Fname.exe")]
    public void BuildArguments_ControlCharacters_RejectsInBothSetAndRemove(string invalidName)
    {
        bool ok = PowerCfgCommandBuilder.TryBuildSetOverrideArguments(
            PowerCallerType.Process,
            invalidName,
            OverrideRequestFlags.System,
            out _,
            out var error);

        Assert.False(ok);
        Assert.Equal(OverrideValidationError.InvalidCharacters, error);
        Assert.Throws<ArgumentException>(() => PowerCfgCommandBuilder.BuildSetOverrideArguments(
            PowerCallerType.Process,
            invalidName,
            OverrideRequestFlags.System));
        Assert.Throws<ArgumentException>(() => PowerCfgCommandBuilder.BuildRemoveOverrideArguments(
            PowerCallerType.Process,
            invalidName));
    }

    [Fact]
    public void BuildSetOverrideArguments_EnglishValidationErrors_MatchEnglishAppStrings()
    {
        var emptyEx = Assert.Throws<ArgumentException>(() => PowerCfgCommandBuilder.BuildSetOverrideArguments(
            PowerCallerType.Process, " ", OverrideRequestFlags.System, AppLanguage.English));
        Assert.StartsWith(AppStrings.English.ValidationErrorMessage(OverrideValidationError.EmptyName), emptyEx.Message);

        var charsEx = Assert.Throws<ArgumentException>(() => PowerCfgCommandBuilder.BuildSetOverrideArguments(
            PowerCallerType.Process, "bad\tname.exe", OverrideRequestFlags.System, AppLanguage.English));
        Assert.StartsWith(AppStrings.English.ValidationErrorMessage(OverrideValidationError.InvalidCharacters), charsEx.Message);

        var callerEx = Assert.Throws<ArgumentException>(() => PowerCfgCommandBuilder.BuildSetOverrideArguments(
            PowerCallerType.Unknown, "app.exe", OverrideRequestFlags.System, AppLanguage.English));
        Assert.StartsWith(AppStrings.English.ValidationErrorMessage(OverrideValidationError.InvalidCallerType), callerEx.Message);

        var flagsEx = Assert.Throws<ArgumentException>(() => PowerCfgCommandBuilder.BuildSetOverrideArguments(
            PowerCallerType.Process, "app.exe", OverrideRequestFlags.None, AppLanguage.English));
        Assert.StartsWith(AppStrings.English.ValidationErrorMessage(OverrideValidationError.MissingFlags), flagsEx.Message);
    }
}
