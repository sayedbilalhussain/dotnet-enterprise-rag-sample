using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Rag.Core.Chunking;
using Rag.Core.Documents;
using Rag.Core.Retrieval;

namespace Rag.Ingestion;

/// <summary>Load → chunk → embed → index. The same embedding model must be used later for queries.</summary>
public sealed partial class IngestionPipeline(
    MarkdownChunker chunker,
    IEmbeddingGenerator<string, Embedding<float>> embeddings,
    IChunkIndexWriter indexWriter,
    IOptions<IngestionOptions> options,
    ILogger<IngestionPipeline> logger)
{
    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var documents = MarkdownDocumentLoader.LoadDirectory(settings.DocsPath);
        var chunks = documents.SelectMany(chunker.Chunk).ToList();
        var fullPath = Path.GetFullPath(settings.DocsPath);
        LogLoaded(logger, documents.Count, chunks.Count, fullPath);

        if (chunks.Count == 0)
        {
            return 0;
        }

        var embedded = new List<EmbeddedChunk>(chunks.Count);
        foreach (var batch in chunks.Chunk(Math.Max(1, settings.EmbeddingBatchSize)))
        {
            // The heading path is embedded with the text so that section titles help retrieval.
            var vectors = await embeddings.GenerateAsync(batch.Select(EmbeddingText), cancellationToken: cancellationToken);
            embedded.AddRange(batch.Zip(vectors, (chunk, vector) => new EmbeddedChunk(chunk, vector.Vector)));
            LogProgress(logger, embedded.Count, chunks.Count);
        }

        var modelId = embeddings.GetService<EmbeddingGeneratorMetadata>()?.DefaultModelId ?? "unknown";
        await indexWriter.WriteAsync(embedded, new IndexMetadata(modelId, embedded[0].Vector.Length), cancellationToken);

        LogIndexed(logger, embedded.Count, modelId, embedded[0].Vector.Length);
        return embedded.Count;
    }

    internal static string EmbeddingText(DocumentChunk chunk) => $"{chunk.HeadingPath}\n\n{chunk.Text}";

    [LoggerMessage(Level = LogLevel.Information, Message = "Loaded {DocumentCount} documents ({ChunkCount} chunks) from {Path}.")]
    private static partial void LogLoaded(ILogger logger, int documentCount, int chunkCount, string path);

    [LoggerMessage(Level = LogLevel.Information, Message = "Embedded {Done}/{Total} chunks.")]
    private static partial void LogProgress(ILogger logger, int done, int total);

    [LoggerMessage(Level = LogLevel.Information, Message = "Indexed {Count} chunks with '{Model}' ({Dimensions} dimensions).")]
    private static partial void LogIndexed(ILogger logger, int count, string model, int dimensions);
}
