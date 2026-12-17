using System.Xml.Linq;
using InsomniaWatch.Core.Localization;
using InsomniaWatch.Core.Startup;

namespace InsomniaWatch.Tests;

public sealed class StartupIntegrationHelpersTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("~ HIGHDPIAWARE", false)]
    [InlineData("~ RUNASADMIN", true)]
    [InlineData("~ HIGHDPIAWARE RUNASADMIN", true)]
    [InlineData("runasadmin", true)]
    public void HasRunAsAdmin_DetectsFlagCorrectly(string? layerValue, bool expected)
    {
        Assert.Equal(expected, AppCompatLayerHelper.HasRunAsAdmin(layerValue));
    }

    [Theory]
    [InlineData(null, "~ RUNASADMIN")]
    [InlineData("", "~ RUNASADMIN")]
    [InlineData("~ HIGHDPIAWARE", "~ HIGHDPIAWARE RUNASADMIN")]
    [InlineData("HIGHDPIAWARE", "~ HIGHDPIAWARE RUNASADMIN")]
    [InlineData("~ HIGHDPIAWARE RUNASADMIN", "~ HIGHDPIAWARE RUNASADMIN")]
    public void EnableRunAsAdmin_PreservesExistingFlagsAndDeduplicates(string? existing, string expected)
    {
        Assert.Equal(expected, AppCompatLayerHelper.EnableRunAsAdmin(existing));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("~ RUNASADMIN", null)]
    [InlineData("RUNASADMIN", null)]
    [InlineData("~ HIGHDPIAWARE RUNASADMIN", "~ HIGHDPIAWARE")]
    public void DisableRunAsAdmin_RemovesFlagAndReturnsNullWhenEmpty(string? existing, string? expected)
    {
        Assert.Equal(expected, AppCompatLayerHelper.DisableRunAsAdmin(existing));
    }

    [Fact]
    public void FormatRunRegistryCommand_QuotesPathWithSpaces()
    {
        var command = AppCompatLayerHelper.FormatRunRegistryCommand(@" C:\Program Files\InsomniaWatch\InsomniaWatch.exe ");

        Assert.Equal("\"C:\\Program Files\\InsomniaWatch\\InsomniaWatch.exe\" --minimized", command);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("C:\\bad\"path\\app.exe")]
    [InlineData("C:\\bad\npath\\app.exe")]
    public void FormatRunRegistryCommand_InvalidPath_ThrowsArgumentException(string invalidPath)
    {
        Assert.Throws<ArgumentException>(() => AppCompatLayerHelper.FormatRunRegistryCommand(invalidPath));
    }

    [Fact]
    public void BuildLogonHighestTaskXml_GeneratesValidXmlAndEscapesSpecialCharacters()
    {
        const string exePath = @"C:\Tools & Apps\InsomniaWatch\InsomniaWatch.exe";
        const string sid = "S-1-5-21-1000-2000-3000-1001";

        var xml = ScheduledTaskXmlBuilder.BuildLogonHighestTaskXml(exePath, sid);

        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"utf-16\"?>", xml, StringComparison.OrdinalIgnoreCase);

        var doc = XDocument.Parse(xml);
        XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";

        Assert.Equal("HighestAvailable", doc.Descendants(ns + "RunLevel").Single().Value);
        Assert.Equal("InteractiveToken", doc.Descendants(ns + "LogonType").Single().Value);
        Assert.Equal("false", doc.Descendants(ns + "DisallowStartIfOnBatteries").Single().Value);
        Assert.Equal("false", doc.Descendants(ns + "StopIfGoingOnBatteries").Single().Value);
        Assert.Equal("PT0S", doc.Descendants(ns + "ExecutionTimeLimit").Single().Value);
        Assert.Equal(exePath, doc.Descendants(ns + "Command").Single().Value);
        Assert.Equal("--minimized", doc.Descendants(ns + "Arguments").Single().Value);
        Assert.Equal(@"C:\Tools & Apps\InsomniaWatch", doc.Descendants(ns + "WorkingDirectory").Single().Value);
        Assert.All(doc.Descendants(ns + "UserId"), el => Assert.Equal(sid, el.Value));
    }

    [Theory]
    [InlineData("", "S-1-5-21-100")]
    [InlineData(@"C:\App\InsomniaWatch.exe", "")]
    [InlineData("C:\\App\nInsomniaWatch.exe", "S-1-5-21-100")]
    public void BuildLogonHighestTaskXml_InvalidInputs_ThrowsArgumentException(string exePath, string sid)
    {
        Assert.Throws<ArgumentException>(() => ScheduledTaskXmlBuilder.BuildLogonHighestTaskXml(exePath, sid));
    }

    [Theory]
    [InlineData(@"C:\Program Files\dotnet\dotnet.exe", true)]
    [InlineData("dotnet.exe", true)]
    [InlineData("/usr/bin/dotnet", true)]
    [InlineData(@"C:\Apps\InsomniaWatch\InsomniaWatch.exe", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsDotNetHostExecutable_DetectsDotNetHostOnly(string? path, bool expected)
    {
        Assert.Equal(expected, AppCompatLayerHelper.IsDotNetHostExecutable(path));
    }

    [Fact]
    public void BuildLogonHighestTaskXml_EnglishLanguage_WritesEnglishDescription()
    {
        var xml = ScheduledTaskXmlBuilder.BuildLogonHighestTaskXml(
            @"C:\Apps\InsomniaWatch\InsomniaWatch.exe",
            "S-1-5-21-1000-2000-3000-1001",
            language: AppLanguage.English);

        var doc = XDocument.Parse(xml);
        XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";

        Assert.Equal(
            AppStrings.English.ScheduledTaskDescription,
            doc.Descendants(ns + "Description").Single().Value);
    }

    [Theory]
    [InlineData("\"C:\\Downloads\\InsomniaWatch.exe (1)\\InsomniaWatch.exe\" --minimized", @"C:\Downloads\InsomniaWatch.exe (1)\InsomniaWatch.exe")]
    [InlineData(@"C:\Projects\power.execution\InsomniaWatch.exe --minimized", @"C:\Projects\power.execution\InsomniaWatch.exe")]
    [InlineData(@"C:\Apps\InsomniaWatch.exe --target C:\Other.exe", @"C:\Apps\InsomniaWatch.exe")]
    [InlineData("\"C:\\Unclosed\\InsomniaWatch.exe", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ExtractExecutablePathFromCommand_HandlesQuotedParentFolderAndArgsExe(string? rawCommand, string? expected)
    {
        Assert.Equal(expected, AppCompatLayerHelper.ExtractExecutablePathFromCommand(rawCommand));
    }

    [Fact]
    public void PathsMatch_NormalizesCaseQuotesAndRelativeSegments()
    {
        Assert.True(AppCompatLayerHelper.PathsMatch(
            " \"C:\\Apps\\sub\\..\\InsomniaWatch.exe\" ",
            @"c:\apps\INSOMNIAWATCH.EXE"));
        Assert.False(AppCompatLayerHelper.PathsMatch(
            @"C:\Apps\A\InsomniaWatch.exe",
            @"C:\Apps\B\InsomniaWatch.exe"));
    }

    [Fact]
    public void ExtractCommandFromTaskXml_ExtractsCommandAndHandlesInvalidXmlSafely()
    {
        const string expectedPath = @"C:\Tools & Apps\power.execution\InsomniaWatch.exe";
        var xml = ScheduledTaskXmlBuilder.BuildLogonHighestTaskXml(expectedPath, "S-1-5-21-1000-2000-3000-1001");

        Assert.Equal(expectedPath, ScheduledTaskXmlBuilder.ExtractCommandFromTaskXml(xml));
        Assert.Null(ScheduledTaskXmlBuilder.ExtractCommandFromTaskXml(null));
        Assert.Null(ScheduledTaskXmlBuilder.ExtractCommandFromTaskXml("<not-valid-xml"));

        const string dtdXml = "<!DOCTYPE Task [<!ENTITY x \"ignored\">]><Task xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\"><Actions><Exec><Command>C:\\Apps\\InsomniaWatch.exe</Command></Exec></Actions></Task>";
        Assert.Null(ScheduledTaskXmlBuilder.ExtractCommandFromTaskXml(dtdXml));
    }

    [Fact]
    public void StartupHelpers_ThrowLocalizedEnglishErrors()
    {
        var emptyPathEx = Assert.Throws<ArgumentException>(() =>
            AppCompatLayerHelper.FormatRunRegistryCommand(" ", language: AppLanguage.English));
        Assert.StartsWith(AppStrings.English.StartupExePathEmptyError, emptyPathEx.Message);

        var tabPathEx = Assert.Throws<ArgumentException>(() =>
            AppCompatLayerHelper.FormatRunRegistryCommand("C:\\Apps\\app\t.exe", language: AppLanguage.English));
        Assert.StartsWith(AppStrings.English.StartupExePathInvalidCharsError, tabPathEx.Message);

        var taskEmptyEx = Assert.Throws<ArgumentException>(() =>
            ScheduledTaskXmlBuilder.BuildLogonHighestTaskXml("", "S-1-5-21-1", language: AppLanguage.English));
        Assert.StartsWith(AppStrings.English.StartupExePathEmptyError, taskEmptyEx.Message);

        var sidEmptyEx = Assert.Throws<ArgumentException>(() =>
            ScheduledTaskXmlBuilder.BuildLogonHighestTaskXml(@"C:\Apps\app.exe", " ", language: AppLanguage.English));
        Assert.StartsWith(AppStrings.English.StartupUserSidEmptyError, sidEmptyEx.Message);

        var taskControlEx = Assert.Throws<ArgumentException>(() =>
            ScheduledTaskXmlBuilder.BuildLogonHighestTaskXml("C:\\Apps\\app\t.exe", "S-1-5-21-1", language: AppLanguage.English));
        Assert.StartsWith(AppStrings.English.StartupInvalidControlCharsError, taskControlEx.Message);
    }
}
