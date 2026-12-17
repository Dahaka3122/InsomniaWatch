using InsomniaWatch.Core.Parsing;

namespace InsomniaWatch.Tests;

public sealed class LastWakeParserTests
{
    [Fact]
    public void Parse_ZeroWakeHistory_ParsesZeroCount()
    {
        const string output = "Wake History Count - 0\r\n";

        var snapshot = LastWakeParser.Parse(output, exitCode: 0);

        Assert.Null(snapshot.ErrorMessage);
        Assert.Equal(0, snapshot.WakeHistoryCount);
        Assert.Equal(0, snapshot.WakeSourceCount);
        Assert.Empty(snapshot.Sources);
    }

    [Fact]
    public void Parse_DeviceWakeSource_ParsesAllMetadataFields()
    {
        const string output = """
            Wake History Count - 1
            Wake History [0]
              Wake Source Count - 1
              Wake Source [0]
                Type: Device
                Instance Path: PCI\VEN_8086&DEV_7AE0&SUBSYS_7D251462&REV_11\3&11583659&0&A0
                Friendly Name: Intel(R) USB 3.20 eXtensible Host Controller - 1.20 (Microsoft)
                Description: USB xHCI Compliant Host Controller
                Manufacturer: Generic USB xHCI Host Controller
            """;

        var snapshot = LastWakeParser.Parse(output, exitCode: 0);

        Assert.Equal(1, snapshot.WakeHistoryCount);
        Assert.Equal(1, snapshot.WakeSourceCount);
        var source = Assert.Single(snapshot.Sources);
        Assert.Equal("Device", source.Type);
        Assert.Equal(@"PCI\VEN_8086&DEV_7AE0&SUBSYS_7D251462&REV_11\3&11583659&0&A0", source.InstancePath);
        Assert.Equal("Intel(R) USB 3.20 eXtensible Host Controller - 1.20 (Microsoft)", source.FriendlyName);
        Assert.Equal("USB xHCI Compliant Host Controller", source.Description);
        Assert.Equal("Generic USB xHCI Host Controller", source.Manufacturer);
    }

    [Fact]
    public void Parse_FixedFeaturePowerButton_CapturesExtraLineAsDisplayName()
    {
        const string output = """
            Wake History Count - 1
            Wake History [0]
              Wake Source Count - 1
              Wake Source [0]
                Type: Fixed Feature
                Power Button
            """;

        var snapshot = LastWakeParser.Parse(output, exitCode: 0);

        var source = Assert.Single(snapshot.Sources);
        Assert.Equal("Fixed Feature", source.Type);
        Assert.Equal(["Power Button"], source.ExtraLines);
        Assert.Equal("Power Button", source.DisplayName);
    }

    [Fact]
    public void Parse_UnknownWakeSourceCountZero_ParsesCountsWithEmptySources()
    {
        const string output = """
            Wake History Count - 1
            Wake History [0]
              Wake Source Count - 0
            """;

        var snapshot = LastWakeParser.Parse(output, exitCode: 0);

        Assert.Equal(1, snapshot.WakeHistoryCount);
        Assert.Equal(0, snapshot.WakeSourceCount);
        Assert.Empty(snapshot.Sources);
    }

    [Fact]
    public void Parse_PolishWakeSource_ParsesLocalizedLabels()
    {
        const string output = """
            Liczba historii wznawiania - 1
            Historia wznawiania [0]
              Liczba źródeł wznawiania - 1
              Źródło wznawiania [0]
                Typ: Urządzenie
                Ścieżka wystąpienia: HID\VID_046D&PID_C548\7&1234
                Przyjazna nazwa: Klawiatura bezprzewodowa
                Opis: Urządzenie klawiatury HID
                Producent: Logitech
            """;

        var snapshot = LastWakeParser.Parse(output, exitCode: 0);

        Assert.Equal(1, snapshot.WakeHistoryCount);
        Assert.Equal(1, snapshot.WakeSourceCount);
        var source = Assert.Single(snapshot.Sources);
        Assert.Equal("Urządzenie", source.Type);
        Assert.Equal("Klawiatura bezprzewodowa", source.FriendlyName);
        Assert.Equal("Logitech", source.Manufacturer);
    }
}
