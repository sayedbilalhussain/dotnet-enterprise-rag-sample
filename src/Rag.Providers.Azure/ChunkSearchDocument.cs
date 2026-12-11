using System.Text.Json.Serialization;
using Rag.Core.Chunking;

namespace Rag.Providers.Azure;

/// <summary>Shape of a chunk in the Azure AI Search index. Field names match <see cref="AzureSearchIndexWriter"/>.</summary>
public sealed class ChunkSearchDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("source_id")]
    public string SourceId { get; set; } = string.Empty;

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("section")]
    public string Section { get; set; } = string.Empty;

    [JsonPropertyName("version")]
    public string Version { get; set; } = string.Empty;

    [JsonPropertyName("content")]
    public string Content { get; set; } = string.Empty;

    [JsonPropertyName("group_ids")]
    public IReadOnlyList<string> GroupIds { get; set; } = [];

    [JsonPropertyName("content_vector")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float[]? ContentVector { get; set; }

    public static ChunkSearchDocument From(DocumentChunk chunk, ReadOnlyMemory<float> vector) => new()
    {
        Id = chunk.Id,
        SourceId = chunk.SourceId,
        Title = chunk.Title,
        Section = chunk.HeadingPath,
        Version = chunk.Version,
        Content = chunk.Text,
        GroupIds = chunk.GroupIds,
        ContentVector = vector.ToArray(),
    };

    public DocumentChunk ToChunk() => new(Id, SourceId, Title, Version, Section, Content, GroupIds);
}
