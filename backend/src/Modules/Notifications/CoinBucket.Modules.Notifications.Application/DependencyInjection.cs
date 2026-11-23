using CoinBucket.BuildingBlocks.Application;
using CoinBucket.Modules.Notifications.Application.Abstractions;
using CoinBucket.Modules.Notifications.Application.Api;
using CoinBucket.Modules.Notifications.Application.Emails;
using CoinBucket.Modules.Notifications.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.Modules.Notifications.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddNotificationsApplication(this IServiceCollection services)
    {
        services.AddModuleApplication(typeof(DependencyInjection).Assembly);
        services.AddScoped<EmailOutboxProcessor>();
        services.AddScoped<INotificationsApi, NotificationsApi>();
        return services;
    }
}
