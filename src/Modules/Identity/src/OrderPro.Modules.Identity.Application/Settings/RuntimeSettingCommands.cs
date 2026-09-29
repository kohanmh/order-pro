using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Domain.Settings;

namespace OrderPro.Modules.Identity.Application.Settings;

public sealed record ListedRuntimeSetting(string Key, string Value, Guid? UpdatedBy, DateTime UpdatedAtUtc);

public sealed record ListRuntimeSettingsQuery : IQuery<IReadOnlyList<ListedRuntimeSetting>>;

internal sealed class ListRuntimeSettingsQueryHandler(IRuntimeSettingRepository settings)
    : IQueryHandler<ListRuntimeSettingsQuery, IReadOnlyList<ListedRuntimeSetting>>
{
    public async Task<Result<IReadOnlyList<ListedRuntimeSetting>>> Handle(
        ListRuntimeSettingsQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<RuntimeSetting> rows = await settings.ListAsync(cancellationToken);
        return rows
            .Select(item => new ListedRuntimeSetting(item.Key, item.Value, item.UpdatedBy, item.UpdatedAtUtc))
            .ToArray();
    }
}

public sealed record UpsertRuntimeSettingCommand(string Key, string? Value, Guid? UpdatedBy) : ICommand<Guid>;

internal sealed class UpsertRuntimeSettingCommandHandler(
    IRuntimeSettingRepository settings,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<UpsertRuntimeSettingCommand, Guid>
{
    public async Task<Result<Guid>> Handle(UpsertRuntimeSettingCommand request, CancellationToken cancellationToken)
    {
        string key = (request.Key ?? string.Empty).Trim();
        if (!RuntimeSettingCatalog.TryNormalize(key, request.Value, out string normalized))
        {
            return Result.Failure<Guid>(RuntimeSettingErrors.Invalid);
        }

        RuntimeSetting? existing = await settings.GetByKeyAsync(key, cancellationToken);
        DateTime now = clock.UtcNow;
        if (existing is not null)
        {
            existing.Replace(normalized, request.UpdatedBy, now);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return existing.Id;
        }

        Result<RuntimeSetting> created = RuntimeSetting.Create(key, normalized, request.UpdatedBy, now);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        settings.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}

public sealed record AdminRuntimeSetting(
    string Key,
    string Group,
    string Help,
    string Accepts,
    int? Minimum,
    string? Default,
    string? Effective,
    bool Overridden);

public sealed record ListAdminRuntimeSettingsQuery : IQuery<IReadOnlyList<AdminRuntimeSetting>>;

internal sealed class ListAdminRuntimeSettingsQueryHandler(IRuntimeSettingRepository settings)
    : IQueryHandler<ListAdminRuntimeSettingsQuery, IReadOnlyList<AdminRuntimeSetting>>
{
    public async Task<Result<IReadOnlyList<AdminRuntimeSetting>>> Handle(
        ListAdminRuntimeSettingsQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<RuntimeSetting> rows = await settings.ListAsync(cancellationToken);
        var overrides = rows.ToDictionary(item => item.Key, item => item.Value, StringComparer.Ordinal);
        return RuntimeSettingCatalog.All.Select(definition =>
        {
            bool overridden = overrides.TryGetValue(definition.Key, out string? stored);
            return new AdminRuntimeSetting(
                definition.Key,
                definition.Group,
                definition.Help,
                definition.Kind,
                definition.Minimum,
                null,
                overridden ? stored : null,
                overridden);
        }).ToArray();
    }
}

public sealed record DeleteRuntimeSettingCommand(string Key) : ICommand;

internal sealed class DeleteRuntimeSettingCommandHandler(IRuntimeSettingRepository settings, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteRuntimeSettingCommand>
{
    public async Task<Result> Handle(DeleteRuntimeSettingCommand request, CancellationToken cancellationToken)
    {
        string key = (request.Key ?? string.Empty).Trim();
        RuntimeSetting? existing = await settings.GetByKeyAsync(key, cancellationToken);
        if (existing is not null)
        {
            settings.Remove(existing);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success();
    }
}
