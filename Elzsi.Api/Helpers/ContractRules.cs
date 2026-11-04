using Elzsi.Api.Entities;

namespace Elzsi.Api.Helpers;

public static class ContractRules
{
    /// The statuses a contract can move to right now. Completed needs 100% completion.
    public static List<ContractStatus> NextStatuses(ContractStatus status, decimal completionPercent) => status switch
    {
        ContractStatus.Draft => new List<ContractStatus> { ContractStatus.Active, ContractStatus.Terminated },
        ContractStatus.Active => completionPercent >= 100m
            ? new List<ContractStatus> { ContractStatus.Completed, ContractStatus.Terminated }
            : new List<ContractStatus> { ContractStatus.Terminated },
        _ => new List<ContractStatus>()
    };
}