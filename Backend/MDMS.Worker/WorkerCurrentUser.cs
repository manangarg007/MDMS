using MDMS.Application.Common.Interfaces;
using MDMS.Domain.Enums;

namespace MDMS.Worker;

internal sealed class WorkerCurrentUser : ICurrentUser
{
    public bool IsAuthenticated => false;
    public Guid? UserId => null;
    public string UserName => string.Empty;
    public UserRole? Role => null;
    public Guid? ZoneId => null;
}
