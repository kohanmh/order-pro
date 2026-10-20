using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Notification.Application.Abstractions.Channels;
using OrderPro.Modules.Notification.Application.Abstractions.Data;
using OrderPro.Modules.Notification.Application.Abstractions.Identity;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Application.Deliveries.Commands.ProcessDueDeliveries;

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
            MarketingDecision gate;
            try
            {
                gate = await marketingGate.EvaluateAsync(delivery, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                delivery.Apply(
                    ProviderOutcome.Retry,
                    dateTimeProvider.UtcNow,
                    exception.Message,
                    "marketing-gate",
                    delivery.Id.ToString("N"));
                if (await SaveDeliveryAsync(cancellationToken))
                {
                    processed++;
                }

                continue;
            }
            if (!gate.Allowed)
            {
                delivery.Apply(
                    gate.Retry ? ProviderOutcome.Retry : ProviderOutcome.Failed,
                    dateTimeProvider.UtcNow,
                    gate.Reason,
                    "marketing-gate",
                    delivery.Id.ToString("N"));
                if (await SaveDeliveryAsync(cancellationToken))
                {
                    await campaignOutcomes.NotifyAsync(delivery, cancellationToken);
                    processed++;
                }

                continue;
            }

            IChannelSender? sender = senders.FirstOrDefault(item => item.Channel == delivery.Channel);
            ChannelSendResult sent;
            try
            {
                sent = sender is null
                    ? new ChannelSendResult(ProviderOutcome.Failed, "no-sender")
                    : await sender.SendAsync(delivery, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                sent = new ChannelSendResult(ProviderOutcome.Retry, exception.Message);
            }

            string provider = sender?.GetType().Name ?? "none";
            delivery.Apply(sent.Outcome, dateTimeProvider.UtcNow, sent.Error, provider, delivery.Id.ToString("N"));
            if (!await SaveDeliveryAsync(cancellationToken))
            {
                continue;
            }

            await campaignOutcomes.NotifyAsync(delivery, cancellationToken);
            if (sent.Outcome == ProviderOutcome.Gone && delivery.SubscriptionId is Guid subscriptionId)
            {
                await directory.DeactivateSubscriptionAsync(subscriptionId, cancellationToken);
            }

            processed++;
        }

        return processed;

        async Task<bool> SaveDeliveryAsync(CancellationToken saveCancellationToken)
        {
            Result saved = await unitOfWork.SaveAsync(
                NotificationErrors.IdempotencyConflict,
                saveCancellationToken);
            return saved.IsSuccess;
        }
    }
}
