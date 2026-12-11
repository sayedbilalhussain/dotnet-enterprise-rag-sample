using Microsoft.Extensions.AI;
using Rag.Core.Retrieval;

namespace Rag.Core.Embeddings;

/// <summary>
/// Deterministic, offline embedding generator based on feature hashing of word tokens.
/// It captures lexical overlap only (no semantics) and exists so tests and CI evaluation can run
/// the real retrieval pipeline without a model. Do not use it to judge answer quality.
/// </summary>
public sealed class HashingEmbeddingGenerator(int dimensions = 256) : IEmbeddingGenerator<string, Embedding<float>>
{
    public const string ModelId = "hashing-bow";

    private readonly EmbeddingGeneratorMetadata _metadata = new(nameof(HashingEmbeddingGenerator), defaultModelId: ModelId, defaultModelDimensions: dimensions);

    public int Dimensions { get; } = dimensions > 0 ? dimensions : throw new ArgumentOutOfRangeException(nameof(dimensions));

    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> values,
        EmbeddingGenerationOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);
        var result = new GeneratedEmbeddings<Embedding<float>>(values.Select(v => new Embedding<float>(Embed(v)) { ModelId = ModelId }));
        return Task.FromResult(result);
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && serviceType == typeof(EmbeddingGeneratorMetadata) ? _metadata
        : serviceKey is null && serviceType.IsInstanceOfType(this) ? this
        : null;

    public void Dispose()
    {
    }

    private float[] Embed(string text)
    {
        var vector = new float[Dimensions];
        foreach (var token in TextTokenizer.Tokenize(text))
        {
            var hash = Fnv1a(token);
            vector[hash % (uint)Dimensions] += (hash & 0x8000_0000) == 0 ? 1f : -1f;
        }

        var norm = MathF.Sqrt(vector.Sum(v => v * v));
        if (norm > 0)
        {
            for (var i = 0; i < vector.Length; i++)
            {
                vector[i] /= norm;
            }
        }

        return vector;
    }

    /// <summary>32-bit FNV-1a: stable across processes and platforms, unlike <see cref="string.GetHashCode()"/>.</summary>
    private static uint Fnv1a(string value)
    {
        var hash = 2166136261u;
        foreach (var c in value)
        {
            hash = (hash ^ c) * 16777619u;
        }

        return hash;
    }
}
