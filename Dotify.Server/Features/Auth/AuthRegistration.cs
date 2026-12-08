using System.Globalization;
using System.Threading.RateLimiting;
using Dotify.Server.Common;
using Dotify.Server.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;

namespace Dotify.Server.Features.Auth;

public static class AuthRegistration
{
    public static IHostApplicationBuilder AddDotifyAuth(this IHostApplicationBuilder builder)
    {
        var auth = builder.Configuration
            .GetSection(DotifyOptions.SectionName)
            .Get<DotifyOptions>()?.Auth ?? new AuthOptions();

        builder.Services
            .AddAuthentication(IdentityConstants.ApplicationScheme)
            .AddIdentityCookies();

        builder.Services.AddIdentityCore<AppUser>(o =>
            {
                o.Password.RequiredLength = 8;
                o.User.RequireUniqueEmail = true;
                o.SignIn.RequireConfirmedAccount = false;

                o.Lockout.MaxFailedAccessAttempts = auth.MaxFailedAccessAttempts;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(auth.LockoutMinutes);
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<DotifyDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders();

        builder.Services.Configure<DataProtectionTokenProviderOptions>(
            o => o.TokenLifespan = TimeSpan.FromDays(1));

        builder.Services.AddHttpContextAccessor();

        builder.Services.ConfigureApplicationCookie(o =>
        {
            o.Cookie.Name = "dotify_auth";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Lax;

            // SameAsRequest in Development: the test host is plain HTTP and would drop a Secure cookie.
            o.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
                ? CookieSecurePolicy.SameAsRequest
                : CookieSecurePolicy.Always;

            o.ExpireTimeSpan = TimeSpan.FromDays(14);
            o.SlidingExpiration = true;

            o.Events.OnRedirectToLogin = ctx =>
                WriteProblemAsync(
                    ctx.HttpContext,
                    ErrorKind.Unauthorized,
                    "not_authenticated",
                    "Not signed in.");
            o.Events.OnRedirectToAccessDenied = ctx =>
                WriteProblemAsync(
                    ctx.HttpContext,
                    ErrorKind.Forbidden,
                    "forbidden",
                    "You do not have permission to perform this action.");
        });

        builder.Services.AddAntiforgery(o =>
        {
            o.HeaderName = "X-XSRF-TOKEN";

            o.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
                ? CookieSecurePolicy.SameAsRequest
                : CookieSecurePolicy.Always;
        });

        builder.Services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            AddPerClientWindow(o, AuthRateLimitPolicies.Login,
                auth.LoginAttemptsPerMinute, TimeSpan.FromMinutes(1));
            AddPerClientWindow(o, AuthRateLimitPolicies.Signup,
                auth.SignupsPerHour, TimeSpan.FromHours(1));
            AddPerClientWindow(o, AuthRateLimitPolicies.PasswordReset,
                auth.PasswordResetsPerHour, TimeSpan.FromHours(1));
            AddPerClientWindow(o, AuthRateLimitPolicies.ConfirmationResend,
                auth.ConfirmationResendsPerHour, TimeSpan.FromHours(1));

            o.OnRejected = async (context, ct) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        ((int)retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }

                await WriteProblemAsync(
                    context.HttpContext,
                    ErrorKind.RateLimited,
                    "rate_limited",
                    "Too many requests. Try again later.");
            };
        });

        builder.Services.AddAuthorization(o =>
            o.AddPolicy("Admin", p => p.RequireRole(AdminSeeder.AdminRole)));

        builder.Services.AddScoped<IAuthService, AuthService>();

        // Validation only; Program.cs binds DotifyOptions.
        builder.Services.AddOptions<DotifyOptions>()
            .Validate(
                o => AuthLinkBuilder.IsValidPublicBaseUrl(o.PublicBaseUrl),
                AuthLinkBuilder.PublicBaseUrlError)
            .ValidateOnStart();

        builder.Services.AddSingleton<AuthLinkBuilder>();

        // SECURITY: unconditional, so #43's reset tokens would reach the log sink outside
        // Development. #44 must replace this before #43 ships to a non-Development environment.
        builder.Services.AddScoped<IEmailSender, LoggingEmailSender>();

        return builder;
    }

    private static Task WriteProblemAsync(
        HttpContext httpContext, ErrorKind kind, string code, string detail) =>
        new Error(kind, code, detail).ToHttpResult().ExecuteAsync(httpContext);

    private static void AddPerClientWindow(
        RateLimiterOptions options, string policyName, int permitLimit, TimeSpan window) =>
        options.AddPolicy(policyName, http =>
            RateLimitPartition.GetFixedWindowLimiter(
                ClientKey(http),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = window
                }));

    // SECURITY: IP partitioning is defeatable by source-address spoofing (BCP 38). Accepted —
    // it bounds casual abuse, and no trusted proxy sits in front that could do better.
    private static string ClientKey(HttpContext http) =>
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
