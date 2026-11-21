namespace OrderPro.Modules.Identity.Application.Abstractions.Security;

public interface IHashingService
{
    string Hash(string input);

    bool Verify(string input, string hash);
}
