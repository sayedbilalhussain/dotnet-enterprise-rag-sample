namespace Rag.Core.Documents;

/// <summary>
/// A document as loaded from disk, before chunking.
/// </summary>
/// <param name="SourceId">Stable identifier derived from the file name, e.g. <c>leave-policy</c>.</param>
/// <param name="Title">Human-readable title from the front matter.</param>
/// <param name="Version">Document version from the front matter (used in citations).</param>
/// <param name="GroupIds">Security groups allowed to read this document.</param>
/// <param name="Body">Markdown body without the front matter.</param>
public sealed record SourceDocument(
    string SourceId,
    string Title,
    string Version,
    IReadOnlyList<string> GroupIds,
    string Body);
