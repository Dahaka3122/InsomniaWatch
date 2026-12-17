using InsomniaWatch.Core.Commands;
using InsomniaWatch.Core.Localization;
using InsomniaWatch.Core.Models;
using InsomniaWatch.Core.Parsing;

namespace InsomniaWatch.Tests;

public sealed class LocalizationTests
{
    [Theory]
    [InlineData(AppLanguage.Polish, "pl")]
    [InlineData(AppLanguage.English, "en")]
    public void AppLanguageHelper_ToCode_ReturnsExpectedIsoCode(AppLanguage language, string expected)
    {
        Assert.Equal(expected, AppLanguageHelper.ToCode(language));
    }

    [Theory]
    [InlineData("pl", AppLanguage.English, AppLanguage.Polish)]
    [InlineData("pl-PL", AppLanguage.English, AppLanguage.Polish)]
    [InlineData("en", AppLanguage.Polish, AppLanguage.English)]
    [InlineData("en-US", AppLanguage.Polish, AppLanguage.English)]
    [InlineData("", AppLanguage.English, AppLanguage.English)]
    [InlineData(null, AppLanguage.Polish, AppLanguage.Polish)]
    [InlineData("de-DE", AppLanguage.English, AppLanguage.English)]
    public void AppLanguageHelper_ParseCode_ParsesValidCodesAndFallsBack(
        string? rawCode,
        AppLanguage fallback,
        AppLanguage expected)
    {
        Assert.Equal(expected, AppLanguageHelper.ParseCode(rawCode, fallback));
    }

    [Theory]
    [InlineData("pl", AppLanguage.Polish)]
    [InlineData("PL", AppLanguage.Polish)]
    [InlineData("en", AppLanguage.English)]
    [InlineData("fr", AppLanguage.English)]
    [InlineData(null, AppLanguage.English)]
    public void AppLanguageHelper_DetectSystemDefault_DetectsPolishOrEnglish(string? iso, AppLanguage expected)
    {
        Assert.Equal(expected, AppLanguageHelper.DetectSystemDefault(iso));
    }

    [Fact]
    public void AppStrings_PolishAndEnglish_HaveAllNonEmptyStringPropertiesAndDistinctUiLabels()
    {
        var stringProps = typeof(AppStrings)
            .GetProperties()
            .Where(p => p.PropertyType == typeof(string));

        foreach (var prop in stringProps)
        {
            var plValue = prop.GetValue(AppStrings.Polish) as string;
            var enValue = prop.GetValue(AppStrings.English) as string;

            Assert.False(string.IsNullOrWhiteSpace(plValue), $"Polish property {prop.Name} is empty.");
            Assert.False(string.IsNullOrWhiteSpace(enValue), $"English property {prop.Name} is empty.");
        }

        Assert.NotEqual(AppStrings.Polish.MenuCategorySystem, AppStrings.English.MenuCategorySystem);
        Assert.NotEqual(AppStrings.Polish.MenuCategoryApp, AppStrings.English.MenuCategoryApp);
        Assert.NotEqual(AppStrings.Polish.TabRequests, AppStrings.English.TabRequests);
        Assert.NotEqual(AppStrings.Polish.TabWakeHistory, AppStrings.English.TabWakeHistory);
        Assert.NotEqual(AppStrings.Polish.TabOverrides, AppStrings.English.TabOverrides);
        Assert.NotEqual(AppStrings.Polish.DialogTitleAdd, AppStrings.English.DialogTitleAdd);
    }

    [Theory]
    [InlineData(OverrideValidationError.InvalidCallerType)]
    [InlineData(OverrideValidationError.EmptyName)]
    [InlineData(OverrideValidationError.NameTooLong)]
    [InlineData(OverrideValidationError.InvalidCharacters)]
    [InlineData(OverrideValidationError.MissingFlags)]
    public void AppStrings_ValidationErrorMessage_IsNonEmptyAndLocalized(OverrideValidationError error)
    {
        var pl = AppStrings.Polish.ValidationErrorMessage(error);
        var en = AppStrings.English.ValidationErrorMessage(error);

        Assert.False(string.IsNullOrWhiteSpace(pl));
        Assert.False(string.IsNullOrWhiteSpace(en));
        Assert.NotEqual(pl, en);
    }

    [Fact]
    public void PowerCfgCommandBuilder_TryBuildSetOverrideArguments_ReturnsTypedErrors()
    {
        Assert.False(PowerCfgCommandBuilder.TryBuildSetOverrideArguments(
            PowerCallerType.Unknown, "app.exe", OverrideRequestFlags.System, out _, out var err1));
        Assert.Equal(OverrideValidationError.InvalidCallerType, err1);

        Assert.False(PowerCfgCommandBuilder.TryBuildSetOverrideArguments(
            PowerCallerType.Process, "  ", OverrideRequestFlags.System, out _, out var err2));
        Assert.Equal(OverrideValidationError.EmptyName, err2);

        Assert.False(PowerCfgCommandBuilder.TryBuildSetOverrideArguments(
            PowerCallerType.Process, new string('a', 261), OverrideRequestFlags.System, out _, out var err3));
        Assert.Equal(OverrideValidationError.NameTooLong, err3);

        Assert.False(PowerCfgCommandBuilder.TryBuildSetOverrideArguments(
            PowerCallerType.Process, "bad\"app.exe", OverrideRequestFlags.System, out _, out var err4));
        Assert.Equal(OverrideValidationError.InvalidCharacters, err4);

        Assert.False(PowerCfgCommandBuilder.TryBuildSetOverrideArguments(
            PowerCallerType.Process, "app.exe", OverrideRequestFlags.None, out _, out var err5));
        Assert.Equal(OverrideValidationError.MissingFlags, err5);
    }

    [Fact]
    public void WakeEventParser_ParseEventXml_RespectsSelectedLanguage()
    {
        const string xml566 = """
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
              </EventData>
            </Event>
            """;

        var plEvent = WakeEventParser.ParseEventXml(xml566, AppLanguage.Polish);
        var enEvent = WakeEventParser.ParseEventXml(xml566, AppLanguage.English);

        Assert.NotNull(plEvent);
        Assert.NotNull(enEvent);
        Assert.Contains("Aktywność użytkownika", plEvent.SourceSummary);
        Assert.Contains("User activity", enEvent.SourceSummary);
        Assert.Contains("Previous session", enEvent.Details);
    }
}
