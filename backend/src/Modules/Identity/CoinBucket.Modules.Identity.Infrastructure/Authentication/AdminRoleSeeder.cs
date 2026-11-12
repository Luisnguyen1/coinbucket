using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Identity.Infrastructure.Authentication;

/// <summary>
/// Ensures the staff roles used by other modules' admin policies exist, and grants every listed
/// admin email all of them (users must already be registered). Runs once at startup; idempotent.
/// Configure: "Admin:SeedAdmins:Emails": "ops@coinbucket.vn,compliance@coinbucket.vn".
/// </summary>
internal sealed partial class AdminRoleSeeder(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<AdminRoleSeeder> logger
) : IHostedService
{
    public static readonly string[] StaffRoles =
    [
        "kyc-admin",
        "audit-admin",
        "audit-compliance",
        "ledger-admin",
        "trading-admin",
        "users-admin",
        "wallet-admin",
    ];

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateAsyncScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();

        foreach (var role in StaffRoles)
        {
            if (!await roles.RoleExistsAsync(role))
            {
                var result = await roles.CreateAsync(new IdentityRole<Guid>(role));
                if (!result.Succeeded)
                {
                    LogRoleCreateFailed(role, string.Join("; ", result.Errors.Select(e => e.Description)));
                }
            }
        }

        var emails = configuration.GetSection("Admin:SeedAdmins:Emails").Get<string[]>() ?? [];
        foreach (var email in emails)
        {
            var user = await users.FindByEmailAsync(email);
            if (user is null)
            {
                LogSeedUserMissing(email);
                continue;
            }

            foreach (var role in StaffRoles)
            {
                if (!await users.IsInRoleAsync(user, role))
                {
                    await users.AddToRoleAsync(user, role);
                }
            }

            LogSeeded(email);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Information, Message = "Granted staff roles to admin {Email}")]
    private partial void LogSeeded(string email);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Admin seed email {Email} has no registered user; skipping")]
    private partial void LogSeedUserMissing(string email);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to create role {Role}: {Errors}")]
    private partial void LogRoleCreateFailed(string role, string errors);
}
