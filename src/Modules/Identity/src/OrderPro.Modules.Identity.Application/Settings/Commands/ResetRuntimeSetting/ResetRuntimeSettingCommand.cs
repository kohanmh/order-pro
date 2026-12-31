using OrderPro.Modules.Identity.Domain.RuntimeSettings;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Application.Abstractions.Settings;
using OrderPro.Modules.Identity.Application.Settings;

namespace OrderPro.Modules.Identity.Application.Settings.Reset;

public sealed record ResetRuntimeSettingCommand(string Key, Guid? UpdatedBy) : ICommand;

internal sealed class ResetRuntimeSettingCommandHandler(
    IRuntimeSettingCommandRepository settings,
    IRuntimeSettingReader reader,
    IUnitOfWork unitOfWork) : ICommandHandler<ResetRuntimeSettingCommand>
{
    public async Task<Result> Handle(ResetRuntimeSettingCommand request, CancellationToken cancellationToken)
    {
        string key = (request.Key ?? string.Empty).Trim();
        if (RuntimeSettingCatalog.Find(key) is null)
        {
            return Result.Failure(RuntimeSettingErrors.UnknownKey);
        }

        RuntimeSetting? existing = await settings.GetByKeyAsync(key, cancellationToken);
        if (existing is null)
        {
            return Result.Success();
        }

        settings.Delete(existing);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await reader.InvalidateAsync(cancellationToken);
        return Result.Success();
    }
}
