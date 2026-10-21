using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Commands.AddSegmentMember;

public sealed record AddSegmentMemberCommand(
    Guid SegmentId,
    Guid UserId,
    Guid? CustomerId = null,
    string? Reason = null,
    DateTime? ValidFromUtc = null,
    DateTime? ValidToUtc = null) : ICommand<Guid>;
