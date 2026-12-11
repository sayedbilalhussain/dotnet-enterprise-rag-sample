namespace Rag.Core.Retrieval;

public interface IChunkIndexWriter
{
    /// <summary>Creates or updates the index schema and writes the given chunks.</summary>
    Task WriteAsync(IReadOnlyList<EmbeddedChunk> chunks, IndexMetadata metadata, CancellationToken cancellationToken = default);
}
