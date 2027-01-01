using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Assistant.Application.Assistant;

internal enum AssistantQuantityUnit
{
    Piece = 0,
    Carton = 1,
    Box = 2,
    Package = 3,
    Can = 4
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

        // Box and package are distinct units — never silently aliased to carton.
        if (value is "box" or "boxes" or "باکس")
        {
            unit = AssistantQuantityUnit.Box;
            return true;
        }

        if (value is "package" or "packages" or "بسته" or "بسته\u200Cها")
        {
            unit = AssistantQuantityUnit.Package;
            return true;
        }

        // قوطی is a distinct packaging unit; conversion requires Catalog PiecesPerCan (not available yet).
        if (value is "can" or "cans" or "قوطی" or "قوطی\u200Cها" or "قوطیها")
        {
            unit = AssistantQuantityUnit.Can;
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
        OrderQuantityDecision bounds = OrderQuantityMath.Describe(
            minOrderQuantity,
            offerMinimum: null,
            productMaximum: 0,
            offerMaximum: null,
            packSize,
            OrderMinimumCombination.Simultaneous);
        return bounds.FirstValidQuantity ?? 0;
    }

    /// <summary>
    /// Legacy overload: carton conversion only. Prefer the packaging overload for box/package.
    /// </summary>
    internal static Result<int> ToBaseQuantity(
        decimal rawQuantity,
        AssistantQuantityUnit unit,
        int piecesPerCarton) =>
        ToBaseQuantity(rawQuantity, unit, piecesPerCarton, piecesPerBox: 0, piecesPerPackage: 0);

    /// <summary>
    /// Converts a requested amount into Ordering base pieces using product packaging facts.
    /// Box/Package require their own conversion ratios; PiecesPerCarton alone is not enough.
    /// </summary>
    internal static Result<int> ToBaseQuantity(
        decimal rawQuantity,
        AssistantQuantityUnit unit,
        int piecesPerCarton,
        int piecesPerBox,
        int piecesPerPackage)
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

        int factor = unit switch
        {
            AssistantQuantityUnit.Carton => piecesPerCarton,
            AssistantQuantityUnit.Box => piecesPerBox,
            AssistantQuantityUnit.Package => piecesPerPackage,
            // Catalog has no PiecesPerCan yet — always ambiguous until that contract exists.
            AssistantQuantityUnit.Can => 0,
            _ => 0
        };

        if (factor < 2)
        {
            string unitName = UnitLabel(unit);
            return Result.Failure<int>(Error.Problem(
                "Assistant.PackagingAmbiguous",
                $"ضریب تبدیل «{unitName}» برای این کالا مشخص نیست؛ تعداد را به عدد بگویید یا واحد را روشن کنید."));
        }

        try
        {
            return checked(count * factor);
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
        OrderQuantityDecision decision = OrderQuantityMath.Evaluate(
            minOrderQuantity,
            offerMinimum: null,
            maxOrderQuantity,
            offerMaximum: null,
            packSize,
            baseQuantity,
            currentQuantity: 0,
            OrderQuantityOperation.Replace,
            OrderMinimumCombination.Simultaneous);
        if (decision.RejectionCode == OrderQuantityMath.PurchaseImpossible
            || decision.FirstValidQuantity is int first && maxOrderQuantity > 0 && first > maxOrderQuantity)
        {
            return Result.Failure(Error.Problem(
                "Assistant.AboveMaxOrder",
                $"حداکثر تعداد قابل سفارش {maxOrderQuantity} است."));
        }

        if (!decision.IsValid || decision.FirstValidQuantity is not int)
        {
            int shown = decision.FirstValidQuantity ?? FirstValidOrderQuantity(minOrderQuantity, packSize);
            if (decision.RejectionCode == OrderQuantityMath.AboveMaximum)
            {
                return Result.Failure(Error.Problem(
                    "Assistant.AboveMaxOrder",
                    $"حداکثر تعداد قابل سفارش {maxOrderQuantity} است."));
            }

            return Result.Failure(Error.Problem(
                "Assistant.BelowMinOrder",
                $"حداقل تعداد قابل سفارش {shown} است."));
        }

        return Result.Success();
    }

    internal static string UnitLabel(AssistantQuantityUnit unit) =>
        unit switch
        {
            AssistantQuantityUnit.Carton => "کارتن",
            AssistantQuantityUnit.Box => "باکس",
            AssistantQuantityUnit.Package => "بسته",
            AssistantQuantityUnit.Can => "قوطی",
            _ => "عدد"
        };
}
