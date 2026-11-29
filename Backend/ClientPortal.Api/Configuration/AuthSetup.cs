using System.Security.Claims;
using ClientPortal.Api.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

namespace ClientPortal.Api.Configuration;

public static class AuthPolicies
{
    public const string Admin = "Admin";
}

/// <summary>
/// Cookie-carried JWT authentication. The browser never sees the token in JavaScript (HttpOnly cookie);
/// every request is re-checked against the ClientSession table and the current ClientDetails row.
/// </summary>
public static class AuthSetup
{
    public const string XsrfCookieName = "XSRF-TOKEN"; // readable by Angular, which echoes it in X-XSRF-TOKEN
    public const string XsrfHeaderName = "X-XSRF-TOKEN";

    public static IServiceCollection AddPortalAuth(this IServiceCollection services, JwtOptions jwt)
    {
        services.AddSingleton(jwt);
        services.AddScoped<ISessionService, SessionService>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<TimeProvider>((o, clock) =>
            {
                o.MapInboundClaims = false;
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = jwt.SigningKey,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateIssuerSigningKey = true,
                    RequireSignedTokens = true,
                    RequireExpirationTime = true,
                    ValidateLifetime = true,
                    NameClaimType = PortalClaims.Name,
                    RoleClaimType = PortalClaims.Role,
                    // Use the app clock so lifetime checks match the rest of the system (and tests).
                    LifetimeValidator = (nbf, exp, _, _) =>
                    {
                        var now = clock.GetUtcNow().UtcDateTime;
                        var skew = TimeSpan.FromSeconds(30);
                        return exp is not null && now < exp.Value + skew && (nbf is null || now >= nbf.Value - skew);
                    },
                };
                o.Events = new JwtBearerEvents
                {
                    OnMessageReceived = ctx =>
                    {
                        // Token only from our HttpOnly cookie. Without a cookie, stop here so the handler
                        // never falls back to an Authorization header.
                        var token = ctx.Request.Cookies[jwt.CookieName];
                        if (string.IsNullOrEmpty(token)) ctx.NoResult(); else ctx.Token = token;
                        return Task.CompletedTask;
                    },
                    OnTokenValidated = OnTokenValidated,
                    OnChallenge = async ctx =>
                    {
                        ctx.HandleResponse();
                        await WriteProblem(ctx.Response, 401, "UNAUTHENTICATED", "Please sign in.");
                    },
                    OnForbidden = ctx => WriteProblem(ctx.Response, 403, "FORBIDDEN", "You do not have access to this resource."),
                };
            });

        services.AddAuthorizationBuilder()
            // Secure by default: every endpoint needs a login unless marked [AllowAnonymous].
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(AuthPolicies.Admin, p => p.RequireAuthenticatedUser().RequireRole(PortalClaims.AdminRole));

        services.AddAntiforgery(o =>
        {
            o.HeaderName = XsrfHeaderName;
            o.Cookie.Name = jwt.AntiforgeryCookieName;
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.Cookie.SecurePolicy = jwt.SecureCookies ? CookieSecurePolicy.Always : CookieSecurePolicy.None;
            o.Cookie.Path = "/";
            o.SuppressXFrameOptionsHeader = true; // set by SecurityHeadersMiddleware
        });

        return services;
    }

    /// <summary>
    /// Runs after signature and lifetime checks. Rejects revoked/expired sessions, refreshes the role from
    /// the database (so admin rights removed in the legacy system apply immediately), and renews the cookie
    /// when more than half of the token lifetime has passed.
    /// </summary>
    private static async Task OnTokenValidated(TokenValidatedContext ctx)
    {
        var services = ctx.HttpContext.RequestServices;
        var sessions = services.GetRequiredService<ISessionService>();
        var clients = services.GetRequiredService<IClientService>();
        var jwt = services.GetRequiredService<JwtOptions>();
        var clock = services.GetRequiredService<TimeProvider>();
        var principal = ctx.Principal!;

        if (!int.TryParse(principal.FindFirstValue(PortalClaims.ClientId), out var clientId) ||
            principal.FindFirstValue(PortalClaims.SessionId) is not { } sessionId)
        {
            ctx.Fail("Malformed token.");
            return;
        }

        var session = await sessions.GetActiveAsync(sessionId, clientId, ctx.HttpContext.RequestAborted);
        var client = session is null ? null : await clients.GetByIdAsync(clientId, ctx.HttpContext.RequestAborted);
        if (session is null || client is null)
        {
            ctx.Fail("Session ended.");
            return;
        }

        ctx.Principal = SessionService.BuildPrincipal(session, client);

        var expClaim = principal.FindFirstValue("exp");
        if (long.TryParse(expClaim, out var exp))
        {
            var remaining = DateTimeOffset.FromUnixTimeSeconds(exp) - clock.GetUtcNow();
            if (remaining < jwt.Lifetime / 2 && session.ExpiresAt > clock.GetUtcNow().UtcDateTime)
                AuthCookies.SetSession(ctx.Response, jwt, sessions.IssueToken(session, client));
        }
    }

    public static Task WriteProblem(HttpResponse response, int status, string code, string title)
    {
        var problem = new ProblemDetails { Status = status, Title = title };
        problem.Extensions["code"] = code;
        response.StatusCode = status;
        return response.WriteAsJsonAsync(problem, (System.Text.Json.JsonSerializerOptions?)null, "application/problem+json");
    }
}

public static class AuthCookies
{
    public static void SetSession(HttpResponse response, JwtOptions jwt, IssuedToken token) =>
        response.Cookies.Append(jwt.CookieName, token.Token, new CookieOptions
        {
            HttpOnly = true,
            Secure = jwt.SecureCookies,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            Expires = token.ExpiresAt,
            IsEssential = true,
        });

    public static void ClearSession(HttpResponse response, JwtOptions jwt) =>
        response.Cookies.Delete(jwt.CookieName, new CookieOptions
        {
            HttpOnly = true, Secure = jwt.SecureCookies, SameSite = SameSiteMode.Strict, Path = "/",
        });

    /// <summary>Issues the JS-readable XSRF-TOKEN cookie for the given user (anonymous or logged in).</summary>
    public static void IssueXsrf(HttpContext ctx, IAntiforgery antiforgery, JwtOptions jwt, ClaimsPrincipal? user = null)
    {
        if (user is not null) ctx.User = user;
        var tokens = antiforgery.GetAndStoreTokens(ctx);
        ctx.Response.Cookies.Append(AuthSetup.XsrfCookieName, tokens.RequestToken!, new CookieOptions
        {
            HttpOnly = false, // Angular must read it
            Secure = jwt.SecureCookies,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            IsEssential = true,
        });
    }
}

/// <summary>
/// CSRF protection: every state-changing /api request must echo the XSRF-TOKEN cookie in the
/// X-XSRF-TOKEN header (Angular's HttpClient does this automatically).
/// </summary>
public sealed class CsrfValidationMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext ctx, IAntiforgery antiforgery)
    {
        if (ctx.Request.Path.StartsWithSegments("/api") &&
            !(HttpMethods.IsGet(ctx.Request.Method) || HttpMethods.IsHead(ctx.Request.Method) ||
              HttpMethods.IsOptions(ctx.Request.Method)))
        {
            try
            {
                await antiforgery.ValidateRequestAsync(ctx);
            }
            catch (AntiforgeryValidationException)
            {
                await AuthSetup.WriteProblem(ctx.Response, 400, "CSRF_INVALID",
                    "Your session security token is missing or out of date. Refresh the page and try again.");
                return;
            }
        }
        await next(ctx);
    }
}
