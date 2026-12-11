namespace Rag.Core.Retrieval;

public sealed class InMemoryIndexOptions
{
    /// <summary>JSON file the index is persisted to by ingestion and loaded from by the API.</summary>
    public string Path { get; set; } = "data/index.ollama.json";

    /// <summary>Weight of the keyword-overlap bonus added to the cosine score (0 disables it).</summary>
    public double KeywordBoost { get; set; } = 0.15;

    /// <summary>Hits scoring below this value are dropped. 0 keeps everything the filter allows.</summary>
    public double MinScore { get; set; }
}
