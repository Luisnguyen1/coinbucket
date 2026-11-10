using CoinBucket.BuildingBlocks.Application;
using CoinBucket.BuildingBlocks.Infrastructure.Database;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Auth;
using CoinBucket.Modules.Identity.Application.Security;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Identity.Domain.Users;
using CoinBucket.Modules.Identity.Infrastructure.Authentication;
using CoinBucket.Modules.Identity.Infrastructure.Database;
using CoinBucket.Modules.Identity.Infrastructure.Email;
using CoinBucket.Modules.Identity.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace CoinBucket.Modules.Identity.Infrastructure;

public static class IdentityModule
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<IdentityModuleDbContext>(configuration, IdentityModuleDbContext.Schema);

        var maxFailedAttempts = configuration.GetValue("Identity:Lockout:MaxFailedAttempts", 5);
        var lockoutMinutes = configuration.GetValue("Identity:Lockout:LockoutMinutes", 15);
        // Reset links must expire quickly; cap the configured value at 30 minutes.
        var resetTokenMinutes = Math.Clamp(configuration.GetValue("Identity:PasswordResetTokenMinutes", 30), 1, 30);

        services
            .AddOptions<PasswordResetTokenProviderOptions>()
            .Configure(options => options.TokenLifespan = TimeSpan.FromMinutes(resetTokenMinutes));

        services
            .AddIdentityCore<User>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.MaxFailedAccessAttempts = maxFailedAttempts;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(lockoutMinutes);
                options.Lockout.AllowedForNewUsers = true;
                options.Tokens.PasswordResetTokenProvider = "PasswordReset";
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<IdentityModuleDbContext>()
            .AddDefaultTokenProviders()
            .AddTokenProvider<PasswordResetTokenProvider>("PasswordReset");

        services
            .AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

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
            .AddOptions<IdentityAppOptions>()
            .Bind(configuration.GetSection(IdentityAppOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.Configure<DataProtectionTokenProviderOptions>(options =>
            options.TokenLifespan = TimeSpan.FromHours(24)
        );

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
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
                }
            );

        if (configuration.GetValue($"{ExternalAuthOptions.SectionName}:Enabled", false))
        {
            var authentication = services.AddAuthentication();
            authentication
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

        services.AddAuthorization();

        services.AddScoped<ITokenService, JwtTokenService>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<AuthSessionFactory>();
        services.AddScoped<IIdentityApi, IdentityApi>();
        services.AddSingleton<IIdentityLinkBuilder, IdentityLinkBuilder>();
        services.AddSingleton<IIdentityEmails, IdentityEmails>();
        services.AddSingleton<IVerificationEmailLimiter, RedisVerificationEmailLimiter>();
        services.AddSingleton<IAuthThrottle, RedisAuthThrottle>();
        services.AddScoped<IExternalLinkTicketStore, RedisExternalLinkTicketStore>();
        services.AddScoped<SecurityEventPublisher>();

        services.AddModuleApplication(typeof(AuthSessionFactory).Assembly);
        services.AddEndpoints(typeof(IdentityModule).Assembly);

        return services;
    }
}
