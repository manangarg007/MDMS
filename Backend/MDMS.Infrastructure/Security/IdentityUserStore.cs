using MDMS.Domain.Entities;
using MDMS.Domain.Enums;
using MDMS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Infrastructure.Security;

public sealed class IdentityUserStore(ApplicationDbContext db)
    : IUserPasswordStore<User>, IUserEmailStore<User>, IUserRoleStore<User>
{
    public async Task<IdentityResult> CreateAsync(User user, CancellationToken cancellationToken)
    {
        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success;
    }

    public async Task<IdentityResult> UpdateAsync(User user, CancellationToken cancellationToken)
    {
        db.Users.Update(user);
        await db.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success;
    }

    public Task<IdentityResult> DeleteAsync(User user, CancellationToken cancellationToken) =>
        Task.FromResult(IdentityResult.Failed(new IdentityError
        {
            Code = "UseAccountDeactivation",
            Description = "Deactivate the account through MDMS account management."
        }));

    public Task<User?> FindByIdAsync(string userId, CancellationToken cancellationToken) =>
        Guid.TryParse(userId, out var id)
            ? db.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Id == id, cancellationToken)
            : Task.FromResult<User?>(null);

    public Task<User?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken) =>
        FindByEmailAsync(normalizedUserName, cancellationToken);

    public Task<User?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().FirstOrDefaultAsync(
            user => user.Email.ToUpper() == normalizedEmail, cancellationToken);

    public Task<string> GetUserIdAsync(User user, CancellationToken cancellationToken) =>
        Task.FromResult(user.Id.ToString());

    public Task<string?> GetUserNameAsync(User user, CancellationToken cancellationToken) =>
        GetEmailAsync(user, cancellationToken);

    public Task SetUserNameAsync(User user, string? userName, CancellationToken cancellationToken) =>
        SetEmailAsync(user, userName, cancellationToken);

    public Task<string?> GetNormalizedUserNameAsync(User user, CancellationToken cancellationToken) =>
        GetNormalizedEmailAsync(user, cancellationToken);

    public Task SetNormalizedUserNameAsync(User user, string? normalizedName, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task<string?> GetEmailAsync(User user, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(user.Email);

    public Task SetEmailAsync(User user, string? email, CancellationToken cancellationToken)
    {
        user.Email = email ?? string.Empty;
        return Task.CompletedTask;
    }

    public Task<string?> GetNormalizedEmailAsync(User user, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(user.Email.ToUpperInvariant());

    public Task SetNormalizedEmailAsync(User user, string? normalizedEmail, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task<bool> GetEmailConfirmedAsync(User user, CancellationToken cancellationToken) =>
        Task.FromResult(false);

    public Task SetEmailConfirmedAsync(User user, bool confirmed, CancellationToken cancellationToken) =>
        throw new NotSupportedException("Email confirmation is not managed by this store.");

    public Task<string?> GetPasswordHashAsync(User user, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(user.PasswordHash);

    public Task<bool> HasPasswordAsync(User user, CancellationToken cancellationToken) =>
        Task.FromResult(!string.IsNullOrEmpty(user.PasswordHash));

    public Task SetPasswordHashAsync(User user, string? passwordHash, CancellationToken cancellationToken)
    {
        user.PasswordHash = passwordHash ?? string.Empty;
        return Task.CompletedTask;
    }

    internal async Task<bool> TryUpgradePasswordAsync(
        Guid userId, string originalHash, string upgradedHash, CancellationToken cancellationToken)
    {
        var updated = await db.Users
            .Where(user => user.Id == userId && user.Status == UserStatus.Active
                && user.PasswordHash == originalHash)
            .ExecuteUpdateAsync(setters => setters.SetProperty(user => user.PasswordHash, upgradedHash),
                cancellationToken);
        return updated == 1;
    }

    public async Task AddToRoleAsync(User user, string normalizedRoleName, CancellationToken cancellationToken)
    {
        var role = await FindRoleAsync(normalizedRoleName, cancellationToken);
        user.Role = role?.Id ?? throw new InvalidOperationException("The MDMS role does not exist.");
    }

    public Task RemoveFromRoleAsync(User user, string normalizedRoleName, CancellationToken cancellationToken) =>
        throw new NotSupportedException("An MDMS account must have one role. Assign a replacement role.");

    public async Task<IList<string>> GetRolesAsync(User user, CancellationToken cancellationToken)
    {
        var roleName = await db.Set<MdmsIdentityRole>()
            .Where(role => role.Id == user.Role)
            .Select(role => role.Name)
            .SingleOrDefaultAsync(cancellationToken);
        return roleName is null ? [] : [roleName];
    }

    public async Task<bool> IsInRoleAsync(User user, string normalizedRoleName, CancellationToken cancellationToken) =>
        (await FindRoleAsync(normalizedRoleName, cancellationToken))?.Id == user.Role;

    public async Task<IList<User>> GetUsersInRoleAsync(string normalizedRoleName, CancellationToken cancellationToken)
    {
        var role = await FindRoleAsync(normalizedRoleName, cancellationToken);
        return role is null
            ? []
            : await db.Users.AsNoTracking().Where(user => user.Role == role.Id).ToListAsync(cancellationToken);
    }

    private Task<MdmsIdentityRole?> FindRoleAsync(string normalizedName, CancellationToken cancellationToken) =>
        db.Set<MdmsIdentityRole>().SingleOrDefaultAsync(role => role.NormalizedName == normalizedName, cancellationToken);

    public void Dispose() { }
}

internal sealed class MdmsIdentityRole
{
    public UserRole Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string NormalizedName { get; set; } = string.Empty;
}

internal sealed class IdentityRoleStore(ApplicationDbContext db) : IRoleStore<MdmsIdentityRole>
{
    public Task<MdmsIdentityRole?> FindByIdAsync(string roleId, CancellationToken cancellationToken) =>
        Enum.TryParse<UserRole>(roleId, out var id)
            ? db.Set<MdmsIdentityRole>().AsNoTracking()
                .SingleOrDefaultAsync(role => role.Id == id, cancellationToken)
            : Task.FromResult<MdmsIdentityRole?>(null);

    public Task<MdmsIdentityRole?> FindByNameAsync(string normalizedRoleName, CancellationToken cancellationToken) =>
        db.Set<MdmsIdentityRole>().AsNoTracking()
            .SingleOrDefaultAsync(role => role.NormalizedName == normalizedRoleName, cancellationToken);

    public Task<string> GetRoleIdAsync(MdmsIdentityRole role, CancellationToken cancellationToken) =>
        Task.FromResult(role.Id.ToString());

    public Task<string?> GetRoleNameAsync(MdmsIdentityRole role, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(role.Name);

    public Task<string?> GetNormalizedRoleNameAsync(MdmsIdentityRole role, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(role.NormalizedName);

    public Task SetRoleNameAsync(MdmsIdentityRole role, string? roleName, CancellationToken cancellationToken)
    {
        role.Name = roleName ?? string.Empty;
        return Task.CompletedTask;
    }

    public Task SetNormalizedRoleNameAsync(MdmsIdentityRole role, string? normalizedName,
        CancellationToken cancellationToken)
    {
        role.NormalizedName = normalizedName ?? string.Empty;
        return Task.CompletedTask;
    }

    public Task<IdentityResult> CreateAsync(MdmsIdentityRole role, CancellationToken cancellationToken) =>
        FixedRoleResult();

    public Task<IdentityResult> UpdateAsync(MdmsIdentityRole role, CancellationToken cancellationToken) =>
        FixedRoleResult();

    public Task<IdentityResult> DeleteAsync(MdmsIdentityRole role, CancellationToken cancellationToken) =>
        FixedRoleResult();

    private static Task<IdentityResult> FixedRoleResult() =>
        Task.FromResult(IdentityResult.Failed(new IdentityError
        {
            Code = "FixedMdmsRoles",
            Description = "MDMS roles are defined by the application."
        }));

    public void Dispose() { }
}
