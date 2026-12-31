using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.EntityFrameworkCore;
using EthioFleet.Application.Notifications;
using EthioFleet.Application.Authentication;
using EthioFleet.Domain.Incidents;
using EthioFleet.Domain.Inspections;
using EthioFleet.Domain.Maintenance;
using EthioFleet.Domain.Notifications;
using EthioFleet.Domain.Reports;
using EthioFleet.Domain.Drivers;
using EthioFleet.Domain.Common;
using EthioFleet.Application.Dashboard;
using EthioFleet.Domain.Assignments;
using EthioFleet.Domain.Documents;
using EthioFleet.Domain.Fuel;
using EthioFleet.Domain.Trips;
using EthioFleet.Domain.Vehicles;
using EthioFleet.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace EthioFleet.Tests.IntegrationTests;

public sealed class AuthenticationTests : IAsyncLifetime
{
    private const string SigningKey = "test-only-signing-key-for-ethiofleet-0000000000001";
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("ethiofleet_auth_test")
        .WithUsername("ethiofleet_test")
        .WithPassword("local-test-only")
        .Build();
    private readonly RecordingEmailSender _emailSender = new();
    private WebApplicationFactory<Program>? _factory;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = _postgres.GetConnectionString(),
                    ["Cors:AllowedOrigins:0"] = "http://localhost:4200",
                    ["Authentication:Jwt:Issuer"] = "EthioFleet.Tests",
                    ["Authentication:Jwt:Audience"] = "EthioFleet.Tests.Api",
                    ["Authentication:Jwt:SigningKey"] = SigningKey,
                    ["Authentication:Jwt:AccessTokenMinutes"] = "15",
                    ["Authentication:Jwt:RefreshTokenDays"] = "14"
                });
            });
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(_emailSender);
            });
        });

        await using var scope = _factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }
        await _postgres.DisposeAsync();
    }

    [Fact]
    public async Task SavedReportFiltersSupportPresetsCrudAndOwnerIsolation()
    {
        using var client = _factory!.CreateClient();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        await SeedOrganizationAsync(tenantA);
        await SeedOrganizationAsync(tenantB);
        var ownerA = Guid.NewGuid();
        var ownerB = Guid.NewGuid();
        await SeedIdentityUserAsync(tenantA, ownerA, "owner-a@example.test");
        await SeedIdentityUserAsync(tenantB, ownerB, "owner-b@example.test");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(ownerA, tenantA, "FinanceManager"));

        var created = await client.PostAsJsonAsync("/api/v1/reports/fleet/saved-filters", new
        {
            name = "Current Month ETB",
            configuration = new
            {
                datePreset = FleetReportDatePreset.ThisMonth,
                currencyCode = "etb"
            }
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var filterId = createdJson.RootElement.GetProperty("id").GetGuid();
        Assert.Equal("ETB", createdJson.RootElement.GetProperty("configuration").GetProperty("currencyCode").GetString());

        var list = await client.GetAsync("/api/v1/reports/fleet/saved-filters");
        using var listJson = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        Assert.Single(listJson.RootElement.EnumerateArray());

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(ownerB, tenantA, "FinanceManager"));
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.GetAsync($"/api/v1/reports/fleet/saved-filters/{filterId}")).StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(ownerA, tenantB, "FinanceManager"));
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.GetAsync($"/api/v1/reports/fleet/saved-filters/{filterId}")).StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(ownerA, tenantA, "FinanceManager"));
        var updated = await client.PutAsJsonAsync($"/api/v1/reports/fleet/saved-filters/{filterId}", new
        {
            name = "Last 30 Days",
            configuration = new { datePreset = FleetReportDatePreset.Last30Days }
        });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await client.DeleteAsync($"/api/v1/reports/fleet/saved-filters/{filterId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.GetAsync($"/api/v1/reports/fleet/saved-filters/{filterId}")).StatusCode);
    }

    private async Task SeedIdentityUserAsync(Guid organizationId, Guid userId, string email)
    {
        await using var scope = _factory!.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        dbContext.Users.Add(new EthioFleet.Infrastructure.Authentication.AppIdentityUser
        {
            Id = userId,
            OrganizationId = organizationId,
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        });
        await dbContext.SaveChangesAsync();
    }
    [Fact]
    public async Task FleetDashboardAggregatesTenantKpisAndUpcomingWork()
    {
        using var client = _factory!.CreateClient();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        await SeedOrganizationAsync(tenantA);
        await SeedOrganizationAsync(tenantB);
        var vehicleA = CreateTestVehicle($"DASH-{Guid.NewGuid():N}"[..12]);
        var vehicleB = CreateTestVehicle($"DASH-{Guid.NewGuid():N}"[..12]);
        var driverA = CreateTestDriver($"dash-{Guid.NewGuid():N}@example.test", $"DASH-LIC-{Guid.NewGuid():N}"[..16]);
        var tenantAContext = CreateTenantContext(tenantA);
        await using (tenantAContext)
        {
            tenantAContext.Vehicles.Add(vehicleA);
            tenantAContext.Drivers.Add(driverA);
            await tenantAContext.SaveChangesAsync();
            tenantAContext.FuelRecords.Add(new EthioFleet.Domain.Fuel.FuelRecord(tenantA, vehicleA, driverA, null,
                DateTimeOffset.UtcNow, 5m, 4m, vehicleA.CurrentMileage));
            tenantAContext.MaintenanceRecords.Add(new EthioFleet.Domain.Maintenance.MaintenanceRecord(tenantA,
                vehicleA, MaintenanceType.Preventive, "Service", DateOnly.FromDateTime(DateTime.UtcNow),
                vehicleA.CurrentMileage, 2m, 3m));
            tenantAContext.VehicleDocuments.Add(new VehicleDocument(tenantA, vehicleA, VehicleDocumentType.Insurance,
                "Insurance", "insurance.pdf", "application/pdf", $"{tenantA:N}/{Guid.NewGuid():N}", 1024,
                expiresOn: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7))));
            tenantAContext.MaintenanceSchedules.Add(new MaintenanceSchedule(tenantA, vehicleA, "Oil service", null,
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)), null, 30, null));
            await tenantAContext.SaveChangesAsync();
        }
        var tenantBContext = CreateTenantContext(tenantB);
        await using (tenantBContext)
        {
            tenantBContext.Vehicles.Add(vehicleB);
            await tenantBContext.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), tenantA, "FleetManager"));
        var response = await client.GetAsync("/api/v1/dashboard/fleet");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(1, json.RootElement.GetProperty("totalVehicles").GetInt32());
        Assert.Equal(1, json.RootElement.GetProperty("activeVehicles").GetInt32());
        Assert.Equal(1, json.RootElement.GetProperty("totalDrivers").GetInt32());
        Assert.Equal(25m, json.RootElement.GetProperty("monthlyCosts")[0].GetProperty("operatingCost").GetDecimal());
        Assert.Equal(1, json.RootElement.GetProperty("upcomingDocumentExpiries").GetArrayLength());
        Assert.Equal(1, json.RootElement.GetProperty("dueMaintenance").GetArrayLength());

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), tenantB, "FleetManager"));
        using var otherTenantJson = JsonDocument.Parse(await (await client.GetAsync("/api/v1/dashboard/fleet"))
            .Content.ReadAsStringAsync());
        Assert.Equal(1, otherTenantJson.RootElement.GetProperty("totalVehicles").GetInt32());
        Assert.Equal(0, otherTenantJson.RootElement.GetProperty("totalDrivers").GetInt32());
        Assert.Empty(otherTenantJson.RootElement.GetProperty("monthlyCosts").EnumerateArray());
        Assert.Empty(otherTenantJson.RootElement.GetProperty("upcomingDocumentExpiries").EnumerateArray());
    }
    [Fact]
    public async Task FleetReportsAggregateCostsAndTripsWithinTenantAndExportCsv()
    {
        using var client = _factory!.CreateClient();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        await SeedOrganizationAsync(tenantA);
        await SeedOrganizationAsync(tenantB);
        var vehicleA = CreateTestVehicle("=CMD()REPORT");
        var vehicleB = CreateTestVehicle("TENANT-B-REPORT");
        var driverA = CreateTestDriver("report-a@example.test", "REPORT-LIC-A");
        var driverB = CreateTestDriver("report-b@example.test", "REPORT-LIC-B");
        var tenantAContext = new TestTenantContext(tenantA);
        var tenantBContext = new TestTenantContext(tenantB);
        VehicleAssignment assignmentA;
        Trip tripA;
        await using (var contextA = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_postgres.GetConnectionString()).UseSnakeCaseNamingConvention().Options,
            new TestClock(), tenantAContext, tenantAContext))
        {
            contextA.Vehicles.Add(vehicleA);
            contextA.Drivers.Add(driverA);
            await contextA.SaveChangesAsync();
            assignmentA = new VehicleAssignment(tenantA, vehicleA, driverA, DateTimeOffset.UtcNow.AddDays(-1));
            contextA.VehicleAssignments.Add(assignmentA);
            await contextA.SaveChangesAsync();
            contextA.FuelRecords.Add(new EthioFleet.Domain.Fuel.FuelRecord(tenantA, vehicleA, driverA, null,
                DateTimeOffset.UtcNow.AddHours(-22), 10m, 3m, 100m));
            await contextA.SaveChangesAsync();
            tripA = new Trip(tenantA, vehicleA, driverA, assignmentA, "Origin", "Destination", "Delivery",
                DateTimeOffset.UtcNow.AddDays(-1), 100m);
            tripA.Start(DateTimeOffset.UtcNow.AddDays(-1));
            tripA.Complete(DateTimeOffset.UtcNow.AddHours(-20), 125m);
            contextA.Trips.Add(tripA);
            contextA.MaintenanceRecords.Add(new EthioFleet.Domain.Maintenance.MaintenanceRecord(tenantA, vehicleA,
                MaintenanceType.Preventive, "Oil service", DateOnly.FromDateTime(DateTime.UtcNow), 125m, 2m, 3m));
            await contextA.SaveChangesAsync();
        }
        await using (var contextB = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_postgres.GetConnectionString()).UseSnakeCaseNamingConvention().Options,
            new TestClock(), tenantBContext, tenantBContext))
        {
            contextB.Vehicles.Add(vehicleB);
            contextB.Drivers.Add(driverB);
            await contextB.SaveChangesAsync();
            contextB.MaintenanceRecords.Add(new EthioFleet.Domain.Maintenance.MaintenanceRecord(tenantB, vehicleB,
                MaintenanceType.Preventive, "Other tenant service", DateOnly.FromDateTime(DateTime.UtcNow), 100m, 100m, 100m));
            await contextB.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), tenantA, "FinanceManager"));
        var from = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2));
        var to = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        var response = await client.GetAsync($"/api/v1/reports/fleet?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var reportJson = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(1, reportJson.RootElement.GetProperty("vehicleCosts").GetArrayLength());
        Assert.Equal(35m, reportJson.RootElement.GetProperty("costsByCurrency")[0].GetProperty("totalCost").GetDecimal());
        Assert.Equal(1, reportJson.RootElement.GetProperty("utilization").GetArrayLength());
        Assert.Equal(25m, reportJson.RootElement.GetProperty("utilization")[0].GetProperty("distanceKm").GetDecimal());

        var csv = await client.GetAsync($"/api/v1/reports/fleet/export.csv?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}");
        Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
        Assert.Equal("text/csv", csv.Content.Headers.ContentType?.MediaType);
        Assert.Contains("'=CMD()REPORT", await csv.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), tenantB, "FinanceManager"));
        using var otherTenantJson = JsonDocument.Parse(await (await client.GetAsync(
            $"/api/v1/reports/fleet?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}")).Content.ReadAsStringAsync());
        Assert.Single(otherTenantJson.RootElement.GetProperty("vehicleCosts").EnumerateArray());
        Assert.Equal(vehicleB.Id, otherTenantJson.RootElement.GetProperty("vehicleCosts")[0].GetProperty("vehicleId").GetGuid());
        Assert.Equal(200m, otherTenantJson.RootElement.GetProperty("vehicleCosts")[0].GetProperty("maintenanceCost").GetDecimal());
        Assert.DoesNotContain(otherTenantJson.RootElement.GetProperty("vehicleCosts").EnumerateArray(), item => item.GetProperty("vehicleId").GetGuid() == vehicleA.Id);
    }
    [Fact]
    public async Task NotificationEndpointsAreTenantScopedAndReminderGenerationIsIdempotent()
    {
        using var client = _factory!.CreateClient();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        await SeedOrganizationAsync(tenantA);
        await SeedOrganizationAsync(tenantB);
        var vehicleA = CreateTestVehicle($"NOTIFY-{Guid.NewGuid():N}"[..14]);
        var vehicleB = CreateTestVehicle($"NOTIFY-{Guid.NewGuid():N}"[..14]);
        var tenantAContext = CreateTenantContext(tenantA);
        var tenantBContext = CreateTenantContext(tenantB);
        await using (tenantAContext)
        {
            tenantAContext.Vehicles.Add(vehicleA);
            await tenantAContext.SaveChangesAsync();
            tenantAContext.VehicleDocuments.Add(new VehicleDocument(tenantA, vehicleA,
                VehicleDocumentType.Insurance, "Policy", "policy.pdf", "application/pdf",
                $"{tenantA:N}/{Guid.NewGuid():N}", 100, expiresOn: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5))));
            tenantAContext.MaintenanceSchedules.Add(new MaintenanceSchedule(tenantA, vehicleA,
                "Oil service", null, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)), null, 30, null));
            await tenantAContext.SaveChangesAsync();
        }
        await using (tenantBContext)
        {
            tenantBContext.Vehicles.Add(vehicleB);
            await tenantBContext.SaveChangesAsync();
            tenantBContext.MaintenanceSchedules.Add(new MaintenanceSchedule(tenantB, vehicleB,
                "Oil service", null, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)), null, 30, null));
            await tenantBContext.SaveChangesAsync();
        }

        var processor = _factory.Services.GetRequiredService<IFleetReminderProcessor>();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var firstCreated = await processor.GenerateDueRemindersAsync(today, CancellationToken.None);
        var repeatedCreated = await processor.GenerateDueRemindersAsync(today, CancellationToken.None);
        Assert.Equal(2, firstCreated);
        Assert.Equal(0, repeatedCreated);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), tenantA, "FleetManager"));
        var notificationsResponse = await client.GetAsync("/api/v1/notifications?unreadOnly=true");
        Assert.Equal(HttpStatusCode.OK, notificationsResponse.StatusCode);
        using var notificationsJson = JsonDocument.Parse(await notificationsResponse.Content.ReadAsStringAsync());
        Assert.Equal(2, notificationsJson.RootElement.GetProperty("totalCount").GetInt32());
        var notificationId = notificationsJson.RootElement.GetProperty("items")[0].GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent,
            (await client.PostAsync($"/api/v1/notifications/{notificationId}/read", null)).StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), tenantB, "FleetManager"));
        using var otherTenantJson = JsonDocument.Parse(await (await client.GetAsync("/api/v1/notifications"))
            .Content.ReadAsStringAsync());
        Assert.Equal(0, otherTenantJson.RootElement.GetProperty("totalCount").GetInt32());
    }
    [Fact]
    public async Task IncidentApiCreatesResolvesAndEnforcesTenantBoundaries()
    {
        using var client = _factory!.CreateClient();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        await SeedOrganizationAsync(tenantA);
        await SeedOrganizationAsync(tenantB);
        var vehicleA = CreateTestVehicle($"INC-{Guid.NewGuid():N}"[..12]);
        var vehicleB = CreateTestVehicle($"INC-{Guid.NewGuid():N}"[..12]);
        await using (var contextA = CreateTenantContext(tenantA))
        {
            contextA.Vehicles.Add(vehicleA);
            await contextA.SaveChangesAsync();
        }
        await using (var contextB = CreateTenantContext(tenantB))
        {
            contextB.Vehicles.Add(vehicleB);
            await contextB.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), tenantA, "CompanyOwner"));
        var response = await client.PostAsJsonAsync("/api/v1/incidents", new
        {
            vehicleId = vehicleA.Id,
            driverId = (Guid?)null,
            type = IncidentType.Accident,
            severity = IncidentSeverity.High,
            occurredAt = DateTimeOffset.UtcNow,
            location = "Bole Road",
            description = "Minor collision",
            estimatedCost = 400m,
            currencyCode = "ETB"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var incidentId = json.RootElement.GetProperty("id").GetGuid();

        var resolved = await client.PatchAsJsonAsync($"/api/v1/incidents/{incidentId}/status", new
        {
            status = IncidentStatus.Resolved,
            resolutionNotes = "Panel repaired",
            actualCost = 350.25m
        });
        Assert.Equal(HttpStatusCode.OK, resolved.StatusCode);
        using var resolvedJson = JsonDocument.Parse(await resolved.Content.ReadAsStringAsync());
        Assert.Equal(350.25m, resolvedJson.RootElement.GetProperty("actualCost").GetDecimal());

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), tenantB, "FleetManager"));
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.GetAsync($"/api/v1/incidents/{incidentId}")).StatusCode);
        using var otherTenant = JsonDocument.Parse(await (await client.GetAsync("/api/v1/incidents"))
            .Content.ReadAsStringAsync());
        Assert.Equal(0, otherTenant.RootElement.GetProperty("totalCount").GetInt32());
    }
    [Fact]
    public async Task InspectionApiSnapshotsChecklistAndReportsCriticalFailuresPerTenant()
    {
        using var client = _factory!.CreateClient();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        await SeedOrganizationAsync(tenantA);
        await SeedOrganizationAsync(tenantB);
        var vehicleA = CreateTestVehicle($"INSP-{Guid.NewGuid():N}"[..12]);
        var vehicleB = CreateTestVehicle($"INSP-{Guid.NewGuid():N}"[..12]);
        await using (var tenantAContext = CreateTenantContext(tenantA))
        {
            tenantAContext.Vehicles.Add(vehicleA);
            await tenantAContext.SaveChangesAsync();
        }
        await using (var tenantBContext = CreateTenantContext(tenantB))
        {
            tenantBContext.Vehicles.Add(vehicleB);
            await tenantBContext.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), tenantA, "Driver"));
        var created = await client.PostAsJsonAsync("/api/v1/inspections", new
        {
            vehicleId = vehicleA.Id,
            odometer = 100m,
            checklistVersion = "v1",
            checklistItems = new[]
            {
                new { key = "tires", label = "Tires", isCritical = false },
                new { key = "brakes", label = "Brakes", isCritical = true }
            },
            notes = "Driver walkaround"
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var inspectionId = createdJson.RootElement.GetProperty("id").GetGuid();

        var completed = await client.PostAsJsonAsync($"/api/v1/inspections/{inspectionId}/complete", new
        {
            responses = new[]
            {
                new { key = "tires", result = InspectionResult.Pass, notes = (string?)null },
                new { key = "brakes", result = InspectionResult.Fail, notes = (string?)"Brake warning light" }
            }
        });
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        using var completedJson = JsonDocument.Parse(await completed.Content.ReadAsStringAsync());
        Assert.Equal((int)InspectionStatus.Failed, completedJson.RootElement.GetProperty("status").GetInt32());
        Assert.True(completedJson.RootElement.GetProperty("requiresVehicleOutOfService").GetBoolean());

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), tenantB, "MaintenanceManager"));
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.GetAsync($"/api/v1/inspections/{inspectionId}")).StatusCode);
        using var otherTenantList = JsonDocument.Parse(await (await client.GetAsync("/api/v1/inspections"))
            .Content.ReadAsStringAsync());
        Assert.Equal(0, otherTenantList.RootElement.GetProperty("totalCount").GetInt32());
    }
    [Fact]
    public async Task VehicleDocumentsUsePrivateStorageAndEnforceTenantAccess()
    {
        using var client = _factory!.CreateClient();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        await SeedOrganizationAsync(tenantA);
        await SeedOrganizationAsync(tenantB);
        var vehicleA = CreateTestVehicle($"DOC-{Guid.NewGuid():N}"[..12]);
        var vehicleB = CreateTestVehicle($"DOC-{Guid.NewGuid():N}"[..12]);
        await using (var contextA = CreateTenantContext(tenantA))
        {
            contextA.Vehicles.Add(vehicleA);
            await contextA.SaveChangesAsync();
        }
        await using (var contextB = CreateTenantContext(tenantB))
        {
            contextB.Vehicles.Add(vehicleB);
            await contextB.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), tenantA, "CompanyOwner"));
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(vehicleA.Id.ToString()), "VehicleId");
        form.Add(new StringContent(((int)VehicleDocumentType.Insurance).ToString()), "Type");
        form.Add(new StringContent("Commercial insurance policy"), "Name");
        form.Add(new StringContent(DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd")), "IssuedOn");
        form.Add(new StringContent(DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(6)).ToString("yyyy-MM-dd")), "ExpiresOn");
        var file = new ByteArrayContent("private-test-document"u8.ToArray());
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/pdf");
        form.Add(file, "File", "policy.pdf");
        var upload = await client.PostAsync("/api/v1/vehicle-documents", form);
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        using var uploadedJson = JsonDocument.Parse(await upload.Content.ReadAsStringAsync());
        var documentId = uploadedJson.RootElement.GetProperty("id").GetGuid();
        Assert.False(uploadedJson.RootElement.TryGetProperty("storageKey", out _));

        var download = await client.GetAsync($"/api/v1/vehicle-documents/{documentId}/content");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("private-test-document", await download.Content.ReadAsStringAsync());

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), tenantB, "FleetManager"));
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.GetAsync($"/api/v1/vehicle-documents/{documentId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.GetAsync($"/api/v1/vehicle-documents/{documentId}/content")).StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), tenantA, "CompanyOwner"));
        Assert.Equal(HttpStatusCode.NoContent,
            (await client.DeleteAsync($"/api/v1/vehicle-documents/{documentId}")).StatusCode);
    }

    private AppDbContext CreateTenantContext(Guid organizationId)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_postgres.GetConnectionString())
            .UseSnakeCaseNamingConvention()
            .Options;
        var tenant = new TestTenantContext(organizationId);
        return new AppDbContext(options, new TestClock(), tenant, tenant);
    }
    [Fact]
    public async Task FuelApiCalculatesCostAndEnforcesTenantAndOdometerRules()
    {
        using var client = _factory!.CreateClient();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        await SeedOrganizationAsync(tenantA);
        await SeedOrganizationAsync(tenantB);
        var vehicle = CreateTestVehicle($"FUEL-{Guid.NewGuid():N}"[..12]);
        var driver = CreateTestDriver($"fuel-{Guid.NewGuid():N}@example.test", $"FUEL-LIC-{Guid.NewGuid():N}"[..18]);
        var tenant = new TestTenantContext(tenantA);
        await using (var context = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_postgres.GetConnectionString()).UseSnakeCaseNamingConvention().Options,
            new TestClock(), tenant, tenant))
        {
            context.Vehicles.Add(vehicle);
            context.Drivers.Add(driver);
            await context.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), tenantA, "CompanyOwner"));
        var create = await client.PostAsJsonAsync("/api/v1/fuel-records", new
        {
            vehicleId = vehicle.Id,
            driverId = driver.Id,
            tripId = (Guid?)null,
            occurredAt = DateTimeOffset.UtcNow,
            quantityLiters = 12.5m,
            unitPrice = 2.35m,
            odometer = 100m,
            station = "Test Station",
            currencyCode = "ETB"
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var createdJson = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        var recordId = createdJson.RootElement.GetProperty("id").GetGuid();
        Assert.Equal(29.38m, createdJson.RootElement.GetProperty("totalCost").GetDecimal());
        Assert.Equal(tenantA, createdJson.RootElement.GetProperty("organizationId").GetGuid());

        var invalidOdometer = await client.PostAsJsonAsync("/api/v1/fuel-records", new
        {
            vehicleId = vehicle.Id,
            driverId = driver.Id,
            occurredAt = DateTimeOffset.UtcNow,
            quantityLiters = 1m,
            unitPrice = 2m,
            odometer = 99m
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidOdometer.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), tenantB, "FleetManager"));
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.GetAsync($"/api/v1/fuel-records/{recordId}")).StatusCode);
        var list = await client.GetAsync("/api/v1/fuel-records");
        using var listJson = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        Assert.Equal(0, listJson.RootElement.GetProperty("totalCount").GetInt32());
    }
    [Fact]
    public async Task MaintenanceApiPersistsRecordsAndFiltersDueSchedulesByTenant()
    {
        using var client = _factory!.CreateClient();
        var organizationA = Guid.NewGuid();
        var organizationB = Guid.NewGuid();
        await SeedOrganizationAsync(organizationA);
        await SeedOrganizationAsync(organizationB);
        var vehicleA = CreateTestVehicle($"MAINT-{Guid.NewGuid():N}"[..12]);
        var vehicleB = CreateTestVehicle($"MAINT-{Guid.NewGuid():N}"[..12]);
        await using (var contextA = CreateTenantContext(organizationA))
        {
            contextA.Vehicles.Add(vehicleA);
            await contextA.SaveChangesAsync();
        }
        await using (var contextB = CreateTenantContext(organizationB))
        {
            contextB.Vehicles.Add(vehicleB);
            await contextB.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), organizationA, "CompanyOwner"));
        var recordResponse = await client.PostAsJsonAsync("/api/v1/maintenance/records", new
        {
            vehicleId = vehicleA.Id,
            type = MaintenanceType.Preventive,
            description = "Oil and filter service",
            performedOn = DateOnly.FromDateTime(DateTime.UtcNow),
            odometer = 100m,
            laborCost = 120.50m,
            partsCost = 300.25m,
            currencyCode = "ETB"
        });
        Assert.Equal(HttpStatusCode.Created, recordResponse.StatusCode);
        using var recordJson = JsonDocument.Parse(await recordResponse.Content.ReadAsStringAsync());
        Assert.Equal(420.75m, recordJson.RootElement.GetProperty("totalCost").GetDecimal());

        var scheduleResponse = await client.PostAsJsonAsync("/api/v1/maintenance/schedules", new
        {
            vehicleId = vehicleA.Id,
            name = "Oil service",
            description = "Every 30 days or 500 km",
            nextDueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)),
            nextDueMileage = (decimal?)null,
            intervalDays = 30,
            intervalMileage = (decimal?)500m
        });
        Assert.Equal(HttpStatusCode.Created, scheduleResponse.StatusCode);
        var dueSchedules = await client.GetAsync("/api/v1/maintenance/schedules?dueOnly=true");
        Assert.Equal(HttpStatusCode.OK, dueSchedules.StatusCode);
        using var dueJson = JsonDocument.Parse(await dueSchedules.Content.ReadAsStringAsync());
        Assert.Equal(1, dueJson.RootElement.GetProperty("totalCount").GetInt32());

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), organizationB, "MaintenanceManager"));
        using var otherTenantJson = JsonDocument.Parse(await (await client.GetAsync(
            "/api/v1/maintenance/records")).Content.ReadAsStringAsync());
        Assert.Equal(0, otherTenantJson.RootElement.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task TripFlowStartsCompletesAndUpdatesVehicleOdometer()
    {
        using var client = _factory!.CreateClient();
        var organizationId = Guid.NewGuid();
        await SeedOrganizationAsync(organizationId);
        var (vehicle, driver) = await SeedTripResourcesAsync(organizationId);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), organizationId, "CompanyOwner"));

        var create = await client.PostAsJsonAsync("/api/v1/trips", new
        {
            vehicleId = vehicle.Id,
            driverId = driver.Id,
            origin = "Addis Ababa",
            destination = "Adama",
            purpose = "Delivery",
            plannedStart = DateTimeOffset.UtcNow.AddMinutes(-1),
            startMileage = 100m,
            notes = "Morning route"
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var createJson = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        var tripId = createJson.RootElement.GetProperty("id").GetGuid();

        var started = await client.PostAsync($"/api/v1/trips/{tripId}/start", null);
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        var completed = await client.PostAsJsonAsync($"/api/v1/trips/{tripId}/complete", new
        {
            actualEnd = DateTimeOffset.UtcNow.AddMinutes(10),
            endMileage = 135.5m
        });
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        using var completedJson = JsonDocument.Parse(await completed.Content.ReadAsStringAsync());
        Assert.Equal((int)TripStatus.Completed, completedJson.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(35.5m, completedJson.RootElement.GetProperty("distanceKm").GetDecimal());

        var verifyTenant = new TestTenantContext(organizationId);
        await using var verifyContext = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_postgres.GetConnectionString()).UseSnakeCaseNamingConvention().Options,
            new TestClock(), verifyTenant, verifyTenant);
        Assert.Equal(135.5m, await verifyContext.Vehicles.Where(item => item.Id == vehicle.Id)
            .Select(item => item.CurrentMileage).SingleAsync());    }

    [Fact]
    public async Task TripRejectsInvalidOdometerAndIsHiddenFromOtherTenant()
    {
        using var client = _factory!.CreateClient();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        await SeedOrganizationAsync(tenantA);
        await SeedOrganizationAsync(tenantB);
        var (vehicle, driver) = await SeedTripResourcesAsync(tenantA);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), tenantA, "CompanyOwner"));
        var create = await client.PostAsJsonAsync("/api/v1/trips", new
        {
            vehicleId = vehicle.Id,
            driverId = driver.Id,
            origin = "Origin",
            destination = "Destination",
            purpose = "Test",
            plannedStart = DateTimeOffset.UtcNow.AddMinutes(-1),
            startMileage = 100m
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var json = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        var tripId = json.RootElement.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/v1/trips/{tripId}/start", null)).StatusCode);
        var invalidCompletion = await client.PostAsJsonAsync($"/api/v1/trips/{tripId}/complete", new
        {
            actualEnd = DateTimeOffset.UtcNow.AddMinutes(1),
            endMileage = 49m
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidCompletion.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), tenantB, "FleetManager"));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/trips/{tripId}")).StatusCode);
    }

    private async Task<(Vehicle Vehicle, Driver Driver)> SeedTripResourcesAsync(Guid organizationId)
    {
        var vehicle = CreateTestVehicle($"TRIP-{Guid.NewGuid():N}"[..12]);
        var driver = CreateTestDriver($"{Guid.NewGuid():N}@example.test", $"LIC-{Guid.NewGuid():N}"[..16]);
        var tenant = new TestTenantContext(organizationId);
        await using var context = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_postgres.GetConnectionString()).UseSnakeCaseNamingConvention().Options,
            new TestClock(), tenant, tenant);
        context.Vehicles.Add(vehicle);
        context.Drivers.Add(driver);
        await context.SaveChangesAsync();
        context.VehicleAssignments.Add(new VehicleAssignment(organizationId, vehicle, driver, DateTimeOffset.UtcNow));
        await context.SaveChangesAsync();
        return (vehicle, driver);
    }

    [Fact]
    public async Task VehicleAssignmentPersistsHistoryAndEnforcesSingleActiveAssignment()
    {
        using var client = _factory!.CreateClient();
        var organizationId = Guid.NewGuid();
        await SeedOrganizationAsync(organizationId);
        var vehicle = CreateTestVehicle("ASSIGN-1");
        var driver = CreateTestDriver("assign-one@example.test", "LICENSE-ASSIGN-1");
        await using (var seedContext = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_postgres.GetConnectionString()).UseSnakeCaseNamingConvention().Options,
            new TestClock(), new TestTenantContext(organizationId), new TestTenantContext(organizationId)))
        {
            seedContext.Vehicles.Add(vehicle);
            seedContext.Drivers.Add(driver);
            await seedContext.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), organizationId, "CompanyOwner"));
        var assignmentResponse = await client.PostAsJsonAsync($"/api/v1/vehicles/{vehicle.Id}/assignment", new
        {
            vehicleId = vehicle.Id,
            driverId = driver.Id,
            notes = "Day shift"
        });
        Assert.Equal(HttpStatusCode.Created, assignmentResponse.StatusCode);
        using var assignmentJson = JsonDocument.Parse(await assignmentResponse.Content.ReadAsStringAsync());
        var assignmentId = assignmentJson.RootElement.GetProperty("id").GetGuid();
        Assert.True(assignmentJson.RootElement.GetProperty("isActive").GetBoolean());

        var anotherVehicle = CreateTestVehicle("ASSIGN-2");
        await using (var seedVehicleContext = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_postgres.GetConnectionString()).UseSnakeCaseNamingConvention().Options,
            new TestClock(), new TestTenantContext(organizationId), new TestTenantContext(organizationId)))
        {
            seedVehicleContext.Vehicles.Add(anotherVehicle);
            await seedVehicleContext.SaveChangesAsync();
        }
        var driverAlreadyAssigned = await client.PostAsJsonAsync($"/api/v1/vehicles/{anotherVehicle.Id}/assignment", new
        {
            vehicleId = anotherVehicle.Id,
            driverId = driver.Id
        });
        Assert.Equal(HttpStatusCode.Conflict, driverAlreadyAssigned.StatusCode);

        var unassigned = await client.DeleteAsync($"/api/v1/vehicles/{vehicle.Id}/assignment");
        Assert.Equal(HttpStatusCode.OK, unassigned.StatusCode);
        using var unassignedJson = JsonDocument.Parse(await unassigned.Content.ReadAsStringAsync());
        Assert.False(unassignedJson.RootElement.GetProperty("isActive").GetBoolean());
        Assert.True(unassignedJson.RootElement.GetProperty("unassignedAt").GetDateTimeOffset() >=
            unassignedJson.RootElement.GetProperty("assignedAt").GetDateTimeOffset());

        var activeForVehicle = await client.GetAsync($"/api/v1/vehicles/{vehicle.Id}/assignment");
        Assert.Equal(HttpStatusCode.NotFound, activeForVehicle.StatusCode);
        await using var verifyScope = _factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var history = await verifyDb.VehicleAssignments.IgnoreQueryFilters()
            .SingleAsync(item => item.Id == assignmentId);
        Assert.False(history.IsActive);
    }

    [Fact]
    public async Task AssignmentCannotReferenceResourcesFromAnotherOrganization()
    {
        using var client = _factory!.CreateClient();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        await SeedOrganizationAsync(tenantA);
        await SeedOrganizationAsync(tenantB);
        var vehicleA = CreateTestVehicle("CROSS-A");
        await using (var tenantAContext = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_postgres.GetConnectionString()).UseSnakeCaseNamingConvention().Options,
            new TestClock(), new TestTenantContext(tenantA), new TestTenantContext(tenantA)))
        {
            tenantAContext.Vehicles.Add(vehicleA);
            await tenantAContext.SaveChangesAsync();
        }

        var driverB = CreateTestDriver("cross-b@example.test", "CROSS-B-LICENSE");
        await using (var tenantBContext = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_postgres.GetConnectionString()).UseSnakeCaseNamingConvention().Options,
            new TestClock(), new TestTenantContext(tenantB), new TestTenantContext(tenantB)))
        {
            tenantBContext.Drivers.Add(driverB);
            await tenantBContext.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), tenantA, "CompanyOwner"));
        var response = await client.PostAsJsonAsync($"/api/v1/vehicles/{vehicleA.Id}/assignment", new
        {
            vehicleId = vehicleA.Id,
            driverId = driverB.Id
        });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await Assert.ThrowsAsync<DomainException>(() => Task.Run(() => new VehicleAssignment(
            tenantA, vehicleA, driverB, DateTimeOffset.UtcNow)));
    }

    [Fact]
    public async Task DriverApiSupportsTenantScopedCrudAndLicenseExpiry()
    {
        using var client = _factory!.CreateClient();
        var organizationId = Guid.NewGuid();
        await SeedOrganizationAsync(organizationId);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), organizationId, "CompanyOwner"));

        var response = await client.PostAsJsonAsync("/api/v1/drivers", new
        {
            fullName = "Hana Bekele",
            email = "hana@example.test",
            phoneNumber = "+251911123456",
            licenseNumber = "ab-1234",
            licenseCategory = "B",
            licenseExpiryDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)),
            emergencyContactName = "Abel Bekele",
            emergencyContactPhone = "+251922123456"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var driverId = json.RootElement.GetProperty("id").GetGuid();
        Assert.Equal(organizationId, json.RootElement.GetProperty("organizationId").GetGuid());
        Assert.Equal("AB-1234", json.RootElement.GetProperty("licenseNumber").GetString());

        var list = await client.GetAsync("/api/v1/drivers?search=hana");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        using var listJson = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        Assert.Equal(1, listJson.RootElement.GetProperty("totalCount").GetInt32());

        var excessiveSearch = await client.GetAsync($"/api/v1/drivers?search={new string('a', 101)}");
        Assert.Equal(HttpStatusCode.BadRequest, excessiveSearch.StatusCode);

        var missing = await client.GetAsync($"/api/v1/drivers/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("application/problem+json", missing.Content.Headers.ContentType?.MediaType);

        var inactive = await client.PatchAsJsonAsync($"/api/v1/drivers/{driverId}/status", new
        {
            status = DriverStatus.Inactive
        });
        Assert.Equal(HttpStatusCode.OK, inactive.StatusCode);
        var deleted = await client.DeleteAsync($"/api/v1/drivers/{driverId}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/drivers/{driverId}")).StatusCode);
    }

    [Fact]
    public async Task DriverApiRejectsDuplicateTenantLicenseAndIsolatesRecords()
    {
        using var client = _factory!.CreateClient();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        await SeedOrganizationAsync(tenantA);
        await SeedOrganizationAsync(tenantB);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), tenantA, "CompanyOwner"));

        var create = new
        {
            fullName = "Driver One",
            email = "driver.one@example.test",
            phoneNumber = "+251911000001",
            licenseNumber = "LIC-12345",
            licenseCategory = "B",
            licenseExpiryDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(1))
        };
        var created = await client.PostAsJsonAsync("/api/v1/drivers", create);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var driverId = createdJson.RootElement.GetProperty("id").GetGuid();

        var duplicateLicense = await client.PostAsJsonAsync("/api/v1/drivers", create with
        {
            fullName = "Driver Two",
            email = "driver.two@example.test",
            phoneNumber = "+251911000002"
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicateLicense.StatusCode);
        Assert.Equal("application/problem+json", duplicateLicense.Content.Headers.ContentType?.MediaType);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), tenantA, "FleetManager"));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/v1/drivers", create with
        {
            fullName = "Driver Three",
            email = "driver.three@example.test",
            phoneNumber = "+251911000003",
            licenseNumber = "LIC-67890"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PatchAsJsonAsync($"/api/v1/drivers/{driverId}/status", new
        {
            status = DriverStatus.Inactive
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync($"/api/v1/drivers/{driverId}")).StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), tenantB, "FleetManager"));
        Assert.Equal(0, JsonDocument.Parse(await (await client.GetAsync("/api/v1/drivers")).Content.ReadAsStringAsync())
            .RootElement.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task VehicleApiSupportsCreateListGetUpdateStatusDeleteWithinTenant()
    {
        using var client = _factory!.CreateClient();
        var organizationId = Guid.NewGuid();
        await SeedOrganizationAsync(organizationId);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), organizationId, "CompanyOwner"));

        var createdResponse = await client.PostAsJsonAsync("/api/v1/vehicles", new
        {
            plateNumber = "ab-555 xy",
            make = "Toyota",
            model = "Hilux",
            year = 2022,
            type = VehicleType.Pickup,
            fuelType = FuelType.Diesel,
            currentMileage = 12345.5m,
            vin = "1HGCM82633A004352",
            currencyCode = "ETB"
        });
        Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
        using var createdJson = JsonDocument.Parse(await createdResponse.Content.ReadAsStringAsync());
        var vehicleId = createdJson.RootElement.GetProperty("id").GetGuid();
        Assert.Equal(organizationId, createdJson.RootElement.GetProperty("organizationId").GetGuid());
        Assert.Equal("AB-555 XY", createdJson.RootElement.GetProperty("plateNumber").GetString());

        var duplicateResponse = await client.PostAsJsonAsync("/api/v1/vehicles", new
        {
            plateNumber = "AB555XY",
            make = "Toyota",
            model = "Duplicate",
            year = 2022,
            type = VehicleType.Pickup,
            fuelType = FuelType.Diesel,
            currentMileage = 0m
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);

        var listResponse = await client.GetAsync("/api/v1/vehicles?page=1&pageSize=10");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        using var listJson = JsonDocument.Parse(await listResponse.Content.ReadAsStringAsync());
        Assert.Equal(1, listJson.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Equal(organizationId, listJson.RootElement.GetProperty("items")[0].GetProperty("organizationId").GetGuid());

        var updateResponse = await client.PutAsJsonAsync($"/api/v1/vehicles/{vehicleId}", new
        {
            plateNumber = "ab-555 xy",
            make = "Toyota",
            model = "Hilux SR5",
            year = 2022,
            type = VehicleType.Pickup,
            fuelType = FuelType.Diesel,
            vin = "1HGCM82633A004352",
            purchaseDate = (DateOnly?)null
        });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var statusResponse = await client.PatchAsJsonAsync($"/api/v1/vehicles/{vehicleId}/status", new
        {
            status = VehicleStatus.Maintenance
        });
        Assert.Equal(HttpStatusCode.OK, statusResponse.StatusCode);
        using var statusJson = JsonDocument.Parse(await statusResponse.Content.ReadAsStringAsync());
        Assert.Equal((int)VehicleStatus.Maintenance, statusJson.RootElement.GetProperty("status").GetInt32());

        var deleteResponse = await client.DeleteAsync($"/api/v1/vehicles/{vehicleId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/vehicles/{vehicleId}")).StatusCode);
    }

    [Fact]
    public async Task VehicleApiEnforcesTenantIsolationAndCompanyOwnerWritePolicy()
    {
        using var client = _factory!.CreateClient();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        await SeedOrganizationAsync(tenantA);
        await SeedOrganizationAsync(tenantB);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), tenantA, "CompanyOwner"));

        var createdResponse = await client.PostAsJsonAsync("/api/v1/vehicles", new
        {
            plateNumber = "TENANT-A-1",
            make = "Toyota",
            model = "Hilux",
            year = 2020,
            type = VehicleType.Pickup,
            fuelType = FuelType.Diesel,
            currentMileage = 0m
        });
        Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
        using var createdJson = JsonDocument.Parse(await createdResponse.Content.ReadAsStringAsync());
        var vehicleId = createdJson.RootElement.GetProperty("id").GetGuid();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), tenantB, "FleetManager"));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/vehicles/{vehicleId}")).StatusCode);
        var forbiddenCreate = await client.PostAsJsonAsync("/api/v1/vehicles", new
        {
            plateNumber = "TENANT-B-1",
            make = "Toyota",
            model = "Hilux",
            year = 2020,
            type = VehicleType.Pickup,
            fuelType = FuelType.Diesel,
            currentMileage = 0m
        });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCreate.StatusCode);
    }

    [Fact]
    public async Task RegistrationLoginRefreshRotationAndLogoutWork()
    {
        using var client = _factory!.CreateClient();
        var email = $"{Guid.NewGuid():N}@example.test";
        var registration = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email,
            userName = "fleet-owner",
            password = "ValidPass123!Secure",
            organizationName = "Auth Integration Test"
        });
        Assert.Equal(HttpStatusCode.Accepted, registration.StatusCode);
        var confirmationEmail = Assert.Single(_emailSender.Messages, m => m.Subject.Contains("Confirm your EthioFleet account"));
        Assert.Equal(2, _emailSender.Messages.Count);
        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email,
            userName = "another-name",
            password = "ValidPass123!Secure",
            organizationName = "Different Organization"
        })).StatusCode);
        Assert.Equal(2, _emailSender.Messages.Count);

        var unconfirmedLogin = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { email, password = "ValidPass123!Secure" });
        Assert.Equal(HttpStatusCode.Unauthorized, unconfirmedLogin.StatusCode);

        var confirmation = await client.PostAsJsonAsync("/api/v1/auth/confirm-email", new
        {
            email,
            token = GetEmailToken(confirmationEmail)
        });
        Assert.Equal(HttpStatusCode.NoContent, confirmation.StatusCode);
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "ValidPass123!Secure" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var loginJson = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var accessToken = loginJson.RootElement.GetProperty("tokens").GetProperty("accessToken").GetString()!;
        var firstRefresh = loginJson.RootElement.GetProperty("tokens").GetProperty("refreshToken").GetString()!;
        Assert.Contains("CompanyAdministrator",
            loginJson.RootElement.GetProperty("user").GetProperty("roles").EnumerateArray().Select(role => role.GetString()));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/vehicles")).StatusCode);

        var concurrentA = client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = firstRefresh });
        var concurrentB = client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = firstRefresh });
        var concurrentResponses = await Task.WhenAll(concurrentA, concurrentB);
        Assert.Single(concurrentResponses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(concurrentResponses, response => response.StatusCode == HttpStatusCode.Unauthorized);

        var rotated = concurrentResponses.Single(response => response.StatusCode == HttpStatusCode.OK);
        using var rotatedJson = JsonDocument.Parse(await rotated.Content.ReadAsStringAsync());
        var secondRefresh = rotatedJson.RootElement.GetProperty("tokens").GetProperty("refreshToken").GetString()!;
        Assert.NotEqual(firstRefresh, secondRefresh);

        var replay = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = firstRefresh });
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        var revokedSession = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = secondRefresh });
        Assert.Equal(HttpStatusCode.Unauthorized, revokedSession.StatusCode);
    }

    [Fact]
    public async Task PasswordResetRevokesSessionsAndEmailDeliveryFailureIsExplicit()
    {
        using var client = _factory!.CreateClient();
        var email = $"{Guid.NewGuid():N}@example.test";
        var registration = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email,
            userName = "password-reset-owner",
            password = "ValidPass123!Secure",
            organizationName = "Password Reset Integration Test"
        });
        Assert.Equal(HttpStatusCode.Accepted, registration.StatusCode);
        var confirmationEmail = Assert.Single(_emailSender.Messages, m => m.Subject.Contains("Confirm your EthioFleet account"));
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/v1/auth/confirm-email", new
        {
            email,
            token = GetEmailToken(confirmationEmail)
        })).StatusCode);

        var beforeReset = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "ValidPass123!Secure" });
        using var beforeResetJson = JsonDocument.Parse(await beforeReset.Content.ReadAsStringAsync());
        var beforeResetRefresh = beforeResetJson.RootElement.GetProperty("tokens").GetProperty("refreshToken").GetString()!;
        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsJsonAsync("/api/v1/auth/password-reset/request",
            new { email })).StatusCode);
        var resetEmail = _emailSender.Messages.Last();
        Assert.Contains("Reset your EthioFleet password", resetEmail.Subject);
        var reset = await client.PostAsJsonAsync("/api/v1/auth/password-reset/confirm", new
        {
            email,
            token = GetEmailToken(resetEmail),
            newPassword = "AnotherPass123!Secure"
        });
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = beforeResetRefresh })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "ValidPass123!Secure" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "AnotherPass123!Secure" })).StatusCode);

        var organizationsBefore = await ReadOrganizationCountAsync();
        _emailSender.FailSend = true;
        var failedDeliveryRegistration = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = $"{Guid.NewGuid():N}@example.test",
            userName = "delivery-failure-owner",
            password = "ValidPass123!Secure",
            organizationName = "Email Delivery Failure"
        });
        Assert.Equal(HttpStatusCode.InternalServerError, failedDeliveryRegistration.StatusCode);
        Assert.Equal(organizationsBefore, await ReadOrganizationCountAsync());

        _emailSender.FailSend = false;
        _emailSender.IsConfigured = false;
        var unavailableRegistration = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = $"{Guid.NewGuid():N}@example.test",
            userName = "unavailable-owner",
            password = "ValidPass123!Secure",
            organizationName = "Email Not Configured"
        });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailableRegistration.StatusCode);
        Assert.Equal(organizationsBefore, await ReadOrganizationCountAsync());
    }

    private static string GetEmailToken(EmailMessage message) =>
        message.TextBody[(message.TextBody.IndexOf('\n') + 1)..].Trim();

    private async Task<int> ReadOrganizationCountAsync()
    {
        await using var scope = _factory!.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Organizations.CountAsync();
    }

    private sealed class RecordingEmailSender : IEmailSender
    {
        public bool IsConfigured { get; set; } = true;
        public bool FailSend { get; set; }
        public List<EmailMessage> Messages { get; } = [];

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (FailSend)
            {
                throw new InvalidOperationException("Test email provider failure.");
            }

            Messages.Add(message);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task OrganizationEndpointRequiresTenantClaimAndFleetRole()
    {
        using var client = _factory!.CreateClient();
        var organizationId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateTestToken(userId, null));
        var missingTenant = await client.GetAsync("/api/v1/organizations/current");
        Assert.Equal(HttpStatusCode.Forbidden, missingTenant.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateTestToken(userId, organizationId));
        var currentOrganization = await client.GetAsync("/api/v1/organizations/current");
        Assert.Equal(HttpStatusCode.OK, currentOrganization.StatusCode);
        using var currentJson = JsonDocument.Parse(await currentOrganization.Content.ReadAsStringAsync());
        Assert.Equal(organizationId, currentJson.RootElement.GetProperty("organizationId").GetGuid());

        var deniedFleet = await client.GetAsync("/api/v1/organizations/current/fleet");
        Assert.Equal(HttpStatusCode.Forbidden, deniedFleet.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(userId, organizationId, "FleetManager"));
        var fleetWorkspace = await client.GetAsync("/api/v1/organizations/current/fleet");
        Assert.Equal(HttpStatusCode.OK, fleetWorkspace.StatusCode);
    }

    private sealed class TestClock : EthioFleet.Application.Interfaces.IClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
    }

    private sealed class TestTenantContext(Guid organizationId) : EthioFleet.Application.Interfaces.ITenantContext, EthioFleet.Application.Interfaces.ICurrentUser
    {
        public Guid? OrganizationId { get; } = organizationId;
        public Guid? UserId => null;
        public string? Email => null;
        public bool IsSystemAdmin => false;
    }
    private static Vehicle CreateTestVehicle(string plate) => new(
        plate, "Toyota", "Hilux", 2022, VehicleType.Pickup, FuelType.Diesel, 100m);

    private static Driver CreateTestDriver(string email, string licenseNumber)
    {
        var driverId = Guid.NewGuid();
        var license = new DriverLicense(driverId, licenseNumber, "B", DateOnly.FromDateTime(DateTime.UtcNow.AddYears(1)));
        return new Driver(driverId, "Assignment Driver", email, "+251911000000", license);
    }

    private async Task SeedOrganizationAsync(Guid organizationId)
    {
        await using var scope = _factory!.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        dbContext.Organizations.Add(new EthioFleet.Domain.Organizations.Organization(
            $"Tenant {organizationId:N}"[..20], $"ORG{organizationId:N}"[..20],
            $"{organizationId:N}@example.test", string.Empty, string.Empty)
        {
            Id = organizationId
        });
        await dbContext.SaveChangesAsync();
    }

    private static string CreateTestToken(Guid userId, Guid? organizationId, string? role = null)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey));
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new(ClaimTypes.NameIdentifier, userId.ToString()),
            new(ClaimTypes.Email, "policy-test@example.test")
        };
        if (organizationId is Guid tenantId)
        {
            claims.Add(new Claim("organization_id", tenantId.ToString()));
        }
        if (role is not null)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var token = new JwtSecurityToken("EthioFleet.Tests", "EthioFleet.Tests.Api", claims,
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    [Fact]
    public async Task AuthenticatedEndpointRejectsMissingBearerToken()
    {
        using var client = _factory!.CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/logout", new { refreshToken = "invalid" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("OperationsManager", "/api/v1/vehicles", HttpStatusCode.OK)]
    [InlineData("OperationsManager", "/api/v1/maintenance/records", HttpStatusCode.OK)]
    [InlineData("Dispatcher", "/api/v1/trips", HttpStatusCode.OK)]
    [InlineData("Dispatcher", "/api/v1/vehicles", HttpStatusCode.Forbidden)]
    [InlineData("ReadOnlyAnalyst", "/api/v1/dashboard/fleet", HttpStatusCode.OK)]
    [InlineData("ReadOnlyAnalyst", "/api/v1/maintenance/records", HttpStatusCode.Forbidden)]
    [InlineData("ReadOnlyAnalyst", "/api/v1/inspections", HttpStatusCode.OK)]
    [InlineData("MaintenanceManager", "/api/v1/inspections", HttpStatusCode.OK)]
    [InlineData("Employee", "/api/v1/inspections", HttpStatusCode.Forbidden)]
    [InlineData("ReadOnlyAnalyst", "/api/v1/finance/summary", HttpStatusCode.OK)]
    [InlineData("Accountant", "/api/v1/finance/summary", HttpStatusCode.OK)]
    [InlineData("FinanceManager", "/api/v1/finance/summary", HttpStatusCode.OK)]
    [InlineData("ReadOnlyAnalyst", "/api/v1/reports/fleet?from=2026-01-01&to=2026-12-31", HttpStatusCode.Forbidden)]
    [InlineData("Employee", "/api/v1/dashboard/fleet", HttpStatusCode.Forbidden)]
    [InlineData("Driver", "/api/v1/trips", HttpStatusCode.Forbidden)]
    [InlineData("Accountant", "/api/v1/reports/fleet?from=2026-01-01&to=2026-12-31", HttpStatusCode.OK)]
    public async Task RoleMatrixEnforcesOperationBoundaries(string role, string path, HttpStatusCode expectedStatus)
    {
        var organizationId = Guid.NewGuid();
        await SeedOrganizationAsync(organizationId);
        using var client = _factory!.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateTestToken(Guid.NewGuid(), organizationId, role));

        var response = await client.GetAsync(path);
        Assert.Equal(expectedStatus, response.StatusCode);
    }
}
