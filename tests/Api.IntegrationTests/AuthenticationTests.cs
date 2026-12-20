using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using bhive.application;
using bhive.application.DTOs.PricingDtos;
using bhive.application.DTOs.UserDtos;
using bhive.application.Interfaces;
using bhive.application.Pricing.GetDiscountRule;
using bhive.application.Pricing.UpdateDiscountRule;
using bhive.domain.Pricing;
using MediatR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Api.IntegrationTests;

public sealed class AuthenticationTests(AuthenticationApiFactory factory) : IClassFixture<AuthenticationApiFactory>
{
    [Theory]
    [InlineData("missing", HttpStatusCode.Unauthorized)]
    [InlineData("signature", HttpStatusCode.Unauthorized)]
    [InlineData("issuer", HttpStatusCode.Unauthorized)]
    [InlineData("audience", HttpStatusCode.Unauthorized)]
    [InlineData("expired", HttpStatusCode.Unauthorized)]
    [InlineData("subject", HttpStatusCode.Unauthorized)]
    [InlineData("scope", HttpStatusCode.Forbidden)]
    [InlineData("valid", HttpStatusCode.OK)]
    public async Task Me_requires_a_valid_user_token_and_scope(string tokenCase, HttpStatusCode expected)
    {
        using var client = factory.CreateOwnerClient(tokenCase: tokenCase);
        using var response = await client.GetAsync("/me");
        Assert.Equal(expected, response.StatusCode);
        if (expected == HttpStatusCode.Unauthorized)
            Assert.Contains(response.Headers.WwwAuthenticate, header => header.Scheme == "Bearer");
        if (expected == HttpStatusCode.OK)
            Assert.Equal(new ExternalIdentityDto("https://issuer.test", "owner-a"),
                await response.Content.ReadFromJsonAsync<ExternalIdentityDto>());
    }

    [Fact]
    public async Task Dispatch_without_a_controller_still_checks_membership()
    {
        using var scope = factory.Services.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var actor = new ExternalIdentityDto("https://issuer.test", "owner-a");
        var other = AuthenticationApiFactory.CompanyB;
        var read = await sender.Send(new GetDiscountRuleQuery(actor, other));
        Assert.IsType<Result<DiscountRuleDto>.Forbidden>(read);
        var write = await sender.Send(new UpdateDiscountRuleCommand(actor, other, new(-1m, 1m)));
        Assert.IsType<Result<Unit>.Forbidden>(write);
    }

    [Theory]
    [InlineData(null, 8d)]
    [InlineData(100d, null)]
    [InlineData(-1d, 8d)]
    [InlineData(100d, 101d)]
    [InlineData(100d, 0.00001)]
    [InlineData(1e16, 8d)]
    public async Task Invalid_rule_returns_validation_errors(double? threshold, double? percentage)
    {
        using var owner = factory.CreateOwnerClient();
        var route = $"/tenants/{AuthenticationApiFactory.CompanyA}/discount-rule";
        using var response = await owner.PutAsJsonAsync(route, new { threshold, percentage });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ValidationProblemDetails>();
        var field = threshold is null or < 0 or >= 1e16 ? "Threshold" : "Percentage";
        Assert.NotEmpty(problem!.Errors[field]);
    }

    [Theory]
    [InlineData(false, HttpStatusCode.NotFound)]
    [InlineData(true, HttpStatusCode.InternalServerError)]
    public async Task Missing_rule_and_unexpected_fault_have_distinct_responses(bool fault, HttpStatusCode expected)
    {
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IDiscountRuleReader>(new StubReader(fault))));
        using var owner = factory.CreateOwnerClient();
        using var client = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Authorization = owner.DefaultRequestHeaders.Authorization;

        using var response = await client.GetAsync($"/tenants/{AuthenticationApiFactory.CompanyA}/discount-rule");
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("private database details", body);
        Assert.Equal((int)expected, System.Text.Json.JsonDocument.Parse(body).RootElement.GetProperty("status").GetInt32());
    }

    private sealed class StubReader(bool fault) : IDiscountRuleReader
    {
        public Task<DiscountRule?> GetAsync(Guid tenantId, CancellationToken cancellationToken) =>
            fault ? throw new InvalidOperationException("private database details") : Task.FromResult<DiscountRule?>(null);
    }

    [Fact]
    public async Task Only_an_active_owner_can_read_and_update_the_company_rule()
    {
        using var owner = factory.CreateOwnerClient();
        using var secondOwner = factory.CreateOwnerClient("owner-b");
        using var disabledOwner = factory.CreateOwnerClient("disabled-owner");
        using var anonymous = factory.CreateOwnerClient(tokenCase: "missing");
        var ownRoute = $"/tenants/{AuthenticationApiFactory.CompanyA}/discount-rule";
        var otherRoute = $"/tenants/{AuthenticationApiFactory.CompanyB}/discount-rule";
        var rule = new DiscountRule(42_000m, 8m);

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(ownRoute)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync(otherRoute)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PutAsJsonAsync(otherRoute, rule)).StatusCode);
        using var spoofed = await owner.PutAsJsonAsync(otherRoute, new
        {
            Identity = new ExternalIdentityDto("https://issuer.test", "owner-b"),
            TenantId = AuthenticationApiFactory.CompanyA,
            rule.Threshold,
            rule.Percentage
        });
        Assert.Equal(HttpStatusCode.Forbidden, spoofed.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await disabledOwner.GetAsync(ownRoute)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await owner.PutAsJsonAsync(ownRoute, new { Threshold = 100.001m, Percentage = 8m })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PutAsJsonAsync(ownRoute, rule)).StatusCode);
        Assert.Equal(rule, await owner.GetFromJsonAsync<DiscountRule>(ownRoute));

        var secondRule = new DiscountRule(75_000m, 12m);
        Assert.Equal(HttpStatusCode.NoContent, (await secondOwner.PutAsJsonAsync(otherRoute, secondRule)).StatusCode);
        Assert.Equal(secondRule, await secondOwner.GetFromJsonAsync<DiscountRule>(otherRoute));
        Assert.Equal(rule, await owner.GetFromJsonAsync<DiscountRule>(ownRoute));
    }
}

public sealed class AuthenticationApiFactory : WebApplicationFactory<Program>
{
    internal static readonly Guid CompanyA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    internal static readonly Guid CompanyB = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private const string Issuer = "https://issuer.test";
    private const string Audience = "test-api";
    private readonly SymmetricSecurityKey signingKey = new(RandomNumberGenerator.GetBytes(32));

    internal HttpClient CreateOwnerClient(string subject = "owner-a", string tokenCase = "valid")
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        if (tokenCase == "missing")
            return client;

        var now = DateTime.UtcNow;
        var claims = new Dictionary<string, object>();
        if (tokenCase != "subject")
            claims["sub"] = subject;
        if (tokenCase != "scope")
            claims["scope"] = "openid access_as_user";

        var key = tokenCase == "signature" ? new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32)) : signingKey;
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = tokenCase == "issuer" ? "https://other-issuer.test" : Issuer,
            Audience = tokenCase == "audience" ? "another-api" : Audience,
            Claims = claims,
            NotBefore = now.AddHours(-2),
            IssuedAt = now.AddHours(-2),
            Expires = tokenCase == "expired" ? now.AddHours(-1) : now.AddHours(1),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        });

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureTestServices(services =>
        {
            var metadata = new OpenIdConnectConfiguration { Issuer = Issuer };
            metadata.SigningKeys.Add(signingKey);
            services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                options.Audience = Audience;
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(metadata);
            });

            if (Environment.GetEnvironmentVariable("BHIVE_AUTH_TEST_POSTGRES") == "1")
            {
                var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__BhiVE");
                var target = new Npgsql.NpgsqlConnectionStringBuilder(connectionString ?? string.Empty);
                if (target.Database != "auth_integration" || target.Host is not ("127.0.0.1" or "localhost"))
                    throw new InvalidOperationException("PostgreSQL authentication tests require a local auth_integration database.");
                return;
            }

            services.RemoveAll<ITenantMembershipReader>();
            services.RemoveAll<IDiscountRuleReader>();
            services.RemoveAll<IDiscountRuleWriter>();
            services.AddSingleton<TestTenantStore>();
            services.AddSingleton<ITenantMembershipReader>(provider => provider.GetRequiredService<TestTenantStore>());
            services.AddSingleton<IDiscountRuleReader>(provider => provider.GetRequiredService<TestTenantStore>());
            services.AddSingleton<IDiscountRuleWriter>(provider => provider.GetRequiredService<TestTenantStore>());
        });
    }

    private sealed class TestTenantStore : ITenantMembershipReader, IDiscountRuleReader, IDiscountRuleWriter
    {
        private readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, DiscountRule> rules = new();

        public Task<bool> IsActiveOwnerAsync(ExternalIdentityDto identity, Guid tenantId, CancellationToken cancellationToken) =>
            Task.FromResult(identity.Issuer == Issuer &&
                ((identity.Subject == "owner-a" && tenantId == CompanyA) ||
                 (identity.Subject == "owner-b" && tenantId == CompanyB)));

        public Task<DiscountRule?> GetAsync(Guid tenantId, CancellationToken cancellationToken) =>
            Task.FromResult(rules.GetValueOrDefault(tenantId));

        public Task SaveAsync(Guid tenantId, DiscountRule rule, CancellationToken cancellationToken)
        {
            rules[tenantId] = rule;
            return Task.CompletedTask;
        }
    }
}
