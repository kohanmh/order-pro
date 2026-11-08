using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.VendorProductReadModels.Commands.ArchiveVendorProductReadModel;

internal sealed class ArchiveVendorProductReadModelCommandValidator
    : AbstractValidator<ArchiveVendorProductReadModelCommand>
{
    public ArchiveVendorProductReadModelCommandValidator()
    {
        RuleFor(x => x.VendorProductId).NotEmpty();
        RuleFor(x => x.VendorId).NotEmpty();
        RuleFor(x => x.VendorBranchId).NotEmpty();
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.VendorSku).NotNull().MaximumLength(100);
        RuleFor(x => x.MinimumQuantity)
            .GreaterThanOrEqualTo(1)
            .When(x => x.MinimumQuantity.HasValue);
        RuleFor(x => x.SourceVersion).GreaterThanOrEqualTo(0);
        RuleFor(x => x.SourceUpdatedAtUtc).NotEmpty();
    }
}
