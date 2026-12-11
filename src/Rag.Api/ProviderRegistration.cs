using Microsoft.Extensions.Configuration;

namespace Microsoft.Extensions.DependencyInjection;

internal static class ProviderRegistration
{
    /// <summary>Selects the AI provider from <c>AI:Provider</c>. The rest of the pipeline does not change.</summary>
    public static IServiceCollection AddRagProvider(this IServiceCollection services, IConfiguration configuration) =>
        configuration["AI:Provider"] switch
        {
            "Ollama" => services.AddOllamaProvider(configuration),
            "AzureFoundry" => services.AddAzureFoundryProvider(configuration),
            var other => throw new InvalidOperationException($"Unknown AI:Provider '{other}'. Use 'Ollama' or 'AzureFoundry'."),
        };
}
