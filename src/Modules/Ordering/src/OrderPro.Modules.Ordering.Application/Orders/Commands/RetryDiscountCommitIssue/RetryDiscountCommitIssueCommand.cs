using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Orders.Commands.RetryDiscountCommitIssue;

public sealed record RetryDiscountCommitIssueCommand(
    Guid OutboxMessageId,
    Guid OrderId,
    Guid ReservationId) : ICommand;
