namespace ClientPortal.Api.Configuration;

public sealed class OtpOptions
{
    public TimeSpan Lifetime { get; init; } = TimeSpan.FromMinutes(5);
    public TimeSpan ResendCooldown { get; init; } = TimeSpan.FromSeconds(60);
    public int MaxVerifyAttempts { get; init; } = 5;

    /// <summary>Max codes per mailbox inside <see cref="IssueWindow"/>.</summary>
    public int MaxIssuesPerWindow { get; init; } = 5;
    public TimeSpan IssueWindow { get; init; } = TimeSpan.FromMinutes(15);

    /// <summary>Server secret mixed into every OTP hash (OTP_PEPPER). Min 32 chars.</summary>
    public string Pepper { get; init; } = "";

    public static OtpOptions FromConfiguration(IConfiguration config)
    {
        var pepper = config["OTP_PEPPER"] ?? "";
        if (pepper.Length < 32)
            throw new InvalidOperationException("OTP_PEPPER must be set and at least 32 characters long.");
        return new OtpOptions { Pepper = pepper };
    }
}
