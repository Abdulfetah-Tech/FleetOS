using EthioFleet.Application.Common;
using EthioFleet.Application.Finance;
using EthioFleet.Application.Interfaces;
using EthioFleet.Domain.Common;
using EthioFleet.Domain.Finance;
using EthioFleet.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EthioFleet.Infrastructure.Services;

public sealed class FinanceService(AppDbContext dbContext, ITenantContext tenantContext) : IFinanceService
{
    public async Task<ExpensePage> ListExpensesAsync(
        Guid? vehicleId,
        ExpenseCategory? category,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var window = PageWindow.Create(page, pageSize);
        IQueryable<Expense> query = dbContext.Expenses
            .AsNoTracking()
            .Include(item => item.Vehicle)
            .Include(item => item.Driver);

        if (vehicleId is Guid requestedVehicle)
        {
            query = query.Where(item => item.VehicleId == requestedVehicle);
        }
        if (category is ExpenseCategory requestedCategory)
        {
            query = query.Where(item => item.Category == requestedCategory);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(item => item.IncurredOn)
            .ThenBy(item => item.Id)
            .Skip(window.Offset)
            .Take(window.PageSize)
            .ToListAsync(cancellationToken);

        return new ExpensePage(items.Select(ToExpenseResponse).ToArray(), window.Page, window.PageSize, total);
    }

    public async Task<ExpenseResult> CreateExpenseAsync(CreateExpenseRequest request, CancellationToken cancellationToken)
    {
        if (tenantContext.OrganizationId is not Guid organizationId)
        {
            return ExpenseResult.Failure("Organization context is required.");
        }

        var vehicle = request.VehicleId is Guid vehicleId
            ? await dbContext.Vehicles.SingleOrDefaultAsync(item => item.Id == vehicleId, cancellationToken)
            : null;
        if (request.VehicleId.HasValue && vehicle is null)
        {
            return ExpenseResult.Failure("Vehicle was not found.", notFound: true);
        }

        var driver = request.DriverId is Guid driverId
            ? await dbContext.Drivers.SingleOrDefaultAsync(item => item.Id == driverId, cancellationToken)
            : null;
        if (request.DriverId.HasValue && driver is null)
        {
            return ExpenseResult.Failure("Driver was not found.", notFound: true);
        }

        var trip = request.TripId is Guid tripId
            ? await dbContext.Trips.SingleOrDefaultAsync(item => item.Id == tripId, cancellationToken)
            : null;
        if (request.TripId.HasValue && trip is null)
        {
            return ExpenseResult.Failure("Trip was not found.", notFound: true);
        }

        try
        {
            var expense = new Expense(
                organizationId,
                vehicle,
                driver,
                trip,
                request.Category,
                request.Description,
                request.Amount,
                request.IncurredOn,
                request.CurrencyCode,
                request.Vendor,
                request.Reference,
                request.Notes);

            dbContext.Expenses.Add(expense);
            await dbContext.SaveChangesAsync(cancellationToken);
            return ExpenseResult.Success(ToExpenseResponse(expense));
        }
        catch (DomainException ex)
        {
            return ExpenseResult.Failure(ex.Message);
        }
    }

    public async Task<bool> DeleteExpenseAsync(Guid expenseId, CancellationToken cancellationToken)
    {
        var expense = await dbContext.Expenses.SingleOrDefaultAsync(item => item.Id == expenseId, cancellationToken);
        if (expense is null)
        {
            return false;
        }
        dbContext.Expenses.Remove(expense);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<RevenuePage> ListRevenuesAsync(
        Guid? vehicleId,
        RevenueSource? source,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var window = PageWindow.Create(page, pageSize);
        IQueryable<Revenue> query = dbContext.Revenues
            .AsNoTracking()
            .Include(item => item.Vehicle);

        if (vehicleId is Guid requestedVehicle)
        {
            query = query.Where(item => item.VehicleId == requestedVehicle);
        }
        if (source is RevenueSource requestedSource)
        {
            query = query.Where(item => item.Source == requestedSource);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(item => item.ReceivedOn)
            .ThenBy(item => item.Id)
            .Skip(window.Offset)
            .Take(window.PageSize)
            .ToListAsync(cancellationToken);

        return new RevenuePage(items.Select(ToRevenueResponse).ToArray(), window.Page, window.PageSize, total);
    }

    public async Task<RevenueResult> CreateRevenueAsync(CreateRevenueRequest request, CancellationToken cancellationToken)
    {
        if (tenantContext.OrganizationId is not Guid organizationId)
        {
            return RevenueResult.Failure("Organization context is required.");
        }

        var vehicle = request.VehicleId is Guid vehicleId
            ? await dbContext.Vehicles.SingleOrDefaultAsync(item => item.Id == vehicleId, cancellationToken)
            : null;
        if (request.VehicleId.HasValue && vehicle is null)
        {
            return RevenueResult.Failure("Vehicle was not found.", notFound: true);
        }

        var trip = request.TripId is Guid tripId
            ? await dbContext.Trips.SingleOrDefaultAsync(item => item.Id == tripId, cancellationToken)
            : null;
        if (request.TripId.HasValue && trip is null)
        {
            return RevenueResult.Failure("Trip was not found.", notFound: true);
        }

        try
        {
            var revenue = new Revenue(
                organizationId,
                vehicle,
                trip,
                request.Source,
                request.Description,
                request.Amount,
                request.ReceivedOn,
                request.CurrencyCode,
                request.CustomerName,
                request.InvoiceReference,
                request.Notes);

            dbContext.Revenues.Add(revenue);
            await dbContext.SaveChangesAsync(cancellationToken);
            return RevenueResult.Success(ToRevenueResponse(revenue));
        }
        catch (DomainException ex)
        {
            return RevenueResult.Failure(ex.Message);
        }
    }

    public async Task<bool> DeleteRevenueAsync(Guid revenueId, CancellationToken cancellationToken)
    {
        var revenue = await dbContext.Revenues.SingleOrDefaultAsync(item => item.Id == revenueId, cancellationToken);
        if (revenue is null)
        {
            return false;
        }
        dbContext.Revenues.Remove(revenue);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<FinanceSummaryResponse> GetSummaryAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken)
    {
        var fromUtc = from.ToUniversalTime();
        var toUtc = to.ToUniversalTime();

        var revenueTotals = await dbContext.Revenues
            .AsNoTracking()
            .Where(item => item.ReceivedOn >= fromUtc && item.ReceivedOn <= toUtc)
            .GroupBy(item => item.CurrencyCode)
            .Select(group => new { CurrencyCode = group.Key, Total = group.Sum(item => item.Amount) })
            .ToListAsync(cancellationToken);

        var expenseTotals = await dbContext.Expenses
            .AsNoTracking()
            .Where(item => item.IncurredOn >= fromUtc && item.IncurredOn <= toUtc)
            .GroupBy(item => item.CurrencyCode)
            .Select(group => new { CurrencyCode = group.Key, Total = group.Sum(item => item.Amount) })
            .ToListAsync(cancellationToken);

        var fuelTotals = await dbContext.FuelRecords
            .AsNoTracking()
            .Where(item => item.OccurredAt >= fromUtc && item.OccurredAt <= toUtc)
            .GroupBy(item => item.CurrencyCode)
            .Select(group => new { CurrencyCode = group.Key, Total = group.Sum(item => item.TotalCost) })
            .ToListAsync(cancellationToken);

        var fromDate = DateOnly.FromDateTime(fromUtc.UtcDateTime);
        var toDate = DateOnly.FromDateTime(toUtc.UtcDateTime);
        var maintenanceTotals = await dbContext.MaintenanceRecords
            .AsNoTracking()
            .Where(item => item.PerformedOn >= fromDate && item.PerformedOn <= toDate)
            .GroupBy(item => item.CurrencyCode)
            .Select(group => new { CurrencyCode = group.Key, Total = group.Sum(item => item.TotalCost) })
            .ToListAsync(cancellationToken);

        var currencies = revenueTotals.Select(x => x.CurrencyCode)
            .Concat(expenseTotals.Select(x => x.CurrencyCode))
            .Concat(fuelTotals.Select(x => x.CurrencyCode))
            .Concat(maintenanceTotals.Select(x => x.CurrencyCode))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase);

        var summary = currencies.Select(currency =>
        {
            var rev = revenueTotals.FirstOrDefault(x => x.CurrencyCode == currency)?.Total ?? 0m;
            var exp = (expenseTotals.FirstOrDefault(x => x.CurrencyCode == currency)?.Total ?? 0m)
                + (fuelTotals.FirstOrDefault(x => x.CurrencyCode == currency)?.Total ?? 0m)
                + (maintenanceTotals.FirstOrDefault(x => x.CurrencyCode == currency)?.Total ?? 0m);
            return new FinanceCurrencySummary(currency, rev, exp, rev - exp);
        }).ToArray();

        return new FinanceSummaryResponse(fromUtc, toUtc, summary);
    }

    private static ExpenseResponse ToExpenseResponse(Expense expense) =>
        new(
            expense.Id,
            expense.OrganizationId,
            expense.VehicleId,
            expense.Vehicle?.PlateNumber,
            expense.DriverId,
            expense.Driver?.FullName,
            expense.TripId,
            expense.Category,
            expense.Description,
            expense.Amount,
            expense.CurrencyCode,
            expense.IncurredOn,
            string.IsNullOrEmpty(expense.Vendor) ? null : expense.Vendor,
            string.IsNullOrEmpty(expense.Reference) ? null : expense.Reference,
            string.IsNullOrEmpty(expense.Notes) ? null : expense.Notes);

    private static RevenueResponse ToRevenueResponse(Revenue revenue) =>
        new(
            revenue.Id,
            revenue.OrganizationId,
            revenue.VehicleId,
            revenue.Vehicle?.PlateNumber,
            revenue.TripId,
            revenue.Source,
            revenue.Description,
            revenue.Amount,
            revenue.CurrencyCode,
            revenue.ReceivedOn,
            string.IsNullOrEmpty(revenue.CustomerName) ? null : revenue.CustomerName,
            string.IsNullOrEmpty(revenue.InvoiceReference) ? null : revenue.InvoiceReference,
            string.IsNullOrEmpty(revenue.Notes) ? null : revenue.Notes);
}
