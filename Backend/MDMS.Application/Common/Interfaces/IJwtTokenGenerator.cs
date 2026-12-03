using MDMS.Domain.Entities;

namespace MDMS.Application.Common.Interfaces;

public sealed record GeneratedTokenDto(string AccessToken, DateTimeOffset ExpiresAtUtc);

public interface IJwtTokenGenerator
{
    GeneratedTokenDto GenerateToken(User user);
}
