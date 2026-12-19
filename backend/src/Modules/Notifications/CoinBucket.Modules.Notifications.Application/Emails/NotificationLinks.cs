namespace CoinBucket.Modules.Notifications.Application.Emails;

/// <summary>Public URL of the web app, used for links in notification emails (from App:FrontendBaseUrl).</summary>
public sealed record NotificationLinks(string? AppUrl);
