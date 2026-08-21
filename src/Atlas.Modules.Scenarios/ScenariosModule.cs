using Atlas.Modules.Scenarios.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Atlas.Modules.Scenarios;

/// <summary>Composition entry point for the Scenarios module (docs/ARCHITECTURE.md §6).</summary>
public static class ScenariosModule
{
    public static IServiceCollection AddScenariosModule(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Postgres")
            ?? throw new InvalidOperationException(
                "Missing required connection string 'Postgres'. Set it via user-secrets in " +
                "development (docs/ARCHITECTURE.md §11) — see src/Atlas.Api/appsettings.Development.json " +
                "for the placeholder and instructions.");

        services.AddDbContext<ScenariosDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable("__EFMigrationsHistory", ScenariosDbContext.Schema)));

        services.AddHealthChecks()
            .AddDbContextCheck<ScenariosDbContext>(name: "scenarios-db");

        services.AddScoped<IScenarioRepository, ScenarioRepository>();

        return services;
    }
}
