using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface IUserService
{
    Task<UserDto> CreateUserWithCredentialsAsync(
        CreateUserWithCredentialsRequest request,
        CancellationToken cancellationToken = default);

    Task<UserDto> UpdateUserAsync(
        Guid id,
        UpdateUserRequest request,
        CancellationToken cancellationToken = default);

    Task<UserDto> SetUserStatusAsync(
        Guid id,
        SetUserStatusRequest request,
        CancellationToken cancellationToken = default);
}
