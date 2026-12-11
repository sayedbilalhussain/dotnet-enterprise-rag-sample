# Architecture

This mirrors the two pipelines in [Enterprise RAG Architecture: Azure OpenAI & ASP.NET Core](https://www.sayedbilal.com/articles/enterprise-rag-architecture): ingestion, which runs offline, and the query path, which runs per request.

## Ingestion pipeline

```mermaid
flowchart LR
    A["samples/docs/*.md<br/>front matter: title, version, groups"] --> B["MarkdownDocumentLoader<br/>(fails if no groups)"]
    B --> C["MarkdownChunker<br/>headings → sections → paragraphs"]
    C --> D["IEmbeddingGenerator<br/>heading path + text"]
    D --> E{AI:Provider}
    E -- Ollama --> F[("InMemoryVectorStore<br/>data/index.ollama.json")]
    E -- AzureFoundry --> G[("Azure AI Search index<br/>content, content_vector, group_ids")]
```

- Chunk IDs are deterministic (`<source-id>-<ordinal>`), so re-ingesting overwrites the same documents.
- The index stores the embedding model and its dimensions. The local store refuses to query with a model of a different size.

## Query pipeline (`POST /ask`)

```mermaid
sequenceDiagram
    autonumber
    participant C as Client
    participant API as Rag.Api
    participant RS as RagService
    participant R as IRetriever
    participant M as IChatClient
    C->>API: POST /ask { question } + token
    API->>API: authenticate, rate limit (per user)
    API->>API: UserScope from claims (oid, groups)
    API->>RS: AskAsync(question, scope, topK ≤ MaxTopK)
    RS->>RS: cache lookup (question + groups + k)
    RS->>R: RetrieveAsync(query, groups, k)
    Note over R: group filter BEFORE ranking<br/>no groups → no results
    R-->>RS: ChunkHit[]
    alt no hits
        RS-->>API: "I don't have that information."
    else hits
        RS->>M: system (static rules) + user (numbered, encoded sources + question)
        M-->>RS: answer with [n]
        RS->>RS: CitationValidator: every [n] must exist
        RS-->>API: answer + cited sources (or refusal if invalid)
    end
    API-->>C: { answer, grounded, citations[] }
```

## Project responsibilities

| Project | Depends on | Responsibility |
|---|---|---|
| `Rag.Core` | `Microsoft.Extensions.AI.Abstractions` | Domain types, chunking, `IRetriever` / `IChunkIndexWriter`, in-memory store, prompt and citation rules, `RagService`, telemetry names |
| `Rag.Providers.Ollama` | Core, OllamaSharp | Registers `IChatClient` and `IEmbeddingGenerator` from Ollama, plus the file-backed store |
| `Rag.Providers.Azure` | Core, Azure.AI.OpenAI, Microsoft.Extensions.AI.OpenAI, Azure.Search.Documents, Azure.Identity | Azure OpenAI (Foundry) clients with `DefaultAzureCredential`, the Azure AI Search retriever and index writer |
| `Rag.Ingestion` | Core, both providers | Console host: load → chunk → embed → write |
| `Rag.Api` | Core, both providers | Minimal API, authentication (Entra JWT or Development demo users), rate limiting, OpenTelemetry |

The provider is chosen once, at startup, by `AI:Provider` (see `ProviderRegistration.cs`). Nothing in `Rag.Core` knows which provider is active.

## Telemetry

| Span | Tags |
|---|---|
| `rag.ask` | `rag.top_k`, `rag.group_count`, `rag.cache_hit` |
| `rag.retrieve` | `rag.hit_count`, `rag.chunk_ids` |
| `rag.embed` | `rag.embedding.dimensions` (local store) |
| `rag.generate` | `gen_ai.usage.input_tokens`, `gen_ai.usage.output_tokens`, `rag.citations.valid` |

The chat and embedding clients are also wrapped with `UseOpenTelemetry()` from `Microsoft.Extensions.AI`, which adds the standard `gen_ai.*` client spans and metrics. All of these use the `Rag` source and meter name. Set `OTEL_EXPORTER_OTLP_ENDPOINT` to send them to the Aspire dashboard, Jaeger or an Azure Monitor collector.

Question text and answers are deliberately *not* recorded as span attributes, because they may contain personal data.
