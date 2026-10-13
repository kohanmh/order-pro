using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Application.Abstractions.Settings;
using OrderPro.Modules.Identity.Application.Settings;
using OrderPro.Modules.Identity.Domain.Settings;

namespace OrderPro.Modules.Identity.Application.Settings.Set;

internal sealed class UpsertRuntimeSettingCommandHandler(
    IRuntimeSettingRepository settings,
    IRuntimeSettingReader reader,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<UpsertRuntimeSettingCommand, Guid>
{
    public async Task<Result<Guid>> Handle(UpsertRuntimeSettingCommand request, CancellationToken cancellationToken)
    {
        string key = (request.Key ?? string.Empty).Trim();
        if (RuntimeSettingCatalog.Find(key) is null
            || RuntimeSettingCatalog.IsCredential(key)
            || RuntimeSettingCatalog.IsBootOnly(key))
        {
            return Result.Failure<Guid>(RuntimeSettingErrors.UnknownKey);
        }

        if (!RuntimeSettingCatalog.TryNormalize(key, request.Value, out string normalized))
        {
            return Result.Failure<Guid>(RuntimeSettingErrors.Invalid);
        }

        RuntimeSetting? existing = await settings.GetByKeyAsync(key, cancellationToken);
        DateTime now = clock.UtcNow;
        if (existing is not null)
        {
            settings.AddAudit(RuntimeSettingAudit.Record(key, existing.Value, normalized, "set", request.UpdatedBy, now));
            existing.Replace(normalized, request.UpdatedBy, now);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await reader.InvalidateAsync(cancellationToken);
            return existing.Id;
        }

        Result<RuntimeSetting> created = RuntimeSetting.Create(key, key, normalized, request.UpdatedBy, false, now);

        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        settings.Add(created.Value);
        settings.AddAudit(RuntimeSettingAudit.Record(key, null, normalized, "set", request.UpdatedBy, now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await reader.InvalidateAsync(cancellationToken);
        return created.Value.Id;
    }
}

