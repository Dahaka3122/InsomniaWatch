using InsomniaWatch.Core.Models;
using InsomniaWatch.Core.Parsing;

namespace InsomniaWatch.Tests;

public sealed class PowerRequestsParserTests
{
    [Fact]
    public void Parse_NonAdminOutput_SetsRequiresElevation()
    {
        const string output = "This command requires administrator privileges and must be executed from an elevated command prompt.\r\n";

        var snapshot = PowerRequestsParser.Parse(output, exitCode: 1);

        Assert.True(snapshot.RequiresElevation);
        Assert.Null(snapshot.ErrorMessage);
        Assert.Empty(snapshot.Entries);
    }

    [Fact]
    public void Parse_EnglishMultiSectionOutput_ParsesAllEntriesAndReasons()
    {
        const string output = """
            DISPLAY:
            [PROCESS] \Device\HarddiskVolume3\Program Files\Google\Chrome\Application\chrome.exe
            Video Wake Lock

            SYSTEM:
            [DRIVER] Realtek High Definition Audio (HDAUDIO\FUNC_01&VEN_10EC&DEV_0897&SUBSYS_1462EC86&REV_1004\5&1234)
            An audio stream is currently in use.
            [SERVICE] \Device\HarddiskVolume3\Windows\System32\svchost.exe (wuauserv)
            Downloading updates

            AWAYMODE:
            None.

            EXECUTION:
            [PROCESS] \Device\HarddiskVolume4\Program Files (x86)\Game\launcher.exe
            Background download

            PERFBOOST:
            [DRIVER] Legacy Kernel Caller

            ACTIVELOCKSCREEN:
            None.
            """;

        var snapshot = PowerRequestsParser.Parse(output, exitCode: 0);

        Assert.False(snapshot.RequiresElevation);
        Assert.Null(snapshot.ErrorMessage);
        Assert.Equal(5, snapshot.Entries.Count);

        var chrome = snapshot.Entries[0];
        Assert.Equal(PowerRequestCategory.Display, chrome.Category);
        Assert.Equal(PowerCallerType.Process, chrome.CallerType);
        Assert.Equal("chrome.exe", chrome.OverrideName);
        Assert.Equal(@"\Device\HarddiskVolume3\Program Files\Google\Chrome\Application\chrome.exe", chrome.SecondaryIdentifier);
        Assert.Equal("Video Wake Lock", chrome.Reason);
        Assert.Equal(OverrideRequestFlags.Display, chrome.ToOverrideFlag());

        var audioDriver = snapshot.Entries[1];
        Assert.Equal(PowerRequestCategory.System, audioDriver.Category);
        Assert.Equal(PowerCallerType.Driver, audioDriver.CallerType);
        Assert.Equal("Realtek High Definition Audio", audioDriver.OverrideName);
        Assert.Equal(@"HDAUDIO\FUNC_01&VEN_10EC&DEV_0897&SUBSYS_1462EC86&REV_1004\5&1234", audioDriver.SecondaryIdentifier);
        Assert.Equal("An audio stream is currently in use.", audioDriver.Reason);

        var service = snapshot.Entries[2];
        Assert.Equal(PowerRequestCategory.System, service.Category);
        Assert.Equal(PowerCallerType.Service, service.CallerType);
        Assert.Equal("wuauserv", service.OverrideName);
        Assert.Equal(@"\Device\HarddiskVolume3\Windows\System32\svchost.exe", service.SecondaryIdentifier);
        Assert.Equal("Downloading updates", service.Reason);

        var launcher = snapshot.Entries[3];
        Assert.Equal(PowerRequestCategory.Execution, launcher.Category);
        Assert.Equal("launcher.exe", launcher.OverrideName);
        Assert.False(launcher.IsDirectlyOverridable);

        var perfDriver = snapshot.Entries[4];
        Assert.Equal(PowerRequestCategory.PerfBoost, perfDriver.Category);
        Assert.Equal(PowerCallerType.Driver, perfDriver.CallerType);
        Assert.Equal("Legacy Kernel Caller", perfDriver.OverrideName);
    }

    [Fact]
    public void Parse_PolishOutput_ParsesCategoriesAndBrakMarkers()
    {
        const string output = """
            EKRAN:
            Brak.

            SYSTEM:
            [PROCES] \Device\HarddiskVolume3\Users\User\AppData\Local\Programs\Spotify\Spotify.exe
            Odtwarzanie dźwięku
            [STEROWNIK] USB Audio Device

            TRYB ODDALONY:
            Brak.

            WYKONANIE:
            Brak.

            PERFBOOST:
            Brak.

            AKTYWNY EKRAN BLOKADY:
            Brak.
            """;

        var snapshot = PowerRequestsParser.Parse(output, exitCode: 0);

        Assert.False(snapshot.RequiresElevation);
        Assert.Equal(2, snapshot.Entries.Count);

        Assert.Equal(PowerRequestCategory.System, snapshot.Entries[0].Category);
        Assert.Equal(PowerCallerType.Process, snapshot.Entries[0].CallerType);
        Assert.Equal("Spotify.exe", snapshot.Entries[0].OverrideName);
        Assert.Equal("Odtwarzanie dźwięku", snapshot.Entries[0].Reason);

        Assert.Equal(PowerCallerType.Driver, snapshot.Entries[1].CallerType);
        Assert.Equal("USB Audio Device", snapshot.Entries[1].OverrideName);
    }

    [Theory]
    [InlineData("Błąd 0x5 odmowy dostępu", true)]
    [InlineData("Access denied (0x5)", true)]
    [InlineData("Error 0x57 parameter incorrect", false)]
    [InlineData("Error 0x50 network failure", false)]
    public void Parse_HexErrorCodes_Distinguishes0x5FromLongerHexCodes(string output, bool expectedElevation)
    {
        var snapshot = PowerRequestsParser.Parse(output, exitCode: 1);

        Assert.Equal(expectedElevation, snapshot.RequiresElevation);
        Assert.Empty(snapshot.Entries);
        if (expectedElevation)
        {
            Assert.Null(snapshot.ErrorMessage);
        }
        else
        {
            Assert.NotNull(snapshot.ErrorMessage);
        }
    }

    [Fact]
    public void Parse_ReasonLineWithUnknownBracketTag_PreservesAsReasonInsteadOfUnknownEntry()
    {
        const string output = """
            DISPLAY:
            [PROCESS] \Device\HarddiskVolume3\Apps\player.exe
            [Audio] Playing stream

            SYSTEM:
            None.
            """;

        var snapshot = PowerRequestsParser.Parse(output, exitCode: 0);

        var entry = Assert.Single(snapshot.Entries);
        Assert.Equal(PowerRequestCategory.Display, entry.Category);
        Assert.Equal(PowerCallerType.Process, entry.CallerType);
        Assert.Equal("player.exe", entry.OverrideName);
        Assert.Equal("[Audio] Playing stream", entry.Reason);
    }

    [Fact]
    public void Parse_ReasonEndingWithColon_DoesNotTriggerOrdinalSectionFallback()
    {
        const string output = """
            DISPLAY:
            [PROCESS] \Device\HarddiskVolume3\Apps\updater.exe
            Downloading updates:
            Checking signature

            SYSTEM:
            None.
            """;

        var snapshot = PowerRequestsParser.Parse(output, exitCode: 0);

        var entry = Assert.Single(snapshot.Entries);
        Assert.Equal(PowerRequestCategory.Display, entry.Category);
        Assert.Equal("updater.exe", entry.OverrideName);
        Assert.Equal("Downloading updates: | Checking signature", entry.Reason);
    }

    [Fact]
    public void Parse_DriverParenthetical_SeparatesHardwareIdsOnlyFromVendorNames()
    {
        const string output = """
            SYSTEM:
            [DRIVER] USB Audio Device (Microsoft)
            Active audio endpoint
            [DRIVER] Realtek Audio (PCI\VEN_10EC&DEV_0897)
            An audio stream is currently in use.
            """;

        var snapshot = PowerRequestsParser.Parse(output, exitCode: 0);

        Assert.Equal(2, snapshot.Entries.Count);

        var vendorDriver = snapshot.Entries[0];
        Assert.Equal(PowerCallerType.Driver, vendorDriver.CallerType);
        Assert.Equal("USB Audio Device (Microsoft)", vendorDriver.OverrideName);
        Assert.Null(vendorDriver.SecondaryIdentifier);

        var hardwareDriver = snapshot.Entries[1];
        Assert.Equal(PowerCallerType.Driver, hardwareDriver.CallerType);
        Assert.Equal("Realtek Audio", hardwareDriver.OverrideName);
        Assert.Equal(@"PCI\VEN_10EC&DEV_0897", hardwareDriver.SecondaryIdentifier);
    }

    [Fact]
    public void Parse_AllEmptySectionsOutput_IsRecognizedWithNoEntries()
    {
        const string output = """
            DISPLAY:
            None.

            SYSTEM:
            None.

            AWAYMODE:
            None.

            EXECUTION:
            None.

            PERFBOOST:
            None.

            ACTIVELOCKSCREEN:
            None.
            """;

        var snapshot = PowerRequestsParser.Parse(output, exitCode: 0);

        Assert.False(snapshot.RequiresElevation);
        Assert.Null(snapshot.ErrorMessage);
        Assert.False(snapshot.UnrecognizedOutput);
        Assert.Empty(snapshot.Entries);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \r\n\t  ")]
    public void Parse_EmptyOrWhitespaceOutputWithExitZero_SetsUnrecognizedOutput(string output)
    {
        var snapshot = PowerRequestsParser.Parse(output, exitCode: 0);

        Assert.False(snapshot.RequiresElevation);
        Assert.Null(snapshot.ErrorMessage);
        Assert.True(snapshot.UnrecognizedOutput);
        Assert.Empty(snapshot.Entries);
    }

    [Theory]
    [InlineData("Unexpected status message\r\n")]
    [InlineData("Error:\r\nSomething went wrong.\r\n")]
    [InlineData("DISPLAY:\r\n")]
    [InlineData("DISPLAY:\r\nNinguno.\r\n")]
    public void Parse_UnsupportedFormatWithExitZero_SetsUnrecognizedOutput(string output)
    {
        var snapshot = PowerRequestsParser.Parse(output, exitCode: 0);

        Assert.False(snapshot.RequiresElevation);
        Assert.Null(snapshot.ErrorMessage);
        Assert.True(snapshot.UnrecognizedOutput);
        Assert.Empty(snapshot.Entries);
    }

    [Fact]
    public void Parse_PartiallyRecognizedOutput_PreservesParsedEntriesAndSetsUnrecognizedOutput()
    {
        const string output = """
            DISPLAY:
            [PROCESS] \Device\HarddiskVolume3\Apps\chrome.exe
            Video Wake Lock

            SYSTEM:
            [PROZESS] \Device\HarddiskVolume3\Apps\spotify.exe
            """;

        var snapshot = PowerRequestsParser.Parse(output, exitCode: 0);

        Assert.False(snapshot.RequiresElevation);
        Assert.Null(snapshot.ErrorMessage);
        Assert.True(snapshot.UnrecognizedOutput);

        var entry = Assert.Single(snapshot.Entries);
        Assert.Equal(PowerRequestCategory.Display, entry.Category);
        Assert.Equal("chrome.exe", entry.OverrideName);
    }
}
