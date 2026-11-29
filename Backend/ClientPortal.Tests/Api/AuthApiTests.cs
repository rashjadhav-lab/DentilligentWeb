using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using ClientPortal.Tests.Infrastructure;

namespace ClientPortal.Tests.Api;

/// <summary>End-to-end tests of the login API against the real app and the local replica database.</summary>
[Collection(ApiCollection.Name)]
public partial class AuthApiTests : IDisposable
{
    private readonly ApiFactory _app = new();
    private readonly PortalClient _http;

    public AuthApiTests()
    {
        _http = new PortalClient(_app);
        _http.InitAsync().GetAwaiter().GetResult();
    }

    public void Dispose() => _app.Dispose();

    // ---------- helpers ----------

    private async Task<(HttpStatusCode Status, JsonElement Body)> Post(string path, object body)
    {
        var res = await _http.PostAsync(path, body);
        var text = await res.Content.ReadAsStringAsync();
        return (res.StatusCode, text.Length > 0 ? JsonDocument.Parse(text).RootElement.Clone() : default);
    }

    private Task<(HttpStatusCode, JsonElement)> SendOtp(string email) =>
        Post("/api/auth/send-otp", new { emailAddress = email });

    private Task<(HttpStatusCode, JsonElement)> Verify(string requestId, string otp) =>
        Post("/api/auth/verify-otp", new { otpRequestId = requestId, otp });

    private async Task<string> WaitForCode(string to, int expectedCount = 1)
    {
        for (var i = 0; i < 100; i++)
        {
            var mails = _app.Outbox.Sent.Where(m => m.To == to).ToList();
            if (mails.Count >= expectedCount) return CodeRegex().Match(mails[expectedCount - 1].TextBody).Value;
            await Task.Delay(50);
        }
        throw new TimeoutException($"No OTP email #{expectedCount} to {to}");
    }

    private async Task<(string RequestId, string Code)> StartLogin(string email, string storedAddress)
    {
        var (status, body) = await SendOtp(email);
        Assert.Equal(HttpStatusCode.OK, status);
        return (body.GetProperty("otpRequestId").GetString()!, await WaitForCode(storedAddress));
    }

    private static string Wrong(string code) => code == "000000" ? "111111" : "000000";

    private static string Code(JsonElement problem) => problem.GetProperty("code").GetString()!;

    [GeneratedRegex(@"\b\d{6}\b")]
    private static partial Regex CodeRegex();

    // ---------- send-otp ----------

    [Fact]
    public async Task Valid_registered_email_gets_code_by_email()
    {
        var (status, body) = await SendOtp("active@test.local");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.True(body.GetProperty("success").GetBoolean());
        Assert.Matches("^[0-9a-f]{32}$", body.GetProperty("otpRequestId").GetString()!);
        Assert.Equal(60, body.GetProperty("resendAfterSeconds").GetInt32());
        Assert.Equal(300, body.GetProperty("expiresInSeconds").GetInt32());
        Assert.Matches(@"^\d{6}$", await WaitForCode("active@test.local"));
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("")]
    [InlineData("a@b")]
    public async Task Invalid_email_format_is_rejected(string email)
    {
        var (status, _) = await SendOtp(email);
        Assert.Equal(HttpStatusCode.BadRequest, status);
    }

    [Fact]
    public async Task Unknown_email_gets_identical_response_and_no_email()
    {
        var (s1, known) = await SendOtp("active@test.local");
        var (s2, unknown) = await SendOtp("nobody-here@test.local");

        Assert.Equal(s1, s2);
        Assert.Equal(known.GetProperty("message").GetString(), unknown.GetProperty("message").GetString());
        Assert.Equal(known.GetProperty("resendAfterSeconds").GetInt32(), unknown.GetProperty("resendAfterSeconds").GetInt32());
        Assert.Matches("^[0-9a-f]{32}$", unknown.GetProperty("otpRequestId").GetString()!);
        Assert.Equal(
            known.EnumerateObject().Select(p => p.Name).Order(),
            unknown.EnumerateObject().Select(p => p.Name).Order());

        await WaitForCode("active@test.local");
        await Task.Delay(200);
        Assert.DoesNotContain(_app.Outbox.Sent, m => m.To.Contains("nobody-here"));
    }

    [Fact]
    public async Task Inactive_client_can_log_in_no_IsActive_check()
    {
        var (id, code) = await StartLogin("inactive@test.local", "inactive@test.local");
        var (status, body) = await Verify(id, code);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(1002, body.GetProperty("client").GetProperty("clientID").GetInt32());
    }

    [Fact]
    public async Task Email_match_ignores_case_and_spaces()
    {
        var (status, _) = await SendOtp("  ACTIVE@Test.Local ");
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Matches(@"^\d{6}$", await WaitForCode("active@test.local"));
    }

    // ---------- verify-otp ----------

    [Fact]
    public async Task Correct_code_logs_in_with_minimum_client_info()
    {
        var (id, code) = await StartLogin("active@test.local", "active@test.local");
        var (status, body) = await Verify(id, code);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.True(body.GetProperty("success").GetBoolean());
        Assert.Equal("Login successful", body.GetProperty("message").GetString());
        var client = body.GetProperty("client");
        Assert.Equal(1001, client.GetProperty("clientID").GetInt32());
        Assert.Equal("Active Client", client.GetProperty("name").GetString());
        Assert.Equal("active@test.local", client.GetProperty("emailAddress").GetString());
        Assert.False(client.GetProperty("isAdmin").GetBoolean());
        Assert.Equal(["clientID", "emailAddress", "isAdmin", "name"], client.EnumerateObject().Select(p => p.Name).Order());
        Assert.DoesNotContain("password", body.GetRawText(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Admin_login_reports_admin_flag()
    {
        var (id, code) = await StartLogin("admin@test.local", "admin@test.local");
        var (_, body) = await Verify(id, code);
        Assert.True(body.GetProperty("client").GetProperty("isAdmin").GetBoolean());
    }

    [Fact]
    public async Task Incorrect_code_is_rejected()
    {
        var (id, code) = await StartLogin("active@test.local", "active@test.local");
        var (status, body) = await Verify(id, Wrong(code));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("OTP_INVALID", Code(body));
    }

    [Fact]
    public async Task Expired_code_is_rejected()
    {
        var (id, code) = await StartLogin("active@test.local", "active@test.local");
        _app.Clock.Advance(TimeSpan.FromMinutes(5));
        var (status, body) = await Verify(id, code);

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("OTP_EXPIRED", Code(body));
    }

    [Fact]
    public async Task Reused_code_is_rejected()
    {
        var (id, code) = await StartLogin("active@test.local", "active@test.local");
        Assert.Equal(HttpStatusCode.OK, (await Verify(id, code)).Item1);
        var (status, body) = await Verify(id, code);

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("OTP_INVALID", Code(body));
    }

    [Fact]
    public async Task Five_wrong_attempts_lock_the_code()
    {
        var (id, code) = await StartLogin("active@test.local", "active@test.local");
        JsonElement last = default;
        for (var i = 0; i < 5; i++) last = (await Verify(id, Wrong(code))).Item2;

        Assert.Equal("OTP_LOCKED", Code(last));
        Assert.Equal("OTP_LOCKED", Code((await Verify(id, code)).Item2));
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("abcdef")]
    [InlineData("")]
    public async Task Malformed_code_is_rejected_by_validation(string otp)
    {
        var (status, _) = await Verify(new string('a', 32), otp);
        Assert.Equal(HttpStatusCode.BadRequest, status);
    }

    // ---------- resend-otp ----------

    [Fact]
    public async Task Resend_within_60_seconds_is_refused()
    {
        var (id, _) = await StartLogin("active@test.local", "active@test.local");
        _app.Clock.Advance(TimeSpan.FromSeconds(30));
        var res = await _http.PostAsync("/api/auth/resend-otp", new { otpRequestId = id });
        var body = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;

        Assert.Equal(HttpStatusCode.TooManyRequests, res.StatusCode);
        Assert.Equal("OTP_THROTTLED", Code(body));
        Assert.Equal(30, body.GetProperty("retryAfterSeconds").GetInt32());
        Assert.Equal("30", res.Headers.GetValues("Retry-After").Single());
    }

    [Fact]
    public async Task Resend_after_60_seconds_sends_new_code_and_invalidates_old()
    {
        var (oldId, oldCode) = await StartLogin("active@test.local", "active@test.local");
        _app.Clock.Advance(TimeSpan.FromSeconds(61));

        var (status, body) = await Post("/api/auth/resend-otp", new { otpRequestId = oldId });
        Assert.Equal(HttpStatusCode.OK, status);
        var newId = body.GetProperty("otpRequestId").GetString()!;
        var newCode = await WaitForCode("active@test.local", expectedCount: 2);

        Assert.NotEqual(oldId, newId);
        Assert.Equal("OTP_INVALID", Code((await Verify(oldId, oldCode)).Item2));
        Assert.Equal(HttpStatusCode.OK, (await Verify(newId, newCode)).Item1);
    }

    [Fact]
    public async Task Sixth_code_within_15_minutes_is_refused()
    {
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await SendOtp("admin@test.local")).Item1);
            _app.Clock.Advance(TimeSpan.FromSeconds(61));
        }
        var (status, body) = await SendOtp("admin@test.local");

        Assert.Equal(HttpStatusCode.TooManyRequests, status);
        Assert.Equal("OTP_THROTTLED", Code(body));
    }

    // ---------- account discovery protection ----------

    [Fact]
    public async Task Unknown_email_behaves_like_real_on_verify_resend_expiry_and_lockout()
    {
        var (_, unknown) = await SendOtp("ghost@test.local");
        var fakeId = unknown.GetProperty("otpRequestId").GetString()!;

        Assert.Equal("OTP_INVALID", Code((await Verify(fakeId, "123456")).Item2));

        var resend = await _http.PostAsync("/api/auth/resend-otp", new { otpRequestId = fakeId });
        Assert.Equal(HttpStatusCode.TooManyRequests, resend.StatusCode);

        JsonElement last = default;
        for (var i = 0; i < 4; i++) last = (await Verify(fakeId, "123456")).Item2;
        Assert.Equal("OTP_LOCKED", Code(last));

        var (_, unknown2) = await SendOtp("ghost2@test.local");
        _app.Clock.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal("OTP_EXPIRED", Code((await Verify(unknown2.GetProperty("otpRequestId").GetString()!, "123456")).Item2));
    }

    [Fact]
    public async Task Unknown_email_is_throttled_exactly_like_registered()
    {
        await SendOtp("ghost3@test.local");
        _app.Clock.Advance(TimeSpan.FromSeconds(10));
        var (status, body) = await SendOtp("ghost3@test.local");

        Assert.Equal(HttpStatusCode.TooManyRequests, status);
        Assert.Equal(50, body.GetProperty("retryAfterSeconds").GetInt32());
    }

    // ---------- duplicate emails: account picker ----------

    [Fact]
    public async Task Shared_email_requires_account_selection_then_logs_in_chosen_account()
    {
        var (id, code) = await StartLogin("dup@test.local", "dup@test.local");
        var (status, body) = await Verify(id, code);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.True(body.GetProperty("requiresAccountSelection").GetBoolean());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("client").ValueKind);
        Assert.Equal([1004, 1005],
            body.GetProperty("accounts").EnumerateArray().Select(a => a.GetProperty("clientID").GetInt32()));
        var token = body.GetProperty("selectionToken").GetString()!;

        var (s2, chosen) = await Post("/api/auth/select-account", new { selectionToken = token, clientId = 1005 });
        Assert.Equal(HttpStatusCode.OK, s2);
        Assert.Equal(1005, chosen.GetProperty("client").GetProperty("clientID").GetInt32());
    }

    [Fact]
    public async Task Account_outside_selection_token_is_refused()
    {
        var (id, code) = await StartLogin("dup@test.local", "dup@test.local");
        var token = (await Verify(id, code)).Item2.GetProperty("selectionToken").GetString()!;

        var (status, body) = await Post("/api/auth/select-account", new { selectionToken = token, clientId = 1001 });
        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("SELECTION_INVALID", Code(body));
    }

    [Fact]
    public async Task Tampered_or_expired_selection_token_is_refused()
    {
        var (id, code) = await StartLogin("dup@test.local", "dup@test.local");
        var token = (await Verify(id, code)).Item2.GetProperty("selectionToken").GetString()!;

        var tampered = token[..^4] + (token[^4..] == "AAAA" ? "BBBB" : "AAAA");
        Assert.Equal(HttpStatusCode.BadRequest,
            (await Post("/api/auth/select-account", new { selectionToken = tampered, clientId = 1004 })).Item1);

        _app.Clock.Advance(TimeSpan.FromMinutes(6));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await Post("/api/auth/select-account", new { selectionToken = token, clientId = 1004 })).Item1);
    }

    [Fact]
    public async Task Shared_email_picker_includes_inactive_accounts()
    {
        var (id, code) = await StartLogin("mixed@test.local", "mixed@test.local");
        var body = (await Verify(id, code)).Item2;
        Assert.Equal([1006, 1007],
            body.GetProperty("accounts").EnumerateArray().Select(a => a.GetProperty("clientID").GetInt32()));
    }
}

[Collection(ApiCollection.Name)]
public class AuthRateLimitTests
{
    [Fact]
    public async Task Per_IP_limit_on_code_requests_returns_429()
    {
        using var app = new ApiFactory(new() { ["RATE_LIMIT_OTP_ISSUE_PER_HOUR"] = "3" });
        var http = new PortalClient(app);
        await http.InitAsync();
        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.OK,
                (await http.PostAsync("/api/auth/send-otp", new { emailAddress = $"ip{i}@test.local" })).StatusCode);

        var res = await http.PostAsync("/api/auth/send-otp", new { emailAddress = "ip9@test.local" });
        var body = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(HttpStatusCode.TooManyRequests, res.StatusCode);
        Assert.Equal("RATE_LIMITED", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Per_IP_limit_on_verification_returns_429()
    {
        using var app = new ApiFactory(new() { ["RATE_LIMIT_OTP_VERIFY_PER_15MIN"] = "2" });
        var http = new PortalClient(app);
        await http.InitAsync();
        var body = new { otpRequestId = new string('b', 32), otp = "123456" };
        await http.PostAsync("/api/auth/verify-otp", body);
        await http.PostAsync("/api/auth/verify-otp", body);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await http.PostAsync("/api/auth/verify-otp", body)).StatusCode);
    }
}
