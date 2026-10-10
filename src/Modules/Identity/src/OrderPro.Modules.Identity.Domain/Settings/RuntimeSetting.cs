using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Domain.Settings;

public sealed class RuntimeSetting
{
    private RuntimeSetting()
    {
    }

    public Guid Id { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Key { get; private set; } = string.Empty;
    public string Value { get; private set; } = string.Empty;
    public bool Autoload { get; set; }
    public Guid? UpdatedBy { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static Result<RuntimeSetting> Create(string key, string title, string? value, Guid? updatedBy, bool autoload, DateTime now)
    {
        string normalized = (key ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 100)
        {
            return Result.Failure<RuntimeSetting>(RuntimeSettingErrors.Invalid);
        }

        return new RuntimeSetting
        {
            Id = Guid.NewGuid(),
            Key = normalized,
            Title = title,
            Value = (value ?? string.Empty).Trim(),
            Autoload = autoload,
            UpdatedBy = updatedBy is Guid id && id != Guid.Empty ? id : null,
            UpdatedAtUtc = now
        };
    }

    public void Replace(string? value, Guid? updatedBy, DateTime now)
    {
        Value = (value ?? string.Empty).Trim();
        UpdatedBy = updatedBy is Guid id && id != Guid.Empty ? id : null;
        UpdatedAtUtc = now;
    }
}

public interface IRuntimeSettingRepository
{
    Task<RuntimeSetting?> GetByKeyAsync(string key, CancellationToken cancellationToken);
    Task<IReadOnlyList<RuntimeSetting>> ListAsync(CancellationToken cancellationToken);
    void Add(RuntimeSetting setting);
    void Remove(RuntimeSetting setting);
}
