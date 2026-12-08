using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface IBillService
{
    Task<BillDetailsDto> GenerateBillAsync(
        GenerateBillRequest request,
        CancellationToken cancellationToken = default);
}
