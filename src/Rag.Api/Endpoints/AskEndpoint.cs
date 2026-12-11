using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using Rag.Api.Security;
using Rag.Core;
using Rag.Core.Generation;

namespace Rag.Api.Endpoints;

/// <summary>
/// Request body. There is intentionally no group or user field: the permission scope comes from the
/// token. Unknown JSON properties (for example a forged "groupIds") are ignored by the serializer.
/// </summary>
public sealed record AskRequest(string Question, int? TopK = null);

public sealed record AskResponse(string Answer, bool Grounded, IReadOnlyList<Citation> Citations);

public static class AskEndpoint
{
    public const string RateLimitPolicy = "ask";

    public static IEndpointRouteBuilder MapAskEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPost("/ask", AskAsync)
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicy)
            .WithName("Ask")
            .WithSummary("Answers a question from documents the caller is allowed to read, with citations.");

        return app;
    }

    internal static async Task<Results<Ok<AskResponse>, ValidationProblem>> AskAsync(
        AskRequest request,
        ClaimsPrincipal principal,
        RagService rag,
        IOptions<RagOptions> ragOptions,
        IConfiguration configuration,
        CancellationToken cancellationToken)
    {
        var question = request.Question?.Trim() ?? string.Empty;
        if (question.Length == 0 || question.Length > ragOptions.Value.MaxQuestionLength)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(AskRequest.Question)] = [$"Question is required and must be at most {ragOptions.Value.MaxQuestionLength} characters."],
            });
        }

        var scope = UserScopeFactory.FromPrincipal(principal, configuration["Authentication:GroupClaimType"] ?? "groups");
        var answer = await rag.AskAsync(question, scope, request.TopK, cancellationToken);

        return TypedResults.Ok(new AskResponse(answer.Answer, answer.Grounded, answer.Citations));
    }
}
