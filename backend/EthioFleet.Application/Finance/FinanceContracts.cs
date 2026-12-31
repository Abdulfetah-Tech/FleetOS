using EthioFleet.Domain.Finance;

namespace EthioFleet.Application.Finance;

public sealed record CreateExpenseRequest(
    Guid? VehicleId,
    Guid? DriverId,
    Guid? TripId,
    ExpenseCategory Category,
    string Description,
    decimal Amount,
    DateTimeOffset IncurredOn,
    string CurrencyCode = "ETB",
    string? Vendor = null,
    string? Reference = null,
    string? Notes = null);

public sealed record ExpenseResponse(
    Guid Id,
    Guid OrganizationId,
    Guid? VehicleId,
    string? VehiclePlateNumber,
    Guid? DriverId,
    string? DriverName,
    Guid? TripId,
    ExpenseCategory Category,
    string Description,
    decimal Amount,
    string CurrencyCode,
    DateTimeOffset IncurredOn,
    string? Vendor,
    string? Reference,
    string? Notes);

public sealed record ExpensePage(IReadOnlyCollection<ExpenseResponse> Items, int Page, int PageSize, int TotalCount);

public sealed record ExpenseResult(bool Succeeded, ExpenseResponse? Expense, string? Error, bool NotFound = false)
{
    public static ExpenseResult Success(ExpenseResponse expense) => new(true, expense, null);
    public static ExpenseResult Failure(string error, bool notFound = false) => new(false, null, error, notFound);
}

public sealed record CreateRevenueRequest(
    Guid? VehicleId,
    Guid? TripId,
    RevenueSource Source,
    string Description,
    decimal Amount,
    DateTimeOffset ReceivedOn,
    string CurrencyCode = "ETB",
    string? CustomerName = null,
    string? InvoiceReference = null,
    string? Notes = null);

public sealed record RevenueResponse(
    Guid Id,
    Guid OrganizationId,
    Guid? VehicleId,
    string? VehiclePlateNumber,
    Guid? TripId,
    RevenueSource Source,
    string Description,
    decimal Amount,
    string CurrencyCode,
    DateTimeOffset ReceivedOn,
    string? CustomerName,
    string? InvoiceReference,
    string? Notes);

public sealed record RevenuePage(IReadOnlyCollection<RevenueResponse> Items, int Page, int PageSize, int TotalCount);

public sealed record RevenueResult(bool Succeeded, RevenueResponse? Revenue, string? Error, bool NotFound = false)
{
    public static RevenueResult Success(RevenueResponse revenue) => new(true, revenue, null);
    public static RevenueResult Failure(string error, bool notFound = false) => new(false, null, error, notFound);
}

public sealed record FinanceCurrencySummary(
    string CurrencyCode,
    decimal TotalRevenue,
    decimal TotalExpenses,
    decimal NetProfit);

public sealed record FinanceSummaryResponse(
    DateTimeOffset From,
    DateTimeOffset To,
    IReadOnlyCollection<FinanceCurrencySummary> ByCurrency);

public interface IFinanceService
{
    Task<ExpensePage> ListExpensesAsync(Guid? vehicleId, ExpenseCategory? category, int page, int pageSize, CancellationToken cancellationToken);
    Task<ExpenseResult> CreateExpenseAsync(CreateExpenseRequest request, CancellationToken cancellationToken);
    Task<bool> DeleteExpenseAsync(Guid expenseId, CancellationToken cancellationToken);
    Task<RevenuePage> ListRevenuesAsync(Guid? vehicleId, RevenueSource? source, int page, int pageSize, CancellationToken cancellationToken);
    Task<RevenueResult> CreateRevenueAsync(CreateRevenueRequest request, CancellationToken cancellationToken);
    Task<bool> DeleteRevenueAsync(Guid revenueId, CancellationToken cancellationToken);
    Task<FinanceSummaryResponse> GetSummaryAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken);
}
