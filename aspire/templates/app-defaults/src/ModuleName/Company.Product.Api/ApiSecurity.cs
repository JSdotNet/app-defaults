using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authorization;

namespace Company.Product.Api;

/// <summary>
/// Who may call this Api, and how often (ADR 0011). An endpoint is closed unless it says
/// <c>AllowAnonymous()</c>, and named policies are registered here.
/// </summary>
internal static class ApiSecurity
{
    /// <summary>The rate limit of a route group: a window per signed-in user, or per address without one.</summary>
    public const string PerClientLimit = "per-client";

    private const int RequestsPerMinute = 100;

    public static IServiceCollection AddApiSecurity(this IServiceCollection services)
    {
        // Reads Authentication:Schemes:Bearer (Authority, ValidAudiences). Without it every token is refused.
        services.AddAuthentication().AddJwtBearer();

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(PerClientLimit, context => RateLimitPartition.GetFixedWindowLimiter(
                ClientOf(context),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = RequestsPerMinute, Window = TimeSpan.FromMinutes(1) }));
        });

        return services;
    }

    /// <summary>The limiter runs after authentication, to know the user, and before authorization, to count refused calls.</summary>
    public static WebApplication UseApiSecurity(this WebApplication app)
    {
        app.UseAuthentication();
        app.UseRateLimiter();
        app.UseAuthorization();

        return app;
    }

    private static string ClientOf(HttpContext context) =>
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) is { } user
            ? $"user:{user}"
            : $"address:{context.Connection.RemoteIpAddress}";
}
