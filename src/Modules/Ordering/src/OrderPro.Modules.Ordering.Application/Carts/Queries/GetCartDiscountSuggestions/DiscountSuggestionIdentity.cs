using System.Security.Cryptography;
using System.Text;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal static class DiscountSuggestionIdentity
{
    public static Guid Create(
        Guid cartId,
        string cartRowVersion,
        Guid vendorBranchId,
        Guid? discountId,
        string suggestionKind,
        IEnumerable<(Guid ProductId, int TargetQuantity)> actions)
    {
        string actionKey = string.Join(
            "|",
            actions
                .OrderBy(action => action.ProductId)
                .Select(action => $"{action.ProductId:D}:{action.TargetQuantity}"));
        string canonical =
            $"{cartId:D}|{cartRowVersion}|{vendorBranchId:D}|{discountId.GetValueOrDefault():D}|{suggestionKind}|{actionKey}";
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return new Guid(hash.AsSpan(0, 16));
    }
}
