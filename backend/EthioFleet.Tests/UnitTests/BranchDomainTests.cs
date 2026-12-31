using EthioFleet.Domain.Common;
using EthioFleet.Domain.Organizations;

namespace EthioFleet.Tests.UnitTests;

public sealed class BranchDomainTests
{
    [Fact]
    public void BranchNormalizesCodeAndSupportsStatusChanges()
    {
        var branch = new Branch("  Addis Ababa  ", "  add-01  ", "  Bole  ");

        Assert.Equal("Addis Ababa", branch.Name);
        Assert.Equal("ADD-01", branch.Code);
        Assert.Equal("Bole", branch.Address);
        Assert.True(branch.IsActive);

        branch.Deactivate();
        Assert.False(branch.IsActive);

        branch.Activate();
        Assert.True(branch.IsActive);
    }

    [Fact]
    public void BranchRejectsMissingNameAndOversizedCode()
    {
        Assert.Throws<DomainException>(() => new Branch(" ", "BR-01"));
        Assert.Throws<DomainException>(() => new Branch("Main", "THIS-CODE-IS-LONGER-THAN-TWENTY"));
    }

    [Fact]
    public void BranchUpdateNormalizesValues()
    {
        var branch = new Branch("Main", "MAIN");

        branch.Update("  Regional HQ  ", "  hq-02  ", "  Piassa  ");

        Assert.Equal("Regional HQ", branch.Name);
        Assert.Equal("HQ-02", branch.Code);
        Assert.Equal("Piassa", branch.Address);
    }
}
