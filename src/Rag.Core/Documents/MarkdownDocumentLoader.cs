namespace Rag.Core.Documents;

/// <summary>
/// Loads Markdown files with a small YAML-style front matter block:
/// <code>
/// ---
/// title: Annual Leave Policy
/// version: 2026-03
/// groups: [all-employees, hr]
/// ---
/// </code>
/// Only the three keys above are read; this is deliberately not a full YAML parser.
/// </summary>
public static class MarkdownDocumentLoader
{
    private const string Fence = "---";

    public static IReadOnlyList<SourceDocument> LoadDirectory(string directory)
    {
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"Document directory not found: {Path.GetFullPath(directory)}");
        }

        return Directory
            .EnumerateFiles(directory, "*.md", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(path => Parse(Path.GetFileNameWithoutExtension(path), File.ReadAllText(path)))
            .ToList();
    }

    public static SourceDocument Parse(string sourceId, string markdown)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        ArgumentNullException.ThrowIfNull(markdown);

        var lines = markdown.ReplaceLineEndings("\n").Split('\n');
        if (lines.Length == 0 || lines[0].Trim() != Fence)
        {
            throw new FormatException($"Document '{sourceId}' must start with a front matter block ('---').");
        }

        var closing = Array.FindIndex(lines, 1, l => l.Trim() == Fence);
        if (closing < 0)
        {
            throw new FormatException($"Document '{sourceId}' has an unterminated front matter block.");
        }

        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines[1..closing])
        {
            var separator = line.IndexOf(':', StringComparison.Ordinal);
            if (separator > 0)
            {
                fields[line[..separator].Trim()] = line[(separator + 1)..].Trim();
            }
        }

        var groups = ParseList(fields.GetValueOrDefault("groups"));
        if (groups.Count == 0)
        {
            // Fail closed: a document without groups would otherwise be invisible or, worse, public by accident.
            throw new FormatException($"Document '{sourceId}' must declare at least one group in 'groups'.");
        }

        return new SourceDocument(
            SourceId: sourceId,
            Title: fields.GetValueOrDefault("title") ?? sourceId,
            Version: fields.GetValueOrDefault("version") ?? "unversioned",
            GroupIds: groups,
            Body: string.Join('\n', lines[(closing + 1)..]).Trim());
    }

    private static List<string> ParseList(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return [];
        }

        return value.Trim().TrimStart('[').TrimEnd(']')
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(g => g.Trim('"', '\''))
            .Where(g => g.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }
}
