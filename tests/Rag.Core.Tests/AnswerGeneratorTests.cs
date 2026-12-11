using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Rag.Core.Chunking;
using Rag.Core.Generation;
using Rag.Core.Retrieval;
using Rag.Tests.Shared;

namespace Rag.Core.Tests;

public sealed class AnswerGeneratorTests
{
    private static readonly ChunkHit[] Hits =
    [
        new(new DocumentChunk("leave-001", "leave", "Leave", "2026-03", "Leave > Carry-over", "Up to 5 days carry over.", ["all"]), 0.9),
        new(new DocumentChunk("leave-002", "leave", "Leave", "2026-03", "Leave > Expiry", "Carried days expire 31 March.", ["all"]), 0.8),
    ];

    private static AnswerGenerator Create(FakeChatClient chat) =>
        new(chat, Options.Create(new RagOptions()), NullLogger<AnswerGenerator>.Instance);

    [Fact]
    public async Task No_hits_returns_no_information_without_calling_the_model()
    {
        var chat = new FakeChatClient("should not be called");

        var answer = await Create(chat).GenerateAsync("Anything?", [], TestContext.Current.CancellationToken);

        Assert.Same(RagAnswer.NoInformation, answer);
        Assert.Empty(chat.Calls);
    }

    [Fact]
    public async Task Valid_citations_are_mapped_to_chunks()
    {
        var answer = await Create(new FakeChatClient("Up to 5 days [1], used by 31 March [2]."))
            .GenerateAsync("How much leave carries over?", Hits, TestContext.Current.CancellationToken);

        Assert.True(answer.Grounded);
        Assert.Equal(["leave-001", "leave-002"], answer.Citations.Select(c => c.ChunkId));
        Assert.Equal("Leave > Expiry", answer.Citations[1].Section);
    }

    [Fact]
    public async Task Only_cited_sources_are_returned()
    {
        var answer = await Create(new FakeChatClient("Up to 5 days [1]."))
            .GenerateAsync("How much leave carries over?", Hits, TestContext.Current.CancellationToken);

        Assert.Single(answer.Citations);
    }

    [Theory]
    [InlineData("Up to 5 days [3].")]
    [InlineData("Up to 5 days, no citation.")]
    public async Task Answers_with_invalid_or_missing_citations_are_discarded(string modelReply)
    {
        var answer = await Create(new FakeChatClient(modelReply))
            .GenerateAsync("How much leave carries over?", Hits, TestContext.Current.CancellationToken);

        Assert.False(answer.Grounded);
        Assert.Equal(PromptBuilder.NoAnswer, answer.Answer);
    }
}
