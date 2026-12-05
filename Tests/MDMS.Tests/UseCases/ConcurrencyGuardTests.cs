using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Security;
using MDMS.Domain.Entities;
using MDMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Tests.UseCases;

public sealed class ConcurrencyGuardTests
{
    [Fact]
    public void EnsureCurrent_AcceptsMatchingVersion()
    {
        var version = Guid.NewGuid();
        ConcurrencyGuard.EnsureCurrent(version, version, "Zone");
    }

    [Fact]
    public void EnsureCurrent_RejectsMissingOrStaleVersion()
    {
        var current = Guid.NewGuid();
        Assert.Throws<ConcurrencyConflictException>(() => ConcurrencyGuard.EnsureCurrent(current, null, "Zone"));
        Assert.Throws<ConcurrencyConflictException>(() => ConcurrencyGuard.EnsureCurrent(current, Guid.NewGuid(), "Zone"));
    }

    [Fact]
    public void AdminEditableEntities_UseEfConcurrencyTokens()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=mdms_test;Username=test;Password=test")
            .Options;
        using var database = new ApplicationDbContext(options);

        foreach (var entity in new[] { typeof(Zone), typeof(Meter), typeof(User), typeof(Alert), typeof(ZoneSettings), typeof(EnterpriseSettings) })
        {
            Assert.True(database.Model.FindEntityType(entity)?.FindProperty("ConcurrencyToken")?.IsConcurrencyToken);
        }
    }
}
