using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Webhooks.Commands;

public sealed record CreateOutboundWebhookCommand(string Name, string Destination, string Secret, string? EventsJson) : ICommand<Guid>;

internal sealed class CreateOutboundWebhookCommandHandler(
    IMarketingIntelRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<CreateOutboundWebhookCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateOutboundWebhookCommand request, CancellationToken cancellationToken)
    {
        Result<OutboundWebhook> created = OutboundWebhook.Create(
            request.Name,
            request.Destination,
            request.Secret,
            request.EventsJson,
            clock.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddWebhook(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}

public sealed record ToggleOutboundWebhookCommand(Guid Id) : ICommand;

internal sealed class ToggleOutboundWebhookCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<ToggleOutboundWebhookCommand>
{
    public async Task<Result> Handle(ToggleOutboundWebhookCommand request, CancellationToken cancellationToken)
    {
        OutboundWebhook? webhook = await store.GetWebhookAsync(request.Id, cancellationToken);
        if (webhook is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        webhook.Toggle();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record SetWebhookActiveCommand(Guid Id, bool IsActive) : ICommand;

internal sealed class SetWebhookActiveCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<SetWebhookActiveCommand>
{
    public async Task<Result> Handle(SetWebhookActiveCommand request, CancellationToken cancellationToken)
    {
        OutboundWebhook? webhook = await store.GetWebhookAsync(request.Id, cancellationToken);
        if (webhook is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        if (webhook.IsActive != request.IsActive)
        {
            webhook.Toggle();
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
