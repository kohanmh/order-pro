using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.Application.Users.Commands.UpdateUser;

internal sealed class UpdateUserCommandHandler(
    IUserRepository userRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateUserCommand>
{
    public async Task<Result> Handle(UpdateUserCommand request, CancellationToken cancellationToken)
    {
        User? user = await userRepository.GetAsync(request.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure(UserErrors.NotFound(request.UserId));
        }

        if (await userRepository.IsEmailTakenAsync(request.Email, request.UserId, cancellationToken))
        {
            return Result.Failure(UserErrors.EmailAlreadyExists(request.Email));
        }

        if (await userRepository.IsMobileTakenAsync(request.Mobile, request.UserId, cancellationToken))
        {
            return Result.Failure(UserErrors.MobileAlreadyExists(request.Mobile));
        }

        string? username = string.IsNullOrWhiteSpace(request.Username) ? null : request.Username.Trim();
        if (username is not null && await userRepository.IsUsernameTakenAsync(username, request.UserId, cancellationToken))
        {
            return Result.Failure(UserErrors.UsernameAlreadyExists(username));
        }

        user.Update(
            request.FirstName,
            request.LastName,
            username,
            request.Email,
            request.Mobile,
            request.Position,
            request.EmailVerified,
            request.MobileVerified,
            request.Status,
            request.IsApprover,
            request.IsAdmin,
            request.IsSuperuser,
            dateTimeProvider.UtcNow);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
