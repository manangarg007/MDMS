using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.Settings;
using MDMS.Domain.Common;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Tests.UseCases.Settings;

public sealed class SettingsServiceTests
{
    [Fact]
    public async Task UpdateZoneSettingsAsync_WhenZoneAdminInOwnZone_SavesAndAudits()
    {
        var zoneId = Guid.NewGuid();
        var zone = new Zone(zoneId) { Code = "Z01", Name = "Koramangala" };
        var existing = new ZoneSettings(Guid.NewGuid()) { ZoneId = zoneId };
        var db = new InMemorySettingsDbContext([zone], [existing], [], [], []);
        var service = new SettingsService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Zone Admin", UserRole.ZoneAdmin, zoneId),
            new UnusedPreferenceStore());

        var result = await service.UpdateZoneSettingsAsync(
            zoneId,
            new UpdateZoneSettingsRequest(800m, 20m, 210m, 245m, true, 10, 12, true, true, existing.ConcurrencyToken));

        Assert.Equal(800m, result.HighConsumptionThreshold);
        Assert.True(result.SmsNotifications);
        var audit = Assert.Single(db.AuditLogStore);
        Assert.Equal("UpdateZoneSettings", audit.Action);
    }

    [Fact]
    public async Task UpdateZoneSettingsAsync_WhenZoneAdminRequestsOtherZone_ThrowsForbidden()
    {
        var db = new InMemorySettingsDbContext([], [], [], [], []);
        var service = new SettingsService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Zone Admin", UserRole.ZoneAdmin, Guid.NewGuid()),
            new UnusedPreferenceStore());

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.UpdateZoneSettingsAsync(
                Guid.NewGuid(),
                new UpdateZoneSettingsRequest(700m, 15m, 205m, 250m, true, 15, 24, true, false)));
    }

    [Fact]
    public async Task UpdateZoneSettingsAsync_WhenThresholdsInverted_ThrowsValidationError()
    {
        var zoneId = Guid.NewGuid();
        var db = new InMemorySettingsDbContext([new Zone(zoneId) { Code = "Z01", Name = "Koramangala" }], [], [], [], []);
        var service = new SettingsService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Zone Admin", UserRole.ZoneAdmin, zoneId),
            new UnusedPreferenceStore());

        var ex = await Assert.ThrowsAsync<DomainValidationException>(() =>
            service.UpdateZoneSettingsAsync(
                zoneId,
                new UpdateZoneSettingsRequest(100m, 200m, 205m, 250m, true, 15, 24, true, false)));

        Assert.True(ex.Errors.ContainsKey("lowConsumptionThreshold"));
    }

    [Fact]
    public async Task UpdateEnterpriseSettingsAsync_UpdatesAndAudits()
    {
        var settings = new EnterpriseSettings(Guid.NewGuid());
        var db = new InMemorySettingsDbContext([], [], [settings], [], []);
        var service = new SettingsService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Enterprise", UserRole.EnterpriseAdmin, null),
            new UnusedPreferenceStore());

        var result = await service.UpdateEnterpriseSettingsAsync(
            new UpdateEnterpriseSettingsRequest(180, 15, 365, "Asia/Kolkata", "hi-IN", "inr", false, true, settings.ConcurrencyToken));

        Assert.Equal(15, result.AutoLogoutMinutes);
        Assert.Equal("INR", result.Currency);
        var audit = Assert.Single(db.AuditLogStore);
        Assert.Equal("UpdateEnterpriseSettings", audit.Action);
    }

    [Fact]
    public async Task UpdateProfileAndNotificationPreferences_PersistsChangesForSelf()
    {
        var userId = Guid.NewGuid();
        var user = new User(userId)
        {
            Code = "U001",
            Name = "Aarav",
            Email = "u001@customers.mdms.in",
            Role = UserRole.EndUser,
            Status = UserStatus.Active
        };
        var db = new InMemorySettingsDbContext([], [], [], [user], []);
        var service = new SettingsService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, userId, "Aarav", UserRole.EndUser, null),
            new UnusedPreferenceStore());

        var prefs = await service.UpdateNotificationPreferencesAsync(
            userId,
            new UpdateNotificationPreferencesRequest(false, true));
        Assert.False(prefs.EmailEnabled);
        Assert.True(prefs.SmsEnabled);

        var profile = await service.UpdateUserProfileAsync(
            userId,
            new UpdateUserProfileRequest("Aarav Updated", "aarav.new@customers.mdms.in", "+91-98450-12345"));
        Assert.Equal("Aarav Updated", profile.Name);
        Assert.Equal("aarav.new@customers.mdms.in", profile.Email);
        Assert.False(profile.NotificationPreferences.EmailEnabled);
        Assert.True(profile.NotificationPreferences.SmsEnabled);
    }

    private sealed class UnusedPreferenceStore : IUserPreferenceStore
    {
        public Task<UserPreferencesDto?> GetAsync(Guid userId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<UserPreferencesDto?> UpdateAsync(Guid userId, UpdateUserPreferencesRequest request, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed record TestCurrentUser(
        bool IsAuthenticated,
        Guid? UserId,
        string UserName,
        UserRole? Role,
        Guid? ZoneId) : ICurrentUser;

    private sealed class InMemorySettingsDbContext(
        List<Zone> zones,
        List<ZoneSettings> zoneSettings,
        List<EnterpriseSettings> enterpriseSettings,
        List<User> users,
        List<UserNotificationPreference> preferences) : IApplicationDbContext
    {
        public List<Zone> ZoneStore { get; } = zones;
        public List<ZoneSettings> ZoneSettingsStore { get; } = zoneSettings;
        public List<EnterpriseSettings> EnterpriseSettingsStore { get; } = enterpriseSettings;
        public List<User> UserStore { get; } = users;
        public List<UserNotificationPreference> PreferenceStore { get; } = preferences;
        public List<AuditLog> AuditLogStore { get; } = [];

        public IQueryable<User> Users => UserStore.AsQueryable();
        public IQueryable<Zone> Zones => ZoneStore.AsQueryable();
        public IQueryable<Meter> Meters => Array.Empty<Meter>().AsQueryable();
        public IQueryable<MeterReading> MeterReadings => Array.Empty<MeterReading>().AsQueryable();
        public IQueryable<Bill> Bills => Array.Empty<Bill>().AsQueryable();
        public IQueryable<BillDay> BillDays => Array.Empty<BillDay>().AsQueryable();
        public IQueryable<Alert> Alerts => Array.Empty<Alert>().AsQueryable();
        public IQueryable<Notification> Notifications => Array.Empty<Notification>().AsQueryable();
        public IQueryable<AuditLog> AuditLogs => AuditLogStore.AsQueryable();
        public IQueryable<ZoneSettings> ZoneSettings => ZoneSettingsStore.AsQueryable();
        public IQueryable<EnterpriseSettings> EnterpriseSettings => EnterpriseSettingsStore.AsQueryable();
        public IQueryable<UserNotificationPreference> UserNotificationPreferences => PreferenceStore.AsQueryable();
        public IQueryable<PasswordResetToken> PasswordResetTokens => Array.Empty<PasswordResetToken>().AsQueryable();
        public IQueryable<MailMessage> MailMessages => Array.Empty<MailMessage>().AsQueryable();

        public void AddEntity<TEntity>(TEntity entity) where TEntity : class
        {
            if (entity is ZoneSettings zs) ZoneSettingsStore.Add(zs);
            else if (entity is EnterpriseSettings es) EnterpriseSettingsStore.Add(es);
            else if (entity is UserNotificationPreference pref) PreferenceStore.Add(pref);
            else if (entity is AuditLog log) AuditLogStore.Add(log);
        }

        public void UpdateEntity<TEntity>(TEntity entity) where TEntity : class { }
        public void RemoveEntity<TEntity>(TEntity entity) where TEntity : class { }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
    }

    private sealed class InMemoryExecutor : IAsyncQueryableExecutor
    {
        public Task<int> CountAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            Task.FromResult(query.Count());

        public Task<List<T>> ToListAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            Task.FromResult(query.ToList());

        public Task<T?> FirstOrDefaultAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            Task.FromResult(query.FirstOrDefault());

        public Task<bool> AnyAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            Task.FromResult(query.Any());
    }
}
