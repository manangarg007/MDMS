using System.Security.Claims;
using MDMS.API.Controllers;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using MDMS.Domain.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace MDMS.Tests.Controllers;

public sealed class EnterpriseSettingsAuthorizationTests
{
    [Fact]
    public async Task GetEnterpriseSettings_WhenEnterpriseAdmin_ReturnsOk()
    {
        var controller = CreateController(UserRole.EnterpriseAdmin);

        var result = await controller.GetEnterpriseSettings();

        Assert.IsType<OkObjectResult>(result);
    }

    [Theory]
    [InlineData(UserRole.ZoneAdmin)]
    [InlineData(UserRole.EndUser)]
    public async Task GetEnterpriseSettings_WhenOtherAuthenticatedRole_ReturnsForbidden(UserRole role)
    {
        var controller = CreateController(role);

        var result = await controller.GetEnterpriseSettings();

        Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    [Fact]
    public async Task GetEnterpriseSettings_WhenAnonymous_ReturnsUnauthorized()
    {
        var controller = CreateController(null);

        var result = await controller.GetEnterpriseSettings();

        Assert.Equal(StatusCodes.Status401Unauthorized, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    [Fact]
    public void GetEnterpriseSettings_UsesExistingEnterpriseOnlyPolicy()
    {
        var authorize = typeof(SettingsController)
            .GetMethod(nameof(SettingsController.GetEnterpriseSettings))!
            .GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .Cast<AuthorizeAttribute>()
            .Single();

        Assert.Equal("EnterpriseOnly", authorize.Policy);
    }

    private static SettingsController CreateController(UserRole? role)
    {
        var controller = new SettingsController(new StubSettingsReadService(), settingsService: null!);
        var claims = role.HasValue
            ? new[] { new Claim(ClaimTypes.Role, role.Value.ToString()) }
            : [];
        var identity = new ClaimsIdentity(claims, role.HasValue ? "TestBearer" : null);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddControllers();
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(identity),
                RequestServices = services.BuildServiceProvider()
            }
        };
        return controller;
    }

    private sealed class StubSettingsReadService : ISettingsReadService
    {
        public Task<ZoneSettingsDto?> GetZoneSettingsAsync(Guid zoneId, CancellationToken cancellationToken = default) =>
            Task.FromResult<ZoneSettingsDto?>(null);

        public Task<EnterpriseSettingsDto?> GetEnterpriseSettingsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<EnterpriseSettingsDto?>(new EnterpriseSettingsDto(
                Guid.NewGuid(), 365, 30, 365, "UTC", "en", "INR", true, true));

        public Task<UserProfileDto?> GetUserProfileAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<UserProfileDto?>(null);
    }
}
