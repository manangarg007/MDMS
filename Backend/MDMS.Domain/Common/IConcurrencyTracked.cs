namespace MDMS.Domain.Common;

public interface IConcurrencyTracked
{
    Guid ConcurrencyToken { get; set; }
}
