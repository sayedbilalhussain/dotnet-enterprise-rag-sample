namespace Rag.Core.Generation;

/// <summary>A source the answer actually cites, numbered as in the answer text.</summary>
public sealed record Citation(int Number, string ChunkId, string SourceId, string Title, string Section, string Version);

/// <param name="Answer">Answer text with <c>[n]</c> markers, or the fixed "no information" reply.</param>
/// <param name="Citations">Only the sources the answer cites.</param>
/// <param name="Grounded">False when nothing was retrieved or the model's citations failed validation.</param>
public sealed record RagAnswer(string Answer, IReadOnlyList<Citation> Citations, bool Grounded)
{
    public static RagAnswer NoInformation { get; } = new(PromptBuilder.NoAnswer, [], Grounded: false);
}
