namespace Rag.Providers.Azure;

/// <summary>
/// Settings for Azure OpenAI models deployed in an Azure AI Foundry (Microsoft Foundry) project,
/// plus the Azure AI Search index. There are no keys here: authentication uses Microsoft Entra ID.
/// </summary>
public sealed class AzureFoundryOptions
{
    public const string SectionName = "AzureFoundry";

    /// <summary>Azure OpenAI endpoint of the Foundry resource, e.g. <c>https://my-foundry.openai.azure.com/</c>.</summary>
    public Uri? OpenAIEndpoint { get; set; }

    public string ChatDeployment { get; set; } = "gpt-4o-mini";

    public string EmbeddingDeployment { get; set; } = "text-embedding-3-small";

    /// <summary>Must match the embedding model's output size (1536 for text-embedding-3-small).</summary>
    public int EmbeddingDimensions { get; set; } = 1536;

    /// <summary>Azure AI Search endpoint, e.g. <c>https://my-search.search.windows.net</c>.</summary>
    public Uri? SearchEndpoint { get; set; }

    public string IndexName { get; set; } = "rag-chunks";

    public string SemanticConfiguration { get; set; } = "default";

    /// <summary>Use the semantic ranker on top of hybrid (keyword + vector) search. Requires a tier that supports it.</summary>
    public bool UseSemanticRanker { get; set; } = true;

    /// <summary>Optional client ID of a user-assigned managed identity.</summary>
    public string? ManagedIdentityClientId { get; set; }
}
