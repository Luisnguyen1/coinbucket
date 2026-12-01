using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.Users;
using ApiKeyEntity = CoinBucket.Modules.Identity.Domain.ApiKeys.ApiKey;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Identity.Infrastructure.Database;

internal sealed class RefreshTokenRepository(IdentityModuleDbContext db, TimeProvider timeProvider)
    : IRefreshTokenRepository
{
    public Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

    public Task<RefreshToken?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        db.RefreshTokens.SingleOrDefaultAsync(t => t.Id == id, cancellationToken);

    public async Task<IReadOnlyList<RefreshToken>> GetActiveForUserAsync(
        Guid userId,
        CancellationToken cancellationToken
    ) =>
        await db
            .RefreshTokens.AsNoTracking()
            .Where(t => t.UserId == userId && t.RevokedAt == null && t.ExpiresAt > timeProvider.GetUtcNow())
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task<int> CountActiveForUserAsync(Guid userId, CancellationToken cancellationToken) =>
        db
            .RefreshTokens.AsNoTracking()
            .CountAsync(
                t => t.UserId == userId && t.RevokedAt == null && t.ExpiresAt > timeProvider.GetUtcNow(),
                cancellationToken
            );

    public void Add(RefreshToken token) => db.RefreshTokens.Add(token);

    public async Task RevokeForSessionAsync(Guid sessionId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var active = await db
            .RefreshTokens.Where(t => t.SessionId == sessionId && t.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var token in active)
        {
            token.Revoke(now);
        }
    }

    public async Task<IReadOnlyList<Guid>> RevokeAllForUserAsync(
        Guid userId,
        DateTimeOffset now,
        RevokedReason reason,
        Guid? exceptSessionId,
        CancellationToken cancellationToken
    )
    {
        var active = await db
            .RefreshTokens.Where(t =>
                t.UserId == userId && t.RevokedAt == null && (exceptSessionId == null || t.SessionId != exceptSessionId)
            )
            .ToListAsync(cancellationToken);

        foreach (var token in active)
        {
            token.Revoke(now);
        }

        var sessions = await db
            .UserSessions.Where(s =>
                s.UserId == userId && s.RevokedAt == null && (exceptSessionId == null || s.Id != exceptSessionId)
            )
            .ToListAsync(cancellationToken);

        foreach (var session in sessions)
        {
            session.Revoke(now, reason);
        }

        return sessions.Select(s => s.Id).ToList();
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}

internal sealed class UserSessionRepository(IdentityModuleDbContext db, TimeProvider timeProvider)
    : IUserSessionRepository
{
    public Task<UserSession?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.UserSessions.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);

    public Task<UserSession?> GetForUserAsync(Guid id, Guid userId, CancellationToken cancellationToken) =>
        db.UserSessions.SingleOrDefaultAsync(s => s.Id == id && s.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<UserSession>> GetActiveForUserAsync(
        Guid userId,
        CancellationToken cancellationToken
    )
    {
        var now = timeProvider.GetUtcNow();
        return await db
            .UserSessions.AsNoTracking()
            .Where(s =>
                s.UserId == userId
                && s.RevokedAt == null
                && db.RefreshTokens.Any(t => t.SessionId == s.Id && t.RevokedAt == null && t.ExpiresAt > now)
            )
            .OrderByDescending(s => s.LastSeenAt)
            .ToListAsync(cancellationToken);
    }

    public void Add(UserSession session) => db.UserSessions.Add(session);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}

internal sealed class RecoveryCodeRepository(IdentityModuleDbContext db) : IRecoveryCodeRepository
{
    public async Task<IReadOnlyList<RecoveryCode>> GetUnusedForUserAsync(
        Guid userId,
        CancellationToken cancellationToken
    ) => await db.RecoveryCodes.Where(c => c.UserId == userId && c.UsedAt == null).ToListAsync(cancellationToken);

    public void Add(RecoveryCode code) => db.RecoveryCodes.Add(code);

    public void RemoveRange(IEnumerable<RecoveryCode> codes) => db.RecoveryCodes.RemoveRange(codes);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}

internal sealed class LoginAttemptRepository(IdentityModuleDbContext db) : ILoginAttemptRepository
{
    public void Add(LoginAttempt attempt) => db.LoginAttempts.Add(attempt);

    public async Task<(IReadOnlyList<LoginAttempt> Items, int TotalCount)> GetHistoryAsync(
        Guid userId,
        DateTimeOffset since,
        int page,
        int pageSize,
        CancellationToken cancellationToken
    )
    {
        var query = db
            .LoginAttempts.AsNoTracking()
            .Where(a => a.UserId == userId && a.OccurredAt >= since)
            .OrderByDescending(a => a.OccurredAt);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}

internal sealed class KnownDeviceRepository(IdentityModuleDbContext db) : IKnownDeviceRepository
{
    public Task<bool> HasAnyForUserAsync(Guid userId, CancellationToken cancellationToken) =>
        db.KnownDevices.AsNoTracking().AnyAsync(d => d.UserId == userId, cancellationToken);

    public Task<KnownDevice?> GetAsync(Guid userId, string deviceHash, CancellationToken cancellationToken) =>
        db.KnownDevices.SingleOrDefaultAsync(d => d.UserId == userId && d.DeviceHash == deviceHash, cancellationToken);

    public void Add(KnownDevice device) => db.KnownDevices.Add(device);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}

internal sealed class ApiKeyRepository(IdentityModuleDbContext db) : IApiKeyRepository
{
    public Task<ApiKeyEntity?> GetAsync(Guid id, Guid userId, CancellationToken cancellationToken) =>
        db.ApiKeys.SingleOrDefaultAsync(k => k.Id == id && k.UserId == userId, cancellationToken);

    public Task<ApiKeyEntity?> GetByKeyIdAsync(string keyId, CancellationToken cancellationToken) =>
        db.ApiKeys.SingleOrDefaultAsync(k => k.KeyId == keyId, cancellationToken);

    public async Task<IReadOnlyList<ApiKeyEntity>> ListForUserAsync(Guid userId, CancellationToken cancellationToken) =>
        await db
            .ApiKeys.AsNoTracking()
            .Where(k => k.UserId == userId)
            .OrderByDescending(k => k.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task<int> CountActiveForUserAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.ApiKeys.CountAsync(
            k => k.UserId == userId && k.RevokedAt == null && (k.ExpiresAt == null || k.ExpiresAt > now),
            cancellationToken
        );

    public void Add(ApiKeyEntity key) => db.ApiKeys.Add(key);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}

internal sealed class PasskeyCredentialRepository(IdentityModuleDbContext db) : IPasskeyCredentialRepository
{
    public Task<PasskeyCredential?> GetAsync(Guid id, Guid userId, CancellationToken cancellationToken) =>
        db.PasskeyCredentials.SingleOrDefaultAsync(p => p.Id == id && p.UserId == userId, cancellationToken);

    public Task<PasskeyCredential?> GetByCredentialIdAsync(byte[] credentialId, CancellationToken cancellationToken) =>
        db.PasskeyCredentials.SingleOrDefaultAsync(
            p => p.CredentialId == credentialId && p.RevokedAt == null,
            cancellationToken
        );

    public async Task<IReadOnlyList<PasskeyCredential>> ListForUserAsync(
        Guid userId,
        CancellationToken cancellationToken
    ) =>
        await db
            .PasskeyCredentials.AsNoTracking()
            .Where(p => p.UserId == userId && p.RevokedAt == null)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(cancellationToken);

    public void Add(PasskeyCredential credential) => db.PasskeyCredentials.Add(credential);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
