using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface IUserPreferenceStore
{
    Task<UserPreferencesDto?> GetAsync(Guid userId, CancellationToken cancellationToken);

    Task<UserPreferencesDto?> UpdateAsync(
        Guid userId, UpdateUserPreferencesRequest request, CancellationToken cancellationToken);
}
