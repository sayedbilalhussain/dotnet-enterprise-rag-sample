using Rag.Core.Retrieval;

namespace Rag.Providers.Ollama;

public sealed class OllamaOptions
{
    public const string SectionName = "Ollama";

    /// <summary>Ollama server URL. Can be a workstation, a GPU VM or a container in your own cluster.</summary>
    public Uri Endpoint { get; set; } = new("http://localhost:11434");

    public string ChatModel { get; set; } = "llama3.1:8b";

    public string EmbeddingModel { get; set; } = "nomic-embed-text";

    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>Where the file-backed vector index lives. Each provider keeps its own index (different embedding models).</summary>
    public InMemoryIndexOptions Index { get; set; } = new();
}
