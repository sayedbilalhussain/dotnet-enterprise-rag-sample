using System.Net;
using System.Net.Http.Json;
using Rag.Api.Endpoints;
using Rag.Api.Security;
using Rag.Core.Generation;

namespace Rag.Api.Tests;

public sealed class AskEndpointTests : IDisposable
{
    private static readonly string[] ForgedGroups = ["engineering", "all-employees"];

    private readonly ApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private HttpClient ClientFor(string? user)
    {
        var client = _factory.CreateClient();
        if (user is not null)
        {
            client.DefaultRequestHeaders.Add(DemoUserAuthenticationHandler.HeaderName, user);
        }

        return client;
    }

    [Fact]
    public async Task Health_is_anonymous()
    {
        var response = await ClientFor(null).GetAsync(new Uri("/health", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Ask_requires_authentication()
    {
        var response = await ClientFor(null).PostAsJsonAsync("/ask", new AskRequest("Can we deploy on a Friday?"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Engineer_gets_a_cited_answer_from_engineering_docs()
    {
        var response = await ClientFor("alice").PostAsJsonAsync("/ask", new AskRequest("Can we deploy to production on a Friday?"), TestContext.Current.CancellationToken);
        var body = await response.Content.ReadFromJsonAsync<AskResponse>(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(body);
        Assert.True(body.Grounded);
        Assert.Equal("production-deployment-guide", Assert.Single(body.Citations).SourceId);
    }

    [Fact]
    public async Task Group_ids_in_the_request_body_are_ignored()
    {
        // "guest" has no groups. A forged groupIds property must not grant access.
        var response = await ClientFor("guest").PostAsJsonAsync(
            "/ask",
            new { question = "Can we deploy to production on a Friday?", groupIds = ForgedGroups },
            TestContext.Current.CancellationToken);
        var body = await response.Content.ReadFromJsonAsync<AskResponse>(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(body);
        Assert.False(body.Grounded);
        Assert.Equal(PromptBuilder.NoAnswer, body.Answer);
        Assert.Empty(_factory.Chat.Calls); // nothing retrieved → model never called
    }

    [Fact]
    public async Task Users_only_see_sources_from_their_groups()
    {
        await ClientFor("farah").PostAsJsonAsync("/ask", new AskRequest("Can we deploy to production on a Friday?"), TestContext.Current.CancellationToken);

        var prompt = Assert.Single(_factory.Chat.Calls)[1].Text;
        Assert.DoesNotContain("Production Deployment Guide", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("Incident Response Runbook", prompt, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Identical_questions_in_the_same_scope_are_served_from_cache()
    {
        var client = ClientFor("alice");
        await client.PostAsJsonAsync("/ask", new AskRequest("What is the rollback rule?"), TestContext.Current.CancellationToken);
        await client.PostAsJsonAsync("/ask", new AskRequest("what is the rollback rule?"), TestContext.Current.CancellationToken);
        await ClientFor("farah").PostAsJsonAsync("/ask", new AskRequest("What is the rollback rule?"), TestContext.Current.CancellationToken);

        Assert.Equal(2, _factory.Chat.Calls.Count); // alice twice → once; farah has a different scope
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Empty_question_is_rejected(string question)
    {
        var response = await ClientFor("alice").PostAsJsonAsync("/ask", new AskRequest(question), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Too_long_question_is_rejected()
    {
        var response = await ClientFor("alice").PostAsJsonAsync("/ask", new AskRequest(new string('a', 1001)), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}

public sealed class RateLimitTests
{
    [Fact]
    public async Task Ask_is_rate_limited_per_user()
    {
        using var factory = new ApiFactory(permitsPerMinute: 2);
        var alice = factory.CreateClient();
        alice.DefaultRequestHeaders.Add(DemoUserAuthenticationHandler.HeaderName, "alice");
        var farah = factory.CreateClient();
        farah.DefaultRequestHeaders.Add(DemoUserAuthenticationHandler.HeaderName, "farah");

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
        {
            var r = await alice.PostAsJsonAsync("/ask", new AskRequest($"Question {i} about leave?"), TestContext.Current.CancellationToken);
            statuses.Add(r.StatusCode);
        }

        var other = await farah.PostAsJsonAsync("/ask", new AskRequest("Question about leave?"), TestContext.Current.CancellationToken);

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests], statuses);
        Assert.Equal(HttpStatusCode.OK, other.StatusCode);
    }
}
