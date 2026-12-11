using Azure.Search.Documents;
using Azure.Search.Documents.Models;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using Rag.Core.Retrieval;
using Rag.Core.Telemetry;

namespace Rag.Providers.Azure;

/// <summary>
/// Hybrid retrieval on Azure AI Search: BM25 keyword search and vector search over the same query,
/// fused by the service, optionally re-ranked by the semantic ranker, always filtered by group.
/// </summary>
public sealed class AzureSearchRetriever(
    SearchClient searchClient,
    IEmbeddingGenerator<string, Embedding<float>> embeddings,
    IOptions<AzureFoundryOptions> options) : IRetriever
{
    private const int VectorCandidates = 50;

    public async Task<IReadOnlyList<ChunkHit>> RetrieveAsync(RetrievalRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.GroupIds.Count == 0 || request.TopK <= 0)
        {
            return [];
        }

        ReadOnlyMemory<float> vector;
        using (RagTelemetry.Source.StartActivity(RagTelemetry.EmbedActivity))
        {
            vector = await embeddings.GenerateVectorAsync(request.Query, cancellationToken: cancellationToken);
        }

        var settings = options.Value;
        var searchOptions = new SearchOptions
        {
            Size = request.TopK,
            Filter = SecurityFilter.ForGroups(request.GroupIds),
            VectorSearch = new VectorSearchOptions
            {
                Queries =
                {
                    new VectorizedQuery(vector)
                    {
                        KNearestNeighborsCount = Math.Max(VectorCandidates, request.TopK),
                        Fields = { AzureSearchIndexWriter.VectorField },
                    },
                },
            },
        };

        if (settings.UseSemanticRanker)
        {
            searchOptions.QueryType = SearchQueryType.Semantic;
            searchOptions.SemanticSearch = new SemanticSearchOptions { SemanticConfigurationName = settings.SemanticConfiguration };
        }

        foreach (var field in AzureSearchIndexWriter.RetrievableFields)
        {
            searchOptions.Select.Add(field);
        }

        var response = await searchClient.SearchAsync<ChunkSearchDocument>(request.Query, searchOptions, cancellationToken);

        var hits = new List<ChunkHit>(request.TopK);
        await foreach (var result in response.Value.GetResultsAsync().WithCancellation(cancellationToken))
        {
            var score = result.SemanticSearch?.RerankerScore ?? result.Score ?? 0;
            hits.Add(new ChunkHit(result.Document.ToChunk(), score));
        }

        return hits;
    }
}
