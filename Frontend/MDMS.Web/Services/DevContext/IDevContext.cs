using MDMS.Web.Configuration;

namespace MDMS.Web.Services.DevContext;

public interface IDevContext
{
    DevelopmentRole CurrentRole { get; }
    string DevelopmentCustomerId { get; }
    string DevelopmentZoneId { get; }
}
