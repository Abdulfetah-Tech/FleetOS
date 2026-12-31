using EthioFleet.Domain.Common;

namespace EthioFleet.Domain.Organizations;

public sealed class Branch : BaseEntity, ITenantOwned, ISoftDeletable
{
    private Branch()
    {
        Name = string.Empty;
        Code = string.Empty;
        Address = string.Empty;
    }

    public Branch(string name, string code, string? address = null)
    {
        Name = NormalizeRequired(name, nameof(name), 160);
        Code = NormalizeRequired(code, nameof(code), 20).ToUpperInvariant();
        Address = NormalizeOptional(address, nameof(address), 300);
        IsActive = true;
    }

    public Guid OrganizationId { get; set; }
    public string Name { get; private set; }
    public string Code { get; private set; }
    public string Address { get; private set; }
    public bool IsActive { get; private set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }

    public void Update(string name, string code, string? address)
    {
        Name = NormalizeRequired(name, nameof(name), 160);
        Code = NormalizeRequired(code, nameof(code), 20).ToUpperInvariant();
        Address = NormalizeOptional(address, nameof(address), 300);
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;

    public void Delete(Guid? deletedBy)
    {
        IsDeleted = true;
        DeletedAt = DateTimeOffset.UtcNow;
        DeletedBy = deletedBy;
    }

    private static string NormalizeRequired(string value, string parameterName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException($"{parameterName} is required.");
        }

        var normalized = value.Trim();
        if (normalized.Length > maxLength)
        {
            throw new DomainException($"{parameterName} cannot exceed {maxLength} characters.");
        }

        return normalized;
    }

    private static string NormalizeOptional(string? value, string parameterName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value.Trim();
        if (normalized.Length > maxLength)
        {
            throw new DomainException($"{parameterName} cannot exceed {maxLength} characters.");
        }

        return normalized;
    }
}
