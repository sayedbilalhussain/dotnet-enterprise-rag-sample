using System.Text;
using Rag.Core.Documents;

namespace Rag.Core.Chunking;

/// <summary>
/// Structure-aware chunker: splits on Markdown headings first, then packs paragraphs
/// up to <see cref="ChunkingOptions.MaxChunkCharacters"/>. Each chunk keeps its heading path
/// (e.g. <c>Annual Leave Policy &gt; Carry-over</c>) so answers can cite a precise section.
/// Headings inside fenced code blocks are ignored.
/// </summary>
public sealed class MarkdownChunker(ChunkingOptions options)
{
    public MarkdownChunker()
        : this(new ChunkingOptions())
    {
    }

    public IReadOnlyList<DocumentChunk> Chunk(SourceDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var chunks = new List<DocumentChunk>();
        foreach (var section in SplitSections(document))
        {
            foreach (var text in PackParagraphs(section.Paragraphs))
            {
                chunks.Add(new DocumentChunk(
                    Id: $"{document.SourceId}-{chunks.Count:D3}",
                    SourceId: document.SourceId,
                    Title: document.Title,
                    Version: document.Version,
                    HeadingPath: section.HeadingPath,
                    Text: text,
                    GroupIds: document.GroupIds));
            }
        }

        return chunks;
    }

    private static IEnumerable<Section> SplitSections(SourceDocument document)
    {
        var headings = new List<(int Level, string Text)>();
        var paragraphs = new List<string>();
        var current = new StringBuilder();
        var inCodeFence = false;

        string HeadingPath() =>
            string.Join(" > ", new[] { document.Title }.Concat(headings.Select(h => h.Text))
                .Distinct(StringComparer.OrdinalIgnoreCase));

        void FlushParagraph()
        {
            if (current.Length > 0)
            {
                paragraphs.Add(current.ToString().Trim());
                current.Clear();
            }
        }

        foreach (var line in document.Body.ReplaceLineEndings("\n").Split('\n'))
        {
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                inCodeFence = !inCodeFence;
            }

            if (!inCodeFence && TryParseHeading(line, out var level, out var heading))
            {
                FlushParagraph();
                if (paragraphs.Count > 0)
                {
                    yield return new Section(HeadingPath(), [.. paragraphs]);
                    paragraphs.Clear();
                }

                headings.RemoveAll(h => h.Level >= level);
                headings.Add((level, heading));
                continue;
            }

            if (!inCodeFence && string.IsNullOrWhiteSpace(line))
            {
                FlushParagraph();
            }
            else
            {
                current.AppendLine(line);
            }
        }

        FlushParagraph();
        if (paragraphs.Count > 0)
        {
            yield return new Section(HeadingPath(), paragraphs);
        }
    }

    private IEnumerable<string> PackParagraphs(IReadOnlyList<string> paragraphs)
    {
        var buffer = new StringBuilder();
        foreach (var paragraph in paragraphs.Where(p => p.Length > 0))
        {
            if (buffer.Length > 0 && buffer.Length + paragraph.Length + 2 > options.MaxChunkCharacters)
            {
                yield return buffer.ToString();
                buffer.Clear();
            }

            if (paragraph.Length > options.MaxChunkCharacters)
            {
                foreach (var piece in SplitLongParagraph(paragraph, options.MaxChunkCharacters))
                {
                    yield return piece;
                }

                continue;
            }

            if (buffer.Length > 0)
            {
                buffer.Append("\n\n");
            }

            buffer.Append(paragraph);
        }

        if (buffer.Length > 0)
        {
            yield return buffer.ToString();
        }
    }

    /// <summary>Splits an oversized paragraph on whitespace so no word is cut in half.</summary>
    private static IEnumerable<string> SplitLongParagraph(string paragraph, int max)
    {
        var start = 0;
        while (start < paragraph.Length)
        {
            var length = Math.Min(max, paragraph.Length - start);
            if (start + length < paragraph.Length)
            {
                var lastSpace = paragraph.LastIndexOf(' ', start + length - 1, length);
                if (lastSpace > start)
                {
                    length = lastSpace - start;
                }
            }

            yield return paragraph.Substring(start, length).Trim();
            start += length;
        }
    }

    private static bool TryParseHeading(string line, out int level, out string text)
    {
        level = 0;
        while (level < line.Length && line[level] == '#')
        {
            level++;
        }

        if (level is >= 1 and <= 6 && level < line.Length && line[level] == ' ')
        {
            text = line[(level + 1)..].Trim();
            return text.Length > 0;
        }

        text = string.Empty;
        return false;
    }

    private sealed record Section(string HeadingPath, IReadOnlyList<string> Paragraphs);
}
