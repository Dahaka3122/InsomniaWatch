using InsomniaWatch.Core.Localization;

namespace InsomniaWatch.Core.Startup;

/// <summary>
/// Pomocnik zarządzający wpisami zgodności <c>AppCompatFlags\Layers</c> (flaga <c>RUNASADMIN</c>) oraz poleceniem startowym w rejestrze.
/// </summary>
public static class AppCompatLayerHelper
{
    public const string RunAsAdminFlag = "RUNASADMIN";

    public static bool HasRunAsAdmin(string? layerValue)
    {
        if (string.IsNullOrWhiteSpace(layerValue))
        {
            return false;
        }

        foreach (var token in layerValue.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (string.Equals(token, RunAsAdminFlag, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static string EnableRunAsAdmin(string? existingLayerValue)
    {
        var tokens = new List<string>();
        if (!string.IsNullOrWhiteSpace(existingLayerValue))
        {
            foreach (var token in existingLayerValue.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (string.Equals(token, RunAsAdminFlag, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                tokens.Add(token);
            }
        }

        if (tokens.Count == 0)
        {
            return $"~ {RunAsAdminFlag}";
        }

        if (tokens[0] != "~")
        {
            tokens.Insert(0, "~");
        }

        tokens.Add(RunAsAdminFlag);
        return string.Join(' ', tokens);
    }

    public static string? DisableRunAsAdmin(string? existingLayerValue)
    {
        if (string.IsNullOrWhiteSpace(existingLayerValue))
        {
            return null;
        }

        var remaining = new List<string>();
        foreach (var token in existingLayerValue.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (string.Equals(token, RunAsAdminFlag, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            remaining.Add(token);
        }

        if (remaining.Count == 0 || (remaining.Count == 1 && remaining[0] == "~"))
        {
            return null;
        }

        return string.Join(' ', remaining);
    }

    public static string FormatRunRegistryCommand(
        string executablePath,
        string arguments = "--minimized",
        AppLanguage language = AppLanguage.Polish)
    {
        var strings = AppStrings.For(language);
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            throw new ArgumentException(strings.StartupExePathEmptyError, nameof(executablePath));
        }

        var trimmed = executablePath.Trim();
        foreach (var ch in trimmed)
        {
            if (ch == '"' || char.IsControl(ch))
            {
                throw new ArgumentException(strings.StartupExePathInvalidCharsError, nameof(executablePath));
            }
        }

        return string.IsNullOrWhiteSpace(arguments)
            ? $"\"{trimmed}\""
            : $"\"{trimmed}\" {arguments.Trim()}";
    }

    public static bool IsDotNetHostExecutable(string? executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            return false;
        }

        var fileName = Path.GetFileName(executablePath.Trim());
        return string.Equals(fileName, "dotnet.exe", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(fileName, "dotnet", StringComparison.OrdinalIgnoreCase);
    }

    public static string? ExtractExecutablePathFromCommand(string? rawCommand)
    {
        if (string.IsNullOrWhiteSpace(rawCommand))
        {
            return null;
        }

        var trimmed = rawCommand.Trim();
        if (trimmed.StartsWith('"'))
        {
            int endQuote = trimmed.IndexOf('"', 1);
            if (endQuote <= 1)
            {
                return null;
            }

            var quoted = trimmed[1..endQuote].Trim();
            return string.IsNullOrWhiteSpace(quoted) ? null : quoted;
        }

        int searchStart = 0;
        while (searchStart < trimmed.Length)
        {
            int exeIdx = trimmed.IndexOf(".exe", searchStart, StringComparison.OrdinalIgnoreCase);
            if (exeIdx < 0)
            {
                break;
            }

            int afterIdx = exeIdx + 4;
            if (afterIdx == trimmed.Length || char.IsWhiteSpace(trimmed[afterIdx]))
            {
                var candidate = trimmed[..afterIdx].Trim();
                return string.IsNullOrWhiteSpace(candidate) ? null : candidate;
            }

            searchStart = exeIdx + 1;
        }

        int spaceIdx = trimmed.IndexOfAny([' ', '\t']);
        return spaceIdx > 0 ? trimmed[..spaceIdx].Trim() : trimmed;
    }

    public static bool PathsMatch(string? configuredPath, string? currentExePath)
    {
        if (string.IsNullOrWhiteSpace(configuredPath) || string.IsNullOrWhiteSpace(currentExePath))
        {
            return false;
        }

        var cleanConfigured = configuredPath.Trim().Trim('"');
        var cleanCurrent = currentExePath.Trim().Trim('"');
        try
        {
            var expanded = Environment.ExpandEnvironmentVariables(cleanConfigured);
            return string.Equals(
                Path.GetFullPath(expanded),
                Path.GetFullPath(cleanCurrent),
                StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return string.Equals(cleanConfigured, cleanCurrent, StringComparison.OrdinalIgnoreCase);
        }
    }
}
