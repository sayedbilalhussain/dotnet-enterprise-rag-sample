using System.Diagnostics;

namespace Rag.Core.Telemetry;

/// <summary>
/// One <see cref="ActivitySource"/> for the whole pipeline. Register it with
/// <c>tracing.AddSource(RagTelemetry.SourceName)</c> to export embed / retrieve / generate spans.
/// </summary>
public static class RagTelemetry
{
    public const string SourceName = "Rag";

    public const string AskActivity = "rag.ask";
    public const string EmbedActivity = "rag.embed";
    public const string RetrieveActivity = "rag.retrieve";
    public const string GenerateActivity = "rag.generate";

    public static readonly ActivitySource Source = new(SourceName);
}
