using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Notification.Application.Abstractions.Channels;
using OrderPro.Modules.Notification.Application.Abstractions.Data;
using OrderPro.Modules.Notification.Application.Abstractions.Identity;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Application.Deliveries.Commands.ProcessDueDeliveries;

public sealed record ProcessDueDeliveriesCommand(int BatchSize) : ICommand<int>;

internal sealed class ProcessDueDeliveriesCommandHandler(
    IDeliveryRepository deliveries,
    IEnumerable<IChannelSender> senders,
    IMarketingGate marketingGate,
    ICampaignOutcomeClient campaignOutcomes,
    IIdentityDirectory directory,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ProcessDueDeliveriesCommand, int>
{
    public async Task<Result<int>> Handle(ProcessDueDeliveriesCommand request, CancellationToken cancellationToken)
    {
        DateTime now = dateTimeProvider.UtcNow;
        IReadOnlyList<Delivery> due = await deliveries.ClaimDueAsync(Math.Max(1, request.BatchSize), now, cancellationToken);
        int processed = 0;
        foreach (Delivery delivery in due)
        {
            Result claimed = delivery.Claim(now);
            if (claimed.IsFailure)
            {
                continue;
            }

            MarketingDecision gate = await marketingGate.EvaluateAsync(delivery, cancellationToken);
            if (!gate.Allowed)
            {
                delivery.Apply(
                    gate.Retry ? ProviderOutcome.Retry : ProviderOutcome.Failed,
                    dateTimeProvider.UtcNow,
                    gate.Reason,
                    "marketing-gate",
                    delivery.Id.ToString("N"));
                await campaignOutcomes.NotifyAsync(delivery, cancellationToken);
                processed++;
                continue;
            }

            IChannelSender? sender = senders.FirstOrDefault(item => item.Channel == delivery.Channel);
            ProviderOutcome outcome = sender is null
                ? ProviderOutcome.Failed
                : await sender.SendAsync(delivery, cancellationToken);
            string provider = sender?.GetType().Name ?? "none";
            delivery.Apply(outcome, dateTimeProvider.UtcNow, null, provider, delivery.Id.ToString("N"));
            await campaignOutcomes.NotifyAsync(delivery, cancellationToken);
            if (outcome == ProviderOutcome.Gone && delivery.SubscriptionId is Guid subscriptionId)
            {
                await directory.DeactivateSubscriptionAsync(subscriptionId, cancellationToken);
            }

            processed++;
        }

        Result saved = await unitOfWork.SaveAsync(NotificationErrors.IdempotencyConflict, cancellationToken);
        return saved.IsFailure ? Result.Failure<int>(saved.Error) : processed;
    }
}
