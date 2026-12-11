using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using Rag.Core.Chunking;
using Rag.Core.Telemetry;

namespace Rag.Core.Retrieval;

/// <summary>
/// Simple vector store for running without a search service: exact cosine similarity plus a small
/// keyword-overlap boost. It is not true hybrid search and has no semantic ranker; that is what
/// Azure AI Search adds in the AzureFoundry configuration. Persists to a JSON file so that
/// <c>Rag.Ingestion</c> and <c>Rag.Api</c> can share it.
/// </summary>
public sealed class InMemoryVectorStore(
    IEmbeddingGenerator<string, Embedding<float>> embeddings,
    IOptions<InMemoryIndexOptions> options) : IRetriever, IChunkIndexWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };

    private readonly Lock _gate = new();
    private IndexSnapshot? _snapshot;

    public int Count => GetSnapshot().Entries.Count;

    public Task WriteAsync(IReadOnlyList<EmbeddedChunk> chunks, IndexMetadata metadata, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(chunks);
        ArgumentNullException.ThrowIfNull(metadata);

        var mismatched = chunks.FirstOrDefault(c => c.Vector.Length != metadata.Dimensions);
        if (mismatched is not null)
        {
            throw new InvalidOperationException(
                $"Chunk '{mismatched.Chunk.Id}' has {mismatched.Vector.Length} dimensions; index expects {metadata.Dimensions}.");
        }

        var snapshot = new IndexSnapshot(metadata, chunks.Select(c => new IndexEntry(c.Chunk, c.Vector.ToArray())).ToList());
        lock (_gate)
        {
            _snapshot = snapshot;
        }

        return string.IsNullOrWhiteSpace(options.Value.Path)
            ? Task.CompletedTask
            : SaveAsync(snapshot, options.Value.Path, cancellationToken);
    }

    public async Task<IReadOnlyList<ChunkHit>> RetrieveAsync(RetrievalRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Security trimming happens before any scoring: chunks the caller cannot read are never ranked.
        var allowed = new HashSet<string>(request.GroupIds, StringComparer.Ordinal);
        var snapshot = GetSnapshot();
        var candidates = snapshot.Entries.Where(e => e.Chunk.GroupIds.Any(allowed.Contains)).ToList();
        if (candidates.Count == 0 || request.TopK <= 0)
        {
            return [];
        }

        ReadOnlyMemory<float> queryVector;
        using (var embedActivity = RagTelemetry.Source.StartActivity(RagTelemetry.EmbedActivity))
        {
            queryVector = await embeddings.GenerateVectorAsync(request.Query, cancellationToken: cancellationToken);
            embedActivity?.SetTag("rag.embedding.dimensions", queryVector.Length);
        }

        if (queryVector.Length != snapshot.Metadata.Dimensions)
        {
            throw new InvalidOperationException(
                $"Query embedding has {queryVector.Length} dimensions but the index was built with " +
                $"'{snapshot.Metadata.EmbeddingModel}' ({snapshot.Metadata.Dimensions}). Re-run ingestion with the current provider.");
        }

        var queryTerms = TextTokenizer.Tokenize(request.Query).ToHashSet(StringComparer.Ordinal);
        var boost = options.Value.KeywordBoost;

        return candidates
            .Select(e => new ChunkHit(
                e.Chunk,
                CosineSimilarity(queryVector.Span, e.Vector) + boost * KeywordOverlap(queryTerms, e.Chunk)))
            .Where(h => h.Score >= options.Value.MinScore)
            .OrderByDescending(h => h.Score)
            .ThenBy(h => h.Chunk.Id, StringComparer.Ordinal)
            .Take(request.TopK)
            .ToList();
    }

    private static double CosineSimilarity(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        double dot = 0, normA = 0, normB = 0;
        for (var i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            normA += a[i] * a[i];
            normB += b[i] * b[i];
        }

        return normA == 0 || normB == 0 ? 0 : dot / (Math.Sqrt(normA) * Math.Sqrt(normB));
    }

    private static double KeywordOverlap(HashSet<string> queryTerms, DocumentChunk chunk)
    {
        if (queryTerms.Count == 0)
        {
            return 0;
        }

        var chunkTerms = TextTokenizer.Tokenize($"{chunk.HeadingPath} {chunk.Text}").ToHashSet(StringComparer.Ordinal);
        return (double)queryTerms.Count(chunkTerms.Contains) / queryTerms.Count;
    }

    private IndexSnapshot GetSnapshot()
    {
        lock (_gate)
        {
            return _snapshot ??= Load(options.Value.Path);
        }
    }

    private static IndexSnapshot Load(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            throw new InvalidOperationException(
                $"No index found at '{path}'. Run Rag.Ingestion first (see README, Quick start).");
        }

        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<IndexSnapshot>(stream, JsonOptions)
            ?? throw new InvalidOperationException($"Index file '{path}' is empty or invalid.");
    }

    private static async Task SaveAsync(IndexSnapshot snapshot, string path, CancellationToken cancellationToken)
    {
        var directory = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using var stream = File.Create(path);
        await JsonSerializer.SerializeAsync(stream, snapshot, JsonOptions, cancellationToken);
        Activity.Current?.SetTag("rag.index.path", path);
    }

    private sealed record IndexEntry(DocumentChunk Chunk, float[] Vector);

    private sealed record IndexSnapshot(IndexMetadata Metadata, List<IndexEntry> Entries);
}
