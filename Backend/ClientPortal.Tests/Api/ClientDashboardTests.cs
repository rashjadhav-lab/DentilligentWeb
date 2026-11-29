using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using ClientPortal.Tests.Infrastructure;

namespace ClientPortal.Tests.Api;

[Collection(ApiCollection.Name)]
public partial class ClientDashboardTests : IDisposable
{
    private readonly ApiFactory _app = new();
    public void Dispose() => _app.Dispose();

    private async Task<PortalClient> LoggedIn(string email)
    {
        var c = new PortalClient(_app);
        await c.InitAsync();
        var before = _app.Outbox.Sent.Count(m => m.To == email);
        var send = JsonDocument.Parse(await (await c.PostAsync("/api/auth/send-otp", new { emailAddress = email })).Content.ReadAsStringAsync()).RootElement;
        string? code = null;
        for (var i = 0; i < 100 && code is null; i++)
        {
            var mails = _app.Outbox.Sent.Where(m => m.To == email).ToList();
            if (mails.Count > before) code = CodeRegex().Match(mails[^1].TextBody).Value; else await Task.Delay(50);
        }
        var res = await c.PostAsync("/api/auth/verify-otp", new { otpRequestId = send.GetProperty("otpRequestId").GetString(), otp = code });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return c;
    }

    private static async Task<JsonElement> Json(HttpResponseMessage r) =>
        JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.Clone();

    [GeneratedRegex(@"\b\d{6}\b")]
    private static partial Regex CodeRegex();

    [Fact]
    public async Task Dashboard_returns_own_details_and_session_times()
    {
        var c = await LoggedIn("active@test.local");
        var d = await Json(await c.GetAsync("/api/client/dashboard"));

        var p = d.GetProperty("profile");
        Assert.Equal(1001, p.GetProperty("clientID").GetInt32());
        Assert.Equal("Active Client", p.GetProperty("name").GetString());
        Assert.Equal(9800000001L, p.GetProperty("phone").GetInt64());
        Assert.Equal("1 Test Road", p.GetProperty("address").GetString());
        Assert.Equal("Pune", p.GetProperty("city").GetString());
        Assert.Equal(11, p.GetProperty("scannerID").GetInt32());
        Assert.True(p.GetProperty("isActive").GetBoolean());
        Assert.DoesNotContain("password", d.GetRawText(), StringComparison.OrdinalIgnoreCase);

        // UTC timestamps are serialised with a Z so browsers convert to local time correctly.
        Assert.EndsWith("Z", d.GetProperty("currentSessionStartedAt").GetString());
        Assert.EndsWith("Z", d.GetProperty("currentSessionEndsAt").GetString());
    }

    [Fact]
    public async Task Last_sign_in_shows_the_previous_session()
    {
        var first = await LoggedIn("admin@test.local");
        var firstStart = (await Json(await first.GetAsync("/api/client/dashboard"))).GetProperty("currentSessionStartedAt").GetString();

        _app.Clock.Advance(TimeSpan.FromMinutes(2));
        var second = await LoggedIn("admin@test.local");
        var d = await Json(await second.GetAsync("/api/client/dashboard"));

        Assert.Equal(firstStart, d.GetProperty("lastSignInAt").GetString());
    }

    [Fact]
    public async Task Inactive_client_sees_inactive_status()
    {
        var c = await LoggedIn("inactive@test.local");
        var p = (await Json(await c.GetAsync("/api/client/dashboard"))).GetProperty("profile");
        Assert.False(p.GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task Dashboard_requires_login()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await new PortalClient(_app).GetAsync("/api/client/dashboard")).StatusCode);
    }

    [Fact]
    public async Task Dashboard_ignores_any_client_id_in_the_request()
    {
        var c = await LoggedIn("active@test.local");
        var d = await Json(await c.GetAsync("/api/client/dashboard?clientId=1003"));
        Assert.Equal(1001, d.GetProperty("profile").GetProperty("clientID").GetInt32());
    }
}
