using OrderPro.BuildingBlocks.Application.Composition;
using MediatR;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Security;
using OrderPro.Modules.MarketingIntel.Application.Events.Commands.TrackCustomerEvents;
using OrderPro.Modules.MarketingIntel.PublicApi.Events;

namespace OrderPro.Modules.MarketingIntel.Application.PublicApi;

[ModulePublicApi(typeof(IMarketingEventIntakeApi))]
internal sealed class MarketingEventIntakeApi(ISender sender, IMarketingIntelCaller caller) : IMarketingEventIntakeApi
{
    public Task<Result<Guid>> TrackServerEventAsync(ServerCustomerEvent request, CancellationToken cancellationToken) =>
        caller.IsAuthenticated
            ? sender.Send(new TrackCustomerEventCommand(request.Name, request.CustomerId, request.UserId, request.PayloadJson, request.EventKey), cancellationToken)
            : Task.FromResult(Result.Failure<Guid>(Error.Unauthorized("MarketingIntel.Unauthorized", "Authentication required.")));
}
