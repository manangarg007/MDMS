using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Infrastructure.Persistence;

public sealed class UserPreferenceStore(ApplicationDbContext db) : IUserPreferenceStore
{
    public Task<UserPreferencesDto?> GetAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Users
            .Where(user => user.Id == userId)
            .Select(user => new UserPreferencesDto(user.PreferredLanguage, user.PreferredTheme))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<UserPreferencesDto?> UpdateAsync(
        Guid userId, UpdateUserPreferencesRequest request, CancellationToken cancellationToken)
    {
        var updated = await db.Users
            .Where(user => user.Id == userId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(user => user.PreferredLanguage, user => request.Language ?? user.PreferredLanguage)
                .SetProperty(user => user.PreferredTheme, user => request.Theme ?? user.PreferredTheme),
                cancellationToken);

        return updated == 0 ? null : await GetAsync(userId, cancellationToken);
    }
}
