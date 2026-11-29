using System.ComponentModel.DataAnnotations;

namespace ClientPortal.Api.DTOs;

public sealed class SendOtpRequest
{
    [Required(ErrorMessage = "Email address is required.")]
    [MaxLength(254)]
    [RegularExpression(@"^\s*[^@\s]+@[^@\s]+\.[^@\s]+\s*$", ErrorMessage = "Enter a valid email address.")]
    public string EmailAddress { get; init; } = "";
}

public sealed class ResendOtpRequest
{
    [Required]
    [RegularExpression("^[0-9a-fA-F]{32}$", ErrorMessage = "Invalid request.")]
    public string OtpRequestId { get; init; } = "";
}

public sealed class VerifyOtpRequest
{
    [Required]
    [RegularExpression("^[0-9a-fA-F]{32}$", ErrorMessage = "Invalid request.")]
    public string OtpRequestId { get; init; } = "";

    [Required(ErrorMessage = "Enter the 6-digit code.")]
    [RegularExpression("^[0-9]{6}$", ErrorMessage = "Enter the 6-digit code.")]
    public string Otp { get; init; } = "";
}

public sealed class SelectAccountRequest
{
    [Required] public string SelectionToken { get; init; } = "";
    [Range(1, int.MaxValue)] public int ClientId { get; init; }
}

/// <summary>Identical shape for known and unknown emails, so responses never reveal whether an account exists.</summary>
public sealed record OtpSentResponse(
    bool Success, string Message, string OtpRequestId, int ResendAfterSeconds, int ExpiresInSeconds);

/// <summary>Minimum client information returned after login.</summary>
public sealed record ClientSummaryDto(int ClientID, string? Name, string EmailAddress, bool IsAdmin);

/// <summary>Shown in the account picker when several accounts share one email.</summary>
public sealed record AccountChoiceDto(int ClientID, string? Name, string? City);

public sealed record VerifyOtpResponse(
    bool Success,
    string Message,
    ClientSummaryDto? Client,
    bool RequiresAccountSelection = false,
    IReadOnlyList<AccountChoiceDto>? Accounts = null,
    string? SelectionToken = null,
    DateTime? ExpiresAt = null);

public sealed record MeResponse(int ClientID, string? Name, string EmailAddress, bool IsAdmin, DateTimeOffset? ExpiresAt);
