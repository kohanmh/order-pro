using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Blacklist.Commands;

public sealed record CreateBlacklistCommand(Guid? UserId, string? Destination, string? Reason) : ICommand<Guid>;

internal sealed class CreateBlacklistCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<CreateBlacklistCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateBlacklistCommand request, CancellationToken cancellationToken)
    {
        if (request.UserId is null && string.IsNullOrWhiteSpace(request.Destination))
        {
            return Result.Failure<Guid>(MarketingIntelErrors.Invalid);
        }

        var entry = BlacklistEntry.Create(request.UserId, request.Destination, request.Reason, clock.UtcNow);
        store.AddBlacklist(entry);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return entry.Id;
    }
}

public sealed record ToggleBlacklistCommand(Guid Id) : ICommand;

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

public sealed record SetBlacklistActiveCommand(Guid Id, bool IsActive) : ICommand;

internal sealed class SetBlacklistActiveCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<SetBlacklistActiveCommand>
{
    public async Task<Result> Handle(SetBlacklistActiveCommand request, CancellationToken cancellationToken)
    {
        BlacklistEntry? entry = await store.GetBlacklistAsync(request.Id, cancellationToken);
        if (entry is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        if (entry.IsActive != request.IsActive)
        {
            entry.Toggle();
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
