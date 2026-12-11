using System.Globalization;
using System.Text.RegularExpressions;

namespace Rag.Core.Generation;

/// <summary>Result of checking the <c>[n]</c> markers in a model answer against the sources it was given.</summary>
public sealed record CitationCheck(IReadOnlyList<int> Cited, IReadOnlyList<int> Unknown, bool IsRefusal)
{
    /// <summary>
    /// Valid when the answer is the explicit refusal, or when it cites at least one source and every citation exists.
    /// </summary>
    public bool IsValid => IsRefusal || (Cited.Count > 0 && Unknown.Count == 0);
}

public static partial class CitationValidator
{
    public static CitationCheck Validate(string answer, int sourceCount)
    {
        ArgumentNullException.ThrowIfNull(answer);

        var numbers = CitationPattern().Matches(answer)
            .SelectMany(m => m.Groups[1].Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            .Select(n => int.Parse(n, CultureInfo.InvariantCulture))
            .Distinct()
            .Order()
            .ToList();

        var isRefusal = answer.Trim().StartsWith(PromptBuilder.NoAnswer.TrimEnd('.'), StringComparison.OrdinalIgnoreCase);

        return new CitationCheck(
            Cited: numbers.Where(n => n >= 1 && n <= sourceCount).ToList(),
            Unknown: numbers.Where(n => n < 1 || n > sourceCount).ToList(),
            IsRefusal: isRefusal);
    }

    // Matches [1], [2,3] and [2, 3]. Limited to 3 digits to avoid matching years such as [2026].
    [GeneratedRegex(@"\[(\d{1,3}(?:\s*,\s*\d{1,3})*)\]", RegexOptions.CultureInvariant)]
    private static partial Regex CitationPattern();
}
