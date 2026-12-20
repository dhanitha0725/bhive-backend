using System.Security.Claims;
using bhive.application.DTOs.UserDtos;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace bhive.api.Authentication;

internal static class AuthenticationRegistration
{
    internal const string OwnerApi = "OwnerApi";

    public static IServiceCollection AddApiAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("Authentication");
        var authority = section["Authority"];
        var audience = section["Audience"];
        var requiredScope = section["RequiredScope"] ?? "access_as_user";
        var scopeClaim = section["ScopeClaim"] ?? "scope";

        if ((authority is not null || audience is not null) &&
            (!Uri.TryCreate(authority, UriKind.Absolute, out var uri) ||
             uri.Scheme != Uri.UriSchemeHttps || string.IsNullOrWhiteSpace(audience)))
        {
            throw new InvalidOperationException("Authentication requires an HTTPS Authority and an API Audience.");
        }

        if (string.IsNullOrWhiteSpace(requiredScope) || requiredScope.Any(char.IsWhiteSpace) ||
            string.IsNullOrWhiteSpace(scopeClaim))
        {
            throw new InvalidOperationException("Configure one required API scope and its claim name.");
        }

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = authority;
                options.Audience = audience;
                options.MapInboundClaims = false;
                options.IncludeErrorDetails = false;
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = context =>
                    {
                        if (context.Principal?.GetExternalIdentity() is null)
                            context.Fail("The access token must identify a user.");
                        return Task.CompletedTask;
                    }
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(OwnerApi, policy => policy.RequireAuthenticatedUser()
                .RequireAssertion(context => context.User.FindAll(scopeClaim)
                    .SelectMany(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    .Contains(requiredScope, StringComparer.Ordinal)));
        return services;
    }

    internal static ExternalIdentityDto? GetExternalIdentity(this ClaimsPrincipal principal)
    {
        var issuer = principal.FindFirstValue("iss");
        var subject = principal.FindFirstValue("sub");
        return string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(subject)
            ? null
            : new ExternalIdentityDto(issuer, subject);
    }
}
