using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Identity.Infrastructure.Database;

public sealed class IdentityModuleDbContext(DbContextOptions<IdentityModuleDbContext> options)
    : IdentityDbContext<User, IdentityRole<Guid>, Guid>(options)
{
    public const string Schema = "identity";

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(Schema);

        builder.Entity<User>(user =>
        {
            user.ToTable("users");
            user.Property(u => u.DisplayName).HasMaxLength(64).IsRequired();
            user.Property(u => u.UpdatedAt).HasDefaultValueSql("now()").IsRequired();

            user.OwnsOne(
                u => u.Preferences,
                preferences =>
                {
                    preferences
                        .Property(p => p.Currency)
                        .HasColumnName("pref_currency")
                        .HasMaxLength(3)
                        .HasDefaultValue(UserPreferences.DefaultCurrency)
                        .IsRequired();
                    preferences
                        .Property(p => p.Theme)
                        .HasColumnName("pref_theme")
                        .HasMaxLength(10)
                        .HasConversion(
                            theme => theme.ToString().ToLowerInvariant(),
                            value => Enum.Parse<Theme>(value, ignoreCase: true)
                        )
                        .HasDefaultValue(Theme.System)
                        // Theme.System is 0, which EF treats as "unset" for a store-generated
                        // property. Move the sentinel so saving System is actually written.
                        .HasSentinel((Theme)(-1))
                        .IsRequired();
                    preferences
                        .Property(p => p.TimeZone)
                        .HasColumnName("pref_time_zone")
                        .HasMaxLength(64)
                        .HasDefaultValue(UserPreferences.DefaultTimeZone)
                        .IsRequired();
                }
            );
        });
        builder.Entity<IdentityRole<Guid>>().ToTable("roles");
        builder.Entity<IdentityUserRole<Guid>>().ToTable("user_roles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("role_claims");

        builder.Entity<RefreshToken>(token =>
        {
            token.ToTable("refresh_tokens");
            token.HasKey(t => t.Id);
            token.Property(t => t.TokenHash).HasMaxLength(128).IsRequired();
            token.HasIndex(t => t.TokenHash).IsUnique();
            token.HasIndex(t => t.UserId);
            token.HasOne<User>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
