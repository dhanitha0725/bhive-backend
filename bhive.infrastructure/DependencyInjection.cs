
using bhive.application.Pricing;
using bhive.infrastructure.Persistence;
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
        services.AddScoped<IDiscountRuleReader, PostgresDiscountRuleReader>();
        healthChecks.AddCheck<PostgresHealthCheck>("postgresql", timeout: TimeSpan.FromSeconds(5));
        return services;
    }
}
