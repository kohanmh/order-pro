using FluentValidation;

namespace OrderPro.Modules.MarketingIntel.Application.Models.Commands.Delete;

internal sealed class DeleteModelCommandValidator : AbstractValidator<DeleteModelCommand>
{
    public DeleteModelCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
