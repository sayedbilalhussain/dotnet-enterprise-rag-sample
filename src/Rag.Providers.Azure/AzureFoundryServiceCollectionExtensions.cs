using Azure.AI.OpenAI;
using Azure.Core;
using Azure.Identity;
using Azure.Search.Documents;
using Azure.Search.Documents.Indexes;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Rag.Core.Retrieval;
using Rag.Core.Telemetry;
using Rag.Providers.Azure;

namespace Microsoft.Extensions.DependencyInjection;

public static class AzureFoundryServiceCollectionExtensions
{
    /// <summary>
    /// Registers Azure OpenAI chat and embeddings from an Azure AI Foundry deployment and Azure AI Search
    /// retrieval. Authentication is Microsoft Entra ID only (<see cref="DefaultAzureCredential"/>):
    /// managed identity in Azure, <c>az login</c> on a developer machine. No API keys are read.
    /// </summary>
    public static IServiceCollection AddAzureFoundryProvider(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<AzureFoundryOptions>()
            .Bind(configuration.GetSection(AzureFoundryOptions.SectionName))
            .Validate(o => o.OpenAIEndpoint is not null, "AzureFoundry:OpenAIEndpoint is required.")
            .Validate(o => o.SearchEndpoint is not null, "AzureFoundry:SearchEndpoint is required.")
            .ValidateOnStart();

        services.AddSingleton<TokenCredential>(sp =>
        {
            var o = sp.GetRequiredService<IOptions<AzureFoundryOptions>>().Value;
            return new DefaultAzureCredential(new DefaultAzureCredentialOptions { ManagedIdentityClientId = o.ManagedIdentityClientId });
        });

        services.AddSingleton(sp => new AzureOpenAIClient(
            sp.GetRequiredService<IOptions<AzureFoundryOptions>>().Value.OpenAIEndpoint!,
            sp.GetRequiredService<TokenCredential>()));

        services.AddChatClient(sp => sp.GetRequiredService<AzureOpenAIClient>()
                .GetChatClient(sp.GetRequiredService<IOptions<AzureFoundryOptions>>().Value.ChatDeployment)
                .AsIChatClient())
            .UseOpenTelemetry(sourceName: RagTelemetry.SourceName)
            .UseLogging();

        services.AddEmbeddingGenerator(sp => sp.GetRequiredService<AzureOpenAIClient>()
                .GetEmbeddingClient(sp.GetRequiredService<IOptions<AzureFoundryOptions>>().Value.EmbeddingDeployment)
                .AsIEmbeddingGenerator())
            .UseOpenTelemetry(sourceName: RagTelemetry.SourceName);

        services.AddSingleton(sp =>
        {
            var o = sp.GetRequiredService<IOptions<AzureFoundryOptions>>().Value;
            return new SearchIndexClient(o.SearchEndpoint!, sp.GetRequiredService<TokenCredential>());
        });
        services.AddSingleton(sp =>
        {
            var o = sp.GetRequiredService<IOptions<AzureFoundryOptions>>().Value;
            return sp.GetRequiredService<SearchIndexClient>().GetSearchClient(o.IndexName);
        });

        services.AddSingleton<IRetriever, AzureSearchRetriever>();
        services.AddSingleton<IChunkIndexWriter, AzureSearchIndexWriter>();

        return services;
    }
}
