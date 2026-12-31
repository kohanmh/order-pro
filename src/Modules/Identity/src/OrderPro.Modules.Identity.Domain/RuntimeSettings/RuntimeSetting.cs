using OrderPro.BuildingBlocks.Domain;
namespace OrderPro.Modules.Identity.Domain.RuntimeSettings;

public sealed class RuntimeSetting : AggregateRoot<Guid>
{
    private RuntimeSetting() { }

    private RuntimeSetting(Guid id) : base(id) { }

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

        return new RuntimeSetting(Guid.NewGuid())
        {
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
