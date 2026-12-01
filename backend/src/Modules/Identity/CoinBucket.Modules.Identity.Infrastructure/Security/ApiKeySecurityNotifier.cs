using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Notifications.Contracts;

namespace CoinBucket.Modules.Identity.Infrastructure.Security;

internal sealed class ApiKeySecurityNotifier(INotificationsApi notifications) : IApiKeySecurityNotifier
{
    public Task NotifyCreatedAsync(Guid userId, string email, string label, CancellationToken cancellationToken) =>
        SendAsync(userId, email, "API key created", $"API key \"{label}\" was created.", cancellationToken);

    public Task NotifyUpdatedAsync(Guid userId, string email, string label, CancellationToken cancellationToken) =>
        SendAsync(userId, email, "API key updated", $"API key \"{label}\" was updated.", cancellationToken);

    public Task NotifyRevokedAsync(Guid userId, string email, string label, CancellationToken cancellationToken) =>
        SendAsync(userId, email, "API key revoked", $"API key \"{label}\" was revoked.", cancellationToken);

    private Task SendAsync(Guid userId, string email, string title, string body, CancellationToken cancellationToken) =>
        notifications.SendEmailAsync(
            new EmailNotificationRequest(
                userId,
                email,
                NotificationCategory.Security,
                NotificationEmailTemplate.SecurityAlert,
                Locale: string.Empty,
                DisplayName: string.Empty,
                Title: title,
                Body: body,
                ActionUrl: null,
                AntiPhishingCode: null
            ),
            cancellationToken
        );
}
