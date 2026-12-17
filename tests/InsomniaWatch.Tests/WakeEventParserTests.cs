using InsomniaWatch.Core.Localization;
using InsomniaWatch.Core.Parsing;

namespace InsomniaWatch.Tests;

public sealed class WakeEventParserTests
{
    [Fact]
    public void ParseEventXml_PowerTroubleshooterEvent1_ParsesSleepAndWakeTimesAndSource()
    {
        const string xml = """
            <Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'>
              <System>
                <Provider Name='Microsoft-Windows-Power-Troubleshooter' Guid='{cdc05e28-c449-49c6-b9d2-88cf761644df}'/>
                <EventID>1</EventID>
                <TimeCreated SystemTime='2026-12-14T10:15:30.0000000Z'/>
              </System>
              <EventData>
                <Data Name='SleepTime'>2026-12-14T08:00:00.0000000Z</Data>
                <Data Name='WakeTime'>2026-12-14T10:15:29.5000000Z</Data>
                <Data Name='WakeSourceType'>5</Data>
                <Data Name='WakeSourceText'>Intel(R) USB 3.20 eXtensible Host Controller</Data>
              </EventData>
            </Event>
            """;

        var result = WakeEventParser.ParseEventXml(xml);

        Assert.NotNull(result);
        Assert.Equal("Power-Troubleshooter", result.Provider);
        Assert.Equal(1, result.EventId);
        Assert.NotNull(result.SleepTime);
        Assert.Equal("Intel(R) USB 3.20 eXtensible Host Controller", result.SourceSummary);
    }

    [Fact]
    public void ParseEventXml_KernelPower566WakeTransition_ParsesWakeEvent()
    {
        const string xml = """
            <Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'>
              <System>
                <Provider Name='Microsoft-Windows-Kernel-Power' Guid='{331c3b3a-2005-44c2-ac5e-77220c37d6b4}'/>
                <EventID>566</EventID>
                <TimeCreated SystemTime='2026-12-14T16:46:16.2838705Z'/>
              </System>
              <EventData>
                <Data Name='Reason'>32</Data>
                <Data Name='PreviousSessionType'>1</Data>
                <Data Name='PreviousSessionDurationInUs'>399194123</Data>
                <Data Name='NextSessionType'>0</Data>
                <Data Name='MonitorReason'>32</Data>
              </EventData>
            </Event>
            """;

        var result = WakeEventParser.ParseEventXml(xml);

        Assert.NotNull(result);
        Assert.Equal("Kernel-Power", result.Provider);
        Assert.Equal(566, result.EventId);
        Assert.NotNull(result.SleepTime);
        Assert.True(result.WakeTime > result.SleepTime.Value);
        Assert.Contains("Aktywność użytkownika", result.SourceSummary);
    }

    [Fact]
    public void ParseEventXml_KernelPower566SleepEntryTransition_ReturnsNull()
    {
        const string xml = """
            <Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'>
              <System>
                <Provider Name='Microsoft-Windows-Kernel-Power' Guid='{331c3b3a-2005-44c2-ac5e-77220c37d6b4}'/>
                <EventID>566</EventID>
                <TimeCreated SystemTime='2026-12-14T16:39:37.0895928Z'/>
              </System>
              <EventData>
                <Data Name='Reason'>12</Data>
                <Data Name='PreviousSessionType'>0</Data>
                <Data Name='PreviousSessionDurationInUs'>12711192772</Data>
                <Data Name='NextSessionType'>1</Data>
              </EventData>
            </Event>
            """;

        var result = WakeEventParser.ParseEventXml(xml);

        Assert.Null(result);
    }

    [Theory]
    [InlineData("9223372036854775807")]
    [InlineData("999999999999999999")]
    public void ParseEventXml_KernelPower566ExtremeDuration_AvoidsOverflowAndLeavesSleepTimeNull(string durationUs)
    {
        string xml = $"""
            <Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'>
              <System>
                <Provider Name='Microsoft-Windows-Kernel-Power'/>
                <EventID>566</EventID>
                <TimeCreated SystemTime='2026-12-14T16:46:16.2838705Z'/>
              </System>
              <EventData>
                <Data Name='Reason'>32</Data>
                <Data Name='PreviousSessionType'>1</Data>
                <Data Name='PreviousSessionDurationInUs'>{durationUs}</Data>
                <Data Name='NextSessionType'>0</Data>
              </EventData>
            </Event>
            """;

        var result = WakeEventParser.ParseEventXml(xml);

        Assert.NotNull(result);
        Assert.Equal(566, result.EventId);
        Assert.Null(result.SleepTime);
    }

    [Fact]
    public void FormatLocalized_ReFormatsAllWakeEventIdsBetweenPolishAndEnglishWithoutXmlReparse()
    {
        const string ptTextXml = """
            <Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'>
              <System>
                <Provider Name='Microsoft-Windows-Power-Troubleshooter'/>
                <EventID>1</EventID>
                <TimeCreated SystemTime='2026-12-14T10:15:30.0000000Z'/>
              </System>
              <EventData>
                <Data Name='WakeSourceType'>5</Data>
                <Data Name='WakeSourceText'>USB Controller</Data>
              </EventData>
            </Event>
            """;
        const string ptTypeOnlyXml = """
            <Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'>
              <System>
                <Provider Name='Microsoft-Windows-Power-Troubleshooter'/>
                <EventID>1</EventID>
                <TimeCreated SystemTime='2026-12-14T10:15:30.0000000Z'/>
              </System>
              <EventData>
                <Data Name='WakeSourceType'>1</Data>
              </EventData>
            </Event>
            """;
        const string kp566Xml = """
            <Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'>
              <System>
                <Provider Name='Microsoft-Windows-Kernel-Power'/>
                <EventID>566</EventID>
                <TimeCreated SystemTime='2026-12-14T16:46:16.2838705Z'/>
              </System>
              <EventData>
                <Data Name='Reason'>32</Data>
                <Data Name='PreviousSessionType'>1</Data>
                <Data Name='PreviousSessionDurationInUs'>1000000</Data>
                <Data Name='NextSessionType'>0</Data>
              </EventData>
            </Event>
            """;
        const string kp107Xml = """
            <Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'>
              <System>
                <Provider Name='Microsoft-Windows-Kernel-Power'/>
                <EventID>107</EventID>
                <TimeCreated SystemTime='2026-12-14T16:46:16.2838705Z'/>
              </System>
              <EventData>
                <Data Name='TargetState'>6</Data>
                <Data Name='EffectiveState'>4</Data>
              </EventData>
            </Event>
            """;
        const string kp507Xml = """
            <Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'>
              <System>
                <Provider Name='Microsoft-Windows-Kernel-Power'/>
                <EventID>507</EventID>
                <TimeCreated SystemTime='2026-12-14T16:46:16.2838705Z'/>
              </System>
              <EventData>
                <Data Name='Reason'>25</Data>
              </EventData>
            </Event>
            """;

        var ptText = WakeEventParser.ParseEventXml(ptTextXml, AppLanguage.Polish)!;
        var (ptTextPlSum, ptTextPlDet) = ptText.FormatLocalized(AppLanguage.Polish);
        var (ptTextEnSum, ptTextEnDet) = ptText.FormatLocalized(AppLanguage.English);
        Assert.Equal("USB Controller", ptTextPlSum);
        Assert.Equal("USB Controller", ptTextEnSum);
        Assert.Equal(AppStrings.Polish.FormatPowerTroubleshooterDetails(5), ptTextPlDet);
        Assert.Equal(AppStrings.English.FormatPowerTroubleshooterDetails(5), ptTextEnDet);
        Assert.NotEqual(ptTextPlDet, ptTextEnDet);

        var ptType = WakeEventParser.ParseEventXml(ptTypeOnlyXml, AppLanguage.Polish)!;
        var (ptTypePlSum, ptTypePlDet) = ptType.FormatLocalized(AppLanguage.Polish);
        var (ptTypeEnSum, ptTypeEnDet) = ptType.FormatLocalized(AppLanguage.English);
        Assert.Equal(AppStrings.Polish.DescribePowerTroubleshooterSourceType(1), ptTypePlSum);
        Assert.Equal(AppStrings.English.DescribePowerTroubleshooterSourceType(1), ptTypeEnSum);
        Assert.Equal(AppStrings.Polish.FormatPowerTroubleshooterDetails(1), ptTypePlDet);
        Assert.Equal(AppStrings.English.FormatPowerTroubleshooterDetails(1), ptTypeEnDet);
        Assert.NotEqual(ptTypePlSum, ptTypeEnSum);

        var kp566 = WakeEventParser.ParseEventXml(kp566Xml, AppLanguage.Polish)!;
        var (kp566PlSum, kp566PlDet) = kp566.FormatLocalized(AppLanguage.Polish);
        var (kp566EnSum, kp566EnDet) = kp566.FormatLocalized(AppLanguage.English);
        Assert.Equal(AppStrings.Polish.DescribeModernStandbyReason(32), kp566PlSum);
        Assert.Equal(AppStrings.English.DescribeModernStandbyReason(32), kp566EnSum);
        Assert.Equal(AppStrings.Polish.FormatModernStandbyDetails(32, 1), kp566PlDet);
        Assert.Equal(AppStrings.English.FormatModernStandbyDetails(32, 1), kp566EnDet);
        Assert.NotEqual(kp566PlSum, kp566EnSum);

        var kp107 = WakeEventParser.ParseEventXml(kp107Xml, AppLanguage.Polish)!;
        var (kp107PlSum, kp107PlDet) = kp107.FormatLocalized(AppLanguage.Polish);
        var (kp107EnSum, kp107EnDet) = kp107.FormatLocalized(AppLanguage.English);
        Assert.Equal(AppStrings.Polish.WakeEvent107Summary, kp107PlSum);
        Assert.Equal(AppStrings.English.WakeEvent107Summary, kp107EnSum);
        Assert.Equal(AppStrings.Polish.FormatTargetStateDetail(6, 4), kp107PlDet);
        Assert.Equal(AppStrings.English.FormatTargetStateDetail(6, 4), kp107EnDet);
        Assert.NotEqual(kp107PlSum, kp107EnSum);

        var kp507 = WakeEventParser.ParseEventXml(kp507Xml, AppLanguage.Polish)!;
        var (kp507PlSum, kp507PlDet) = kp507.FormatLocalized(AppLanguage.Polish);
        var (kp507EnSum, kp507EnDet) = kp507.FormatLocalized(AppLanguage.English);
        Assert.Equal(AppStrings.Polish.WakeEvent507Summary, kp507PlSum);
        Assert.Equal(AppStrings.English.WakeEvent507Summary, kp507EnSum);
        Assert.Equal(AppStrings.Polish.FormatReasonCodeDetail(25), kp507PlDet);
        Assert.Equal(AppStrings.English.FormatReasonCodeDetail(25), kp507EnDet);
        Assert.NotEqual(kp507PlSum, kp507EnSum);
    }
}
