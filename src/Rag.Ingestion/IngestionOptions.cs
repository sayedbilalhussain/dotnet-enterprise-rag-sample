namespace Rag.Ingestion;

public sealed class IngestionOptions
{
    public const string SectionName = "Ingestion";

    public string DocsPath { get; set; } = "../../samples/docs";

    public int EmbeddingBatchSize { get; set; } = 16;
}
