using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using OllamaSharp;
using Rag.Core.Retrieval;
using Rag.Core.Telemetry;
using Rag.Providers.Ollama;

namespace Microsoft.Extensions.DependencyInjection;

public static class OllamaServiceCollectionExtensions
{
    /// <summary>
    /// Registers chat and embeddings served by Ollama (via OllamaSharp, which implements the
    /// Microsoft.Extensions.AI abstractions) and the file-backed in-memory vector store.
    /// </summary>
    /// <summary>Name of the <see cref="HttpClient"/> used for Ollama; configure it to add proxies, handlers or resilience.</summary>
    public const string HttpClientName = "Ollama";

    public static IServiceCollection AddOllamaProvider(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var section = configuration.GetSection(OllamaOptions.SectionName);
        services.AddOptions<OllamaOptions>().Bind(section);
        services.AddOptions<InMemoryIndexOptions>().Bind(section.GetSection(nameof(OllamaOptions.Index)));

        services.AddHttpClient(HttpClientName, (sp, http) =>
        {
            var options = sp.GetRequiredService<IOptions<OllamaOptions>>().Value;
            http.BaseAddress = options.Endpoint;
            http.Timeout = options.RequestTimeout;
        });

        services.AddChatClient(sp => CreateClient(sp, o => o.ChatModel))
            .UseOpenTelemetry(sourceName: RagTelemetry.SourceName)
            .UseLogging();

        services.AddEmbeddingGenerator(sp => CreateClient(sp, o => o.EmbeddingModel))
            .UseOpenTelemetry(sourceName: RagTelemetry.SourceName);

        services.AddSingleton<InMemoryVectorStore>();
        services.AddSingleton<IRetriever>(sp => sp.GetRequiredService<InMemoryVectorStore>());
        services.AddSingleton<IChunkIndexWriter>(sp => sp.GetRequiredService<InMemoryVectorStore>());

        return services;
    }

    private static OllamaApiClient CreateClient(IServiceProvider services, Func<OllamaOptions, string> model)
    {
        var options = services.GetRequiredService<IOptions<OllamaOptions>>().Value;
        var http = services.GetRequiredService<IHttpClientFactory>().CreateClient(HttpClientName);
        return new OllamaApiClient(http, model(options));
    }
}
