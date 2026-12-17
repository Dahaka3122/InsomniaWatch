using InsomniaWatch.Core.Models;
using InsomniaWatch.Core.Parsing;

namespace InsomniaWatch.Tests;

public sealed class RequestsOverrideParserTests
{
    [Fact]
    public void Parse_EmptySections_ReturnsEmptyEntriesWithoutError()
    {
        const string output = """
            [SERVICE]

            [PROCESS]

            [DRIVER]

            """;

        var snapshot = RequestsOverrideParser.Parse(output, exitCode: 0);

        Assert.Null(snapshot.ErrorMessage);
        Assert.Empty(snapshot.Entries);
    }

    [Fact]
    public void Parse_PopulatedSectionsIncludingSpacesInDriverName_ParsesCorrectly()
    {
        const string output = """
            [SERVICE]
            wuauserv SYSTEM

            [PROCESS]
            chrome.exe DISPLAY SYSTEM
            spotify.exe SYSTEM AWAYMODE

            [DRIVER]
            Realtek High Definition Audio SYSTEM DISPLAY
            Legacy Kernel Caller SYSTEM
            """;

        var snapshot = RequestsOverrideParser.Parse(output, exitCode: 0);

        Assert.Null(snapshot.ErrorMessage);
        Assert.Equal(5, snapshot.Entries.Count);

        Assert.Equal(new PowerOverrideEntry(PowerCallerType.Service, "wuauserv", OverrideRequestFlags.System), snapshot.Entries[0]);
        Assert.Equal(new PowerOverrideEntry(PowerCallerType.Process, "chrome.exe", OverrideRequestFlags.Display | OverrideRequestFlags.System), snapshot.Entries[1]);
        Assert.Equal(new PowerOverrideEntry(PowerCallerType.Process, "spotify.exe", OverrideRequestFlags.System | OverrideRequestFlags.AwayMode), snapshot.Entries[2]);
        Assert.Equal(new PowerOverrideEntry(PowerCallerType.Driver, "Realtek High Definition Audio", OverrideRequestFlags.System | OverrideRequestFlags.Display), snapshot.Entries[3]);
        Assert.Equal(new PowerOverrideEntry(PowerCallerType.Driver, "Legacy Kernel Caller", OverrideRequestFlags.System), snapshot.Entries[4]);
    }

    [Theory]
    [InlineData("My Audio System SYSTEM", "My Audio System", OverrideRequestFlags.System)]
    [InlineData("Virtual Display DISPLAY", "Virtual Display", OverrideRequestFlags.Display)]
    [InlineData("My display SYSTEM", "My display", OverrideRequestFlags.System)]
    [InlineData("System Monitor SYSTEM SYSTEM", "System Monitor SYSTEM", OverrideRequestFlags.System)]
    [InlineData("SYSTEM SYSTEM", "SYSTEM", OverrideRequestFlags.System)]
    public void Parse_TargetNamesContainingFlagKeywordsAndDuplicates_PreservesTargetName(
        string line,
        string expectedName,
        OverrideRequestFlags expectedFlags)
    {
        string output = $"""
            [DRIVER]
            {line}
            """;

        var snapshot = RequestsOverrideParser.Parse(output, exitCode: 0);

        var entry = Assert.Single(snapshot.Entries);
        Assert.Equal(PowerCallerType.Driver, entry.CallerType);
        Assert.Equal(expectedName, entry.Name);
        Assert.Equal(expectedFlags, entry.Flags);
    }
}
