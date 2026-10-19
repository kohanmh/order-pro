using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.RequestOfferApproval;

public sealed record RequestOfferApprovalCommand(Guid Id) : ICommand;
