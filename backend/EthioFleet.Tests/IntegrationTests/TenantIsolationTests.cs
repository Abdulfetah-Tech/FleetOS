using EthioFleet.Application.Interfaces;
using EthioFleet.Application.Fuel;
using EthioFleet.Application.Maintenance;
using EthioFleet.Application.Organizations;
using EthioFleet.Application.Trips;
using EthioFleet.Application.Vehicles;
using EthioFleet.Domain.Assignments;
using EthioFleet.Domain.Drivers;
using EthioFleet.Domain.Maintenance;
using EthioFleet.Domain.Organizations;
using EthioFleet.Domain.Trips;
using EthioFleet.Domain.Users;
using EthioFleet.Domain.Vehicles;
using EthioFleet.Infrastructure.Authentication;
using EthioFleet.Infrastructure.Persistence;
using EthioFleet.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace EthioFleet.Tests.IntegrationTests;

public sealed class TenantIsolationTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("ethiofleet_tenant_test")
        .WithUsername("ethiofleet_test")
        .WithPassword("local-test-only")
        .Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await using var context = CreateContext(Guid.NewGuid());
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await _postgres.DisposeAsync();

    [Fact]
    public async Task IdentityUsernamesAreTenantScopedButEmailRemainsGloballyUnique()
    {
        var organizationA = new Organization("Organization A", $"A{Guid.NewGuid():N}"[..20], "a@example.test", string.Empty, string.Empty);
        var organizationB = new Organization("Organization B", $"B{Guid.NewGuid():N}"[..20], "b@example.test", string.Empty, string.Empty);
        await using (var context = CreateContext(null))
        {
            context.Organizations.AddRange(organizationA, organizationB);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext(organizationA.Id))
        {
            context.Users.Add(CreateIdentityUser(organizationA.Id, "shared-name", "tenant-a@example.test"));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext(organizationB.Id))
        {
            context.Users.Add(CreateIdentityUser(organizationB.Id, "shared-name", "tenant-b@example.test"));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext(organizationA.Id))
        {
            context.Users.Add(CreateIdentityUser(organizationA.Id, "shared-name", "another@example.test"));
            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }

        await using var emailDuplicateContext = CreateContext(organizationB.Id);
        emailDuplicateContext.Users.Add(CreateIdentityUser(organizationB.Id, "different-name", "tenant-a@example.test"));
        await Assert.ThrowsAsync<DbUpdateException>(() => emailDuplicateContext.SaveChangesAsync());
    }

    [Fact]
    public async Task VehiclePlateAndVinUniquenessAreScopedToOrganization()
    {
        var organizationA = Guid.NewGuid();
        var organizationB = Guid.NewGuid();
        await SeedOrganizationsAsync(organizationA, organizationB);
        var vehicleA = CreateVehicle("ab-123 cd", "1HGCM82633A004352");
        var vehicleB = CreateVehicle("AB123CD", "1hgcm82633a004352");

        await using (var context = CreateContext(organizationA))
        {
            context.Vehicles.Add(vehicleA);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext(organizationB))
        {
            context.Vehicles.Add(vehicleB);
            await context.SaveChangesAsync();
            Assert.Equal(organizationB, vehicleB.OrganizationId);
        }

        await using var duplicatePlateContext = CreateContext(organizationA);
        duplicatePlateContext.Vehicles.Add(CreateVehicle("AB123CD", null));
        await Assert.ThrowsAsync<DbUpdateException>(() => duplicatePlateContext.SaveChangesAsync());

        await using var duplicateVinContext = CreateContext(organizationA);
        duplicateVinContext.Vehicles.Add(CreateVehicle("OTHER-PLATE", "1hgcm82633a004352"));
        await Assert.ThrowsAsync<DbUpdateException>(() => duplicateVinContext.SaveChangesAsync());
    }

    [Fact]
    public async Task VehicleServiceScopesReadsAndDeletionAndStampsCreationToTrustedTenant()
    {
        var organizationA = Guid.NewGuid();
        var organizationB = Guid.NewGuid();
        await SeedOrganizationsAsync(organizationA, organizationB);
        Guid vehicleBId;
        await using (var tenantAContext = CreateContext(organizationA))
        {
            var service = new VehicleService(tenantAContext);
            var created = await service.CreateAsync(BuildVehicleRequest("TENANT-A"), CancellationToken.None);
            Assert.Equal(organizationA, created.Vehicle!.OrganizationId);
        }

        await using (var tenantBContext = CreateContext(organizationB))
        {
            var service = new VehicleService(tenantBContext);
            var created = await service.CreateAsync(BuildVehicleRequest("TENANT-B"), CancellationToken.None);
            vehicleBId = created.Vehicle!.Id;
            Assert.Equal(organizationB, created.Vehicle.OrganizationId);
        }

        await using var verifyTenantAContext = CreateContext(organizationA);
        var tenantAService = new VehicleService(verifyTenantAContext);
        var page = await tenantAService.ListAsync(new VehicleListQuery(), CancellationToken.None);

        Assert.Single(page.Items);
        Assert.Equal(organizationA, page.Items.Single().OrganizationId);
        Assert.True((await tenantAService.GetAsync(vehicleBId, CancellationToken.None)).NotFound);
        Assert.False(await tenantAService.DeleteAsync(vehicleBId, CancellationToken.None));
        Assert.Equal(1, (await tenantAService.ListAsync(new VehicleListQuery(), CancellationToken.None)).TotalCount);
    }

    [Fact]
    public async Task BranchServiceScopesReadsWritesAndCodeUniquenessToOrganization()
    {
        var organizationA = Guid.NewGuid();
        var organizationB = Guid.NewGuid();
        await SeedOrganizationsAsync(organizationA, organizationB);

        Guid branchBId;
        await using (var tenantAContext = CreateContext(organizationA))
        {
            var service = new BranchService(tenantAContext);
            var created = await service.CreateAsync(
                new CreateBranchRequest("Addis Ababa", "ADD-01", "Bole"),
                CancellationToken.None);

            Assert.True(created.Succeeded);
            Assert.Equal(organizationA, created.Branch!.OrganizationId);
        }

        await using (var tenantBContext = CreateContext(organizationB))
        {
            var service = new BranchService(tenantBContext);
            var created = await service.CreateAsync(
                new CreateBranchRequest("Addis Ababa", "ADD-01", "Central"),
                CancellationToken.None);

            Assert.True(created.Succeeded);
            Assert.Equal(organizationB, created.Branch!.OrganizationId);
            branchBId = created.Branch.Id;
        }

        await using var verifyTenantAContext = CreateContext(organizationA);
        var tenantAService = new BranchService(verifyTenantAContext);
        var tenantAPage = await tenantAService.ListAsync(1, 20, null, CancellationToken.None);

        Assert.Single(tenantAPage.Items);
        Assert.Equal(organizationA, tenantAPage.Items.Single().OrganizationId);
        Assert.True((await tenantAService.GetAsync(branchBId, CancellationToken.None)).NotFound);
        Assert.False(await tenantAService.DeleteAsync(branchBId, CancellationToken.None));

        await using var verifyTenantBContext = CreateContext(organizationB);
        var tenantBService = new BranchService(verifyTenantBContext);
        var tenantBPage = await tenantBService.ListAsync(1, 20, null, CancellationToken.None);
        Assert.Single(tenantBPage.Items);
    }

    [Fact]
    public async Task FuelAndMaintenanceServicesScopeReadsAndWritesToTrustedTenant()
    {
        var organizationA = Guid.NewGuid();
        var organizationB = Guid.NewGuid();
        await SeedOrganizationsAsync(organizationA, organizationB);

        Guid vehicleAId;
        Guid vehicleBId;
        Guid fuelAId;

        await using (var tenantAContext = CreateContext(organizationA))
        {
            var vehicleA = CreateVehicle("FUEL-MAINT-A", null);
            tenantAContext.Vehicles.Add(vehicleA);
            await tenantAContext.SaveChangesAsync();
            vehicleAId = vehicleA.Id;

            var fuelService = new FuelRecordService(tenantAContext);
            var fuel = await fuelService.CreateAsync(new CreateFuelRecordRequest(
                vehicleA.Id, null, null, DateTimeOffset.UtcNow, 20m, 90m, 110m), CancellationToken.None);
            fuelAId = fuel.FuelRecord!.Id;
            Assert.Equal(organizationA, fuel.FuelRecord.OrganizationId);
            Assert.Equal(110m, vehicleA.CurrentMileage);

            var maintenanceService = new MaintenanceService(tenantAContext, new TestClock());
            var maintenance = await maintenanceService.CreateRecordAsync(new CreateMaintenanceRecordRequest(
                vehicleA.Id, MaintenanceType.Preventive, "Oil change",
                DateOnly.FromDateTime(DateTime.UtcNow), 120m, 100m, 250m), CancellationToken.None);
            Assert.Equal(organizationA, maintenance.OrganizationId);
            Assert.Equal(120m, vehicleA.CurrentMileage);
        }

        await using (var tenantBContext = CreateContext(organizationB))
        {
            var vehicleB = CreateVehicle("FUEL-MAINT-B", null);
            tenantBContext.Vehicles.Add(vehicleB);
            await tenantBContext.SaveChangesAsync();
            vehicleBId = vehicleB.Id;
        }

        await using var verifyTenantAContext = CreateContext(organizationA);
        var verifyFuelService = new FuelRecordService(verifyTenantAContext);
        var tenantAFuelPage = await verifyFuelService.ListAsync(
            new FuelRecordListQuery(), CancellationToken.None);
        Assert.Single(tenantAFuelPage.Items);
        Assert.Equal(fuelAId, tenantAFuelPage.Items.Single().Id);
        Assert.True((await verifyFuelService.GetAsync(Guid.NewGuid(), CancellationToken.None)).NotFound);
        var crossTenantFuel = await verifyFuelService.CreateAsync(new CreateFuelRecordRequest(
            vehicleBId, null, null, DateTimeOffset.UtcNow, 10m, 90m, 130m), CancellationToken.None);
        Assert.True(crossTenantFuel.NotFound);

        await using var verifyTenantBContext = CreateContext(organizationB);
        var verifyTenantBFuel = await new FuelRecordService(verifyTenantBContext)
            .GetAsync(fuelAId, CancellationToken.None);
        Assert.True(verifyTenantBFuel.NotFound);

        var verifyMaintenanceService = new MaintenanceService(verifyTenantAContext, new TestClock());
        var maintenancePage = await verifyMaintenanceService.ListRecordsAsync(
            vehicleAId, 1, 20, CancellationToken.None);
        Assert.Single(maintenancePage.Items);
        Assert.Equal(organizationA, maintenancePage.Items.Single().OrganizationId);

        var crossTenantMaintenancePage = await verifyMaintenanceService.ListRecordsAsync(
            vehicleBId, 1, 20, CancellationToken.None);
        Assert.Empty(crossTenantMaintenancePage.Items);
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            verifyMaintenanceService.CreateRecordAsync(new CreateMaintenanceRecordRequest(
                vehicleBId, MaintenanceType.Preventive, "Cross-tenant repair",
                DateOnly.FromDateTime(DateTime.UtcNow), 130m, 50m, 50m), CancellationToken.None));
    }

    [Fact]
    public async Task DomainUserNamesAreUniqueWithinAnOrganizationButMayRepeatAcrossOrganizations()
    {
        var organizationA = Guid.NewGuid();
        var organizationB = Guid.NewGuid();
        await using (var tenantA = CreateContext(organizationA))
        {
            tenantA.DomainUsers.Add(new User("same@example.test", "same-user", organizationA));
            await tenantA.SaveChangesAsync();
        }

        await using (var tenantB = CreateContext(organizationB))
        {
            tenantB.DomainUsers.Add(new User("same@example.test", "same-user", organizationB));
            await tenantB.SaveChangesAsync();
        }

        await using var duplicateTenant = CreateContext(organizationA);
        duplicateTenant.DomainUsers.Add(new User("other@example.test", "same-user", organizationA));
        await Assert.ThrowsAsync<DbUpdateException>(() => duplicateTenant.SaveChangesAsync());
    }

    [Fact]
    public async Task OrganizationCodesAreUniqueAfterDomainNormalization()
    {
        var organizationA = new EthioFleet.Domain.Organizations.Organization(
            "First", "fleet-code", "first@example.test", string.Empty, string.Empty);
        var organizationB = new EthioFleet.Domain.Organizations.Organization(
            "Second", "FLEET-CODE", "second@example.test", string.Empty, string.Empty);

        await using (var context = CreateContext(Guid.NewGuid()))
        {
            context.Organizations.Add(organizationA);
            await context.SaveChangesAsync();
        }

        await using var duplicateContext = CreateContext(Guid.NewGuid());
        duplicateContext.Organizations.Add(organizationB);
        await Assert.ThrowsAsync<DbUpdateException>(() => duplicateContext.SaveChangesAsync());
    }

    [Fact]
    public async Task RoleMembershipIsUniquePerOrganizationUserAndRole()
    {
        var organizationId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        await using (var context = CreateContext(organizationId))
        {
            context.DomainUserRoles.Add(new UserRole(userId, roleId, organizationId));
            await context.SaveChangesAsync();
        }

        await using var duplicateContext = CreateContext(organizationId);
        duplicateContext.DomainUserRoles.Add(new UserRole(userId, roleId, organizationId));
        await Assert.ThrowsAsync<DbUpdateException>(() => duplicateContext.SaveChangesAsync());
    }

    [Fact]
    public async Task TenantQueryFilterOnlyReturnsRecordsForCurrentOrganization()
    {
        var organizationA = Guid.NewGuid();
        var organizationB = Guid.NewGuid();
        var userA = new User("a@example.test", "tenant-a-user", organizationA);
        var userB = new User("b@example.test", "tenant-b-user", organizationB);

        await using (var context = CreateContext(organizationA))
        {
            context.DomainUsers.Add(userA);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext(organizationB))
        {
            context.DomainUsers.Add(userB);
            await context.SaveChangesAsync();
        }

        await using var tenantAContext = CreateContext(organizationA);
        await using var tenantBContext = CreateContext(organizationB);
        var tenantARecords = await tenantAContext.DomainUsers.AsNoTracking().ToListAsync();
        var tenantBRecords = await tenantBContext.DomainUsers.AsNoTracking().ToListAsync();

        Assert.Collection(tenantARecords, user => Assert.Equal("a@example.test", user.Email));
        Assert.Collection(tenantBRecords, user => Assert.Equal("b@example.test", user.Email));
        Assert.DoesNotContain(tenantARecords, user => user.OrganizationId != organizationA);
        Assert.DoesNotContain(tenantBRecords, user => user.OrganizationId != organizationB);
    }

    [Fact]
    public async Task TenantAssignmentIgnoresClientOrganizationAndUsesTrustedContext()
    {
        var clientSuppliedOrganization = Guid.NewGuid();
        var authenticatedOrganization = Guid.NewGuid();
        var user = new User("stamped@example.test", "stamped-user", clientSuppliedOrganization);

        await using var context = CreateContext(authenticatedOrganization);
        context.DomainUsers.Add(user);
        await context.SaveChangesAsync();

        Assert.Equal(authenticatedOrganization, user.OrganizationId);
        Assert.Null(await context.DomainUsers.SingleOrDefaultAsync(entity => entity.Id == user.Id &&
            entity.OrganizationId == clientSuppliedOrganization));
        Assert.NotNull(await context.DomainUsers.SingleOrDefaultAsync(entity => entity.Id == user.Id));
    }

    [Fact]
    public async Task MissingTenantContextCannotReadOrCreateTenantOwnedData()
    {
        var organizationId = Guid.NewGuid();
        var user = new User("no-tenant@example.test", "no-tenant-user", organizationId);
        await using (var tenantContext = CreateContext(organizationId))
        {
            tenantContext.DomainUsers.Add(user);
            await tenantContext.SaveChangesAsync();
        }

        await using var anonymousContext = CreateContext(null);
        Assert.Empty(await anonymousContext.DomainUsers.ToListAsync());
        var newUser = new User("blocked@example.test", "blocked-user", organizationId);
        anonymousContext.DomainUsers.Add(newUser);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => anonymousContext.SaveChangesAsync());
    }

    [Fact]
    public async Task CrossTenantModificationIsRejectedDuringSaveChanges()
    {
        var organizationA = Guid.NewGuid();
        var organizationB = Guid.NewGuid();
        var userA = new User("protected@example.test", "protected-user", organizationA);
        await using (var tenantAContext = CreateContext(organizationA))
        {
            tenantAContext.DomainUsers.Add(userA);
            await tenantAContext.SaveChangesAsync();
        }

        await using var tenantBContext = CreateContext(organizationB);
        tenantBContext.DomainUsers.Attach(userA);
        tenantBContext.Entry(userA).Property(entity => entity.Email).IsModified = true;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => tenantBContext.SaveChangesAsync());
    }

    [Fact]
    public async Task TripLifecycleScopesRecordsAndUpdatesVehicleMileage()
    {
        var organizationA = Guid.NewGuid();
        var organizationB = Guid.NewGuid();
        await SeedOrganizationsAsync(organizationA, organizationB);

        Guid vehicleId;
        Guid driverId;
        Guid tripId;

        await using (var tenantAContext = CreateContext(organizationA))
        {
            var vehicle = CreateVehicle("TRIP-A-100", null);
            var tripDriverId = Guid.NewGuid();
            var driver = new Driver(
                tripDriverId,
                "Trip Aster",
                "trip-aster@example.test",
                "+251911000001",
                new DriverLicense(
                    tripDriverId,
                    $"LIC-{Guid.NewGuid():N}"[..16],
                    "B",
                    DateOnly.FromDateTime(DateTime.UtcNow.AddYears(1))));
            tenantAContext.Vehicles.Add(vehicle);
            tenantAContext.Drivers.Add(driver);
            await tenantAContext.SaveChangesAsync();
            vehicleId = vehicle.Id;
            driverId = driver.Id;

            var assignment = new VehicleAssignment(
                organizationA,
                vehicle,
                driver,
                DateTimeOffset.UtcNow.AddHours(-1));
            tenantAContext.VehicleAssignments.Add(assignment);
            await tenantAContext.SaveChangesAsync();

            var tripService = new TripService(tenantAContext, new TestClock());
            var created = await tripService.CreateAsync(new CreateTripRequest(
                vehicle.Id,
                driver.Id,
                "Addis Ababa",
                "Adama",
                "Delivery",
                DateTimeOffset.UtcNow.AddHours(-1),
                100m), CancellationToken.None);

            Assert.True(created.Succeeded);
            Assert.NotNull(created.Trip);
            Assert.Equal(TripStatus.Planned, created.Trip.Status);
            tripId = created.Trip.Id;

            var started = await tripService.StartAsync(tripId, CancellationToken.None);
            Assert.True(started.Succeeded);
            Assert.Equal(TripStatus.InProgress, started.Trip!.Status);

            var completed = await tripService.CompleteAsync(
                tripId,
                new CompleteTripRequest(DateTimeOffset.UtcNow.AddHours(1), 125.5m),
                CancellationToken.None);
            Assert.True(completed.Succeeded);
            Assert.Equal(TripStatus.Completed, completed.Trip!.Status);
            Assert.Equal(125.5m, completed.Trip.EndMileage);
            Assert.Equal(25.5m, completed.Trip.DistanceKm);
            Assert.Equal(125.5m, vehicle.CurrentMileage);
        }

        await using (var tenantBContext = CreateContext(organizationB))
        {
            var tripService = new TripService(tenantBContext, new TestClock());
            Assert.True((await tripService.GetAsync(tripId, CancellationToken.None)).NotFound);
            Assert.True((await tripService.CancelAsync(tripId, CancellationToken.None)).NotFound);
            Assert.Empty((await tripService.ListAsync(new TripListQuery(), CancellationToken.None)).Items);
        }

        await using var verifyTenantAContext = CreateContext(organizationA);
        var verifyTripService = new TripService(verifyTenantAContext, new TestClock());
        var tripPage = await verifyTripService.ListAsync(
            new TripListQuery(Status: TripStatus.Completed),
            CancellationToken.None);
        Assert.Equal(tripId, tripPage.Items.Single().Id);
        Assert.Equal(vehicleId, tripPage.Items.Single().VehicleId);
        Assert.Equal(driverId, tripPage.Items.Single().DriverId);
    }

    private async Task SeedOrganizationsAsync(params Guid[] organizationIds)
    {
        await using var context = CreateContext(null);
        foreach (var organizationId in organizationIds)
        {
            context.Organizations.Add(new Organization(
                $"Tenant {organizationId:N}"[..20], $"ORG{organizationId:N}"[..20],
                $"{organizationId:N}@example.test", string.Empty, string.Empty)
            {
                Id = organizationId
            });
        }

        await context.SaveChangesAsync();
    }

    private static Vehicle CreateVehicle(string plate, string? vin) => new(
        plate, "Toyota", "Hilux", 2020, VehicleType.Pickup, FuelType.Diesel, 100, vin);

    private static CreateVehicleRequest BuildVehicleRequest(string plate) => new(
        plate, "Toyota", "Hilux", 2020, VehicleType.Pickup, FuelType.Diesel, 100, null);

    private static AppIdentityUser CreateIdentityUser(Guid organizationId, string userName, string email) => new()
    {
        Id = Guid.NewGuid(),
        OrganizationId = organizationId,
        UserName = userName,
        NormalizedUserName = userName.ToUpperInvariant(),
        Email = email,
        NormalizedEmail = email.ToUpperInvariant(),
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow,
        EmailConfirmed = false
    };

    private AppDbContext CreateContext(Guid? organizationId)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_postgres.GetConnectionString())
            .UseSnakeCaseNamingConvention()
            .Options;
        var tenant = new TestTenantContext(organizationId);
        return new AppDbContext(options, new TestClock(), tenant, tenant);
    }

    private sealed class TestClock : IClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
    }

    private sealed class TestTenantContext(Guid? organizationId) : ITenantContext, ICurrentUser
    {
        public Guid? OrganizationId { get; } = organizationId;
        public Guid? UserId => null;
        public string? Email => null;
        public bool IsSystemAdmin => false;
    }
}
