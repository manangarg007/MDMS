using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface IBillReadService
{
    Task<PagedResult<BillDto>> GetBillsAsync(
        BillQueryParams query,
        CancellationToken cancellationToken = default);

    Task<BillDetailsDto?> GetBillByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<TariffDto> GetActiveTariffAsync(
        CancellationToken cancellationToken = default);
}
