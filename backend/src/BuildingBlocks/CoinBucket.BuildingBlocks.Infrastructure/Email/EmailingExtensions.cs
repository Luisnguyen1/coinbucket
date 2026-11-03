using CoinBucket.BuildingBlocks.Application.Abstractions.Email;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.BuildingBlocks.Infrastructure.Email;

public static class EmailingExtensions
{
    /// <summary>Registers the configured email sender, the bounded queue and the background dispatcher.</summary>
    public static IServiceCollection AddEmailing(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(EmailOptions.SectionName);
        services.AddOptions<EmailOptions>().Bind(section).ValidateDataAnnotations().ValidateOnStart();

        var options = section.Get<EmailOptions>() ?? new EmailOptions();
        switch (options.Provider)
        {
            case EmailProvider.Smtp:
                services.AddSingleton<IEmailSender, SmtpEmailSender>();
                break;
            case EmailProvider.InMemory:
                services.AddSingleton<InMemoryEmailSender>();
                services.AddSingleton<IEmailSender>(sp => sp.GetRequiredService<InMemoryEmailSender>());
                break;
            default:
                services.AddSingleton<IEmailSender, LoggingEmailSender>();
                break;
        }

        services.AddSingleton<ChannelEmailQueue>();
        services.AddSingleton<IEmailQueue>(sp => sp.GetRequiredService<ChannelEmailQueue>());
        services.AddHostedService<EmailDispatcherWorker>();
        return services;
    }
}
