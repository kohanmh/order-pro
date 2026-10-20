using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Blacklist.Commands.Toggle;

internal sealed class ToggleBlacklistCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<ToggleBlacklistCommand>
{
    public async Task<Result> Handle(ToggleBlacklistCommand request, CancellationToken cancellationToken)
    {
        BlacklistEntry? entry = await store.GetBlacklistAsync(request.Id, cancellationToken);
        if (entry is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        entry.Toggle();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
