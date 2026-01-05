using Identity.Service.Models;

namespace Identity.Service.Services;

public interface ITokenService
{
    string GenerateJwtToken(ApplicationUser user);
    string GenerateRefreshToken();
    bool ValidateToken(string token);
}
