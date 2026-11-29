namespace ClientPortal.Api.DTOs;

/// <summary>What a client may see about their own account. No Password or internal fields.</summary>
public sealed record ClientProfileDto(
    int ClientID,
    string? Name,
    string EmailAddress,
    long? Phone,
    string? OtherPhone,
    string? Address,
    string? Area,
    string? City,
    string? StateCode,
    int? ScannerID,
    bool IsActive,
    bool IsAdmin);

/// <summary>Dashboard summary for the logged-in client.</summary>
public sealed record ClientDashboardDto(
    ClientProfileDto Profile,
    DateTime? LastSignInAt,
    DateTime CurrentSessionStartedAt,
    DateTime CurrentSessionEndsAt);
