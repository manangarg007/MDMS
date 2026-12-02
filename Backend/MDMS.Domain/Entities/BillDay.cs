using MDMS.Domain.Common;

namespace MDMS.Domain.Entities;

public sealed class BillDay : BaseEntity
{
    public BillDay()
    {
    }

    public BillDay(Guid id)
    {
        Id = id;
    }

    public Guid BillId { get; set; }
    public DateOnly Date { get; set; }
    public decimal Reading { get; set; }
    public decimal Consumption { get; set; }
    public decimal Cost { get; set; }

    public Bill Bill { get; set; } = null!;
}
