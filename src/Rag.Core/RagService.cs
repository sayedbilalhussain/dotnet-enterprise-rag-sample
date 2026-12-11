using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Rag.Core.Generation;
using Rag.Core.Retrieval;
using Rag.Core.Telemetry;

namespace Rag.Core;

/// <summary>
/// The query pipeline: retrieve (security-trimmed) → generate (grounded, cited) → cache per permission scope.
/// </summary>
public sealed class RagService(
    IRetriever retriever,
    IAnswerGenerator generator,
    IMemoryCache cache,
    IOptions<RagOptions> options)
{
    public async Task<RagAnswer> AskAsync(string question, UserScope user, int? topK = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(question);
        ArgumentNullException.ThrowIfNull(user);

        var settings = options.Value;
        var k = Math.Clamp(topK ?? settings.DefaultTopK, 1, settings.MaxTopK);

        using var activity = RagTelemetry.Source.StartActivity(RagTelemetry.AskActivity);
        activity?.SetTag("rag.top_k", k);
        activity?.SetTag("rag.group_count", user.GroupIds.Count);

        var cacheKey = AnswerCacheKey.Create(question, user.GroupIds, k);
        if (settings.AnswerCacheDuration > TimeSpan.Zero && cache.TryGetValue(cacheKey, out RagAnswer? cached) && cached is not null)
        {
            activity?.SetTag("rag.cache_hit", true);
            return cached;
        }

        IReadOnlyList<ChunkHit> hits;
        using (var retrieveActivity = RagTelemetry.Source.StartActivity(RagTelemetry.RetrieveActivity))
        {
            hits = await retriever.RetrieveAsync(new RetrievalRequest(question, user.GroupIds, k), cancellationToken);
            retrieveActivity?.SetTag("rag.hit_count", hits.Count);
            retrieveActivity?.SetTag("rag.chunk_ids", string.Join(',', hits.Select(h => h.Chunk.Id)));
        }

        var answer = await generator.GenerateAsync(question, hits, cancellationToken);

        if (settings.AnswerCacheDuration > TimeSpan.Zero && answer.Grounded)
        {
            cache.Set(cacheKey, answer, settings.AnswerCacheDuration);
        }

        return answer;
    }
}
