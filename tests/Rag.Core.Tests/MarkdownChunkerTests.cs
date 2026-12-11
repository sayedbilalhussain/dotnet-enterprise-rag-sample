using Rag.Core.Chunking;
using Rag.Core.Documents;

namespace Rag.Core.Tests;

public sealed class MarkdownChunkerTests
{
    private const string Sample =
        """
        ---
        title: Travel Policy
        version: 2026-05
        groups: [all-employees, "finance"]
        ---

        # Travel Policy

        Intro paragraph.

        ## Booking

        Book through the travel portal.

        ### Hotels

        Hotels up to 150 EUR per night.

        ## Approvals

        Managers approve trips.

        ```bash
        # this is a shell comment, not a heading
        echo done
        ```
        """;

    [Fact]
    public void Parse_reads_front_matter()
    {
        var doc = MarkdownDocumentLoader.Parse("travel-policy", Sample);

        Assert.Equal("Travel Policy", doc.Title);
        Assert.Equal("2026-05", doc.Version);
        Assert.Equal(["all-employees", "finance"], doc.GroupIds);
        Assert.DoesNotContain("groups:", doc.Body, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_rejects_documents_without_groups()
    {
        const string noGroups = "---\ntitle: Open\n---\nBody";

        Assert.Throws<FormatException>(() => MarkdownDocumentLoader.Parse("open", noGroups));
    }

    [Fact]
    public void Chunks_keep_heading_path_and_metadata()
    {
        var chunks = new MarkdownChunker().Chunk(MarkdownDocumentLoader.Parse("travel-policy", Sample));

        Assert.Collection(
            chunks,
            c => Assert.Equal("Travel Policy", c.HeadingPath),
            c => Assert.Equal("Travel Policy > Booking", c.HeadingPath),
            c => Assert.Equal("Travel Policy > Booking > Hotels", c.HeadingPath),
            c => Assert.Equal("Travel Policy > Approvals", c.HeadingPath));

        Assert.All(chunks, c =>
        {
            Assert.Equal("travel-policy", c.SourceId);
            Assert.Equal("2026-05", c.Version);
            Assert.Equal(["all-employees", "finance"], c.GroupIds);
        });
    }

    [Fact]
    public void Headings_inside_code_fences_are_not_sections()
    {
        var chunks = new MarkdownChunker().Chunk(MarkdownDocumentLoader.Parse("travel-policy", Sample));

        var approvals = chunks.Single(c => c.HeadingPath.EndsWith("Approvals", StringComparison.Ordinal));
        Assert.Contains("# this is a shell comment", approvals.Text, StringComparison.Ordinal);
        Assert.DoesNotContain(chunks, c => c.HeadingPath.Contains("shell comment", StringComparison.Ordinal));
    }

    [Fact]
    public void Long_sections_are_split_without_exceeding_the_limit()
    {
        var paragraphs = string.Join("\n\n", Enumerable.Range(1, 30).Select(i => $"Paragraph {i} " + string.Concat(Enumerable.Repeat("lorem ipsum ", 8))));
        var doc = new SourceDocument("long", "Long", "1", ["g"], "# Long\n\n" + paragraphs + "\n\n" + string.Concat(Enumerable.Repeat("word ", 400)));
        var chunker = new MarkdownChunker(new ChunkingOptions { MaxChunkCharacters = 300 });

        var chunks = chunker.Chunk(doc);

        Assert.True(chunks.Count > 5);
        Assert.All(chunks, c => Assert.InRange(c.Text.Length, 1, 300));
        Assert.Equal(chunks.Count, chunks.Select(c => c.Id).Distinct().Count());
    }

    [Fact]
    public void Chunk_ids_are_deterministic()
    {
        var doc = MarkdownDocumentLoader.Parse("travel-policy", Sample);

        var first = new MarkdownChunker().Chunk(doc).Select(c => c.Id);
        var second = new MarkdownChunker().Chunk(doc).Select(c => c.Id);

        Assert.Equal(first, second);
        Assert.Equal("travel-policy-000", first.First());
    }

    [Fact]
    public void Sample_documents_all_load_and_chunk()
    {
        var docs = MarkdownDocumentLoader.LoadDirectory(Rag.Tests.Shared.TestPaths.SampleDocs);

        Assert.InRange(docs.Count, 6, 10);
        Assert.All(docs, d => Assert.NotEmpty(new MarkdownChunker().Chunk(d)));
    }
}
