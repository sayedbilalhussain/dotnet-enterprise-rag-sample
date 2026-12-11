namespace Rag.Core.Chunking;

/// <summary>
/// A retrievable unit of text. Every chunk carries enough metadata to build a citation
/// and to enforce security trimming without going back to the source document.
/// </summary>
public sealed record DocumentChunk(
    string Id,
    string SourceId,
    string Title,
    string Version,
    string HeadingPath,
    string Text,
    IReadOnlyList<string> GroupIds);
