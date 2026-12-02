using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface ICustomerReadService
{
    Task<PagedResult<UserDto>> GetUsersAsync(
        CustomerQueryParams query,
        CancellationToken cancellationToken = default);

    Task<PagedResult<CustomerDto>> GetCustomersAsync(
        CustomerQueryParams query,
        CancellationToken cancellationToken = default);

    Task<CustomerDetailsDto?> GetCustomerByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}
