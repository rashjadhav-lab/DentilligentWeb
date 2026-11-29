using ClientPortal.Api.Services;
using ClientPortal.Tests.Infrastructure;

namespace ClientPortal.Tests.Services;

public class ClientServiceTests
{
    private static ClientService Svc() => new(DbContextFactory.Create());

    [Fact]
    public async Task Finds_single_account_by_email()
    {
        var r = await Svc().FindByEmailAsync("active@test.local");
        Assert.Equal([1001], r.Select(c => c.ClientID));
    }

    [Theory]
    [InlineData("  ACTIVE@Test.Local ")]
    [InlineData("Active@test.local")]
    public async Task Email_match_ignores_case_and_spaces(string input)
    {
        var r = await Svc().FindByEmailAsync(input);
        Assert.Equal([1001], r.Select(c => c.ClientID));
    }

    [Fact]
    public async Task Duplicate_emails_return_all_accounts_including_stored_spaces_and_case()
    {
        // 1005 is stored as " DUP@Test.local " in the replica.
        var r = await Svc().FindByEmailAsync("dup@test.local");
        Assert.Equal([1004, 1005], r.Select(c => c.ClientID));
    }

    [Fact]
    public async Task Inactive_accounts_are_returned_no_IsActive_filter()
    {
        var r = await Svc().FindByEmailAsync("mixed@test.local");
        Assert.Equal([1006, 1007], r.Select(c => c.ClientID));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Blank_input_never_matches_blank_stored_emails(string? input)
    {
        // Production has 1,569 blank EmailAddress rows; blank input must not match them.
        Assert.Empty(await Svc().FindByEmailAsync(input!));
    }

    [Fact]
    public async Task Unknown_email_returns_empty()
    {
        Assert.Empty(await Svc().FindByEmailAsync("nobody@test.local"));
    }

    [Fact]
    public async Task Email_input_is_parameterised_not_injectable()
    {
        Assert.Empty(await Svc().FindByEmailAsync("' OR '1'='1"));
    }

    [Fact]
    public async Task GetById_returns_record_or_null()
    {
        Assert.Equal("Portal Admin", (await Svc().GetByIdAsync(1003))!.Name);
        Assert.Null(await Svc().GetByIdAsync(999999));
    }
}
