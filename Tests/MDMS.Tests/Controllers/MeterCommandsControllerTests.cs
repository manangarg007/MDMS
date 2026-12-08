using System.Security.Claims;
using MDMS.API.Controllers;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Domain.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace MDMS.Tests.Controllers;

public sealed class MeterCommandsControllerTests
{
    [Fact]
    public async Task CreateBulkCommand_WhenUnauthenticated_ReturnsUnauthorized()
    {
        var controller = CreateController();
        AttachAnonymous(controller);

        var result = await controller.CreateBulkCommand(
            new CreateBulkCommandRequest(MeterCommandType.PingMeter, [Guid.NewGuid()]));

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status401Unauthorized, objectResult.StatusCode);
    }

    [Fact]
    public async Task CreateBulkCommand_WhenEndUser_ReturnsForbidden()
    {
        var controller = CreateController();
        AttachPrincipal(controller, Guid.NewGuid(), UserRole.EndUser, Guid.NewGuid());

        var result = await controller.CreateBulkCommand(
            new CreateBulkCommandRequest(MeterCommandType.PingMeter, [Guid.NewGuid()]));

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, objectResult.StatusCode);
    }

    [Fact]
    public async Task CreateBulkCommand_WhenZoneAdmin_ReturnsCreatedSummary()
    {
        var controller = CreateController();
        var userId = Guid.NewGuid();
        var zoneId = Guid.NewGuid();
        AttachPrincipal(controller, userId, UserRole.ZoneAdmin, zoneId);

        var result = await controller.CreateBulkCommand(
            new CreateBulkCommandRequest(MeterCommandType.RequestLatestReading, [Guid.NewGuid(), Guid.NewGuid()]));

        var createdResult = Assert.IsType<CreatedAtActionResult>(result);
        Assert.Equal(nameof(MeterCommandsController.GetBulkCommandRequestById), createdResult.ActionName);
        var summary = Assert.IsType<BulkCommandRequestSummaryDto>(createdResult.Value);
        Assert.Equal(MeterCommandType.RequestLatestReading, summary.CommandType);
        Assert.Equal(2, summary.TotalCount);
    }

    [Fact]
    public async Task GetBulkCommandRequestById_WhenMissing_ReturnsNotFoundProblem()
    {
        var controller = CreateController(returnSummary: false);
        AttachPrincipal(controller, Guid.NewGuid(), UserRole.EnterpriseAdmin, null);

        var result = await controller.GetBulkCommandRequestById(Guid.NewGuid());

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status404NotFound, objectResult.StatusCode);
    }

    [Fact]
    public async Task GetBulkCommandRequestById_WhenUnauthenticated_ReturnsUnauthorized()
    {
        var controller = CreateController();
        AttachAnonymous(controller);

        var result = await controller.GetBulkCommandRequestById(Guid.NewGuid());

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status401Unauthorized, objectResult.StatusCode);
    }

    [Fact]
    public async Task GetBulkCommandRequestById_WhenEndUser_ReturnsForbidden()
    {
        var controller = CreateController();
        AttachPrincipal(controller, Guid.NewGuid(), UserRole.EndUser, Guid.NewGuid());

        var result = await controller.GetBulkCommandRequestById(Guid.NewGuid());

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, objectResult.StatusCode);
    }

    [Fact]
    public async Task GetMeterCommands_WhenUnauthenticated_ReturnsUnauthorized()
    {
        var controller = CreateController();
        AttachAnonymous(controller);

        var result = await controller.GetMeterCommands(Guid.NewGuid());

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status401Unauthorized, objectResult.StatusCode);
    }

    [Fact]
    public async Task GetMeterCommands_WhenEndUser_ReturnsForbidden()
    {
        var controller = CreateController();
        AttachPrincipal(controller, Guid.NewGuid(), UserRole.EndUser, Guid.NewGuid());

        var result = await controller.GetMeterCommands(Guid.NewGuid());

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, objectResult.StatusCode);
    }

    [Fact]
    public async Task GetMeterCommands_WhenInvalidSortField_ReturnsBadRequestProblem()
    {
        var controller = CreateController();
        AttachPrincipal(controller, Guid.NewGuid(), UserRole.EnterpriseAdmin, null);

        var result = await controller.GetMeterCommands(Guid.NewGuid(), sortBy: "unsupportedField");

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, objectResult.StatusCode);
    }

    private static MeterCommandsController CreateController(bool returnSummary = true) =>
        new(
            new StubBulkCommandService(),
            new StubBulkCommandReadService(returnSummary),
            NullLogger<MeterCommandsController>.Instance);

    private static void AttachPrincipal(
        ControllerBase controller,
        Guid userId,
        UserRole role,
        Guid? zoneId)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId.ToString()),
            new(ClaimTypes.Role, role.ToString())
        };
        if (zoneId.HasValue)
        {
            claims.Add(new Claim("zoneId", zoneId.Value.ToString()));
        }

        SetHttpContext(controller, new ClaimsPrincipal(new ClaimsIdentity(claims, "TestBearer")));
    }

    private static void AttachAnonymous(ControllerBase controller) =>
        SetHttpContext(controller, new ClaimsPrincipal(new ClaimsIdentity()));

    private static void SetHttpContext(ControllerBase controller, ClaimsPrincipal user)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddControllers();
        var provider = services.BuildServiceProvider();

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = user,
                RequestServices = provider
            }
        };
    }

    private sealed class StubBulkCommandService : IBulkCommandService
    {
        public Task<BulkCommandRequestSummaryDto> CreateBulkCommandAsync(
            CreateBulkCommandRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new BulkCommandRequestSummaryDto(
                Guid.NewGuid(),
                request.CommandType,
                MeterCommandStatus.Pending,
                Guid.NewGuid(),
                "Admin",
                null,
                null,
                request.MeterIds.Count,
                0,
                0,
                DateTimeOffset.UtcNow,
                null,
                null));
    }

    private sealed class StubBulkCommandReadService : IBulkCommandReadService
    {
        private readonly bool _returnSummary;

        public StubBulkCommandReadService(bool returnSummary)
        {
            _returnSummary = returnSummary;
        }

        public Task<PagedResult<BulkCommandRequestSummaryDto>> GetBulkCommandRequestsAsync(
            BulkCommandRequestQueryParams query,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new PagedResult<BulkCommandRequestSummaryDto>([], 0, query.Page, query.PageSize));

        public Task<BulkCommandRequestSummaryDto?> GetBulkCommandRequestByIdAsync(
            Guid id,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(_returnSummary
                ? new BulkCommandRequestSummaryDto(
                    id,
                    MeterCommandType.PingMeter,
                    MeterCommandStatus.Pending,
                    Guid.NewGuid(),
                    "Admin",
                    null,
                    null,
                    1,
                    0,
                    0,
                    DateTimeOffset.UtcNow,
                    null,
                    null)
                : null);

        public Task<PagedResult<MeterCommandDto>> GetMeterCommandsAsync(
            Guid bulkCommandRequestId,
            MeterCommandQueryParams query,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new PagedResult<MeterCommandDto>([], 0, query.Page, query.PageSize));
    }
}
