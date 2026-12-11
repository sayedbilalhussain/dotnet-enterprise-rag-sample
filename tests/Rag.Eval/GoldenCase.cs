namespace Rag.Eval;

/// <summary>
/// One evaluation case. <see cref="ExpectedSources"/> should appear in the top k; <see cref="ForbiddenSources"/>
/// must never appear (security trimming). "*" in forbidden sources means "no results at all".
/// </summary>
public sealed record GoldenCase(
    string Question,
    IReadOnlyList<string> Groups,
    IReadOnlyList<string> ExpectedSources,
    IReadOnlyList<string>? ForbiddenSources = null,
    string? Note = null);
