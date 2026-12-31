using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.SalesLines;

public static class SalesLineErrors
{
    public static readonly Error InvalidText =
        Error.Problem("SalesLines.InvalidText", "متن الزامی نامعتبر است.");

    public static readonly Error CodeAlreadyExists =
        Error.Conflict("SalesLines.CodeAlreadyExists", "کد خط فروش از قبل وجود دارد.");

    public static Error NotFound(Guid salesLineId) =>
        Error.NotFound("SalesLines.NotFound", $"خط فروش با شناسه {salesLineId} یافت نشد.");
}
