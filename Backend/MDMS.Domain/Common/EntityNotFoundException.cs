namespace MDMS.Domain.Common;

public sealed class EntityNotFoundException : DomainException
{
    public EntityNotFoundException(string message) : base(message)
    {
    }
}
