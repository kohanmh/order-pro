using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductsByIds;

internal sealed class GetProductsByIdsQueryValidator : AbstractValidator<GetProductsByIdsQuery>
{
    public GetProductsByIdsQueryValidator()
    {
        RuleFor(x => x.ProductIds).NotNull();
        RuleFor(x => x.ProductIds).Must(ids => ids.Count <= 500)
            .WithMessage("Product id list is invalid");
        RuleFor(x => x.ProductIds).Must(ids => ids.All(id => id != Guid.Empty))
            .WithMessage("Product id list is invalid");
    }
}
