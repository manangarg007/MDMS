using MDMS.Application.Common.Exceptions;

namespace MDMS.Application.Common.Security;

public static class ConcurrencyGuard
{
    public static void EnsureCurrent(Guid actual, Guid? expected, string resource)
    {
        if (!expected.HasValue || expected.Value != actual)
            throw new ConcurrencyConflictException(resource);
    }
}
