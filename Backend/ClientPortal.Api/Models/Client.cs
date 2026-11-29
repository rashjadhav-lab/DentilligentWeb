namespace ClientPortal.Api.Models;

/// <summary>
/// Read-only projection of the existing production table <c>ClientDetails</c>.
/// The <c>Password</c> column is intentionally NOT mapped so it can never be read or serialised.
/// Columns not needed by the portal (DeliveryBoyID, Lat, Lng, GPSAddress, SplInstruction) are also unmapped.
/// </summary>
public sealed class Client
{
    public int ClientID { get; private set; }
    public string? Name { get; private set; }
    public long? Phone { get; private set; }
    public string? Address { get; private set; }
    public string EmailAddress { get; private set; } = "";
    public bool IsAdmin { get; private set; }
    public bool IsActive { get; private set; }
    public string? StateCode { get; private set; }
    public string? City { get; private set; }
    public int? ScannerID { get; private set; }
    public string? OtherPhone { get; private set; }
    public int? LoginTypesID { get; private set; }
    public string? Area { get; private set; }
    public bool? IsContinue { get; private set; }
}
