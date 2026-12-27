using InsomniaWatch.Core.Models;

namespace InsomniaWatch.Core.Monitoring;

/// <summary>
/// Wynik dopasowania aktywnego żądania zasilania do skonfigurowanych wyjątków <c>powercfg /requestsoverride</c>.
/// </summary>
public readonly record struct OverrideMatch(
    string? PreferredTargetName,
    OverrideRequestFlags CombinedFlags)
{
    public static OverrideMatch None => new(null, OverrideRequestFlags.None);
}

/// <summary>
/// Dopasowuje aktywne żądanie zasilania do skonfigurowanych wyjątków dla tego samego typu obiektu.
/// </summary>
public static class OverrideMatcher
{
    public static OverrideMatch Match(
        PowerRequestEntry request,
        PowerOverridesSnapshot? overrides)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (overrides is null || overrides.Entries.Count == 0)
        {
            return OverrideMatch.None;
        }

        OverrideRequestFlags combined = OverrideRequestFlags.None;
        string? primaryMatchName = null;
        string? secondaryMatchName = null;

        foreach (var ov in overrides.Entries)
        {
            if (ov.CallerType != request.CallerType)
            {
                continue;
            }

            if (string.Equals(ov.Name, request.OverrideName, StringComparison.OrdinalIgnoreCase))
            {
                combined |= ov.Flags;
                primaryMatchName ??= ov.Name;
            }
            else if (!string.IsNullOrEmpty(request.SecondaryIdentifier) &&
                     string.Equals(ov.Name, request.SecondaryIdentifier, StringComparison.OrdinalIgnoreCase))
            {
                combined |= ov.Flags;
                secondaryMatchName ??= ov.Name;
            }
        }

        return new OverrideMatch(primaryMatchName ?? secondaryMatchName, combined);
    }
}
