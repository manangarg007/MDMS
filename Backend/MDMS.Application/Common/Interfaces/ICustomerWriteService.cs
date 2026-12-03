using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface ICustomerWriteService
{
    Task<CustomerDto> CreateCustomerAsync(
        CreateCustomerRequest request,
        CancellationToken cancellationToken = default);

    Task<UserDto> CreateUserWithCredentialsAsync(
        CreateUserWithCredentialsRequest request,
        CancellationToken cancellationToken = default);

    Task<CustomerDto> UpdateCustomerAsync(
        Guid id,
        UpdateCustomerRequest request,
        CancellationToken cancellationToken = default);

    Task<CustomerDto> SetCustomerStatusAsync(
        Guid id,
        SetCustomerStatusRequest request,
        CancellationToken cancellationToken = default);
}
