namespace Rag.Core;

public sealed class RagOptions
{
    public const string SectionName = "Rag";

    /// <summary>Chunks retrieved when the request does not ask for a specific number.</summary>
    public int DefaultTopK { get; set; } = 5;

    /// <summary>Hard cap on chunks per request. Keeps prompt size, latency and cost bounded.</summary>
    public int MaxTopK { get; set; } = 8;

    /// <summary>Maximum question length accepted by the API.</summary>
    public int MaxQuestionLength { get; set; } = 1000;

    public float Temperature { get; set; } = 0.1f;

    public int MaxOutputTokens { get; set; } = 500;

    /// <summary>How long identical questions from the same permission scope are served from cache. Zero disables caching.</summary>
    public TimeSpan AnswerCacheDuration { get; set; } = TimeSpan.FromMinutes(10);
}
