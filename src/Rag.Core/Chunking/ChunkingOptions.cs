namespace Rag.Core.Chunking;

public sealed class ChunkingOptions
{
    /// <summary>Soft upper bound for chunk size in characters. Paragraphs are never split mid-sentence unless a single paragraph is larger.</summary>
    public int MaxChunkCharacters { get; set; } = 1200;
}
