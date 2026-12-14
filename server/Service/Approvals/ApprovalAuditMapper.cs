using Infra.Dtos;
using Infra.Entities;

namespace Service.Approvals;

public static class ApprovalAuditMapper
{
    public static List<int> DistinctApproverIds(IEnumerable<VacationRequest> requests)
    {
        return requests
            .Where(r => r.ProcessedByUserAccountId.HasValue)
            .Select(r => r.ProcessedByUserAccountId!.Value)
            .Distinct()
            .ToList();
    }

    public static void ApplyApprover(
        ApprovalItemDto item,
        int? processedByUserAccountId,
        IReadOnlyDictionary<int, UserAccount> approvers)
    {
        if (processedByUserAccountId.HasValue
            && approvers.TryGetValue(processedByUserAccountId.Value, out var approver))
        {
            item.ApprovedByUserAccountId = approver.UserAccountId;
            item.ApprovedByName = approver.UserName;
        }
    }
}