using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Rag.Core;

/// <summary>
/// Cache key for answers. It includes the caller's permission scope (sorted group IDs), so a cached
/// answer is only ever served to users who could see exactly the same documents.
/// </summary>
public static class AnswerCacheKey
{
    public static string Create(string question, IReadOnlyCollection<string> groupIds, int topK)
    {
        ArgumentNullException.ThrowIfNull(question);
        ArgumentNullException.ThrowIfNull(groupIds);

        var normalizedQuestion = string.Join(' ', question.ToUpperInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var scope = string.Join('|', groupIds.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
        var material = string.Create(CultureInfo.InvariantCulture, $"{normalizedQuestion}\n{scope}\n{topK}");

        return "rag:answer:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(material)));
    }
}
