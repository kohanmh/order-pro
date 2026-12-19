using FluentValidation;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;

namespace OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Commands.Create;

internal sealed class CreateVendorBranchAccessRequestCommandValidator : AbstractValidator<CreateVendorBranchAccessRequestCommand>
{
    public CreateVendorBranchAccessRequestCommandValidator()
    {
        RuleFor(x => x.VendorId)
            .NotEmpty()
            ;

        RuleFor(x => x.StoreId)
            .NotEmpty();

        RuleFor(x => x.CustomerId)
           .NotEmpty();

        RuleFor(x => x.UserId)
      .NotEmpty();

    }
}
