using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Email;
using CoinBucket.Modules.Identity.Domain.Users;

namespace CoinBucket.Modules.Identity.Application.Auth.Login;

/// <summary>
/// Sends the "new device sign-in" email (SEC-003) when a successful sign-in comes from a device
/// fingerprint the user has never signed in from before. Best-effort: delivery problems are logged
/// and swallowed — an alert must never block or fail a login.
/// </summary>
internal sealed class NewDeviceLoginAlerter(AccountEmailSender emails)
{
    public Task AlertAsync(User user, DeviceMetadata device, CancellationToken cancellationToken) =>
        emails.SendNewDeviceLoginEmailAsync(user, device, cancellationToken);
}
