using System.Text;
using ClientPortal.Api.Configuration;
using ClientPortal.Api.Services;
using ClientPortal.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace ClientPortal.Tests.Services;

public class OtpServiceTests : IAsyncLifetime
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 29, 10, 0, 0, TimeSpan.Zero));
    private static readonly OtpOptions Options = new() { Pepper = new string('p', 40) };

    // Unique mailbox per test so tests never interfere.
    private readonly string _email = $"{Guid.NewGuid():N}@test.local";

    public Task InitializeAsync() => MigratedDatabase.EnsureAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private OtpService Svc() => new(DbContextFactory.Create(), Options, _clock);

    private static string WrongCode(string code) => code == "000000" ? "111111" : "000000";

    [Fact]
    public async Task Issue_returns_six_digit_code_and_opaque_request_id()
    {
        var r = await Svc().IssueAsync(_email, 1001, "127.0.0.1");

        Assert.Equal(OtpIssueStatus.Issued, r.Status);
        Assert.Matches("^[0-9]{6}$", r.Code!);
        Assert.Matches("^[0-9a-f]{32}$", r.RequestId!);
    }

    [Fact]
    public async Task Code_is_stored_only_as_hash()
    {
        var r = await Svc().IssueAsync(_email, 1001, null);
        await using var db = DbContextFactory.Create();
        var row = await db.ClientOtps.SingleAsync(o => o.RequestId == r.RequestId);

        Assert.Equal(32, row.OTPHash.Length);
        Assert.DoesNotContain(r.Code!, Convert.ToHexString(row.OTPHash));
        Assert.NotEqual(Encoding.UTF8.GetBytes(r.Code!), row.OTPHash);
        Assert.Equal(_clock.GetUtcNow().UtcDateTime.AddMinutes(5), row.ExpiresAt);
    }

    [Fact]
    public async Task Correct_code_succeeds_and_returns_client()
    {
        var r = await Svc().IssueAsync(_email, 1001, null);
        var v = await Svc().VerifyAsync(r.RequestId!, r.Code!);

        Assert.Equal(OtpVerifyStatus.Success, v.Status);
        Assert.Equal(1001, v.ClientId);
        Assert.Equal(OtpService.HashEmail(_email), v.EmailHash);
    }

    [Fact]
    public async Task Incorrect_code_fails_and_counts_attempt()
    {
        var r = await Svc().IssueAsync(_email, 1001, null);
        var v = await Svc().VerifyAsync(r.RequestId!, WrongCode(r.Code!));

        Assert.Equal(OtpVerifyStatus.Invalid, v.Status);
        await using var db = DbContextFactory.Create();
        Assert.Equal(1, (await db.ClientOtps.SingleAsync(o => o.RequestId == r.RequestId)).AttemptCount);
    }

    [Fact]
    public async Task Five_wrong_attempts_lock_the_code_even_for_the_right_code()
    {
        var r = await Svc().IssueAsync(_email, 1001, null);
        var statuses = new List<OtpVerifyStatus>();
        for (var i = 0; i < 5; i++)
            statuses.Add((await Svc().VerifyAsync(r.RequestId!, WrongCode(r.Code!))).Status);

        Assert.Equal(OtpVerifyStatus.TooManyAttempts, statuses[^1]);
        Assert.Equal(OtpVerifyStatus.TooManyAttempts, (await Svc().VerifyAsync(r.RequestId!, r.Code!)).Status);
    }

    [Fact]
    public async Task Expired_code_is_rejected()
    {
        var r = await Svc().IssueAsync(_email, 1001, null);
        _clock.Advance(TimeSpan.FromMinutes(5));

        Assert.Equal(OtpVerifyStatus.Expired, (await Svc().VerifyAsync(r.RequestId!, r.Code!)).Status);
    }

    [Fact]
    public async Task Code_just_before_expiry_still_works()
    {
        var r = await Svc().IssueAsync(_email, 1001, null);
        _clock.Advance(TimeSpan.FromMinutes(5) - TimeSpan.FromSeconds(1));

        Assert.Equal(OtpVerifyStatus.Success, (await Svc().VerifyAsync(r.RequestId!, r.Code!)).Status);
    }

    [Fact]
    public async Task Code_cannot_be_reused()
    {
        var r = await Svc().IssueAsync(_email, 1001, null);
        Assert.Equal(OtpVerifyStatus.Success, (await Svc().VerifyAsync(r.RequestId!, r.Code!)).Status);
        Assert.Equal(OtpVerifyStatus.Invalid, (await Svc().VerifyAsync(r.RequestId!, r.Code!)).Status);
    }

    [Fact]
    public async Task New_code_invalidates_previous_code()
    {
        var first = await Svc().IssueAsync(_email, 1001, null);
        _clock.Advance(TimeSpan.FromSeconds(61));
        var second = await Svc().IssueAsync(_email, 1001, null);

        Assert.Equal(OtpVerifyStatus.Invalid, (await Svc().VerifyAsync(first.RequestId!, first.Code!)).Status);
        Assert.Equal(OtpVerifyStatus.Success, (await Svc().VerifyAsync(second.RequestId!, second.Code!)).Status);
    }

    [Fact]
    public async Task Resend_within_60_seconds_is_refused_with_retry_time()
    {
        await Svc().IssueAsync(_email, 1001, null);
        _clock.Advance(TimeSpan.FromSeconds(20));
        var r = await Svc().IssueAsync(_email, 1001, null);

        Assert.Equal(OtpIssueStatus.CooldownActive, r.Status);
        Assert.Null(r.Code);
        Assert.Equal(TimeSpan.FromSeconds(40), r.RetryAfter);
    }

    [Fact]
    public async Task More_than_five_codes_in_15_minutes_is_rate_limited()
    {
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(OtpIssueStatus.Issued, (await Svc().IssueAsync(_email, 1001, null)).Status);
            _clock.Advance(TimeSpan.FromSeconds(61));
        }
        var r = await Svc().IssueAsync(_email, 1001, null);

        Assert.Equal(OtpIssueStatus.RateLimited, r.Status);
        Assert.True(r.RetryAfter > TimeSpan.Zero);

        _clock.Advance(TimeSpan.FromMinutes(15));
        Assert.Equal(OtpIssueStatus.Issued, (await Svc().IssueAsync(_email, 1001, null)).Status);
    }

    [Fact]
    public async Task Future_dated_codes_do_not_lock_the_mailbox()
    {
        var future = new FakeTimeProvider(_clock.GetUtcNow().AddYears(1));
        for (var i = 0; i < 5; i++)
        {
            await new OtpService(DbContextFactory.Create(), Options, future).IssueAsync(_email, 1001, null);
            future.Advance(TimeSpan.FromSeconds(61));
        }
        Assert.Equal(OtpIssueStatus.Issued, (await Svc().IssueAsync(_email, 1001, null)).Status);
    }

    [Fact]
    public async Task Limits_are_per_mailbox()
    {
        await Svc().IssueAsync(_email, 1001, null);
        var other = await Svc().IssueAsync($"{Guid.NewGuid():N}@test.local", 1003, null);
        Assert.Equal(OtpIssueStatus.Issued, other.Status);
    }

    [Theory]
    [InlineData("not-a-request-id", "123456")]
    [InlineData("0123456789abcdef0123456789abcdef", "12345")]
    [InlineData("0123456789abcdef0123456789abcdef", "abcdef")]
    [InlineData("0123456789abcdef0123456789abcdef", "123456")]
    [InlineData("", "")]
    public async Task Malformed_or_unknown_input_is_invalid(string requestId, string code)
    {
        Assert.Equal(OtpVerifyStatus.Invalid, (await Svc().VerifyAsync(requestId, code)).Status);
    }

    [Fact]
    public async Task Parallel_verification_of_correct_code_succeeds_only_once()
    {
        var r = await Svc().IssueAsync(_email, 1001, null);
        var results = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(_ => Svc().VerifyAsync(r.RequestId!, r.Code!)));

        Assert.Equal(1, results.Count(x => x.Status == OtpVerifyStatus.Success));
    }

    [Fact]
    public async Task Purge_removes_codes_expired_over_a_day_ago()
    {
        var r = await Svc().IssueAsync(_email, 1001, null);
        _clock.Advance(TimeSpan.FromDays(2));
        await Svc().PurgeExpiredAsync();

        await using var db = DbContextFactory.Create();
        Assert.False(await db.ClientOtps.AnyAsync(o => o.RequestId == r.RequestId));
    }

    [Fact]
    public void Short_pepper_is_rejected_at_startup()
    {
        var cfg = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["OTP_PEPPER"] = "short" }).Build();
        Assert.Throws<InvalidOperationException>(() => OtpOptions.FromConfiguration(cfg));
    }
}
