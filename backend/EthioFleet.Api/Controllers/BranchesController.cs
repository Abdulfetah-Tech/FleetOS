using System.ComponentModel.DataAnnotations;
using Asp.Versioning;
using EthioFleet.Application.Organizations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EthioFleet.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/branches")]
[Authorize(Policy = "FleetManager")]
public sealed class BranchesController(IBranchService branchService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<BranchPage>> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery, StringLength(100)] string? search = null,
        CancellationToken cancellationToken = default) =>
        Ok(await branchService.ListAsync(page, pageSize, search, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<BranchResponse>> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await branchService.GetAsync(id, cancellationToken);
        return result.Succeeded
            ? Ok(result.Branch)
            : Problem(statusCode: StatusCodes.Status404NotFound, title: "Branch not found", detail: result.Error);
    }

    [HttpPost]
    [Authorize(Policy = "CompanyOwner")]
    public async Task<ActionResult<BranchResponse>> Create(CreateBranchRequest request, CancellationToken cancellationToken)
    {
        var result = await branchService.CreateAsync(request, cancellationToken);
        if (!result.Succeeded)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "Branch conflict", detail: result.Error);
        }

        return CreatedAtAction(nameof(Get), new { id = result.Branch!.Id, version = "1.0" }, result.Branch);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = "CompanyOwner")]
    public async Task<ActionResult<BranchResponse>> Update(Guid id, UpdateBranchRequest request, CancellationToken cancellationToken)
    {
        var result = await branchService.UpdateAsync(id, request, cancellationToken);
        if (result.NotFound)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Branch not found", detail: result.Error);
        }
        if (!result.Succeeded)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "Branch conflict", detail: result.Error);
        }

        return Ok(result.Branch);
    }

    [HttpPatch("{id:guid}/status")]
    [Authorize(Policy = "CompanyOwner")]
    public async Task<ActionResult<BranchResponse>> ChangeStatus(Guid id, BranchStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await branchService.ChangeStatusAsync(id, request, cancellationToken);
        return result.Succeeded
            ? Ok(result.Branch)
            : Problem(statusCode: StatusCodes.Status404NotFound, title: "Branch not found", detail: result.Error);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "CompanyOwner")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await branchService.DeleteAsync(id, cancellationToken);
        return deleted
            ? NoContent()
            : Problem(statusCode: StatusCodes.Status404NotFound, title: "Branch not found", detail: "Branch was not found.");
    }
}
