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

        // باکس/بسته فقط وقتی به کارتن تبدیل می‌شوند که بسته‌بندی معتبر PiecesPerCarton داشته باشد
        // (در ToBaseQuantity بررسی می‌شود).
        if (value is "carton" or "cartons" or "کارتن" or "کارتن\u200Cها" or "کارتنها" or "ctn"
            or "box" or "boxes" or "باکس" or "بسته" or "بسته\u200Cها")
        {
            unit = AssistantQuantityUnit.Carton;
            return true;
        }

        unit = AssistantQuantityUnit.Piece;
        return false;
    }

    /// <summary>
    /// First purchasable quantity: ceil(minOrder / packSize) * packSize.
    /// PackSize alone is never treated as minimum order.
    /// </summary>
    internal static int FirstValidOrderQuantity(int minOrderQuantity, int packSize)
    {
        int pack = Math.Max(1, packSize);
        int minimum = Math.Max(1, minOrderQuantity);
        return (minimum + pack - 1) / pack * pack;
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

        if (piecesPerCarton < 2)
        {
            return Result.Failure<int>(Error.Problem(
                "Assistant.PackagingMissing",
                "تبدیل کارتن/باکس فقط با تعداد در کارتن معتبر مجاز است."));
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

    internal static Result EnsureOrderQuantityBounds(
        int baseQuantity,
        int minOrderQuantity,
        int maxOrderQuantity,
        int packSize)
    {
        int firstValid = FirstValidOrderQuantity(minOrderQuantity, packSize);
        if (baseQuantity < firstValid)
        {
            return Result.Failure(Error.Problem(
                "Assistant.BelowMinOrder",
                $"حداقل تعداد قابل سفارش {firstValid} است."));
        }

        int max = maxOrderQuantity <= 0 ? int.MaxValue : maxOrderQuantity;
        if (baseQuantity > max)
        {
            return Result.Failure(Error.Problem(
                "Assistant.AboveMaxOrder",
                $"حداکثر تعداد قابل سفارش {max} است."));
        }

        return Result.Success();
    }

    internal static string UnitLabel(AssistantQuantityUnit unit) =>
        unit == AssistantQuantityUnit.Carton ? "کارتن" : "عدد";
}
