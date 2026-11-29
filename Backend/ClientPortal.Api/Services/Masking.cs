namespace ClientPortal.Api.Services;

/// <summary>Helpers for logging personal data safely.</summary>
public static class Masking
{
    /// <summary>"jane.doe@example.com" → "j***@example.com".</summary>
    public static string Email(string? email)
    {
        var e = (email ?? "").Trim();
        var at = e.IndexOf('@');
        if (at <= 0) return "***";
        return $"{e[0]}***{e[at..]}";
    }
}
