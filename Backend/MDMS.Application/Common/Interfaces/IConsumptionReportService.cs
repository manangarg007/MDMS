using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface IConsumptionReportService
{
    Task<ConsumptionReportDto> GetConsumptionAsync(
        ConsumptionReportQuery query, CancellationToken cancellationToken = default);
}
