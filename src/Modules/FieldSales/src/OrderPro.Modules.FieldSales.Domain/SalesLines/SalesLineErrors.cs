using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.SalesLines;

public static class SalesLineErrors
{
    public static readonly Error InvalidText =
        Error.Problem("SalesLines.InvalidText", "Required text is invalid");

    public static readonly Error CodeAlreadyExists =
        Error.Conflict("SalesLines.CodeAlreadyExists", "Sales line code already exists");

    public static Error NotFound(Guid salesLineId) =>
        Error.NotFound("SalesLines.NotFound", $"The sales line with the identifier {salesLineId} was not found");
}
