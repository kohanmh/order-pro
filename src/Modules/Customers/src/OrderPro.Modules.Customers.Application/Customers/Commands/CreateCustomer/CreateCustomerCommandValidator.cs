using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.CreateCustomer;

internal sealed class CreateCustomerCommandValidator : AbstractValidator<CreateCustomerCommand>
{
    public CreateCustomerCommandValidator()
    {
        RuleFor(c => c.ActorUserId).NotEmpty();
        RuleFor(c => c.Name).NotEmpty().MaximumLength(300);
        RuleFor(c => c.IdempotencyKey).NotEmpty().MaximumLength(IdempotencyKey.MaxLength);
        RuleFor(c => c.Code).MaximumLength(50);
        RuleFor(c => c.FirstName).MaximumLength(150);
        RuleFor(c => c.LastName).MaximumLength(150);
        RuleFor(c => c.NationalCode).MaximumLength(20);
        RuleFor(c => c.EconomicCode).MaximumLength(50);
        RuleFor(c => c.RegistrationNumber).MaximumLength(100);
        RuleFor(c => c.Phone).MaximumLength(50);
        RuleFor(c => c.PostalCode).MaximumLength(20);
        RuleFor(c => c.CreditLimit).GreaterThanOrEqualTo(0);
    }
}
