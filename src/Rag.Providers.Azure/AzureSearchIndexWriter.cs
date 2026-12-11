using Azure.Search.Documents;
using Azure.Search.Documents.Indexes;
using Azure.Search.Documents.Indexes.Models;
using Microsoft.Extensions.Options;
using Rag.Core.Retrieval;

namespace Rag.Providers.Azure;

/// <summary>Creates or updates the Azure AI Search index schema and uploads chunks in batches.</summary>
public sealed class AzureSearchIndexWriter(
    SearchIndexClient indexClient,
    SearchClient searchClient,
    IOptions<AzureFoundryOptions> options) : IChunkIndexWriter
{
    public const string VectorField = "content_vector";

    public static readonly IReadOnlyList<string> RetrievableFields = ["id", "source_id", "title", "section", "version", "content", "group_ids"];

    private const int BatchSize = 500;
    private const string VectorProfile = "default-vector-profile";
    private const string HnswConfig = "default-hnsw";

    public async Task WriteAsync(IReadOnlyList<EmbeddedChunk> chunks, IndexMetadata metadata, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(chunks);
        ArgumentNullException.ThrowIfNull(metadata);

        await indexClient.CreateOrUpdateIndexAsync(BuildIndex(options.Value, metadata.Dimensions), cancellationToken: cancellationToken);

        foreach (var batch in chunks.Chunk(BatchSize))
        {
            var documents = batch.Select(c => ChunkSearchDocument.From(c.Chunk, c.Vector));
            await searchClient.MergeOrUploadDocumentsAsync(documents, new IndexDocumentsOptions { ThrowOnAnyError = true }, cancellationToken);
        }
    }

    internal static SearchIndex BuildIndex(AzureFoundryOptions settings, int dimensions)
    {
        var index = new SearchIndex(settings.IndexName)
        {
            Fields =
            {
                new SearchField("id", SearchFieldDataType.String) { IsKey = true, IsFilterable = true },
                new SearchField("source_id", SearchFieldDataType.String) { IsFilterable = true, IsFacetable = true },
                new SearchField("title", SearchFieldDataType.String) { IsSearchable = true },
                new SearchField("section", SearchFieldDataType.String) { IsSearchable = true },
                new SearchField("version", SearchFieldDataType.String) { IsFilterable = true },
                new SearchField("content", SearchFieldDataType.String) { IsSearchable = true, AnalyzerName = LexicalAnalyzerName.EnMicrosoft },
                new SearchField("group_ids", SearchFieldDataType.Collection(SearchFieldDataType.String)) { IsFilterable = true },
                new SearchField(VectorField, SearchFieldDataType.Collection(SearchFieldDataType.Single))
                {
                    IsSearchable = true,
                    VectorSearchDimensions = dimensions,
                    VectorSearchProfileName = VectorProfile,
                },
            },
            VectorSearch = new VectorSearch
            {
                Profiles = { new VectorSearchProfile(VectorProfile, HnswConfig) },
                Algorithms = { new HnswAlgorithmConfiguration(HnswConfig) },
            },
            SemanticSearch = new SemanticSearch
            {
                DefaultConfigurationName = settings.SemanticConfiguration,
                Configurations =
                {
                    new SemanticConfiguration(settings.SemanticConfiguration, new SemanticPrioritizedFields
                    {
                        TitleField = new SemanticField("title"),
                        ContentFields = { new SemanticField("content") },
                        KeywordsFields = { new SemanticField("section") },
                    }),
                },
            },
        };

        return index;
    }
}
