namespace MDMS.Domain.Common;

public sealed class ForbiddenDomainException : DomainException
{
    public ForbiddenDomainException(string message) : base(message)
    {
    }
}
