using MDMS.Domain.Common;
using MDMS.Domain.Enums;

namespace MDMS.Domain.Entities;

public sealed class Bill : BaseEntity
{
    public Bill()
    {
    }

    public Bill(Guid id)
    {
        Id = id;
    }

    public string Code { get; set; } = string.Empty;
    public Guid UserId { get; set; }
    public Guid MeterId { get; set; }
    public string BillingMonth { get; set; } = string.Empty;
    public decimal Units { get; set; }
    public decimal Amount { get; set; }
    public DateOnly GeneratedDate { get; set; }
    public DateOnly DueDate { get; set; }
    public DateOnly? PaidDate { get; set; }
    public BillStatus Status { get; set; } = BillStatus.Pending;

    public User User { get; set; } = null!;
    public Meter Meter { get; set; } = null!;
    public ICollection<BillDay> DailyBreakdowns { get; set; } = new List<BillDay>();
}
