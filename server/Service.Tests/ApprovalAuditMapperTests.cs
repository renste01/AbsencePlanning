using Infra.Dtos;
using Infra.Entities;
using Service.Approvals;
using Xunit;

namespace Service.Tests;

public class ApprovalAuditMapperTests
{
    private static UserAccount Account(int id, string userName) => new()
    {
        UserAccountId = id,
        EmployeeId = 99,
        RoleName = "Accountant",
        Email = $"{userName}@example.com",
        UserName = userName,
        PasswordHash = "hash"
    };

    private static VacationRequest Request(int? processedByUserAccountId) => new()
    {
        EmployeeId = 1,
        HolidayType = HolidayTypes.Weeks1To5,
        StartDate = TestData.Today,
        EndDate = TestData.Today,
        RequestedHours = 7.5m,
        RequestStatus = RequestStatuses.Approved,
        RequestedAt = DateTime.UtcNow,
        ProcessedByUserAccountId = processedByUserAccountId
    };

    [Fact]
    public void DistinctApproverIds_IgnoresPendingRequestsWithNoApprover()
    {
        var requests = new List<VacationRequest> { Request(null), Request(5) };

        var ids = ApprovalAuditMapper.DistinctApproverIds(requests);

        Assert.Single(ids);
        Assert.Equal(5, ids[0]);
    }

    [Fact]
    public void DistinctApproverIds_RemovesDuplicates()
    {
        var requests = new List<VacationRequest> { Request(5), Request(5), Request(7) };

        var ids = ApprovalAuditMapper.DistinctApproverIds(requests);

        Assert.Equal(2, ids.Count);
        Assert.Contains(5, ids);
        Assert.Contains(7, ids);
    }

    [Fact]
    public void ApplyApprover_SetsIdAndNameWhenApproverIsKnown()
    {
        var item = new ApprovalItemDto();
        var approvers = new Dictionary<int, UserAccount> { [5] = Account(5, "tobias") };

        ApprovalAuditMapper.ApplyApprover(item, 5, approvers);

        Assert.Equal(5, item.ApprovedByUserAccountId);
        Assert.Equal("tobias", item.ApprovedByName);
    }

    [Fact]
    public void ApplyApprover_LeavesFieldsNullWhenRequestIsStillPending()
    {
        var item = new ApprovalItemDto();
        var approvers = new Dictionary<int, UserAccount> { [5] = Account(5, "tobias") };

        ApprovalAuditMapper.ApplyApprover(item, null, approvers);

        Assert.Null(item.ApprovedByUserAccountId);
        Assert.Null(item.ApprovedByName);
    }

    [Fact]
    public void ApplyApprover_LeavesFieldsNullWhenApproverIdIsUnknown()
    {
        var item = new ApprovalItemDto();
        var approvers = new Dictionary<int, UserAccount>();

        ApprovalAuditMapper.ApplyApprover(item, 5, approvers);

        Assert.Null(item.ApprovedByUserAccountId);
        Assert.Null(item.ApprovedByName);
    }
}