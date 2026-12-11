# dotnet-enterprise-rag-sample

> **Sample / reference implementation.** This repo goes with the article [Enterprise RAG Architecture: Azure OpenAI & ASP.NET Core](https://www.sayedbilal.com/articles/enterprise-rag-architecture). It shows the patterns from the article in small, readable code. It is not a production system and contains no client code or data.

[![ci](https://github.com/sayedbilalhussain/dotnet-enterprise-rag-sample/actions/workflows/ci.yml/badge.svg)](https://github.com/sayedbilalhussain/dotnet-enterprise-rag-sample/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![License: MIT](https://img.shields.io/badge/license-MIT-blue)

Retrieval-augmented generation (RAG) in .NET 10 with ASP.NET Core. The model provider is chosen by configuration, so the same code runs on:

- **Ollama** (`AI:Provider = Ollama`): open models served on infrastructure you run yourself, such as a workstation, an on-premises GPU server or a VM or container in your cloud.
- **Azure AI Foundry** (`AI:Provider = AzureFoundry`): managed Azure OpenAI model deployments in an Azure AI Foundry (now Microsoft Foundry) project, with Azure AI Search for retrieval.

You can use either provider from local development to production. Both sit behind the `Microsoft.Extensions.AI` abstractions (`IChatClient`, `IEmbeddingGenerator`), so switching between them doesn't touch the pipeline code.

## What it shows

Each item maps to a section of the article.

1. **Structure-aware chunking.** Markdown is split by headings and then by paragraphs. Each chunk keeps its heading path (`Annual Leave Policy > Carry-over`), source and version. → [`MarkdownChunker`](src/Rag.Core/Chunking/MarkdownChunker.cs)
2. **Hybrid retrieval with a security filter.** On Azure, keyword and vector search plus the semantic ranker, with `group_ids/any(g: search.in(...))` as a hard filter. Group IDs come from token claims, never from the request body. → [`AzureSearchRetriever`](src/Rag.Providers.Azure/AzureSearchRetriever.cs), [`UserScopeFactory`](src/Rag.Api/Security/UserScopeFactory.cs)
3. **Grounding and citations.** Sources are numbered in the prompt, and code checks that every `[n]` in the answer exists. An answer with missing or invented citations is replaced by "I don't have that information." → [`CitationValidator`](src/Rag.Core/Generation/CitationValidator.cs), [`AnswerGenerator`](src/Rag.Core/Generation/AnswerGenerator.cs)
4. **Prompt-injection hygiene.** Retrieved text is encoded and wrapped in `<source>` elements as data. Instructions live only in the system message. → [`PromptBuilder`](src/Rag.Core/Generation/PromptBuilder.cs)
5. **Evaluation in CI.** `Rag.Eval` runs a golden question set and reports recall@k and MRR. It also runs permission checks that must never leak a document. → [`tests/Rag.Eval`](tests/Rag.Eval)
6. **Observability.** OpenTelemetry spans for `rag.ask`, `rag.retrieve`, `rag.embed` and `rag.generate`, carrying chunk IDs and token counts. The `Microsoft.Extensions.AI` `gen_ai` spans and metrics are included too. → [`RagTelemetry`](src/Rag.Core/Telemetry/RagTelemetry.cs)
7. **Cost controls.** Top-k is capped, the static system prompt comes first so providers can cache the prompt prefix, answers are cached with the permission scope in the cache key, and there's per-user rate limiting. → [`AnswerCacheKey`](src/Rag.Core/AnswerCacheKey.cs), [`Program.cs`](src/Rag.Api/Program.cs)

## Architecture

```mermaid
flowchart LR
    subgraph Ingestion["Rag.Ingestion (console)"]
        D[samples/docs/*.md] --> L[Load + front matter] --> C[Structure-aware chunks] --> E1[Embed]
    end
    subgraph Query["Rag.Api: POST /ask"]
        U[Caller + token] --> S[UserScope from claims] --> R[Retrieve, filtered by groups]
        R --> P[Grounded prompt] --> G[Chat model] --> V[Validate citations] --> A[Answer + citations]
    end
    E1 --> IDX[(Index)]
    IDX --> R
    E1 -. IEmbeddingGenerator .- PROV{{"Ollama | Azure AI Foundry"}}
    G -. IChatClient .- PROV
```

More detail, including the sequence diagram and project responsibilities, is in [docs/architecture.md](docs/architecture.md).

| Concern | `AI:Provider = Ollama` | `AI:Provider = AzureFoundry` |
|---|---|---|
| Chat model | Ollama, e.g. `llama3.1:8b` | Azure OpenAI deployment in a Foundry project, e.g. `gpt-4o-mini` |
| Embeddings | Ollama `nomic-embed-text` | Azure OpenAI `text-embedding-3-small` |
| Retrieval | File-backed in-memory store: cosine similarity plus a keyword boost | Azure AI Search: hybrid query plus semantic ranker |
| Auth to the model | None by default (secure the Ollama endpoint at network level) | `DefaultAzureCredential`: managed identity, or `az login` locally. No keys |
| Security trimming | Group filter applied in code before ranking | `group_ids` OData filter in the search query |

## Projects

```
src/
  Rag.Core/               chunking, retrieval contracts, in-memory store, prompt builder, citation checks, RagService
  Rag.Ingestion/          console: load → chunk → embed → index
  Rag.Providers.Ollama/   OllamaSharp chat + embeddings, file-backed vector store
  Rag.Providers.Azure/    Azure OpenAI (Foundry) chat + embeddings, Azure AI Search retriever and index writer
  Rag.Api/                ASP.NET Core minimal API: POST /ask, auth, rate limiting, OpenTelemetry
tests/
  Rag.Core.Tests/         xUnit: chunking, citation validation, prompt-injection wrapping, trimming, cache keys
  Rag.Api.Tests/          xUnit + WebApplicationFactory: endpoint security, caching, rate limiting, provider wiring
  Rag.Eval/               golden set + recall@k runner (fake embedder in CI, Ollama optional)
samples/docs/             7 fictional policy and manual documents tagged with group IDs
```

## Quick start with Ollama

Prerequisites: [.NET 10 SDK](https://dotnet.microsoft.com/download) and [Ollama](https://ollama.com).

```bash
ollama pull llama3.1:8b
ollama pull nomic-embed-text

# 1. Build the index (writes data/index.ollama.json)
dotnet run --project src/Rag.Ingestion -- --provider Ollama

# 2. Start the API (Development environment, demo users enabled)
dotnet run --project src/Rag.Api
```

In Development, the API accepts an `X-Demo-User` header instead of a real token. The demo users are defined in `appsettings.Development.json`:

| User | Groups |
|---|---|
| `alice` | `all-employees`, `engineering` |
| `farah` | `all-employees`, `finance`, `hr` |
| `guest` | *(none)* |

```bash
# A user with the right group gets a cited answer
curl -s http://localhost:5080/ask \
  -H "Content-Type: application/json" -H "X-Demo-User: alice" \
  -d '{"question":"Can we deploy to production on a Friday?"}'

# A user without groups gets no results. The forged groupIds field is ignored.
curl -s http://localhost:5080/ask \
  -H "Content-Type: application/json" -H "X-Demo-User: guest" \
  -d '{"question":"Can we deploy to production on a Friday?","groupIds":["engineering"]}'
# → {"answer":"I don't have that information.","grounded":false,"citations":[]}
```

The response has the shape `{ "answer": "... [1]", "grounded": true, "citations": [{ "number": 1, "chunkId": "...", "sourceId": "...", "title": "...", "section": "...", "version": "..." }] }`.

Demo authentication only works in the Development environment. The API refuses to start with `Authentication:Mode = Demo` anywhere else.

## Deploy on Azure AI Foundry

The short version is below. The full steps, with `az` commands, are in [docs/azure-deploy.md](docs/azure-deploy.md).

1. Create a Foundry resource and project, then deploy a chat model (e.g. `gpt-4o-mini`) and an embedding model (e.g. `text-embedding-3-small`).
2. Create an Azure AI Search service (Basic or higher for the semantic ranker) and enable Microsoft Entra ID (RBAC) authentication.
3. Assign the RBAC roles:
   - **Cognitive Services OpenAI User** on the Foundry resource, for both the ingestion and the API identities.
   - **Search Service Contributor** and **Search Index Data Contributor**, for ingestion.
   - **Search Index Data Reader**, for the API.
4. Set the configuration (environment variables shown):
   ```bash
   AI__Provider=AzureFoundry
   AzureFoundry__OpenAIEndpoint=https://<foundry-resource>.openai.azure.com/
   AzureFoundry__SearchEndpoint=https://<search-service>.search.windows.net
   ```
5. Run ingestion with `dotnet run --project src/Rag.Ingestion -- --provider AzureFoundry`, then host `Rag.Api` (App Service or Container Apps) with a managed identity and `Authentication:Mode = Entra`.

## Configuration reference

| Key | Default | Purpose |
|---|---|---|
| `AI:Provider` | `Ollama` | `Ollama` or `AzureFoundry` |
| `Rag:DefaultTopK` / `Rag:MaxTopK` | `5` / `8` | Chunks per request; requests are clamped to the max |
| `Rag:MaxQuestionLength` | `1000` | Longer questions are rejected with 400 |
| `Rag:MaxOutputTokens` / `Rag:Temperature` | `500` / `0.1` | Generation settings |
| `Rag:AnswerCacheDuration` | `00:10:00` | Answer cache per permission scope; `00:00:00` disables it |
| `Rag:Chunking:MaxChunkCharacters` | `1200` | Soft chunk size limit (ingestion) |
| `Ollama:Endpoint` | `http://localhost:11434` | Ollama server |
| `Ollama:ChatModel` / `Ollama:EmbeddingModel` | `llama3.1:8b` / `nomic-embed-text` | Models |
| `Ollama:Index:Path` | `../../data/index.ollama.json` | Local index file, relative to the project folder |
| `Ollama:Index:KeywordBoost` / `MinScore` | `0.15` / `0` | Local ranking tweaks |
| `AzureFoundry:OpenAIEndpoint` | – | Azure OpenAI endpoint of the Foundry resource |
| `AzureFoundry:ChatDeployment` / `EmbeddingDeployment` | `gpt-4o-mini` / `text-embedding-3-small` | Deployment names |
| `AzureFoundry:EmbeddingDimensions` | `1536` | Must match the embedding model |
| `AzureFoundry:SearchEndpoint` / `IndexName` | – / `rag-chunks` | Azure AI Search |
| `AzureFoundry:UseSemanticRanker` / `SemanticConfiguration` | `true` / `default` | Semantic re-ranking |
| `AzureFoundry:ManagedIdentityClientId` | – | For a user-assigned managed identity |
| `Authentication:Mode` | `Entra` (`Demo` in Development) | Token validation mode |
| `Authentication:Entra:Authority` / `Audience` | placeholders | Your tenant and API app registration |
| `Authentication:GroupClaimType` | `groups` | Claim that carries group IDs |
| `RateLimiting:AskPermitsPerMinute` | `10` | Per-user fixed window for `/ask` |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | – | When set, traces and metrics are exported over OTLP |

## Security notes

- **Permission trimming.** The permission scope comes only from the authenticated principal. `AskRequest` has no group field, and unknown JSON properties are ignored. Retrievers apply the group filter *before* ranking, and a caller with no groups gets no results. Documents without groups fail ingestion (fail closed).
- **Retrieved content is untrusted.** It is HTML-encoded and wrapped as data, so a document can't close its own `<source>` element or pose as instructions. Answers must cite real sources or they're discarded. This reduces prompt-injection risk; it doesn't remove it (see Limitations).
- **No secrets in config.** Azure access uses Microsoft Entra ID through `DefaultAzureCredential`. There are no API keys anywhere in the code or settings. If you expose Ollama beyond localhost, put it behind your network controls or a gateway.
- **Shared cache, scoped keys.** Cached answers are keyed by question, top-k and the sorted group set. A cached answer is only reused for callers who can see exactly the same documents.

## Evaluation

```bash
# What CI runs: deterministic hashing embedder, no models or network
dotnet run --project tests/Rag.Eval -- --k 5 --threshold 0.8

# Same golden set with real embeddings from a running Ollama server
dotnet run --project tests/Rag.Eval -- --embedder ollama --model nomic-embed-text
```

The runner ingests `samples/docs` with the same `IngestionPipeline` as `Rag.Ingestion`, then runs each case in [`golden-set.json`](tests/Rag.Eval/golden-set.json). It reports source-level recall@k and MRR. It exits non-zero if recall falls below the threshold or if any permission case retrieves a forbidden document.

To add a case, append an object with `question`, `groups` and `expectedSources` (source IDs are file names without `.md`). For a permission check, use `forbiddenSources` instead (`"*"` means "no results at all").

The fake embedder only measures lexical overlap, so in fake mode the eval is a regression test for chunking, filtering and ranking plumbing. It is not a measure of semantic quality. Use `--embedder ollama`, or Foundry evaluators, for that.

## What is tested, and what isn't

- **Runs in CI (offline):** 49 xUnit tests and the eval. The API tests host the real app with `WebApplicationFactory`. Two wiring tests run the real OllamaSharp, Azure.AI.OpenAI and Azure.Search.Documents clients against **stubbed HTTP**. They check request shapes (bearer token and no API key, deployment names, the hybrid query with semantic ranker and group filter) and the response mapping.
- **Not exercised against live services in this repo:** a running Ollama server, real Azure OpenAI or Foundry deployments, and a real Azure AI Search index. That covers index creation, semantic ranker scores, RBAC and Entra token validation. Follow docs/azure-deploy.md to try them.

## Limitations

This is a sample. A production system would add:

- **Native document-level access control.** For example, Entra ID-based ACLs or permission filters that the search service manages, plus handling of the Entra *groups overage* claim (users in many groups get no `groups` claim and need a Graph lookup).
- **Azure AI Content Safety Prompt Shields** (or an equivalent) for direct and indirect prompt-injection detection. Output filtering and PII redaction.
- **Foundry evaluators** for groundedness, relevance and answer quality, beyond retrieval recall.
- **Multi-tenant isolation.** Index per tenant, or a tenant filter, with separate keys and quotas.
- **Incremental ingestion.** Change detection, deleting chunks of removed documents, document versioning and re-index jobs. The sample rewrites the local index and upserts to Azure without deleting stale chunks.
- **A real vector database for the Ollama setup.** The file-backed in-memory store does exact search over all chunks and is fine for samples, not for large corpora. Plug in Azure AI Search, PostgreSQL with pgvector, Qdrant and so on through `IRetriever` / `IChunkIndexWriter`.
- **Local mode has no semantic ranker and no real hybrid search.** It is cosine similarity plus a simple keyword-overlap boost.
- **Embeddings are not interchangeable.** The two embedding models have different dimensions (768 vs 1536), so each provider keeps its own index. Switching providers means re-indexing, which is the article's "same embedding model for indexing and queries" rule. The local store detects a dimension mismatch and asks you to re-run ingestion.
- **Resilience and streaming.** Retries and circuit breakers around model calls, and streaming responses.

## License

[MIT](LICENSE) © 2026 Sayed Bilal Hussain Shah

## Related articles

- [Enterprise RAG Architecture: Azure OpenAI & ASP.NET Core](https://www.sayedbilal.com/articles/enterprise-rag-architecture), the article this repo accompanies
- [Production-Ready AI Assistants with ASP.NET Core](https://www.sayedbilal.com/articles/production-ready-ai-assistants-with-aspnet-core)
- [AI-Powered Workflow Automation with Ollama and Azure OpenAI](https://www.sayedbilal.com/articles/ai-powered-workflow-automation-with-ollama-and-azure-openai)
- [Azure Application Architecture](https://www.sayedbilal.com/articles/azure-application-architecture)
- [Modern Enterprise Applications with .NET](https://www.sayedbilal.com/articles/modern-enterprise-applications-with-net)
