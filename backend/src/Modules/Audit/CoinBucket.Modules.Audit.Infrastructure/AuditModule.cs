using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Infrastructure.Database;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.Modules.Audit.Application;
using CoinBucket.Modules.Audit.Application.Abstractions;
using CoinBucket.Modules.Audit.Infrastructure.Database;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.Modules.Audit.Infrastructure;

/// <summary>Named authorization policies owned by the Audit module; roles are seeded by the Identity module.</summary>
public static class AuditAuthorizationPolicies
{
    /// <summary>Search and chain verification of the audit trail (AUD-001).</summary>
    public const string Admin = "audit-admin";

    /// <summary>CSV export of audit entries for compliance (AUD-002).</summary>
    public const string Compliance = "audit-compliance";
}

public static class AuditModule
{
    public static IServiceCollection AddAuditModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<AuditDbContext>(configuration, AuditDbContext.Schema);
        services.AddScoped<IAuditDbContext>(sp => sp.GetRequiredService<AuditDbContext>());

        // The shared append-only audit trail every module writes through (BuildingBlocks IAuditLog).
        services.AddScoped<IAuditLog, AuditLog>();

        // Deny-by-default until the orchestrator wires Identity's password check (see the type's doc).
        services.AddScoped<IAccountPasswordVerifier, Accounts.IdentityAccountPasswordVerifier>();

        services
            .AddAuthorizationBuilder()
            .AddPolicy(AuditAuthorizationPolicies.Admin, policy => policy.RequireRole("audit-admin"))
            .AddPolicy(AuditAuthorizationPolicies.Compliance, policy => policy.RequireRole("audit-compliance"));

        services.AddAuditApplication();
        services.AddEndpoints(typeof(AuditModule).Assembly);

        return services;
    }
}
