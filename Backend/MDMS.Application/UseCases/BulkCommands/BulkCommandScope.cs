using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.BulkCommands;

internal static class BulkCommandScope
{
    public static (Guid UserId, UserRole Role, Guid? ZoneId) EnsureAuthorizedAdmin(ICurrentUser currentUser)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue || currentUser.UserId.Value == Guid.Empty)
        {
            throw new ForbiddenAccessException("Authenticated administrator identity is required.");
        }

        if (currentUser.Role != UserRole.ZoneAdmin && currentUser.Role != UserRole.EnterpriseAdmin)
        {
            throw new ForbiddenAccessException("Only Zone or Enterprise administrators can access bulk meter commands.");
        }

        if (currentUser.Role == UserRole.ZoneAdmin && (!currentUser.ZoneId.HasValue || currentUser.ZoneId.Value == Guid.Empty))
        {
            throw new ForbiddenAccessException("Zone administrator account is not assigned to a zone.");
        }

        return (currentUser.UserId.Value, currentUser.Role.Value, currentUser.ZoneId);
    }
}
