using MediatR;
using OrderPro.BuildingBlocks.Application.Security;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Security;
using OrderPro.Modules.MarketingIntel.Application.Deliveries.Commands;
using OrderPro.Modules.MarketingIntel.Application.KillSwitches.Queries.EvaluateSendGate;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Domain.Campaigns;
using OrderPro.Modules.MarketingIntel.PublicApi.Deliveries;

namespace OrderPro.Modules.MarketingIntel.Application.Deliveries.PublicApi;

public sealed class MarketingDeliveryApi(ISender sender, MarketingIntelOptions options) : IMarketingDeliveryApi
{
    private static readonly Error Unauthorized = Error.Unauthorized("MarketingIntel.InternalKey", "Internal key is required.");

    public async Task<Result<DeliveryGate>> EvaluateAsync(
        string internalKey, Guid? userId, string? destination, DeliveryChannel channel, CancellationToken cancellationToken)
    {
        if (!InternalServiceKey.Matches(internalKey, options.InternalApiKey))
        {
            return Result.Failure<DeliveryGate>(Unauthorized);
        }

        Result<SendGate> result = await sender.Send(new EvaluateSendGateQuery(userId, destination, (IntelChannel)channel), cancellationToken);
        return result.IsFailure
            ? Result.Failure<DeliveryGate>(result.Error)
            : Result.Success(new DeliveryGate(result.Value.Allowed, result.Value.Reason));
    }

    public Task<Result> RecordOutcomeAsync(
        string internalKey, string externalId, DeliveryOutcome outcome, string? provider, string? errorCode,
        CancellationToken cancellationToken) =>
        InternalServiceKey.Matches(internalKey, options.InternalApiKey)
            ? sender.Send(new ApplyDeliveryCallbackCommand(externalId, (DeliveryStatus)outcome, provider, errorCode), cancellationToken)
            : Task.FromResult(Result.Failure(Unauthorized));
}
