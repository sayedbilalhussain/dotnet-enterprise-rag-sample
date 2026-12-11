using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Rag.Core.Retrieval;
using Rag.Core.Telemetry;

namespace Rag.Core.Generation;

/// <summary>
/// Generates an answer with any <see cref="IChatClient"/> (Ollama, Azure OpenAI, ...) and refuses to
/// return answers whose citations do not match the sources that were supplied.
/// </summary>
public sealed partial class AnswerGenerator(
    IChatClient chatClient,
    IOptions<RagOptions> options,
    ILogger<AnswerGenerator> logger) : IAnswerGenerator
{
    public async Task<RagAnswer> GenerateAsync(string question, IReadOnlyList<ChunkHit> hits, CancellationToken cancellationToken = default)
    {
        if (hits.Count == 0)
        {
            // Nothing the caller may read matched: do not ask the model to guess.
            return RagAnswer.NoInformation;
        }

        using var activity = RagTelemetry.Source.StartActivity(RagTelemetry.GenerateActivity);

        var chatOptions = new ChatOptions
        {
            Temperature = options.Value.Temperature,
            MaxOutputTokens = options.Value.MaxOutputTokens,
        };

        var response = await chatClient.GetResponseAsync(PromptBuilder.Build(question, hits), chatOptions, cancellationToken);
        var text = response.Text.Trim();

        activity?.SetTag("gen_ai.usage.input_tokens", response.Usage?.InputTokenCount);
        activity?.SetTag("gen_ai.usage.output_tokens", response.Usage?.OutputTokenCount);

        var check = CitationValidator.Validate(text, hits.Count);
        activity?.SetTag("rag.citations.valid", check.IsValid);

        if (!check.IsValid)
        {
            LogInvalidCitations(logger, string.Join(',', check.Unknown), check.Cited.Count);
            return RagAnswer.NoInformation;
        }

        if (check.IsRefusal)
        {
            return RagAnswer.NoInformation;
        }

        var citations = check.Cited
            .Select(n => (Number: n, hits[n - 1].Chunk))
            .Select(x => new Citation(x.Number, x.Chunk.Id, x.Chunk.SourceId, x.Chunk.Title, x.Chunk.HeadingPath, x.Chunk.Version))
            .ToList();

        return new RagAnswer(text, citations, Grounded: true);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Discarded answer with invalid citations (unknown: [{Unknown}], valid: {ValidCount}).")]
    private static partial void LogInvalidCitations(ILogger logger, string unknown, int validCount);
}
