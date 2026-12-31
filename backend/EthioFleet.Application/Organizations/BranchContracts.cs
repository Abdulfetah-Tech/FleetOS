namespace EthioFleet.Application.Organizations;

public sealed record CreateBranchRequest(string Name, string Code, string? Address = null);

public sealed record UpdateBranchRequest(string Name, string Code, string? Address = null);

public sealed record BranchStatusRequest(bool IsActive);

public sealed record BranchResponse(
    Guid Id,
    Guid OrganizationId,
    string Name,
    string Code,
    string Address,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record BranchPage(IReadOnlyCollection<BranchResponse> Items, int Page, int PageSize, int TotalCount);

public sealed record BranchResult(bool Succeeded, BranchResponse? Branch, string? Error, bool NotFound = false)
{
    public static BranchResult Success(BranchResponse branch) => new(true, branch, null);
    public static BranchResult Failure(string error, bool notFound = false) => new(false, null, error, notFound);
}

public interface IBranchService
{
    Task<BranchPage> ListAsync(int page, int pageSize, string? search, CancellationToken cancellationToken);
    Task<BranchResult> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<BranchResult> CreateAsync(CreateBranchRequest request, CancellationToken cancellationToken);
    Task<BranchResult> UpdateAsync(Guid id, UpdateBranchRequest request, CancellationToken cancellationToken);
    Task<BranchResult> ChangeStatusAsync(Guid id, BranchStatusRequest request, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);
}
