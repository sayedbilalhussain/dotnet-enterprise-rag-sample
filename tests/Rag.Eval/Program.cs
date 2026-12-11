using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OllamaSharp;
using Rag.Core.Chunking;
using Rag.Core.Embeddings;
using Rag.Core.Retrieval;
using Rag.Eval;
using Rag.Ingestion;

// Usage:
//   dotnet run --project tests/Rag.Eval                       (fake embedder, no models; what CI runs)
//   dotnet run --project tests/Rag.Eval -- --embedder ollama   (real embeddings from a running Ollama server)
// Options: --k 5 --threshold 0.8 --docs ../../samples/docs --golden golden-set.json --ollama http://localhost:11434
var arguments = ParseArgs(args);
var k = int.Parse(arguments.GetValueOrDefault("k", "5"), CultureInfo.InvariantCulture);
var threshold = double.Parse(arguments.GetValueOrDefault("threshold", "0.8"), CultureInfo.InvariantCulture);
var docsPath = arguments.GetValueOrDefault("docs", "../../samples/docs");
var goldenPath = arguments.GetValueOrDefault("golden", Path.Combine(AppContext.BaseDirectory, "golden-set.json"));
var embedderName = arguments.GetValueOrDefault("embedder", "fake");

using IEmbeddingGenerator<string, Embedding<float>> embedder = embedderName switch
{
    "fake" => new HashingEmbeddingGenerator(),
    "ollama" => new OllamaApiClient(new Uri(arguments.GetValueOrDefault("ollama", "http://localhost:11434")), arguments.GetValueOrDefault("model", "nomic-embed-text")),
    _ => throw new ArgumentException($"Unknown --embedder '{embedderName}'. Use 'fake' or 'ollama'."),
};

// Same ingestion code as Rag.Ingestion, writing to an in-memory index (no file).
var store = new InMemoryVectorStore(embedder, Options.Create(new InMemoryIndexOptions { Path = string.Empty }));
var pipeline = new IngestionPipeline(
    new MarkdownChunker(),
    embedder,
    store,
    Options.Create(new IngestionOptions { DocsPath = docsPath }),
    NullLogger<IngestionPipeline>.Instance);

using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(10));
await pipeline.RunAsync(cts.Token);

var cases = JsonSerializer.Deserialize<List<GoldenCase>>(await File.ReadAllTextAsync(goldenPath, cts.Token), new JsonSerializerOptions(JsonSerializerDefaults.Web))
    ?? throw new InvalidOperationException($"Golden set '{goldenPath}' is empty.");

var report = await EvalRunner.RunAsync(store, cases, k, cts.Token);

Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Embedder: {embedderName}, chunks indexed: {store.Count}"));
EvalRunner.Print(report, Console.Out);

var passed = report.RecallAtK >= threshold && report.Leaks == 0;
Console.WriteLine(passed
    ? string.Create(CultureInfo.InvariantCulture, $"PASS (threshold {threshold:F2}, no permission leaks)")
    : string.Create(CultureInfo.InvariantCulture, $"FAIL (threshold {threshold:F2}, leaks must be 0)"));
return passed ? 0 : 1;

static Dictionary<string, string> ParseArgs(string[] args)
{
    var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (var i = 0; i < args.Length - 1; i++)
    {
        if (args[i].StartsWith("--", StringComparison.Ordinal))
        {
            result[args[i][2..]] = args[++i];
        }
    }

    return result;
}
