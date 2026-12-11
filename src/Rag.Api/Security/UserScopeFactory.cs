using System.Security.Claims;
using Rag.Core;

namespace Rag.Api.Security;

/// <summary>
/// Builds the caller's permission scope from the authenticated principal. This is the only place
/// group IDs come from; the request body is never consulted.
/// </summary>
public static class UserScopeFactory
{
    public static UserScope FromPrincipal(ClaimsPrincipal principal, string groupClaimType)
    {
        ArgumentNullException.ThrowIfNull(principal);

        var userId = principal.FindFirstValue("oid")
            ?? principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? principal.FindFirstValue("sub")
            ?? throw new InvalidOperationException("Authenticated principal has no user identifier claim.");

        var groups = principal.FindAll(groupClaimType)
            .Select(c => c.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return new UserScope(userId, groups);
    }
}
