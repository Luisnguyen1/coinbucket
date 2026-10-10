using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Domain.Users;

/// <summary>
/// A CoinBucket account. Built on ASP.NET Core Identity so we get password hashing, lockout,
/// email confirmation and TOTP two-factor support (Phase 2) without rolling our own crypto.
/// </summary>
public sealed class User : IdentityUser<Guid>
{
    // Required by EF Core.
    private User() { }

    public string DisplayName { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public static User Create(string email, string displayName, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            Email = email,
            UserName = email,
            DisplayName = displayName,
            CreatedAt = now,
        };
}
