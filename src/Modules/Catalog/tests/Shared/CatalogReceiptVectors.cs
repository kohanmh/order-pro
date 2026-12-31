using System.Reflection;
using OrderPro.Modules.Catalog.Application.Products.Commands.BulkArchiveProducts;
using OrderPro.Modules.Catalog.Application.Products.Commands.CreateProduct;
using OrderPro.Modules.Catalog.Application.Products.Commands.UpdateProduct;

namespace OrderPro.Modules.Catalog.Testing;

internal static class CatalogReceiptVectors
{
    internal const string ActorId = "11111111-2222-3333-4444-555555555555";
    internal static readonly Guid ResourceId = Guid.Parse("affff111-2222-3333-4444-555555555555");
    private static readonly Guid SecondId = Guid.Parse("bffff111-2222-3333-4444-555555555555");

    // Captured by executing the 24 handlers from commit 6e912e16 with a recording store.
    internal static readonly IReadOnlyDictionary<string, string> Fingerprints = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["ArchiveBrandCommandHandler"] = "v2:5rgIwJYswk4PQ2rdKBvWbkzfAX2B8gzglXJlCar1nnA=",
        ["ArchiveCategoryCommandHandler"] = "v2:TSF93rW81kQx+lBb2niZj1zp07PbAKPwyxpvAbm1hW0=",
        ["ArchiveProductCommandHandler"] = "v2:HWk42ZoPJt+X0MUDvZyuB5bXNJlDqmWRLv3ZJL4q1kQ=",
        ["ArchiveProductImageCommandHandler"] = "v2:+7kRECFoi2inQFUIkvJlVD23xyJNAFfqmQCIAC4zN8Q=",
        ["ArchiveTaxRateCommandHandler"] = "v2:nD6Mcn7lAse4M6QXrRjDhNlZyleOgR8JsMP7jgDQAL8=",
        ["BulkArchiveProductsCommandHandler"] = "v2:lqrnhbFozxe11IWbvAycBwbDGC4qLGWhdZlBklPSkK8=",
        ["CreateBrandCommandHandler"] = "v2:1waVL7Y1b7J8kcwKPmwUj4HzrOs1qrH/ZrymkyUjLrk=",
        ["CreateCategoryCommandHandler"] = "v2:7sskAGjPliO4fjSft18r3c3D3O98oPAFzjoRGs3j9O8=",
        ["CreateGlobalProductImageCommandHandler"] = "v2:y2jwvfiVTLqp+B9rKtYNp8uye/JMDSPbF7/XpWMjBp8=",
        ["CreateHomepageSectionCommandHandler"] = "v2:6uFGM3KnvpBRLUDwt76hIdibpCz/u8qeFG33k4I/ATc=",
        ["CreateProductCommandHandler"] = "v2:riBQzajX6nYE75rw46dvNJ4OknvvVtUjbFgkX4lHgxs=",
        ["CreateProductImageCommandHandler"] = "v2:Y1xrpOeQRIkBkanh65qn+CRMUQ8xPcWVvKQTsgzANUk=",
        ["CreateTaxRateCommandHandler"] = "v2:c8WT1y1T7BQyJxmqBkshjomqHhy0lrbnpQIlhsEjckE=",
        ["DeleteHomepageSectionCommandHandler"] = "v2:lQCpa6F6rmyVLQ+fl9DFRk1sZUbbt/ae1h2tYTTuUEY=",
        ["HomepageSectionActivationCommandHandler"] = "v2:S8kIfvv0z+Q5utebudHro8Xvn5oPMAPY721nmabVS+8=",
        ["ImportAdminProductsCommandHandler"] = "v2:4uzg0zJYMtqsu7BDbSzd+XUjXX59+hoi1czm3o4oeG8=",
        ["ProductActivationCommandHandler"] = "v2:WtjXu3NyRA9dHk5RfqEMxDxOsR7KMhfLNmVJn7wfmNU=",
        ["UpdateBrandCommandHandler"] = "v2:TuwQbqG8moZxiAX9gMJcC8WFe9OMUc7Er2J/fSZlOkU=",
        ["UpdateCategoryCommandHandler"] = "v2:navb1lVWiIsvEzotPraBtovhbEEdMEtYwqPK5C1iaA0=",
        ["UpdateGlobalProductImageCommandHandler"] = "v2:iQ4RxLiCmTRVe+FBeotFYPpGvSfLah5j4HjlEqBEjmQ=",
        ["UpdateHomepageSectionCommandHandler"] = "v2:75N4YK23cStRA8sybdV3HkR/YrAZrkdlN/kFaoOblMM=",
        ["UpdateProductCommandHandler"] = "v2:WR+XXRI2F11toHoDRn1WejyIKQhKnkTniiPx/FqLN/c=",
        ["UpdateProductImageCommandHandler"] = "v2:Z060NmLbuFLNnyzL2qB8WTNPVtHwJVBkcRJ9E+qSm/4=",
        ["UpdateTaxRateCommandHandler"] = "v2:2sObCHh8mILDKiEDRHVxa3C3gypfOlwcjmUE9AChLzg=",
    };

    internal static object Command(Type type, string key = "  Golden-Key  ", bool changed = false)
    {
        ConstructorInfo constructor = Assert.Single(type.GetConstructors());
        return constructor.Invoke(constructor.GetParameters().Select(parameter => GoldenValue(parameter, key, changed)).ToArray());
    }

    private static object? GoldenValue(ParameterInfo parameter, string key, bool changed)
    {
        Type type = Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType;
        if (type == typeof(string))
        {
            return parameter.Name switch
            {
                "IdempotencyKey" => key,
                "RowVersion" => "AAAAAAAAAAE=",
                _ => $" Golden {parameter.Name}|{(changed ? "y" : "x")} "
            };
        }
        if (type == typeof(Guid))
        {
            return (parameter.Name == "Id") != changed ? ResourceId : SecondId;
        }
        if (type == typeof(bool))
        {
            return parameter.Name != "IsFeatured";
        }
        if (type == typeof(int))
        {
            return 7;
        }
        if (type == typeof(decimal))
        {
            return 17.250m;
        }
        if (type == typeof(DateTime))
        {
            return new DateTime(2026, 4, 2, 14, 3, 2, DateTimeKind.Utc);
        }
        if (type.IsAssignableFrom(typeof(Guid[])))
        {
            return new Guid[] { SecondId, ResourceId, Guid.Empty, SecondId };
        }
        if (type.IsAssignableFrom(typeof(CreateProductImageItem[])))
        {
            return new CreateProductImageItem[] { new("img/one|two", "caption", true, 3) };
        }
        if (type.IsAssignableFrom(typeof(UpdateProductImageItem[])))
        {
            return new UpdateProductImageItem[] { new(SecondId, "img/edit", null, false, 4) };
        }
        if (type.IsAssignableFrom(typeof(BulkArchiveProductItem[])))
        {
            return new BulkArchiveProductItem[] { new(changed ? Guid.Empty : SecondId, "AAAAAAAABAA="), new(ResourceId, "AAAAAAAAAAE="), new(changed ? Guid.Empty : SecondId, "AAAAAAAAAAM=") };
        }
        throw new InvalidOperationException($"Missing sample for {parameter.Name} ({type}).");
    }
}
