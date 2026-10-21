using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Commands.Update;

public sealed record UpdateSegmentMembershipCommand(
    Guid Id,
    Guid SegmentId,
    Guid UserId,
    Guid? CustomerId,
    string? Reason,
    DateTime? ValidFromUtc,
    DateTime? ValidToUtc) : ICommand;
