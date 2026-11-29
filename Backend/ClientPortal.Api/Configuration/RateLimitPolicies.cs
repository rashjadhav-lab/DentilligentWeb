using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ClientPortal.Api.Configuration;

/// <summary>
/// Per-IP limits on top of the per-mailbox limits in OtpThrottle. Values configurable by environment:
/// RATE_LIMIT_OTP_ISSUE_PER_HOUR (default 20), RATE_LIMIT_OTP_VERIFY_PER_15MIN (default 30).
/// </summary>
public static class RateLimitPolicies
{
    public const string OtpIssue = "otp-issue";
    public const string OtpVerify = "otp-verify";

    public static IServiceCollection AddPortalRateLimiting(this IServiceCollection services, IConfiguration _)
    {
        return services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(OtpIssue, ctx => RateLimitPartition.GetFixedWindowLimiter(Ip(ctx),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = Limit(ctx, "RATE_LIMIT_OTP_ISSUE_PER_HOUR", 20), Window = TimeSpan.FromHours(1),
                }));
            o.AddPolicy(OtpVerify, ctx => RateLimitPartition.GetFixedWindowLimiter(Ip(ctx),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = Limit(ctx, "RATE_LIMIT_OTP_VERIFY_PER_15MIN", 30), Window = TimeSpan.FromMinutes(15),
                }));
            o.OnRejected = async (ctx, ct) =>
            {
                var seconds = ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var ra) ? (int)ra.TotalSeconds : 60;
                ctx.HttpContext.Response.Headers.RetryAfter = seconds.ToString();
                var problem = new ProblemDetails
                {
                    Status = 429,
                    Title = "Too many requests from this network. Please try again later.",
                };
                problem.Extensions["code"] = "RATE_LIMITED";
                problem.Extensions["retryAfterSeconds"] = seconds;
                await ctx.HttpContext.Response.WriteAsJsonAsync(problem, (System.Text.Json.JsonSerializerOptions?)null,
                    "application/problem+json", ct);
            };
        });
    }

    private static int Limit(HttpContext ctx, string key, int fallback) =>
        int.TryParse(ctx.RequestServices.GetRequiredService<IConfiguration>()[key], out var v) && v > 0 ? v : fallback;

    private static string Ip(HttpContext ctx) => ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
