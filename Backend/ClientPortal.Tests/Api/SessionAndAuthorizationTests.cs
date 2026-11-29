using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ClientPortal.Tests.Infrastructure;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ClientPortal.Tests.Api;

/// <summary>M5: session cookie, logout, /me, JWT validation, client vs admin authorization, CSRF.</summary>
[Collection(ApiCollection.Name)]
public partial class SessionAndAuthorizationTests : IDisposable
{
    private readonly ApiFactory _app = new();
    public void Dispose() => _app.Dispose();

    private const string SessionCookie = "cp_session"; // non-HTTPS name used in Testing

    // ---------- helpers ----------

    private async Task<PortalClient> LoggedIn(string email)
    {
        var c = new PortalClient(_app);
        await c.InitAsync();
        var send = await Json(await c.PostAsync("/api/auth/send-otp", new { emailAddress = email }));
        var id = send.GetProperty("otpRequestId").GetString()!;
        var code = await WaitForCode(email);
        var res = await c.PostAsync("/api/auth/verify-otp", new { otpRequestId = id, otp = code });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return c;
    }

    private async Task<string> WaitForCode(string to)
    {
        for (var i = 0; i < 100; i++)
        {
            var m = _app.Outbox.Sent.LastOrDefault(x => x.To == to);
            if (m is not null) return CodeRegex().Match(m.TextBody).Value;
            await Task.Delay(50);
        }
        throw new TimeoutException();
    }

    private static async Task<JsonElement> Json(HttpResponseMessage r) =>
        JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.Clone();

    private string Token(DateTimeOffset expires, string sub = "1001", string jti = "00000000-0000-0000-0000-000000000000",
        string role = "Client", string secret = ApiFactory.TestJwtSecret, string issuer = "ClientPortal") =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = "ClientPortalUsers",
            IssuedAt = expires.UtcDateTime.AddMinutes(-30),
            NotBefore = expires.UtcDateTime.AddMinutes(-30),
            Expires = expires.UtcDateTime,
            Subject = new ClaimsIdentity([new Claim("sub", sub), new Claim("jti", jti), new Claim("role", role)]),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)), SecurityAlgorithms.HmacSha256),
        });

    private async Task<HttpStatusCode> MeWithRawToken(string token)
    {
        var c = new PortalClient(_app);
        c.Cookies[SessionCookie] = token;
        return (await c.GetAsync("/api/auth/me")).StatusCode;
    }

    [GeneratedRegex(@"\b\d{6}\b")]
    private static partial Regex CodeRegex();

    // ---------- session cookie ----------

    [Fact]
    public async Task Login_sets_httponly_strict_cookie_and_never_returns_token_in_body()
    {
        var c = new PortalClient(_app);
        await c.InitAsync();
        var send = await Json(await c.PostAsync("/api/auth/send-otp", new { emailAddress = "active@test.local" }));
        var res = await c.PostAsync("/api/auth/verify-otp", new
        {
            otpRequestId = send.GetProperty("otpRequestId").GetString(),
            otp = await WaitForCode("active@test.local"),
        });

        var cookie = c.SetCookieFor(SessionCookie)!;
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", cookie, StringComparison.OrdinalIgnoreCase);

        var body = await res.Content.ReadAsStringAsync();
        Assert.DoesNotContain("accessToken", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(c.Cookies[SessionCookie], body);
        Assert.True((await Json(res)).TryGetProperty("expiresAt", out _));
    }

    [Fact]
    public async Task Token_carries_ClientID_and_role_claims()
    {
        var c = await LoggedIn("admin@test.local");
        var jwt = new JsonWebToken(c.Cookies[SessionCookie]);
        Assert.Equal("1003", jwt.GetClaim("sub").Value);
        Assert.Equal("Admin", jwt.GetClaim("role").Value);
        Assert.True(Guid.TryParse(jwt.GetClaim("jti").Value, out _));
    }

    [Fact]
    public async Task Me_requires_login_and_returns_current_client()
    {
        var anon = new PortalClient(_app);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/auth/me")).StatusCode);

        var c = await LoggedIn("active@test.local");
        var me = await Json(await c.GetAsync("/api/auth/me"));
        Assert.Equal(1001, me.GetProperty("clientID").GetInt32());
        Assert.False(me.GetProperty("isAdmin").GetBoolean());
    }

    [Fact]
    public async Task Logout_revokes_session_server_side_even_if_old_cookie_is_replayed()
    {
        var c = await LoggedIn("active@test.local");
        var stolen = c.Cookies[SessionCookie];

        Assert.Equal(HttpStatusCode.NoContent, (await c.PostAsync("/api/auth/logout")).StatusCode);
        Assert.False(c.Cookies.ContainsKey(SessionCookie));
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await MeWithRawToken(stolen));
    }

    // ---------- JWT validation ----------

    [Fact]
    public async Task Expired_session_token_is_rejected()
    {
        var c = await LoggedIn("active@test.local");
        _app.Clock.Advance(TimeSpan.FromMinutes(31));
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Expired_jwt_with_valid_signature_is_rejected()
    {
        var expired = Token(_app.Clock.GetUtcNow().AddMinutes(-5));
        Assert.Equal(HttpStatusCode.Unauthorized, await MeWithRawToken(expired));
    }

    [Fact]
    public async Task Jwt_signed_with_wrong_key_is_rejected()
    {
        var forged = Token(_app.Clock.GetUtcNow().AddMinutes(20), role: "Admin",
            secret: "attacker-secret-attacker-secret-attacker-secret!!");
        Assert.Equal(HttpStatusCode.Unauthorized, await MeWithRawToken(forged));
    }

    [Theory]
    [InlineData("not-a-jwt")]
    [InlineData("eyJhbGciOiJub25lIiwidHlwIjoiSldUIn0.eyJzdWIiOiIxMDAzIiwicm9sZSI6IkFkbWluIn0.")]
    public async Task Malformed_or_unsigned_jwt_is_rejected(string token)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, await MeWithRawToken(token));
    }

    [Fact]
    public async Task Validly_signed_token_without_a_session_row_is_rejected()
    {
        var orphan = Token(_app.Clock.GetUtcNow().AddMinutes(20), jti: Guid.NewGuid().ToString());
        Assert.Equal(HttpStatusCode.Unauthorized, await MeWithRawToken(orphan));
    }

    [Fact]
    public async Task Token_from_another_issuer_is_rejected()
    {
        var other = Token(_app.Clock.GetUtcNow().AddMinutes(20), issuer: "SomeoneElse");
        Assert.Equal(HttpStatusCode.Unauthorized, await MeWithRawToken(other));
    }

    [Fact]
    public async Task Bearer_header_is_ignored_only_the_cookie_counts()
    {
        var c = await LoggedIn("active@test.local");
        var token = c.Cookies[SessionCookie];
        var anon = new PortalClient(_app);
        var req = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        req.Headers.Authorization = new("Bearer", token);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.SendAsync(req)).StatusCode);
    }

    [Fact]
    public async Task Active_user_gets_sliding_renewal_until_absolute_limit()
    {
        var c = await LoggedIn("active@test.local");
        var first = c.Cookies[SessionCookie];

        _app.Clock.Advance(TimeSpan.FromMinutes(20));
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/auth/me")).StatusCode);
        Assert.NotEqual(first, c.Cookies[SessionCookie]); // renewed

        _app.Clock.Advance(TimeSpan.FromMinutes(20)); // 40 min after login, beyond original 30
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/auth/me")).StatusCode);

        // Keep active every 20 minutes until the 8-hour hard limit.
        for (var elapsed = 40; elapsed < 8 * 60; elapsed += 20)
        {
            _app.Clock.Advance(TimeSpan.FromMinutes(20));
            await c.GetAsync("/api/auth/me");
        }
        _app.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/auth/me")).StatusCode);
    }

    // ---------- authorization ----------

    [Fact]
    public async Task Client_can_read_own_profile()
    {
        var c = await LoggedIn("active@test.local");
        var p = await Json(await c.GetAsync("/api/client/profile"));

        Assert.Equal(1001, p.GetProperty("clientID").GetInt32());
        Assert.Equal("Pune", p.GetProperty("city").GetString());
        Assert.Equal(11, p.GetProperty("scannerID").GetInt32());
        Assert.DoesNotContain("password", p.GetRawText(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Client_cannot_read_another_clients_profile_by_passing_an_id()
    {
        var c = await LoggedIn("active@test.local");
        foreach (var path in new[] { "/api/client/profile?clientId=1003", "/api/client/profile?ClientID=1003" })
            Assert.Equal(1001, (await Json(await c.GetAsync(path))).GetProperty("clientID").GetInt32());
    }

    [Fact]
    public async Task Anonymous_user_cannot_read_profile()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await new PortalClient(_app).GetAsync("/api/client/profile")).StatusCode);
    }

    [Fact]
    public async Task Normal_client_cannot_use_admin_endpoints()
    {
        var c = await LoggedIn("active@test.local");
        var res = await c.GetAsync("/api/admin/clients/1003");
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        Assert.Equal("FORBIDDEN", (await Json(res)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Admin_can_use_admin_endpoints()
    {
        var c = await LoggedIn("admin@test.local");
        var res = await c.GetAsync("/api/admin/clients/1001");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("Active Client", (await Json(res)).GetProperty("name").GetString());
    }

    [Fact]
    public async Task Forged_admin_role_claim_is_not_trusted()
    {
        // A real session for a normal client, re-signed by an attacker who claims Admin: signature fails.
        var c = await LoggedIn("active@test.local");
        var jwt = new JsonWebToken(c.Cookies[SessionCookie]);
        var forged = Token(_app.Clock.GetUtcNow().AddMinutes(20), sub: "1001", jti: jwt.GetClaim("jti").Value,
            role: "Admin", secret: "attacker-secret-attacker-secret-attacker-secret!!");
        var attacker = new PortalClient(_app);
        attacker.Cookies[SessionCookie] = forged;
        Assert.Equal(HttpStatusCode.Unauthorized, (await attacker.GetAsync("/api/admin/clients/1003")).StatusCode);
    }

    [Fact]
    public async Task Account_picker_login_creates_session_for_chosen_account()
    {
        var c = new PortalClient(_app);
        await c.InitAsync();
        var send = await Json(await c.PostAsync("/api/auth/send-otp", new { emailAddress = "dup@test.local" }));
        var verify = await Json(await c.PostAsync("/api/auth/verify-otp", new
        {
            otpRequestId = send.GetProperty("otpRequestId").GetString(),
            otp = await WaitForCode("dup@test.local"),
        }));
        Assert.False(c.Cookies.ContainsKey(SessionCookie)); // no session until an account is chosen

        await c.PostAsync("/api/auth/select-account",
            new { selectionToken = verify.GetProperty("selectionToken").GetString(), clientId = 1005 });
        Assert.Equal(1005, (await Json(await c.GetAsync("/api/auth/me"))).GetProperty("clientID").GetInt32());
    }

    // ---------- CSRF ----------

    [Fact]
    public async Task State_changing_request_without_xsrf_header_is_rejected()
    {
        var c = await LoggedIn("active@test.local");
        var res = await c.PostAsync("/api/auth/logout", withXsrf: false);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("CSRF_INVALID", (await Json(res)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/auth/me")).StatusCode); // still logged in
    }

    [Fact]
    public async Task Login_requests_also_require_xsrf_token()
    {
        var c = new PortalClient(_app); // never fetched /api/auth/csrf
        var res = await c.PostAsync("/api/auth/send-otp", new { emailAddress = "active@test.local" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Xsrf_cookie_is_readable_by_angular_but_session_cookie_is_not()
    {
        var c = new PortalClient(_app);
        await c.InitAsync();
        var xsrf = c.SetCookieFor("XSRF-TOKEN")!;
        Assert.DoesNotContain("httponly", xsrf, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", xsrf, StringComparison.OrdinalIgnoreCase);
    }
}
