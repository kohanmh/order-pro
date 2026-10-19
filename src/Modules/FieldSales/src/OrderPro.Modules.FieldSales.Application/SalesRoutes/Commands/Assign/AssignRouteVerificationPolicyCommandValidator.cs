using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Commands.Assign;

internal sealed class AssignRouteVerificationPolicyCommandValidator
    : AbstractValidator<AssignRouteVerificationPolicyCommand>
{
    public AssignRouteVerificationPolicyCommandValidator()
    {
        RuleFor(x => x.RouteId).NotEmpty();
    }
}
