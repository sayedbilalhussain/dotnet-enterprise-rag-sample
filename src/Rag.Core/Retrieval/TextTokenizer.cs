using System.Text;

namespace Rag.Core.Retrieval;

/// <summary>
/// Minimal lexical tokenizer used for the keyword boost and the deterministic test embedder.
/// Lower-cases, splits on non-alphanumerics, drops short tokens and common English stop words,
/// and strips a trailing plural "s". Good enough for a sample; not a real analyzer.
/// </summary>
internal static class TextTokenizer
{
    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        "the", "and", "for", "are", "but", "not", "you", "your", "with", "this", "that", "from",
        "have", "has", "was", "were", "can", "what", "when", "where", "which", "who", "how", "does",
        "into", "our", "its", "any", "all", "may", "must", "should", "will", "been", "they", "their",
        "them", "there", "than", "then", "also", "each", "per", "about", "more", "most", "after", "before",
    };

    public static IEnumerable<string> Tokenize(string text)
    {
        var token = new StringBuilder();
        foreach (var c in text)
        {
            if (char.IsLetterOrDigit(c))
            {
                token.Append(char.ToLowerInvariant(c));
                continue;
            }

            if (Normalize(token) is { } t)
            {
                yield return t;
            }
        }

        if (Normalize(token) is { } last)
        {
            yield return last;
        }
    }

    private static string? Normalize(StringBuilder token)
    {
        if (token.Length == 0)
        {
            return null;
        }

        var value = token.ToString();
        token.Clear();

        if (value.Length < 3 || StopWords.Contains(value))
        {
            return null;
        }

        return value.Length > 4 && value.EndsWith('s') && !value.EndsWith("ss", StringComparison.Ordinal)
            ? value[..^1]
            : value;
    }
}
