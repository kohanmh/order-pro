using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.Application.Carts;

internal static class CheckoutScope
{
    public static Result<IReadOnlyList<T>> Select<T>(IEnumerable<T> items, Func<T, Guid> vendorId, Guid? selectedVendor)
    {
        if (selectedVendor == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<T>>(OrderingErrors.VendorInvalid);
        }

        T[] result = items.Where(x => !selectedVendor.HasValue || vendorId(x) == selectedVendor.Value).ToArray();
        return result.Length == 0
            ? Result.Failure<IReadOnlyList<T>>(CartErrors.Empty)
            : result;
    }
}
