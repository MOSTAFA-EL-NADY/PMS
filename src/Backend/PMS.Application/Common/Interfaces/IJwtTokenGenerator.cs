using PMS.Domain.Entities;

namespace PMS.Application.Common.Interfaces;

public record GeneratedToken(string Token, DateTime ExpiresAt);

public interface IJwtTokenGenerator
{
    GeneratedToken Generate(User user, string roleName);
}
