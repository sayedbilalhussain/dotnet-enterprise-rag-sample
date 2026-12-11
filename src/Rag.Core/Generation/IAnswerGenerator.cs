using Rag.Core.Retrieval;

namespace Rag.Core.Generation;

public interface IAnswerGenerator
{
    Task<RagAnswer> GenerateAsync(string question, IReadOnlyList<ChunkHit> hits, CancellationToken cancellationToken = default);
}
