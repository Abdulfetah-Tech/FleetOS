using EthioFleet.Application.Common;
using EthioFleet.Application.Organizations;
using EthioFleet.Domain.Organizations;
using EthioFleet.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EthioFleet.Infrastructure.Services;

public sealed class BranchService(AppDbContext dbContext) : IBranchService
{
    public async Task<BranchPage> ListAsync(int page, int pageSize, string? search, CancellationToken cancellationToken)
    {
        var window = PageWindow.Create(page, pageSize);
        var branches = dbContext.Branches.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            branches = branches.Where(branch =>
                EF.Functions.ILike(branch.Name, $"%{term}%") ||
                EF.Functions.ILike(branch.Code, $"%{term}%"));
        }

        var totalCount = await branches.CountAsync(cancellationToken);
        var items = await branches
            .OrderBy(branch => branch.Name)
            .ThenBy(branch => branch.Id)
            .Skip(window.Offset)
            .Take(window.PageSize)
            .Select(branch => ToResponse(branch))
            .ToListAsync(cancellationToken);

        return new BranchPage(items, window.Page, window.PageSize, totalCount);
    }

    public async Task<BranchResult> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var branch = await dbContext.Branches.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        return branch is null
            ? BranchResult.Failure("Branch was not found.", notFound: true)
            : BranchResult.Success(ToResponse(branch));
    }

    public async Task<BranchResult> CreateAsync(CreateBranchRequest request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await dbContext.Branches.AnyAsync(branch => branch.Code == code, cancellationToken))
        {
            return BranchResult.Failure("A branch with this code already exists.");
        }

        var branch = new Branch(request.Name, request.Code, request.Address);
        dbContext.Branches.Add(branch);
        await dbContext.SaveChangesAsync(cancellationToken);
        return BranchResult.Success(ToResponse(branch));
    }

    public async Task<BranchResult> UpdateAsync(Guid id, UpdateBranchRequest request, CancellationToken cancellationToken)
    {
        var branch = await dbContext.Branches.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (branch is null)
        {
            return BranchResult.Failure("Branch was not found.", notFound: true);
        }

        var code = request.Code.Trim().ToUpperInvariant();
        if (await dbContext.Branches.AnyAsync(item => item.Id != id && item.Code == code, cancellationToken))
        {
            return BranchResult.Failure("A branch with this code already exists.");
        }

        branch.Update(request.Name, request.Code, request.Address);
        await dbContext.SaveChangesAsync(cancellationToken);
        return BranchResult.Success(ToResponse(branch));
    }

    public async Task<BranchResult> ChangeStatusAsync(Guid id, BranchStatusRequest request, CancellationToken cancellationToken)
    {
        var branch = await dbContext.Branches.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (branch is null)
        {
            return BranchResult.Failure("Branch was not found.", notFound: true);
        }

        if (request.IsActive)
        {
            branch.Activate();
        }
        else
        {
            branch.Deactivate();
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return BranchResult.Success(ToResponse(branch));
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var branch = await dbContext.Branches.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (branch is null)
        {
            return false;
        }

        branch.Delete(null);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static BranchResponse ToResponse(Branch branch) =>
        new(branch.Id, branch.OrganizationId, branch.Name, branch.Code, branch.Address,
            branch.IsActive, branch.CreatedAt, branch.UpdatedAt);
}
