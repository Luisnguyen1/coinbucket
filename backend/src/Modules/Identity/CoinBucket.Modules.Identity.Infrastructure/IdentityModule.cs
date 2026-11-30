using CoinBucket.BuildingBlocks.Infrastructure.Authentication;
using CoinBucket.BuildingBlocks.Infrastructure.Database;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.Modules.Identity.Application;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Auth;
using CoinBucket.Modules.Identity.Application.Email;
using CoinBucket.Modules.Identity.Application.Security;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Identity.Domain.Users;
using CoinBucket.Modules.Identity.Infrastructure.Authentication;
using CoinBucket.Modules.Identity.Infrastructure.Database;
using CoinBucket.Modules.Identity.Infrastructure.Email;
using CoinBucket.Modules.Identity.Infrastructure.Endpoints;
using CoinBucket.Modules.Identity.Infrastructure.Security;
using CoinBucket.Modules.Identity.Infrastructure.Workers;
using Fido2NetLib;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using StackExchange.Redis;

namespace CoinBucket.Modules.Identity.Infrastructure;

/// <summary>Named authorization policies owned by the Identity module; roles are seeded by <see cref="AdminRoleSeeder"/>.</summary>
public static class IdentityAuthorizationPolicies
{
    /// <summary>Admin user management console: search, freeze/unfreeze, force logout (ADM-002).</summary>
    public const string UsersAdmin = "users-admin";

    /// <summary>Requires an authenticated user with a verified email (ACC-003 / SEC-001).</summary>
    public const string EmailVerified = "email-verified";
}

public static class IdentityModule
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<IdentityModuleDbContext>(configuration, IdentityModuleDbContext.Schema);

        services
            .AddIdentityCore<User>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 12;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredUniqueChars = 4;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.Lockout.AllowedForNewUsers = true;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<IdentityModuleDbContext>()
            .AddDefaultTokenProviders()
            .AddPasswordValidator<PwnedPasswordValidator>()
            .AddPasswordValidator<UserInfoPasswordValidator>();

        // SEC-001: encrypted authenticator keys + hashed recovery codes.
        services.AddScoped<IUserStore<User>, CoinBucketUserStore>();

        // Email confirmation and password reset tokens are single-use and expire after 30 minutes (ACC-003/004).
        services.Configure<DataProtectionTokenProviderOptions>(options =>
            options.TokenLifespan = TimeSpan.FromMinutes(30)
        );

        services
            .AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Code defaults target local dev (Mailpit on localhost:1025); production overrides via config.
        services.AddOptions<EmailOptions>().Bind(configuration.GetSection(EmailOptions.SectionName));

        // Application services inject the plain instance (the Application project avoids Options types).
        services.AddSingleton(resolver => resolver.GetRequiredService<IOptions<EmailOptions>>().Value);

        services
            .AddOptions<ExternalAuthOptions>()
            .Bind(configuration.GetSection(ExternalAuthOptions.SectionName))
            // Credentials are only mandatory when the provider is switched on.
            .Validate(
                options =>
                    !options.Enabled
                    || (
                        !string.IsNullOrWhiteSpace(options.ClientId) && !string.IsNullOrWhiteSpace(options.ClientSecret)
                    ),
                "Authentication:Google:ClientId and ClientSecret are required when Google sign-in is enabled."
            )
            .ValidateOnStart();

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer()
            .AddScheme<ApiKeyAuthenticationOptions, ApiKeyAuthenticationHandler>(CoinBucket.BuildingBlocks.Infrastructure.Authentication.ApiKeyDefaults.Scheme, _ => { });
        services
            .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>(
                (bearer, jwt) =>
                {
                    bearer.MapInboundClaims = false;
                    bearer.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidIssuer = jwt.Value.Issuer,
                        ValidAudience = jwt.Value.Audience,
                        IssuerSigningKey = jwt.Value.GetSecurityKey(),
                        ValidateIssuerSigningKey = true,
                        ClockSkew = TimeSpan.FromSeconds(30),
                        NameClaimType = JwtRegisteredClaimNames.Name,
                    };
                    // SignalR's WebSockets transport cannot set headers, so the browser client sends
                    // the access token as a query string on the negotiate/upgrade requests.
                    bearer.Events = new JwtBearerEvents
                    {
                        OnMessageReceived = context =>
                        {
                            var accessToken = context.Request.Query["access_token"];
                            if (
                                !string.IsNullOrEmpty(accessToken)
                                && context.HttpContext.Request.Path.StartsWithSegments("/hubs")
                            )
                            {
                                context.Token = accessToken;
                            }

                            return Task.CompletedTask;
                        },
                        OnTokenValidated = async context =>
                        {
                            var sessionId = context.Principal?.GetSessionId();
                            if (sessionId is null)
                            {
                                return;
                            }

                            var revocationList =
                                context.HttpContext.RequestServices.GetRequiredService<ISessionRevocationList>();
                            if (
                                await revocationList.IsRevokedAsync(sessionId.Value, context.HttpContext.RequestAborted)
                            )
                            {
                                context.Fail("session_revoked");
                            }
                        },
                    };
                }
            );

        // Google sign-in (ACC-007): only registered when enabled, so a missing client id never blocks startup.
        if (configuration.GetValue($"{ExternalAuthOptions.SectionName}:Enabled", false))
        {
            services
                .AddAuthentication()
                .AddCookie(
                    ExternalAuthOptions.CookieScheme,
                    cookie =>
                    {
                        // Remote callbacks are cross-site navigations, so Lax (not Strict) is required.
                        cookie.Cookie.Name = "cb_ext";
                        cookie.Cookie.HttpOnly = true;
                        cookie.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                        cookie.Cookie.SameSite = SameSiteMode.Lax;
                        cookie.Cookie.Path = "/api/auth/external";
                        cookie.Cookie.IsEssential = true;
                        cookie.ExpireTimeSpan = TimeSpan.FromMinutes(5);
                        cookie.SlidingExpiration = false;
                    }
                )
                .AddGoogle(google =>
                {
                    google.ClientId = configuration[$"{ExternalAuthOptions.SectionName}:ClientId"] ?? string.Empty;
                    google.ClientSecret =
                        configuration[$"{ExternalAuthOptions.SectionName}:ClientSecret"] ?? string.Empty;
                    google.SignInScheme = ExternalAuthOptions.CookieScheme;
                    google.CallbackPath = ExternalAuthOptions.CallbackPath;
                    google.UsePkce = true;
                    google.SaveTokens = false;
                    google.Scope.Add("openid");
                    google.Scope.Add("email");
                    google.Scope.Add("profile");
                    // The provider asserts this; the handler does not map it by default.
                    google.ClaimActions.MapJsonKey("email_verified", "email_verified");
                });
        }

        services.AddAuthorization(options =>
        {
            options.AddPolicy(
                CoinBucket.BuildingBlocks.Infrastructure.Authentication.AuthorizationPolicies.ApiKeyRead,
                p => p.AddAuthenticationSchemes(CoinBucket.BuildingBlocks.Infrastructure.Authentication.ApiKeyDefaults.Scheme)
                    .RequireClaim(CoinBucket.BuildingBlocks.Infrastructure.Authentication.ApiKeyDefaults.ScopeClaimType, CoinBucket.BuildingBlocks.Infrastructure.Authentication.ApiKeyDefaults.ReadScope)
            );
            options.AddPolicy(
                CoinBucket.BuildingBlocks.Infrastructure.Authentication.AuthorizationPolicies.ApiKeyTrade,
                p => p.AddAuthenticationSchemes(CoinBucket.BuildingBlocks.Infrastructure.Authentication.ApiKeyDefaults.Scheme)
                    .RequireClaim(CoinBucket.BuildingBlocks.Infrastructure.Authentication.ApiKeyDefaults.ScopeClaimType, CoinBucket.BuildingBlocks.Infrastructure.Authentication.ApiKeyDefaults.TradeScope)
            );
            options.AddPolicy(
                CoinBucket.BuildingBlocks.Infrastructure.Authentication.AuthorizationPolicies.ApiKeyWithdraw,
                p => p.AddAuthenticationSchemes(CoinBucket.BuildingBlocks.Infrastructure.Authentication.ApiKeyDefaults.Scheme)
                    .RequireClaim(CoinBucket.BuildingBlocks.Infrastructure.Authentication.ApiKeyDefaults.ScopeClaimType, CoinBucket.BuildingBlocks.Infrastructure.Authentication.ApiKeyDefaults.WithdrawScope)
            );
            options.AddPolicy(
                CoinBucket.BuildingBlocks.Infrastructure.Authentication.AuthorizationPolicies.UserOrApiKeyRead,
                p => p.AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme, CoinBucket.BuildingBlocks.Infrastructure.Authentication.ApiKeyDefaults.Scheme)
                    .RequireAuthenticatedUser()
                    .AddRequirements(new UserOrApiKeyReadRequirement())
            );
            // Admin user management (ADM-002); the role is seeded by AdminRoleSeeder.
            options.AddPolicy(
                IdentityAuthorizationPolicies.UsersAdmin,
                policy => policy.RequireRole(IdentityAuthorizationPolicies.UsersAdmin)
            );
            options.AddPolicy(
                IdentityAuthorizationPolicies.EmailVerified,
                policy =>
                    policy
                        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
                        .RequireAuthenticatedUser()
                        .AddRequirements(new EmailVerifiedRequirement())
            );
        });

        services.AddSingleton<IAuthorizationHandler, UserOrApiKeyReadAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, EmailVerifiedAuthorizationHandler>();

        services.Configure<ApiKeyAuthenticationOptions>(configuration.GetSection(ApiKeyAuthenticationOptions.SectionName));
        services
            .AddOptions<HibpOptions>()
            .Bind(configuration.GetSection(HibpOptions.SectionName))
            .Bind(configuration.GetSection("PasswordPolicy"));

        // Recoverable secrets are encrypted per purpose with Data Protection (AES-GCM).
        services.AddKeyedScoped<ISecretProtector>(
            SecretPurposes.Totp,
            (sp, key) =>
                new DataProtectionSecretProtector(
                    sp.GetRequiredService<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>(),
                    (string)key
                )
        );
        services.AddKeyedScoped<ISecretProtector>(
            SecretPurposes.ApiKey,
            (sp, key) =>
                new DataProtectionSecretProtector(
                    sp.GetRequiredService<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>(),
                    (string)key
                )
        );

        // HIBP range API client: resilience pipeline capped at a 3s total timeout with no retries —
        // the check must fail open quickly so offline development is never blocked.
        services
            .AddHttpClient<IBreachedPasswordChecker, HibpBreachedPasswordChecker>()
            .ConfigureHttpClient(
                (sp, client) =>
                {
                    var hibp = sp.GetRequiredService<IOptions<HibpOptions>>().Value;
                    client.BaseAddress = new Uri(hibp.BaseUrl);
                    client.DefaultRequestHeaders.Add("Accept", "text/plain");
                    client.DefaultRequestHeaders.Add("Add-Padding", "true");
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("CoinBucket");
                }
            )
            .AddStandardResilienceHandler(options =>
            {
                // Minimum allowed retry count is 1; the 3s total timeout still caps worst-case latency.
                options.Retry.MaxRetryAttempts = 1;
                options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(2);
                options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(5);
            });

        services.AddScoped<ITokenService, JwtTokenService>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IUserSessionRepository, UserSessionRepository>();
        services.AddScoped<ISessionRevocationList, RedisSessionRevocationList>();
        services.AddSingleton<IUserAgentParser, UaParserUserAgentParser>();
        services.AddScoped<IRecoveryCodeRepository, RecoveryCodeRepository>();
        services.AddScoped<ILoginAttemptRepository, LoginAttemptRepository>();
        services.AddScoped<IKnownDeviceRepository, KnownDeviceRepository>();
        services.AddScoped<IApiKeyRepository, ApiKeyRepository>();
        services.AddScoped<IApiKeySecretProtector, DataProtectionApiKeySecretProtector>();
        services.AddScoped<IApiKeySecurityNotifier, ApiKeySecurityNotifier>();
        services.AddScoped<IApiKeyLookup, ApiKeyLookup>();
        services.AddSingleton<IApiKeyReplayGuard, RedisApiKeyReplayGuard>();
        services.AddSingleton<IApiKeyLastUsedThrottle, RedisApiKeyLastUsedThrottle>();
        services.AddScoped<IPasskeyCredentialRepository, PasskeyCredentialRepository>();
        services.AddScoped<AuthSessionFactory>();
        services.AddScoped<IEmailSender, QueuedEmailSender>();
        services.AddSingleton<IAuthThrottle, RedisAuthThrottle>();
        services.AddScoped<IExternalLinkTicketStore, RedisExternalLinkTicketStore>();
        services.AddScoped<SecurityEventPublisher>();
        services.AddScoped<ILoginAuditor, LoginAuditor>();
        services.AddScoped<INotMeService, NotMeService>();
        services.AddScoped<ITotpReplayGuard, RedisTotpReplayGuard>();
        services.AddScoped<ITwoFactorChallengeStore, RedisTwoFactorChallengeStore>();

        // Passkeys (SEC-007): WebAuthn relying party config from Identity:Passkeys (dev defaults:
        // localhost + Vite origin); challenges are single-use entries in Redis for a few minutes.
        services.AddOptions<PasskeyOptions>().Bind(configuration.GetSection(PasskeyOptions.SectionName));
        services.AddSingleton(resolver =>
        {
            var passkeys = resolver.GetRequiredService<IOptions<PasskeyOptions>>().Value;
            return new Fido2Configuration
            {
                RPName = passkeys.RpName,
                RPID = passkeys.Rpid,
                Origins = new HashSet<string>(passkeys.Origins, StringComparer.Ordinal),
                ChallengeSize = 32,
            };
        });
        services.AddSingleton<IFido2>(resolver => new Fido2(resolver.GetRequiredService<Fido2Configuration>()));
        services.TryAddSingleton<IConnectionMultiplexer>(sp =>
            ConnectionMultiplexer.Connect(
                new ConfigurationOptions
                {
                    AbortOnConnectFail = false,
                    EndPoints = { configuration.GetConnectionString("Redis")! },
                }
            )
        );
        services.AddScoped<IPasskeyChallengeStore, RedisPasskeyChallengeStore>();
        services.AddScoped<IPasskeyCeremony, Fido2PasskeyCeremony>();

        // Role claims are enriched per request (fresh revocation) and staff roles are seeded at startup.
        services.AddScoped<Microsoft.AspNetCore.Authentication.IClaimsTransformation, RolesClaimsTransformation>();
        services.AddHostedService<AdminRoleSeeder>();
        services.AddHostedService<IdentityCleanupWorker>();

        services.AddIdentityApplication();
        services.AddEndpoints(typeof(IdentityModule).Assembly);

        return services;
    }
}
