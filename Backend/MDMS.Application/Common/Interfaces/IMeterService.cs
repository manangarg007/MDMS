using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface IMeterService
{
    Task<MeterDto> CreateMeterAsync(
        CreateMeterRequest request,
        CancellationToken cancellationToken = default);

    Task<MeterDto> UpdateMeterAsync(
        Guid id,
        UpdateMeterRequest request,
        CancellationToken cancellationToken = default);

    Task<MeterDto> SetMeterStatusAsync(
        Guid id,
        SetMeterStatusRequest request,
        CancellationToken cancellationToken = default);
}
