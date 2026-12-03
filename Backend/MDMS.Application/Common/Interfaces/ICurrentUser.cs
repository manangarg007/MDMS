using MDMS.Domain.Enums;

namespace MDMS.Application.Common.Interfaces;

public interface ICurrentUser
{
    Guid? UserId { get; }
    UserRole? Role { get; }
    Guid? ZoneId { get; }
    bool IsAuthenticated { get; }
}
