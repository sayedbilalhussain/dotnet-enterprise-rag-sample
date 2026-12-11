using Microsoft.Extensions.Options;
using Rag.Core.Chunking;
using Rag.Core.Documents;
using Rag.Core.Embeddings;
using Rag.Core.Retrieval;
using Rag.Tests.Shared;

namespace Rag.Core.Tests;

public sealed class InMemoryVectorStoreTests
{
    private static async Task<InMemoryVectorStore> IndexSampleDocsAsync()
    {
        var embedder = new HashingEmbeddingGenerator();
        var store = new InMemoryVectorStore(embedder, Options.Create(new InMemoryIndexOptions { Path = string.Empty }));
        var chunks = MarkdownDocumentLoader.LoadDirectory(TestPaths.SampleDocs).SelectMany(new MarkdownChunker().Chunk).ToList();
        var vectors = await embedder.GenerateAsync(chunks.Select(c => c.Text));
        await store.WriteAsync(
            chunks.Zip(vectors, (c, v) => new EmbeddedChunk(c, v.Vector)).ToList(),
            new IndexMetadata(HashingEmbeddingGenerator.ModelId, embedder.Dimensions));
        return store;
    }

    [Fact]
    public async Task Caller_without_groups_gets_nothing()
    {
        var store = await IndexSampleDocsAsync();

        var hits = await store.RetrieveAsync(new RetrievalRequest("annual leave carry over", [], 5), TestContext.Current.CancellationToken);

        Assert.Empty(hits);
    }

    [Fact]
    public async Task Restricted_documents_are_trimmed_before_ranking()
    {
        var store = await IndexSampleDocsAsync();
        const string question = "When is the payroll cut-off date?";

        var engineer = await store.RetrieveAsync(new RetrievalRequest(question, ["all-employees", "engineering"], 8), TestContext.Current.CancellationToken);
        var finance = await store.RetrieveAsync(new RetrievalRequest(question, ["finance"], 8), TestContext.Current.CancellationToken);

        Assert.DoesNotContain(engineer, h => h.Chunk.SourceId == "payroll-processing-manual");
        Assert.Equal("payroll-processing-manual", finance[0].Chunk.SourceId);
    }

    [Fact]
    public async Task Top_k_is_respected_and_results_are_ordered()
    {
        var store = await IndexSampleDocsAsync();

        var hits = await store.RetrieveAsync(new RetrievalRequest("remote work VPN", ["all-employees"], 3), TestContext.Current.CancellationToken);

        Assert.Equal(3, hits.Count);
        Assert.True(hits.Zip(hits.Skip(1)).All(p => p.First.Score >= p.Second.Score));
    }

    [Fact]
    public async Task Query_embedding_with_different_dimensions_is_rejected()
    {
        // Index built with a 128-dimension model, queried with a 64-dimension one (e.g. after switching provider).
        var chunk = new DocumentChunk("c-000", "c", "C", "1", "C", "text", ["g"]);
        var store = new InMemoryVectorStore(new HashingEmbeddingGenerator(dimensions: 64), Options.Create(new InMemoryIndexOptions { Path = string.Empty }));
        await store.WriteAsync([new EmbeddedChunk(chunk, new float[128])], new IndexMetadata("other-model", 128), TestContext.Current.CancellationToken);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.RetrieveAsync(new RetrievalRequest("q", ["g"], 1), TestContext.Current.CancellationToken));
        Assert.Contains("Re-run ingestion", error.Message, StringComparison.Ordinal);
    }
}
