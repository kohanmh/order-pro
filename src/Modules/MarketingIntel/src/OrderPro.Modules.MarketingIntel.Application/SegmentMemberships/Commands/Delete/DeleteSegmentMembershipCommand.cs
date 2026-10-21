using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Commands.Delete;

public sealed record DeleteSegmentMembershipCommand(Guid Id) : ICommand;
