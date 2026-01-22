using System.Security.Cryptography;

namespace KeytShop.Backend.WebApi.Services;

public interface ITokenService
{
    string GenerateRandomToken(int bytes = 32);
    // JWT Generation will be in AuthController or here if refactored
}

public class TokenService : ITokenService
{
    public string GenerateRandomToken(int bytes = 32)
    {
        return Convert.ToHexString(RandomNumberGenerator.GetBytes(bytes));
    }
}
