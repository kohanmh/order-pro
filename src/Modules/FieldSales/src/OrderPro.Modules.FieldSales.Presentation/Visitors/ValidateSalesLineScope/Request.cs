namespace OrderPro.Modules.FieldSales.Presentation.Visitors.ValidateSalesLineScope;

internal sealed class Request
{
    public IReadOnlyList<Guid>? ProductIds { get; init; }
}
