using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Abstractions.Security;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.Repositories;

namespace OrderPro.Modules.Identity.Application.Users.Commands.RegisterUser;

internal sealed class RegisterUserCommandHandler(
    IIdentityProviderService identityProviderService,
    IEncryptionService encryptionService,
    IUserRepository userRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork)
    : ICommandHandler<RegisterUserCommand, Guid>
{
    public async Task<Result<Guid>> Handle(RegisterUserCommand request, CancellationToken cancellationToken)
    {
        if (await userRepository.IsEmailTakenAsync(request.Email, null, cancellationToken))
        {
            return Result.Failure<Guid>(UserErrors.EmailAlreadyExists(request.Email));
        }
        if (await userRepository.IsMobileTakenAsync(request.Mobile, null, cancellationToken))
        {
            return Result.Failure<Guid>(UserErrors.MobileAlreadyExists(request.Mobile));
        }
        Result<string> result = await identityProviderService.RegisterUserAsync(new UserModel(request.Mobile,request.Email, request.Password, request.FirstName, request.LastName), cancellationToken);

        if (result.IsFailure)
        {
            return Result.Failure<Guid>(result.Error);
        }

        string passwordHash = encryptionService.Encrypt(request.Password);

        var user = User.Create(
            request.FirstName,
            request.LastName,
            request.Email,
            request.Mobile,
            identityId: result.Value,
            dateTimeProvider.UtcNow,
            passwordHash);

        userRepository.Insert(user);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return user.Id;
    }
}
