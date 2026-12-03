namespace MDMS.Domain.Common;

public sealed class DuplicateEmailException : DomainException
{
    public DuplicateEmailException(string email)
        : base($"An account with email '{email}' already exists.")
    {
    }
}
