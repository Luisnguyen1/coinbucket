namespace CoinBucket.Modules.Notifications.Application.Templates;

public sealed record EmailTemplateDefinition(string Key, int Version, NotificationCategory Category, Type ModelType);

public static class TemplateCatalog
{
    public static readonly EmailTemplateDefinition Welcome = new(
        "welcome",
        1,
        NotificationCategory.Account,
        typeof(Models.WelcomeEmailModel)
    );

    public static readonly EmailTemplateDefinition NewDeviceLogin = new(
        "new-device-login",
        1,
        NotificationCategory.Security,
        typeof(Models.NewDeviceLoginEmailModel)
    );

    public static readonly IReadOnlyDictionary<(string Key, int Version), EmailTemplateDefinition> All = new Dictionary<
        (string, int),
        EmailTemplateDefinition
    >
    {
        [(Welcome.Key, Welcome.Version)] = Welcome,
        [(NewDeviceLogin.Key, NewDeviceLogin.Version)] = NewDeviceLogin,
    };

    public static EmailTemplateDefinition Get(string key, int version)
    {
        if (All.TryGetValue((key, version), out var definition))
        {
            return definition;
        }

        throw new InvalidOperationException($"Unknown email template '{key}' v{version}.");
    }
}
