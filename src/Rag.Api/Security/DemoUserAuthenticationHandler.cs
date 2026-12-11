using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Rag.Api.Security;

public sealed class DemoUserOptions : AuthenticationSchemeOptions
{
    /// <summary>Demo user name → group IDs. Configured in appsettings.Development.json only.</summary>
    public Dictionary<string, DemoUser> Users { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public string GroupClaimType { get; set; } = "groups";
}

public sealed class DemoUser
{
    public List<string> Groups { get; set; } = [];
}

/// <summary>
/// Development-only authentication: the <c>X-Demo-User</c> header picks one of the configured demo users.
/// It exists so the sample can be tried with curl without an identity provider. Startup refuses to
/// register it outside the Development environment.
/// </summary>
public sealed class DemoUserAuthenticationHandler(
    IOptionsMonitor<DemoUserOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<DemoUserOptions>(options, logger, encoder)
{
    public const string SchemeName = "DemoUser";
    public const string HeaderName = "X-Demo-User";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(HeaderName, out var values) || string.IsNullOrWhiteSpace(values.ToString()))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var name = values.ToString().Trim();
        if (!Options.Users.TryGetValue(name, out var user))
        {
            return Task.FromResult(AuthenticateResult.Fail($"Unknown demo user '{name}'."));
        }

        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, name), new(ClaimTypes.Name, name) };
        claims.AddRange(user.Groups.Select(g => new Claim(Options.GroupClaimType, g)));

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }
}
