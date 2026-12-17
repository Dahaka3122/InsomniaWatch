using System.Text;
using System.Xml;
using System.Xml.Linq;
using InsomniaWatch.Core.Localization;

namespace InsomniaWatch.Core.Startup;

/// <summary>
/// Buduje plik XML zadania Harmonogramu Zadań Windows 1.2 uruchamiającego aplikację przy logowaniu z najwyższymi uprawnieniami.
/// </summary>
public static class ScheduledTaskXmlBuilder
{
    private static readonly XNamespace TaskNs = "http://schemas.microsoft.com/windows/2004/02/mit/task";
    private static readonly XmlReaderSettings TaskXmlReaderSettings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null
    };

    public static string BuildLogonHighestTaskXml(
        string executablePath,
        string userSid,
        string arguments = "--minimized",
        AppLanguage language = AppLanguage.Polish)
    {
        var strings = AppStrings.For(language);
        ValidateValue(executablePath, nameof(executablePath), strings.StartupExePathEmptyError, strings.StartupInvalidControlCharsError);
        ValidateValue(userSid, nameof(userSid), strings.StartupUserSidEmptyError, strings.StartupInvalidControlCharsError);

        var cleanExePath = executablePath.Trim();
        var cleanUserSid = userSid.Trim();
        var workingDirectory = Path.GetDirectoryName(cleanExePath) ?? string.Empty;
        var description = strings.ScheduledTaskDescription;

        var execElement = new XElement(
            TaskNs + "Exec",
            new XElement(TaskNs + "Command", cleanExePath));

        if (!string.IsNullOrWhiteSpace(arguments))
        {
            execElement.Add(new XElement(TaskNs + "Arguments", arguments.Trim()));
        }

        if (!string.IsNullOrWhiteSpace(workingDirectory))
        {
            execElement.Add(new XElement(TaskNs + "WorkingDirectory", workingDirectory));
        }

        var doc = new XDocument(
            new XDeclaration("1.0", "UTF-16", null),
            new XElement(
                TaskNs + "Task",
                new XAttribute("version", "1.2"),
                new XElement(
                    TaskNs + "RegistrationInfo",
                    new XElement(TaskNs + "Description", description),
                    new XElement(TaskNs + "URI", "\\InsomniaWatch")),
                new XElement(
                    TaskNs + "Triggers",
                    new XElement(
                        TaskNs + "LogonTrigger",
                        new XElement(TaskNs + "Enabled", "true"),
                        new XElement(TaskNs + "UserId", cleanUserSid))),
                new XElement(
                    TaskNs + "Principals",
                    new XElement(
                        TaskNs + "Principal",
                        new XAttribute("id", "Author"),
                        new XElement(TaskNs + "UserId", cleanUserSid),
                        new XElement(TaskNs + "LogonType", "InteractiveToken"),
                        new XElement(TaskNs + "RunLevel", "HighestAvailable"))),
                new XElement(
                    TaskNs + "Settings",
                    new XElement(TaskNs + "MultipleInstancesPolicy", "IgnoreNew"),
                    new XElement(TaskNs + "DisallowStartIfOnBatteries", "false"),
                    new XElement(TaskNs + "StopIfGoingOnBatteries", "false"),
                    new XElement(TaskNs + "AllowHardTerminate", "true"),
                    new XElement(TaskNs + "StartWhenAvailable", "false"),
                    new XElement(TaskNs + "RunOnlyIfNetworkAvailable", "false"),
                    new XElement(TaskNs + "AllowStartOnDemand", "true"),
                    new XElement(TaskNs + "Enabled", "true"),
                    new XElement(TaskNs + "Hidden", "false"),
                    new XElement(TaskNs + "ExecutionTimeLimit", "PT0S"),
                    new XElement(TaskNs + "Priority", "7")),
                new XElement(
                    TaskNs + "Actions",
                    new XAttribute("Context", "Author"),
                    execElement)));

        using var writer = new UnicodeStringWriter();
        using var xmlWriter = XmlWriter.Create(writer, new XmlWriterSettings
        {
            Encoding = Encoding.Unicode,
            Indent = true,
            OmitXmlDeclaration = false
        });
        doc.Save(xmlWriter);
        xmlWriter.Flush();
        return writer.ToString();
    }

    public static string? ExtractCommandFromTaskXml(string? xml)
    {
        if (string.IsNullOrWhiteSpace(xml))
        {
            return null;
        }

        try
        {
            using var stringReader = new StringReader(xml);
            using var reader = XmlReader.Create(stringReader, TaskXmlReaderSettings);
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.Element &&
                    string.Equals(reader.LocalName, "Command", StringComparison.Ordinal))
                {
                    var raw = reader.ReadElementContentAsString().Trim().Trim('"');
                    return string.IsNullOrWhiteSpace(raw) ? null : raw;
                }
            }
        }
        catch
        {
        }

        return null;
    }

    private static void ValidateValue(string value, string paramName, string emptyMessage, string controlCharMessage)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException(emptyMessage, paramName);
        }

        foreach (var ch in value)
        {
            if (char.IsControl(ch))
            {
                throw new ArgumentException(controlCharMessage, paramName);
            }
        }
    }

    private sealed class UnicodeStringWriter : StringWriter
    {
        public override Encoding Encoding => Encoding.Unicode;
    }
}
