using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.UpdateCustomer;

internal sealed class UpdateCustomerCommandValidator : AbstractValidator<UpdateCustomerCommand>
{
    public UpdateCustomerCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(300);
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(IdempotencyKey.MaxLength);
        RuleFor(x => x.Code).MaximumLength(50);
        RuleFor(x => x.FirstName).MaximumLength(150);
        RuleFor(x => x.LastName).MaximumLength(150);
        RuleFor(x => x.NationalCode).MaximumLength(20);
        RuleFor(x => x.EconomicCode).MaximumLength(50);
        RuleFor(x => x.RegistrationNumber).MaximumLength(100);
        RuleFor(x => x.Phone).MaximumLength(50);
        RuleFor(x => x.PostalCode).MaximumLength(20);
    }
}
