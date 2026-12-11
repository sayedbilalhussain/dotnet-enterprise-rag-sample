using System.Globalization;
using Rag.Core.Retrieval;

namespace Rag.Eval;

public sealed record CaseResult(GoldenCase Case, IReadOnlyList<string> RetrievedSources, double? Recall, double? ReciprocalRank, bool Leaked);

public sealed record EvalReport(IReadOnlyList<CaseResult> Results, int K)
{
    private IEnumerable<CaseResult> Scored => Results.Where(r => r.Recall is not null);

    public double RecallAtK => Scored.Any() ? Scored.Average(r => r.Recall!.Value) : 0;

    public double MeanReciprocalRank => Scored.Any() ? Scored.Average(r => r.ReciprocalRank!.Value) : 0;

    public int Leaks => Results.Count(r => r.Leaked);
}

/// <summary>Runs every golden case through the retriever and scores it at the source-document level.</summary>
public static class EvalRunner
{
    public static async Task<EvalReport> RunAsync(IRetriever retriever, IReadOnlyList<GoldenCase> cases, int k, CancellationToken cancellationToken)
    {
        var results = new List<CaseResult>(cases.Count);
        foreach (var c in cases)
        {
            var hits = await retriever.RetrieveAsync(new RetrievalRequest(c.Question, c.Groups, k), cancellationToken);
            var sources = hits.Select(h => h.Chunk.SourceId).Distinct(StringComparer.Ordinal).ToList();

            double? recall = null, rr = null;
            if (c.ExpectedSources.Count > 0)
            {
                recall = (double)c.ExpectedSources.Count(sources.Contains) / c.ExpectedSources.Count;
                var firstRank = sources.FindIndex(c.ExpectedSources.Contains);
                rr = firstRank < 0 ? 0 : 1.0 / (firstRank + 1);
            }

            var forbidden = c.ForbiddenSources ?? [];
            var leaked = forbidden.Contains("*") ? hits.Count > 0 : sources.Any(forbidden.Contains);

            results.Add(new CaseResult(c, sources, recall, rr, leaked));
        }

        return new EvalReport(results, k);
    }

    public static void Print(EvalReport report, TextWriter output)
    {
        foreach (var r in report.Results)
        {
            var status = r.Leaked ? "LEAK" : r.Recall switch { null => "ok  ", 1.0 => "hit ", > 0 => "part", _ => "miss" };
            var groups = r.Case.Groups.Count == 0 ? "(none)" : string.Join(',', r.Case.Groups);
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"[{status}] {r.Case.Question}"));
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"        groups={groups} retrieved={string.Join(", ", r.RetrievedSources)}"));
        }

        output.WriteLine();
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"cases={report.Results.Count} k={report.K} recall@{report.K}={report.RecallAtK:F3} mrr={report.MeanReciprocalRank:F3} leaks={report.Leaks}"));
    }
}
