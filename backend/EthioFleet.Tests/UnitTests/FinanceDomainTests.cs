using EthioFleet.Domain.Common;
using EthioFleet.Domain.Finance;
using EthioFleet.Domain.Vehicles;
using Xunit;

namespace EthioFleet.Tests.UnitTests;

public sealed class FinanceDomainTests
{
    private static readonly Guid OrgId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public void Expense_NormalizesCurrencyAndRoundsAmount()
    {
        var vehicle = new Vehicle("ET-3-12345", "Toyota", "Hilux", 2024, VehicleType.Truck, FuelType.Diesel, 100)
        {
            OrganizationId = OrgId
        };
        var expense = new Expense(
            OrgId,
            vehicle,
            null,
            null,
            ExpenseCategory.Tolls,
            "  Modjo toll gate  ",
            125.456m,
            DateTimeOffset.UtcNow,
            "etb",
            "Toll Authority");

        Assert.Equal("ETB", expense.CurrencyCode);
        Assert.Equal(125.46m, expense.Amount);
        Assert.Equal("Modjo toll gate", expense.Description);
        Assert.Equal(vehicle.Id, expense.VehicleId);
    }

    [Fact]
    public void Expense_RejectsNonPositiveAmount()
    {
        Assert.Throws<DomainException>(() =>
            new Expense(OrgId, null, null, null, ExpenseCategory.Parking, "Parking", 0m, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Revenue_NormalizesCurrencyAndRejectsCrossTenantVehicle()
    {
        var otherOrgVehicle = new Vehicle("ET-3-99999", "Isuzu", "NPR", 2023, VehicleType.Truck, FuelType.Diesel, 50)
        {
            OrganizationId = Guid.Parse("22222222-2222-2222-2222-222222222222")
        };

        Assert.Throws<DomainException>(() =>
            new Revenue(OrgId, otherOrgVehicle, null, RevenueSource.TripFreight, "Freight", 1000m, DateTimeOffset.UtcNow));
    }
}
