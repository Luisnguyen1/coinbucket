using CoinBucket.Modules.Identity.Domain.Users;
using ApiKeyEntity = CoinBucket.Modules.Identity.Domain.ApiKeys.ApiKey;
using ApiKeyScopesEntity = CoinBucket.Modules.Identity.Domain.ApiKeys.ApiKeyScopes;
using CoinBucket.Modules.Identity.Domain.ApiKeys;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Identity.Infrastructure.Database;

public sealed class IdentityModuleDbContext(DbContextOptions<IdentityModuleDbContext> options)
    : IdentityDbContext<User, IdentityRole<Guid>, Guid>(options)
{
    public const string Schema = "identity";

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();
    public DbSet<RecoveryCode> RecoveryCodes => Set<RecoveryCode>();
    public DbSet<LoginAttempt> LoginAttempts => Set<LoginAttempt>();
    public DbSet<KnownDevice> KnownDevices => Set<KnownDevice>();
    public DbSet<ApiKeyEntity> ApiKeys => Set<ApiKeyEntity>();
    public DbSet<PasskeyCredential> PasskeyCredentials => Set<PasskeyCredential>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(Schema);

        builder.Entity<User>(user =>
        {
            user.ToTable("users");
            user.Property(u => u.DisplayName).HasMaxLength(64).IsRequired();
            user.Property(u => u.TimeZone).HasMaxLength(64).IsRequired();
            user.Property(u => u.AntiPhishingCode).HasMaxLength(User.AntiPhishingCodeMaxLength);
            user.Property(u => u.TwoFactorSecret);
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
            token.HasIndex(t => t.SessionId);
            token.HasOne<User>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
            token.HasOne<UserSession>().WithMany().HasForeignKey(t => t.SessionId).OnDelete(DeleteBehavior.Cascade);
            token.Property(t => t.DeviceName).HasMaxLength(64);
            token.Property(t => t.Browser).HasMaxLength(32);
            token.Property(t => t.Os).HasMaxLength(32);
            token.Property(t => t.IpAddress).HasMaxLength(45);
            token.Property(t => t.UserAgentFingerprint).HasMaxLength(128);
        });

        builder.Entity<UserSession>(session =>
        {
            session.ToTable("user_sessions");
            session.HasKey(s => s.Id);
            session.HasIndex(s => s.UserId);
            session.Property(s => s.IpAddress).HasMaxLength(UserSession.IpAddressMaxLength);
            session.Property(s => s.UserAgent).HasMaxLength(UserSession.UserAgentMaxLength);
            session.Property(s => s.DeviceName).HasMaxLength(UserSession.DeviceNameMaxLength);
            session.Property(s => s.Country).HasMaxLength(UserSession.CountryMaxLength);
            session.Property(s => s.City).HasMaxLength(UserSession.CityMaxLength);
            session.HasOne<User>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<RecoveryCode>(code =>
        {
            code.ToTable("recovery_codes");
            code.HasKey(c => c.Id);
            code.Property(c => c.CodeHash).HasMaxLength(128).IsRequired();
            code.HasIndex(c => c.UserId);
            code.HasOne<User>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<LoginAttempt>(attempt =>
        {
            attempt.ToTable("login_attempts");
            attempt.HasKey(a => a.Id);
            attempt.Property(a => a.EmailHash).HasMaxLength(LoginAttempt.EmailHashMaxLength).IsRequired();
            attempt.Property(a => a.FailureReason).HasMaxLength(LoginAttempt.FailureReasonMaxLength);
            attempt.Property(a => a.Method).HasMaxLength(LoginAttempt.MethodMaxLength).IsRequired();
            attempt.Property(a => a.IpAddress).HasMaxLength(LoginAttempt.IpAddressMaxLength);
            attempt.Property(a => a.UserAgent).HasMaxLength(LoginAttempt.UserAgentMaxLength);
            attempt.Property(a => a.DeviceName).HasMaxLength(LoginAttempt.DeviceNameMaxLength);
            attempt.Property(a => a.Country).HasMaxLength(LoginAttempt.CountryMaxLength);
            attempt.Property(a => a.City).HasMaxLength(LoginAttempt.CityMaxLength);
            attempt.Property(a => a.OccurredAt).IsRequired();
            attempt.HasIndex(a => new { a.UserId, a.OccurredAt });
        });

        builder.Entity<KnownDevice>(device =>
        {
            device.ToTable("known_devices");
            device.HasKey(d => d.Id);
            device.Property(d => d.DeviceHash).HasMaxLength(KnownDevice.DeviceHashLength).IsRequired();
            device.HasIndex(d => new { d.UserId, d.DeviceHash }).IsUnique();
            device.HasOne<User>().WithMany().HasForeignKey(d => d.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ApiKeyEntity>(key =>
        {
            key.ToTable("api_keys");
            key.HasKey(k => k.Id);
            key.Property(k => k.KeyId).HasMaxLength(36).IsRequired();
            key.HasIndex(k => k.KeyId).IsUnique();
            key.Property(k => k.Label).HasMaxLength(ApiKeyEntity.LabelMaxLength).IsRequired();
            key.Property(k => k.SecretCiphertext).HasColumnType("bytea").IsRequired();
            key.Property(k => k.Scopes).HasConversion<int>().IsRequired();
            key.Property(k => k.IpWhitelist).HasColumnType("text[]").IsRequired();
            key.Property(k => k.LastUsedIp).HasMaxLength(45);
            key.Property(k => k.CreatedAt).IsRequired();
            key.HasIndex(k => k.UserId);
            key.HasOne<User>().WithMany().HasForeignKey(k => k.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<PasskeyCredential>(passkey =>
        {
            passkey.ToTable("passkey_credentials");
            passkey.HasKey(p => p.Id);
            passkey.Property(p => p.CredentialId).IsRequired();
            passkey.HasIndex(p => p.CredentialId).IsUnique();
            passkey.Property(p => p.PublicKey).IsRequired();
            passkey
                .Property(p => p.Transports)
                .HasConversion(v => PasskeyTransportsConverter.ToJson(v), v => PasskeyTransportsConverter.FromJson(v))
                .HasMaxLength(256);
            passkey.Property(p => p.Label).HasMaxLength(PasskeyCredential.LabelMaxLength).IsRequired();
            passkey.HasIndex(p => p.UserId);
            passkey.HasIndex(p => p.RevokedAt);
            passkey.HasOne<User>().WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
