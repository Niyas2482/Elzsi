using Elzsi.Api.Entities;

namespace Elzsi.Api.IServices;

public interface ITokenService
{
    (string Token, DateTime ExpiresAtUtc) CreateAccessToken(User user, IEnumerable<string> roles, string panel);
    (string Raw, string Hash) CreateRefreshToken();
    string Hash(string rawToken);
}