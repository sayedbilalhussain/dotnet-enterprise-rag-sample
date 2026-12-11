namespace Rag.Providers.Azure;

/// <summary>Builds the OData filter that trims results to the caller's groups.</summary>
public static class SecurityFilter
{
    /// <summary>
    /// Returns <c>group_ids/any(g: search.in(g, 'a,b', ','))</c>. Group IDs come from token claims,
    /// but are still validated: a value containing the delimiter or a quote could widen the filter.
    /// </summary>
    public static string ForGroups(IReadOnlyCollection<string> groupIds)
    {
        ArgumentNullException.ThrowIfNull(groupIds);
        if (groupIds.Count == 0)
        {
            throw new ArgumentException("At least one group is required; callers without groups must not query the index.", nameof(groupIds));
        }

        foreach (var group in groupIds)
        {
            if (string.IsNullOrWhiteSpace(group) || group.Contains(',', StringComparison.Ordinal) || group.Contains('\'', StringComparison.Ordinal))
            {
                throw new ArgumentException($"Invalid group id '{group}'.", nameof(groupIds));
            }
        }

        return $"group_ids/any(g: search.in(g, '{string.Join(',', groupIds.Distinct(StringComparer.Ordinal))}', ','))";
    }
}
