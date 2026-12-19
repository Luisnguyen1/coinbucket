using CoinBucket.BuildingBlocks.Infrastructure.Database;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.Modules.Notifications.Application;
using CoinBucket.Modules.Notifications.Application.Abstractions;
using CoinBucket.Modules.Notifications.Infrastructure.Database;
using CoinBucket.Modules.Notifications.Infrastructure.Emails;
using CoinBucket.Modules.Notifications.Infrastructure.Locking;
using CoinBucket.Modules.Notifications.Infrastructure.RealTime;
using CoinBucket.Modules.Notifications.Infrastructure.Rendering;
using CoinBucket.Modules.Notifications.Infrastructure.Workers;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CoinBucket.Modules.Notifications.Infrastructure;

/// <summary>
/// The Notifications module (EPIC-NTF): transactional email via a durable outbox with retries (NTF-001),
/// the in-app notification center with real-time pushes (NTF-002) and per-channel preferences (NTF-003).
///
/// Email trigger rule: other modules NEVER send email themselves. They enqueue through
/// <see cref="Contracts.INotificationsApi.SendEmailAsync"/> (or publish integration events this module
/// subscribes to) and only Notifications renders templates and talks SMTP. Identity keeps its own
/// auth-critical verify/reset emails by design; everything else flows through this module.
/// </summary>
public static class NotificationsModule
{
    public static IServiceCollection AddNotificationsModule(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services
            .AddOptions<NotificationsOptions>()
            .Bind(configuration.GetSection(NotificationsOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(
                o => o.Outbox.Leadership.RenewSeconds < o.Outbox.Leadership.LeaseSeconds,
                "Outbox leadership renewal must be more frequent than the lease."
            )
            .Validate(o => o.Outbox.MaxAttempts >= 1, "Outbox MaxAttempts must be at least 1.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.DefaultLocale), "DefaultLocale is required.")
            .Validate(o => o.Email.PollIntervalSeconds > 0, "Email PollIntervalSeconds must be positive.")
            .Validate(o => o.Email.BatchSize > 0, "Email BatchSize must be positive.")
            .Validate(o => o.Email.MaxAttempts >= 1, "Email MaxAttempts must be at least 1.")
            .Validate(o => o.Email.RetentionDays > 0, "Email RetentionDays must be positive.")
            .ValidateOnStart();
        var options =
            configuration.GetSection(NotificationsOptions.SectionName).Get<NotificationsOptions>()
            ?? new NotificationsOptions();

        services.AddModuleDbContext<NotificationsDbContext>(configuration, NotificationsDbContext.Schema);
        services.AddScoped<INotificationsDbContext>(sp => sp.GetRequiredService<NotificationsDbContext>());

        // SMTP settings are shared with Identity via the same configuration keys (Mailpit in dev).
        services
            .AddOptions<NotificationSmtpOptions>()
            .Bind(configuration.GetSection(NotificationSmtpOptions.SectionName))
            .PostConfigure(smtp =>
            {
                // Deployments set the sender once (Email:FromAddress / Email:FromName, as the account emails use);
                // a separate Email:Smtp:From only overrides it. Providers reject unknown senders.
                var smtpSection = configuration.GetSection(NotificationSmtpOptions.SectionName);
                if (
                    string.IsNullOrWhiteSpace(smtpSection["From"])
                    && configuration["Email:FromAddress"] is { Length: > 0 } from
                )
                {
                    smtp.From = from;
                }

                if (
                    string.IsNullOrWhiteSpace(smtpSection["FromName"])
                    && configuration["Email:FromName"] is { Length: > 0 } name
                )
                {
                    smtp.FromName = name;
                }
            });
        services.AddSingleton(resolver => resolver.GetRequiredService<IOptions<NotificationSmtpOptions>>().Value);
        services.AddSingleton<INotificationEmailSender, MailKitNotificationEmailSender>();

        // Links in notification emails point at the public web app (the host derives this key from App:FrontendBaseUrl).
        services.AddSingleton(
            new Application.Emails.NotificationLinks(
                configuration["Email:FrontendBaseUrl"] ?? configuration["App:FrontendBaseUrl"]
            )
        );

        // Real-time: the authenticated hub addresses users by the JWT "sub" claim (MapInboundClaims is off),
        // so Clients.User(userId) works without any client-side subscription.
        services.TryAddSingleton<IUserIdProvider, TokenSubjectUserIdProvider>();
        services.AddSingleton<INotificationRealTimePush, SignalRNotificationPush>();

        // Redis leader lock for the outbox worker, on the shared multiplexer registered by the API host.
        services.TryAddSingleton<IConnectionMultiplexer>(sp =>
            ConnectionMultiplexer.Connect(
                new ConfigurationOptions
                {
                    AbortOnConnectFail = false,
                    EndPoints = { sp.GetRequiredService<IConfiguration>().GetConnectionString("Redis")! },
                }
            )
        );
        services.AddSingleton<RedisLeaderLock>();

        if (options.Outbox.Enabled)
        {
            services.AddHostedService<EmailOutboxWorker>();
        }

        services.AddNotificationsApplication();
        services.AddScoped<IEmailQueue, EmailQueue>();
        services.AddScoped<IEmailTemplateRenderer, FluidEmailTemplateRenderer>();
        services.AddHostedService<EmailDispatchWorker>();
        services.AddEndpoints(typeof(NotificationsModule).Assembly);

        return services;
    }
}
