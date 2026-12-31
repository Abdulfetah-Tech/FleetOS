using EthioFleet.Domain.Common;
using EthioFleet.Domain.Drivers;
using EthioFleet.Domain.Trips;
using EthioFleet.Domain.Vehicles;

namespace EthioFleet.Domain.Finance;

public sealed class Expense : BaseEntity, ITenantOwned, ISoftDeletable
{
    private Expense()
    {
        Description = string.Empty;
        CurrencyCode = "ETB";
        Vendor = string.Empty;
        Reference = string.Empty;
        Notes = string.Empty;
    }

    public Expense(
        Guid organizationId,
        Vehicle? vehicle,
        Driver? driver,
        Trip? trip,
        ExpenseCategory category,
        string description,
        decimal amount,
        DateTimeOffset incurredOn,
        string currencyCode = "ETB",
        string? vendor = null,
        string? reference = null,
        string? notes = null)
    {
        if (organizationId == Guid.Empty)
        {
            throw new DomainException("Expense must belong to a valid organization.");
        }
        if ((vehicle is not null && vehicle.OrganizationId != organizationId) ||
            (driver is not null && driver.OrganizationId != organizationId) ||
            (trip is not null && trip.OrganizationId != organizationId))
        {
            throw new DomainException("Expense vehicle, driver, and trip must belong to the expense organization.");
        }
        if (!Enum.IsDefined(category))
        {
            throw new DomainException("Expense category is invalid.");
        }
        if (amount <= 0)
        {
            throw new DomainException("Expense amount must be greater than zero.");
        }

        OrganizationId = organizationId;
        VehicleId = vehicle?.Id;
        Vehicle = vehicle;
        DriverId = driver?.Id;
        Driver = driver;
        TripId = trip?.Id;
        Trip = trip;
        Category = category;
        Description = NormalizeRequired(description, nameof(description), 500);
        Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        CurrencyCode = NormalizeCurrency(currencyCode);
        IncurredOn = incurredOn.ToUniversalTime();
        Vendor = NormalizeOptional(vendor, 160);
        Reference = NormalizeOptional(reference, 100);
        Notes = NormalizeOptional(notes, 1000);
    }

    public Guid OrganizationId { get; set; }
    public Guid? VehicleId { get; private set; }
    public Vehicle? Vehicle { get; private set; }
    public Guid? DriverId { get; private set; }
    public Driver? Driver { get; private set; }
    public Guid? TripId { get; private set; }
    public Trip? Trip { get; private set; }
    public ExpenseCategory Category { get; private set; }
    public string Description { get; private set; }
    public decimal Amount { get; private set; }
    public string CurrencyCode { get; private set; }
    public DateTimeOffset IncurredOn { get; private set; }
    public string Vendor { get; private set; }
    public string Reference { get; private set; }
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
