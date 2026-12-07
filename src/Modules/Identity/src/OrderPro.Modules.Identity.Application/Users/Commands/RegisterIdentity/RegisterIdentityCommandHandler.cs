using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Abstractions.Security;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.Application.Users.Commands.RegisterIdentity;

internal sealed class RegisterIdentityCommandHandler(
    IIdentityProviderService identityProviderService,
    IEncryptionService encryptionService,
    IUserRepository userRepository,
    IUnitOfWork unitOfWork)
    : ICommandHandler<RegisterIdentityCommand, Guid>
{
    public async Task<Result<Guid>> Handle(RegisterIdentityCommand request, CancellationToken cancellationToken)
    {
        User? user = await userRepository.GetAsync(request.UserId, cancellationToken);
        if(user == null)
        {
            return Result.Failure<Guid>(IdentityProviderErrors.UserNotFound);
        }
        
        Result<string> result = await identityProviderService.RegisterUserAsync(new UserModel(request.UserId, request.Mobile,request.Email, request.Password, request.FirstName, request.LastName), cancellationToken);

        if (result.IsFailure)
        {
            return Result.Failure<Guid>(result.Error);
        }

        string passwordHash = encryptionService.Encrypt(request.Password);

        DateTime now = DateTime.UtcNow;
        user.SetIdentity(result.Value, now);
        user.SetPasswordHash(passwordHash, now);
        user.SetStatus(UserStatus.Active, now);        

        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (Guid.TryParse(result.Value, out Guid identityId))
        {
            return identityId;
        }

        return Guid.Empty;
    }
}
