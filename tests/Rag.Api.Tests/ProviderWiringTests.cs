using System.ClientModel.Primitives;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Azure.AI.OpenAI;
using Azure.Core;
using Azure.Search.Documents;
using Azure.Search.Documents.Indexes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Rag.Api.Endpoints;
using Rag.Api.Security;
using Rag.Core.Embeddings;
using Rag.Core.Retrieval;
using Rag.Providers.Ollama;
using Rag.Tests.Shared;

namespace Rag.Api.Tests;

/// <summary>
/// Runs the real provider registrations (OllamaSharp, Azure.AI.OpenAI, Azure.Search.Documents) end to end,
/// with HTTP answered by stubs. This proves the wiring and request shapes offline; it does not prove
/// behaviour against a live Ollama server or Azure resources.
/// </summary>
public sealed class ProviderWiringTests
{
    private static readonly HashingEmbeddingGenerator Hashing = new();

    [Fact]
    public async Task Ollama_provider_ingests_and_answers_through_OllamaSharp()
    {
        var indexPath = Path.Combine(Path.GetTempPath(), $"rag-test-{Guid.NewGuid():N}.json");
        var ollama = new StubHttpHandler((request, body) => request.RequestUri!.AbsolutePath switch
        {
            "/api/embed" => OllamaEmbedResponse(body),
            "/api/chat" => """{"model":"llama3.1:8b","created_at":"2026-01-01T00:00:00Z","message":{"role":"assistant","content":"No Friday deployments [1]."},"done":true,"done_reason":"stop","prompt_eval_count":120,"eval_count":8}""",
            var path => throw new InvalidOperationException($"Unexpected Ollama call {path}"),
        });

        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("AI:Provider", "Ollama");
            builder.UseSetting("Ollama:Index:Path", indexPath);
            builder.ConfigureTestServices(services =>
                services.AddHttpClient(OllamaServiceCollectionExtensions.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => ollama));
        });

        try
        {
            // Ingest with the provider's own embedding generator and index writer (file-backed).
            await ApiFactory.IngestAsync(
                factory.Services.GetRequiredService<IChunkIndexWriter>(),
                factory.Services.GetRequiredService<IEmbeddingGenerator<string, Embedding<float>>>());
            Assert.True(File.Exists(indexPath));

            var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add(DemoUserAuthenticationHandler.HeaderName, "alice");
            var response = await client.PostAsJsonAsync("/ask", new AskRequest("Can we deploy to production on a Friday?"), TestContext.Current.CancellationToken);
            var body = await response.Content.ReadFromJsonAsync<AskResponse>(TestContext.Current.CancellationToken);

            Assert.NotNull(body);
            Assert.True(body.Grounded);
            Assert.Equal("production-deployment-guide", Assert.Single(body.Citations).SourceId);

            var chat = Assert.Single(ollama.Requests, r => r.Request.RequestUri!.AbsolutePath == "/api/chat");
            Assert.Contains("\"model\":\"llama3.1:8b\"", chat.Body, StringComparison.Ordinal);
            Assert.All(ollama.Requests.Where(r => r.Request.RequestUri!.AbsolutePath == "/api/embed"),
                r => Assert.Contains("\"model\":\"nomic-embed-text\"", r.Body, StringComparison.Ordinal));
        }
        finally
        {
            File.Delete(indexPath);
        }
    }

    [Fact]
    public async Task Azure_provider_uses_entra_auth_and_a_group_filtered_hybrid_query()
    {
        var openAi = new StubHttpHandler((request, body) => request.RequestUri!.AbsolutePath switch
        {
            var p when p.EndsWith("/embeddings", StringComparison.Ordinal) => OpenAIEmbeddingResponse(body),
            var p when p.EndsWith("/chat/completions", StringComparison.Ordinal) => """{"id":"chatcmpl-1","object":"chat.completion","created":1767225600,"model":"gpt-4o-mini","choices":[{"index":0,"message":{"role":"assistant","content":"Deployments run Monday to Thursday [1]."},"finish_reason":"stop"}],"usage":{"prompt_tokens":150,"completion_tokens":9,"total_tokens":159}}""",
            var p => throw new InvalidOperationException($"Unexpected Azure OpenAI call {p}"),
        });
        var search = new StubHttpHandler((_, _) => """
            {"value":[{"@search.score":0.03,"@search.rerankerScore":2.9,"id":"production-deployment-guide-001","source_id":"production-deployment-guide","title":"Production Deployment Guide","section":"Production Deployment Guide > Deployment windows","version":"2026-04","content":"No production deployments on Fridays.","group_ids":["engineering"]}]}
            """);

        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("AI:Provider", "AzureFoundry");
            builder.UseSetting("AzureFoundry:OpenAIEndpoint", "https://contoso-foundry.openai.azure.com/");
            builder.UseSetting("AzureFoundry:SearchEndpoint", "https://contoso-search.search.windows.net");
            builder.ConfigureTestServices(services =>
            {
                var credential = new StaticTokenCredential();
                services.AddSingleton<TokenCredential>(credential);
                services.AddSingleton(new AzureOpenAIClient(
                    new Uri("https://contoso-foundry.openai.azure.com/"),
                    credential,
                    new AzureOpenAIClientOptions { Transport = new HttpClientPipelineTransport(new HttpClient(openAi)) }));
                services.AddSingleton(new SearchIndexClient(
                    new Uri("https://contoso-search.search.windows.net"),
                    credential,
                    new SearchClientOptions { Transport = new Azure.Core.Pipeline.HttpClientTransport(new HttpClient(search)) }));
            });
        });

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(DemoUserAuthenticationHandler.HeaderName, "alice");
        var response = await client.PostAsJsonAsync("/ask", new AskRequest("Can we deploy to production on a Friday?"), TestContext.Current.CancellationToken);
        var body = await response.Content.ReadFromJsonAsync<AskResponse>(TestContext.Current.CancellationToken);

        Assert.NotNull(body);
        Assert.True(body.Grounded);
        Assert.Equal("production-deployment-guide-001", Assert.Single(body.Citations).ChunkId);

        // Entra ID bearer token, never an API key.
        Assert.All(openAi.Requests.Concat(search.Requests), r =>
        {
            Assert.Equal("Bearer", r.Request.Headers.Authorization?.Scheme);
            Assert.False(r.Request.Headers.Contains("api-key"));
        });
        Assert.Contains(openAi.Requests, r => r.Request.RequestUri!.AbsolutePath.Contains("/deployments/gpt-4o-mini/", StringComparison.Ordinal));

        // Hybrid query: keyword text + vector query, semantic ranker, and the caller's groups as a hard filter.
        var query = JsonNode.Parse(Assert.Single(search.Requests).Body)!;
        Assert.Equal("Can we deploy to production on a Friday?", (string?)query["search"]);
        Assert.Equal("group_ids/any(g: search.in(g, 'all-employees,engineering', ','))", (string?)query["filter"]);
        Assert.Equal("semantic", (string?)query["queryType"]);
        Assert.Equal("content_vector", (string?)query["vectorQueries"]![0]!["fields"]);
    }

    private static string OllamaEmbedResponse(string requestBody)
    {
        var input = JsonNode.Parse(requestBody)!["input"]!;
        var texts = input is JsonArray array ? array.Select(n => (string)n!).ToList() : [(string)input!];
        var vectors = texts.Select(t => Hashing.GenerateVectorAsync(t).GetAwaiter().GetResult().ToArray());
        return JsonSerializer.Serialize(new { model = "nomic-embed-text", embeddings = vectors });
    }

    private static string OpenAIEmbeddingResponse(string requestBody)
    {
        var request = JsonNode.Parse(requestBody)!;
        var input = request["input"]!;
        var texts = input is JsonArray array ? array.Select(n => (string)n!).ToList() : [(string)input!];
        var base64 = (string?)request["encoding_format"] == "base64";
        var data = texts.Select((t, i) =>
        {
            var vector = Hashing.GenerateVectorAsync(t).GetAwaiter().GetResult().ToArray();
            object embedding = base64 ? Convert.ToBase64String(System.Runtime.InteropServices.MemoryMarshal.AsBytes(vector.AsSpan())) : vector;
            return new { @object = "embedding", index = i, embedding };
        });
        return JsonSerializer.Serialize(new { @object = "list", data, model = "text-embedding-3-small", usage = new { prompt_tokens = 5, total_tokens = 5 } });
    }

    private sealed class StaticTokenCredential : TokenCredential
    {
        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            new("test-token", DateTimeOffset.UtcNow.AddHours(1));

        public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            ValueTask.FromResult(GetToken(requestContext, cancellationToken));
    }
}
