namespace Rag.Core.Retrieval;

public interface IRetriever
{
    /// <summary>
    /// Returns at most <see cref="RetrievalRequest.TopK"/> chunks that the caller's groups are allowed to read.
    /// An empty group list must return no results (fail closed).
    /// </summary>
    Task<IReadOnlyList<ChunkHit>> RetrieveAsync(RetrievalRequest request, CancellationToken cancellationToken = default);
}
