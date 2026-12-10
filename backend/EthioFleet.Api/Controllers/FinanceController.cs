using Asp.Versioning;
using EthioFleet.Application.Authentication;
using EthioFleet.Application.Finance;
using EthioFleet.Domain.Finance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EthioFleet.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/finance")]
[Authorize(Policy = AuthorizationPolicies.FleetReadOnly)]
public sealed class FinanceController(IFinanceService financeService) : ControllerBase
{
    [HttpGet("summary")]
    [ProducesResponseType<FinanceSummaryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<FinanceSummaryResponse>> GetSummary(
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null,
        CancellationToken cancellationToken = default)
    {
        var effectiveTo = to ?? DateTimeOffset.UtcNow;
        var effectiveFrom = from ?? effectiveTo.AddDays(-30);
        if (effectiveFrom > effectiveTo)
        {
            return BadRequest(new { error = "'from' must be earlier than or equal to 'to'." });
        }
        return Ok(await financeService.GetSummaryAsync(effectiveFrom, effectiveTo, cancellationToken));
    }

    [HttpGet("expenses")]
    [ProducesResponseType<ExpensePage>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ExpensePage>> ListExpenses(
        [FromQuery] Guid? vehicleId = null,
        [FromQuery] ExpenseCategory? category = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await financeService.ListExpensesAsync(vehicleId, category, page, pageSize, cancellationToken));

    [HttpPost("expenses")]
    [Authorize(Policy = AuthorizationPolicies.FinanceManager)]
    [ProducesResponseType<ExpenseResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExpenseResponse>> CreateExpense(
        CreateExpenseRequest request,
        CancellationToken cancellationToken)
    {
        var result = await financeService.CreateExpenseAsync(request, cancellationToken);
        if (result.NotFound)
        {
            return NotFound(new { error = result.Error });
        }
        if (!result.Succeeded)
        {
            return BadRequest(new { error = result.Error });
        }
        return Created($"/api/v1/finance/expenses/{result.Expense!.Id}", result.Expense);
    }

    [HttpDelete("expenses/{id:guid}")]
    [Authorize(Policy = AuthorizationPolicies.FinanceManager)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteExpense(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await financeService.DeleteExpenseAsync(id, cancellationToken);
        return deleted ? NoContent() : NotFound();
    }

    [HttpGet("revenues")]
    [ProducesResponseType<RevenuePage>(StatusCodes.Status200OK)]
    public async Task<ActionResult<RevenuePage>> ListRevenues(
        [FromQuery] Guid? vehicleId = null,
        [FromQuery] RevenueSource? source = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await financeService.ListRevenuesAsync(vehicleId, source, page, pageSize, cancellationToken));

    [HttpPost("revenues")]
    [Authorize(Policy = AuthorizationPolicies.FinanceManager)]
    [ProducesResponseType<RevenueResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RevenueResponse>> CreateRevenue(
        CreateRevenueRequest request,
        CancellationToken cancellationToken)
    {
        var result = await financeService.CreateRevenueAsync(request, cancellationToken);
        if (result.NotFound)
        {
            return NotFound(new { error = result.Error });
        }
        if (!result.Succeeded)
        {
            return BadRequest(new { error = result.Error });
        }
        return Created($"/api/v1/finance/revenues/{result.Revenue!.Id}", result.Revenue);
    }

    [HttpDelete("revenues/{id:guid}")]
    [Authorize(Policy = AuthorizationPolicies.FinanceManager)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteRevenue(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await financeService.DeleteRevenueAsync(id, cancellationToken);
        return deleted ? NoContent() : NotFound();
    }
}
