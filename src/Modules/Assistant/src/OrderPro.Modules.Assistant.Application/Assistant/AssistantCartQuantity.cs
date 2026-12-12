using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Assistant.Application.Assistant;

internal enum AssistantQuantityUnit
{
    Piece = 0,
    Carton = 1
}

internal static class AssistantCartQuantity
{
    internal static bool TryParseUnit(string? raw, out AssistantQuantityUnit unit)
    {
        string value = (raw ?? string.Empty).Trim().ToLowerInvariant();
        if (value is "" or "piece" or "pieces" or "عدد" or "عددها" or "pcs" or "unit" or "units")
        {
            unit = AssistantQuantityUnit.Piece;
            return true;
        }

        if (value is "carton" or "cartons" or "کارتن" or "کارتن\u200Cها" or "کارتنها" or "ctn")
        {
            unit = AssistantQuantityUnit.Carton;
            return true;
        }

        unit = AssistantQuantityUnit.Piece;
        return false;
    }

    /// <summary>
    /// Legacy tool calls without unit stay base pieces (what Ordering already consumed).
    /// </summary>
    internal static Result<int> ToBaseQuantity(
        decimal rawQuantity,
        AssistantQuantityUnit unit,
        int piecesPerCarton)
    {
        if (rawQuantity <= 0 || rawQuantity > int.MaxValue)
        {
            return Result.Failure<int>(Error.Problem(
                "Assistant.InvalidQuantity",
                "تعداد باید بزرگ\u200Cتر از صفر باشد."));
        }

        if (decimal.Truncate(rawQuantity) != rawQuantity)
        {
            return Result.Failure<int>(Error.Problem(
                "Assistant.InvalidQuantity",
                "تعداد کسری پذیرفته نیست."));
        }

        int count = decimal.ToInt32(rawQuantity);
        if (unit == AssistantQuantityUnit.Piece)
        {
            return count;
        }

        if (piecesPerCarton < 1)
        {
            return Result.Failure<int>(Error.Problem(
                "Assistant.PackagingMissing",
                "تعداد در کارتن برای این کالا مشخص نیست."));
        }

        try
        {
            return checked(count * piecesPerCarton);
        }
        catch (OverflowException)
        {
            return Result.Failure<int>(Error.Problem(
                "Assistant.InvalidQuantity",
                "تعداد درخواستی از حد مجاز بیشتر است."));
        }
    }

    internal static Result EnsurePackCompatible(int baseQuantity, int packSize)
    {
        if (packSize < 1)
        {
            return Result.Failure(Error.Problem(
                "Assistant.InvalidPackSize",
                "گام خرید کالا نامعتبر است."));
        }

        if (baseQuantity % packSize != 0)
        {
            return Result.Failure(Error.Problem(
                "Assistant.QuantityStepMismatch",
                $"تعداد پایه {baseQuantity} با گام خرید {packSize} سازگار نیست."));
        }

        return Result.Success();
    }

    internal static string UnitLabel(AssistantQuantityUnit unit) =>
        unit == AssistantQuantityUnit.Carton ? "کارتن" : "عدد";
}
