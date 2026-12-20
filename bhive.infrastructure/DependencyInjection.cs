
using bhive.application.Interfaces;
using bhive.infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace bhive.infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var healthChecks = services.AddHealthChecks();
        var connectionString = configuration.GetConnectionString("BhiVE");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            healthChecks.AddCheck("postgresql", () => HealthCheckResult.Unhealthy("ConnectionStrings:BhiVE is missing."));
            return services;
        }

        services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
        services.AddDbContext<ApplicationDbContext>(
            (provider, options) => options.UseNpgsql(provider.GetRequiredService<NpgsqlDataSource>()));
        services.AddScoped<IDiscountRuleReader, PostgresDiscountRuleReader>();
        services.AddScoped<IDiscountRuleWriter, PostgresDiscountRuleWriter>();
        services.AddScoped<ITenantMembershipReader, PostgresTenantMembershipReader>();
        healthChecks.AddCheck<PostgresHealthCheck>("postgresql", timeout: TimeSpan.FromSeconds(5));
        return services;
    }
}
