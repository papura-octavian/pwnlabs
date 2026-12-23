using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Pwnlabs.Api.RateLimiting;

public static class AttemptLimits
{
    public const string RegisterPolicy = "register";
    public const string FlagPolicy = "flag";

    public static readonly ProblemDetails TooManyRequests = new()
    {
        Status = StatusCodes.Status429TooManyRequests,
        Title = "Too Many Requests",
        Detail = "Too many attempts. Wait a minute and try again."
    };

    public static IServiceCollection AddAttemptLimits(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<RateLimitOptions>(configuration.GetSection("RateLimits"));
        services.AddSingleton<LoginRateLimiter>();

        services.AddRateLimiter(limiter =>
        {
            limiter.AddPolicy(RegisterPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => PerMinute(Limits(context).RegistrationsPerMinute)));

            limiter.AddPolicy(FlagPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
                context.User.FindFirstValue("sub") ?? "anonymous",
                _ => PerMinute(Limits(context).FlagsPerMinute)));

            limiter.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await context.HttpContext.Response.WriteAsJsonAsync(TooManyRequests, cancellationToken);
            };
        });

        return services;
    }

    public static FixedWindowRateLimiterOptions PerMinute(int attempts) => new()
    {
        PermitLimit = attempts,
        Window = TimeSpan.FromMinutes(1)
    };

    private static RateLimitOptions Limits(HttpContext context) =>
        context.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>().Value;
}
