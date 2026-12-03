using MDMS.Domain.Enums;

namespace MDMS.Application.Common.Interfaces;

public interface ICurrentUser
{
    bool IsAuthenticated { get; }
    Guid? UserId { get; }
    string UserName { get; }
    UserRole? Role { get; }
    Guid? ZoneId { get; }
}
