using MDMS.Domain.Common;
using MDMS.Domain.Enums;

namespace MDMS.Domain.Entities;

public sealed class Zone : BaseEntity, IConcurrencyTracked
{
    public Zone()
    {
    }

    public Zone(Guid id)
    {
        Id = id;
    }

    public Guid ConcurrencyToken { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string Pincode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public Guid? AdminId { get; set; }
    public ZoneStatus Status { get; set; } = ZoneStatus.Active;

    public User? Admin { get; set; }
    public ZoneSettings? Settings { get; set; }
    public ICollection<User> Users { get; set; } = new List<User>();
    public ICollection<Meter> Meters { get; set; } = new List<Meter>();
    public ICollection<Alert> Alerts { get; set; } = new List<Alert>();
}
