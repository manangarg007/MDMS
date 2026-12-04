using MDMS.Domain.Entities;

namespace MDMS.Application.Common.Interfaces;

public interface IPasswordHasher
{
    string HashPassword(string password);
    bool VerifyPassword(string password, string encodedHash);
    Task<bool> VerifyLoginAsync(User user, string password, CancellationToken cancellationToken);
}
