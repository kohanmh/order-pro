using FluentValidation;

namespace OrderPro.Modules.SalesAi.Application.Policies.Commands.CreateSalesPolicy;

internal sealed class CreateSalesPolicyCommandValidator : AbstractValidator<CreateSalesPolicyCommand>
{
    public CreateSalesPolicyCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.RuleJson).MaximumLength(4000);
    }
}
