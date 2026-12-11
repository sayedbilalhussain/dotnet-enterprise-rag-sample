using Rag.Core.Chunking;

namespace Rag.Core.Retrieval;

/// <summary>A chunk together with its embedding vector, ready to be written to an index.</summary>
public sealed record EmbeddedChunk(DocumentChunk Chunk, ReadOnlyMemory<float> Vector);

/// <summary>A retrieved chunk and its relevance score (higher is better; scale depends on the retriever).</summary>
public sealed record ChunkHit(DocumentChunk Chunk, double Score);

/// <summary>
/// A retrieval request. <see cref="GroupIds"/> must come from the authenticated user's claims,
/// never from the request body; retrievers apply it as a hard filter before ranking.
/// </summary>
public sealed record RetrievalRequest(string Query, IReadOnlyCollection<string> GroupIds, int TopK);

/// <summary>Describes how an index was built, so a mismatched query embedding can be detected.</summary>
public sealed record IndexMetadata(string EmbeddingModel, int Dimensions);
