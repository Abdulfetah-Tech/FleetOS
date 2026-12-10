using EthioFleet.Domain.Common;
using EthioFleet.Domain.Trips;
using EthioFleet.Domain.Vehicles;

namespace EthioFleet.Domain.Finance;

public sealed class Revenue : BaseEntity, ITenantOwned, ISoftDeletable
{
    private Revenue()
    {
        Description = string.Empty;
        CurrencyCode = "ETB";
        CustomerName = string.Empty;
        InvoiceReference = string.Empty;
        Notes = string.Empty;
    }

    public Revenue(
        Guid organizationId,
        Vehicle? vehicle,
        Trip? trip,
        RevenueSource source,
        string description,
        decimal amount,
        DateTimeOffset receivedOn,
        string currencyCode = "ETB",
        string? customerName = null,
        string? invoiceReference = null,
        string? notes = null)
    {
        if (organizationId == Guid.Empty)
        {
            throw new DomainException("Revenue must belong to a valid organization.");
        }
        if ((vehicle is not null && vehicle.OrganizationId != organizationId) ||
            (trip is not null && trip.OrganizationId != organizationId))
        {
            throw new DomainException("Revenue vehicle and trip must belong to the revenue organization.");
        }
        if (!Enum.IsDefined(source))
        {
            throw new DomainException("Revenue source is invalid.");
        }
        if (amount <= 0)
        {
            throw new DomainException("Revenue amount must be greater than zero.");
        }

        OrganizationId = organizationId;
        VehicleId = vehicle?.Id;
        Vehicle = vehicle;
        TripId = trip?.Id;
        Trip = trip;
        Source = source;
        Description = NormalizeRequired(description, nameof(description), 500);
        Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        CurrencyCode = NormalizeCurrency(currencyCode);
        ReceivedOn = receivedOn.ToUniversalTime();
        CustomerName = NormalizeOptional(customerName, 160);
        InvoiceReference = NormalizeOptional(invoiceReference, 100);
        Notes = NormalizeOptional(notes, 1000);
    }

    public Guid OrganizationId { get; set; }
    public Guid? VehicleId { get; private set; }
    public Vehicle? Vehicle { get; private set; }
    public Guid? TripId { get; private set; }
    public Trip? Trip { get; private set; }
    public RevenueSource Source { get; private set; }
    public string Description { get; private set; }
    public decimal Amount { get; private set; }
    public string CurrencyCode { get; private set; }
    public DateTimeOffset ReceivedOn { get; private set; }
    public string CustomerName { get; private set; }
    public string InvoiceReference { get; private set; }
    public string Notes { get; private set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }

    private static string NormalizeRequired(string value, string name, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException($"{name} is required.");
        }
        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new DomainException($"{name} cannot exceed {maxLength} characters.");
        }
        return trimmed;
    }

    private static string NormalizeOptional(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }
        var trimmed = value.Trim();
        return trimmed.Length > maxLength ? trimmed[..maxLength] : trimmed;
    }

    private static string NormalizeCurrency(string currencyCode)
    {
        if (string.IsNullOrWhiteSpace(currencyCode) || currencyCode.Trim().Length != 3)
        {
            throw new DomainException("Currency code must be a 3-letter ISO code.");
        }
        return currencyCode.Trim().ToUpperInvariant();
    }
}
