using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Rag.Core.Chunking;
using Rag.Core.Embeddings;
using Rag.Core.Retrieval;
using Rag.Ingestion;
using Rag.Tests.Shared;

namespace Rag.Api.Tests;

/// <summary>
/// Hosts the real API (Development environment, demo users) with the model replaced by a fake chat
/// client and the deterministic embedder, over an in-memory index of samples/docs.
/// </summary>
internal sealed class ApiFactory(int permitsPerMinute = 100) : WebApplicationFactory<Program>
{
    public FakeChatClient Chat { get; } = new(messages => "Answer from the first source [1].");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("AI:Provider", "Ollama");
        builder.UseSetting("Ollama:Index:Path", string.Empty);
        builder.UseSetting("RateLimiting:AskPermitsPerMinute", permitsPerMinute.ToString(System.Globalization.CultureInfo.InvariantCulture));

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IChatClient>(Chat);
            services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(new HashingEmbeddingGenerator());
            services.AddSingleton(sp =>
            {
                var store = new InMemoryVectorStore(
                    sp.GetRequiredService<IEmbeddingGenerator<string, Embedding<float>>>(),
                    Options.Create(new InMemoryIndexOptions { Path = string.Empty }));
                IngestAsync(store, sp.GetRequiredService<IEmbeddingGenerator<string, Embedding<float>>>()).GetAwaiter().GetResult();
                return store;
            });
        });
    }

    internal static Task IngestAsync(IChunkIndexWriter writer, IEmbeddingGenerator<string, Embedding<float>> embedder) =>
        new IngestionPipeline(
                new MarkdownChunker(),
                embedder,
                writer,
                Options.Create(new IngestionOptions { DocsPath = TestPaths.SampleDocs }),
                Microsoft.Extensions.Logging.Abstractions.NullLogger<IngestionPipeline>.Instance)
            .RunAsync(CancellationToken.None);
}
