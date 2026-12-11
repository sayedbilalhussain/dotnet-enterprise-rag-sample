using Microsoft.AspNetCore.Authentication.JwtBearer;
using Rag.Api.Security;

namespace Microsoft.Extensions.DependencyInjection;

internal static class AuthenticationSetup
{
    /// <summary>
    /// <c>Authentication:Mode = Entra</c> validates Microsoft Entra ID access tokens (JWT bearer).
    /// <c>Authentication:Mode = Demo</c> enables the header-based demo users, Development only.
    /// </summary>
    public static IServiceCollection AddRagAuthentication(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var section = configuration.GetSection("Authentication");
        var groupClaimType = section["GroupClaimType"] ?? "groups";

        switch (section["Mode"])
        {
            case "Demo":
                if (!environment.IsDevelopment())
                {
                    throw new InvalidOperationException("Authentication:Mode 'Demo' is only allowed in the Development environment.");
                }

                services.AddAuthentication(DemoUserAuthenticationHandler.SchemeName)
                    .AddScheme<DemoUserOptions, DemoUserAuthenticationHandler>(DemoUserAuthenticationHandler.SchemeName, o =>
                    {
                        section.GetSection("DemoUsers").Bind(o.Users);
                        o.GroupClaimType = groupClaimType;
                    });
                break;

            case "Entra":
                services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                    .AddJwtBearer(o =>
                    {
                        o.Authority = section["Entra:Authority"];
                        o.Audience = section["Entra:Audience"];
                        o.MapInboundClaims = false; // keep "oid" and "groups" as issued by Entra ID
                    });
                break;

            default:
                throw new InvalidOperationException($"Unknown Authentication:Mode '{section["Mode"]}'. Use 'Entra' or 'Demo'.");
        }

        services.AddAuthorization();
        return services;
    }
}
