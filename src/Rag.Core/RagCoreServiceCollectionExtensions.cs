using Microsoft.Extensions.Configuration;
using Rag.Core;
using Rag.Core.Chunking;
using Rag.Core.Generation;

namespace Microsoft.Extensions.DependencyInjection;

public static class RagCoreServiceCollectionExtensions
{
    /// <summary>
    /// Registers the provider-agnostic pipeline. A provider package must also register
    /// <c>IChatClient</c>, <c>IEmbeddingGenerator</c>, <c>IRetriever</c> and <c>IChunkIndexWriter</c>.
    /// </summary>
    public static IServiceCollection AddRagCore(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<RagOptions>()
            .Bind(configuration.GetSection(RagOptions.SectionName))
            .Validate(o => o.DefaultTopK >= 1 && o.MaxTopK >= o.DefaultTopK, "Rag:DefaultTopK must be between 1 and Rag:MaxTopK.")
            .ValidateOnStart();
        services.AddOptions<ChunkingOptions>().Bind(configuration.GetSection($"{RagOptions.SectionName}:Chunking"));

        services.AddMemoryCache();
        services.AddSingleton(sp => new MarkdownChunker(sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<ChunkingOptions>>().Value));
        services.AddSingleton<IAnswerGenerator, AnswerGenerator>();
        services.AddSingleton<RagService>();

        return services;
    }
}
