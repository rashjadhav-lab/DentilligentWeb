using ClientPortal.Api.Configuration;
using ClientPortal.Api.DTOs;
using ClientPortal.Api.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ClientPortal.Api.Controllers;

[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public sealed class AuthController(
    IAuthService auth,
    ISessionService sessions,
    IClientService clients,
    IAntiforgery antiforgery,
    JwtOptions jwt) : ControllerBase
{
    /// <summary>Issues the XSRF-TOKEN cookie. Angular calls this once on start-up.</summary>
    [HttpGet("csrf")]
    [AllowAnonymous]
    public IActionResult Csrf()
    {
        AuthCookies.IssueXsrf(HttpContext, antiforgery, jwt);
        return NoContent();
    }

    /// <summary>Who is logged in. Used by Angular on start-up and after refresh.</summary>
    [HttpGet("me")]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var client = await clients.GetByIdAsync(User.GetClientId(), ct);
        if (client is null) return Unauthorized();
        AuthCookies.IssueXsrf(HttpContext, antiforgery, jwt);
        var exp = long.TryParse(User.FindFirst("exp")?.Value, out var e) ? DateTimeOffset.FromUnixTimeSeconds(e) : (DateTimeOffset?)null;
        return Ok(new MeResponse(client.ClientID, client.Name, client.EmailAddress.Trim(), client.IsAdmin, exp));
    }

    /// <summary>Ends the session server-side (the token stops working immediately) and clears the cookie.</summary>
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await sessions.RevokeAsync(User.GetSessionId(), ct);
        AuthCookies.ClearSession(Response, jwt);
        AuthCookies.IssueXsrf(HttpContext, antiforgery, jwt, new System.Security.Claims.ClaimsPrincipal());
        return NoContent();
    }

    /// <summary>Step 1: request a login code by email. Same response whether or not the email is registered.</summary>
    [HttpPost("send-otp")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.OtpIssue)]
    public async Task<IActionResult> SendOtp([FromBody] SendOtpRequest request, CancellationToken ct)
    {
        var r = await auth.SendOtpAsync(request.EmailAddress, ClientIp(), ct);
        return r.Outcome == AuthOutcome.Ok ? Ok(r.Response) : Throttled(r.RetryAfter);
    }

    /// <summary>Request a fresh code for the same login attempt (60 s cooldown).</summary>
    [HttpPost("resend-otp")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.OtpIssue)]
    public async Task<IActionResult> ResendOtp([FromBody] ResendOtpRequest request, CancellationToken ct)
    {
        var r = await auth.ResendOtpAsync(request.OtpRequestId, ClientIp(), ct);
        return r.Outcome == AuthOutcome.Ok ? Ok(r.Response) : Throttled(r.RetryAfter);
    }

    /// <summary>Step 2: verify the 6-digit code.</summary>
    [HttpPost("verify-otp")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.OtpVerify)]
    public async Task<IActionResult> VerifyOtp([FromBody] VerifyOtpRequest request, CancellationToken ct)
    {
        var r = await auth.VerifyOtpAsync(request.OtpRequestId, request.Otp, ct);
        return r.Outcome switch
        {
            AuthOutcome.Ok => await LoginOk(r, ct),
            AuthOutcome.ExpiredCode => Fail("OTP_EXPIRED", "This code has expired. Request a new code."),
            AuthOutcome.TooManyAttempts => Fail("OTP_LOCKED", "Too many incorrect attempts. Request a new code."),
            _ => Fail("OTP_INVALID", "The code is incorrect. Check your email and try again."),
        };
    }

    /// <summary>Step 3 (only when several accounts share the email): choose one.</summary>
    [HttpPost("select-account")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.OtpVerify)]
    public async Task<IActionResult> SelectAccount([FromBody] SelectAccountRequest request, CancellationToken ct)
    {
        var r = await auth.SelectAccountAsync(request.SelectionToken, request.ClientId, ct);
        return r.Outcome == AuthOutcome.Ok
            ? await LoginOk(r, ct)
            : Fail("SELECTION_INVALID", "Your account selection has expired. Please sign in again.");
    }

    /// <summary>
    /// Completes login: creates the server-side session, sets the HttpOnly session cookie and a fresh
    /// XSRF token bound to the new identity. The token itself is never put in the response body.
    /// </summary>
    private async Task<IActionResult> LoginOk(VerifyResult r, CancellationToken ct)
    {
        if (r.LoggedInClient is null) return Ok(r.Response); // account picker step: no session yet

        var (_, token, principal) = await sessions.CreateAsync(
            r.LoggedInClient, ClientIp(), Request.Headers.UserAgent.ToString(), ct);
        AuthCookies.SetSession(Response, jwt, token);
        AuthCookies.IssueXsrf(HttpContext, antiforgery, jwt, principal);
        return Ok(r.Response! with { ExpiresAt = token.ExpiresAt });
    }

    private string? ClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString();

    private ObjectResult Fail(string code, string message)
    {
        var problem = new ProblemDetails { Status = 400, Title = message };
        problem.Extensions["code"] = code;
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
        return new ObjectResult(problem) { StatusCode = 400, ContentTypes = { "application/problem+json" } };
    }

    private ObjectResult Throttled(TimeSpan retryAfter)
    {
        var seconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
        Response.Headers.RetryAfter = seconds.ToString();
        var problem = new ProblemDetails
        {
            Status = 429,
            Title = seconds <= 60
                ? $"Please wait {seconds} seconds before requesting another code."
                : "Too many codes requested. Please try again later.",
        };
        problem.Extensions["code"] = "OTP_THROTTLED";
        problem.Extensions["retryAfterSeconds"] = seconds;
        return new ObjectResult(problem) { StatusCode = 429, ContentTypes = { "application/problem+json" } };
    }
}
