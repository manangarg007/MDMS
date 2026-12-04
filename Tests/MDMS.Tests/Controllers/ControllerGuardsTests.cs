using System.Security.Claims;
using MDMS.API.Controllers;
using MDMS.API.Security;
using MDMS.API.Services;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Domain.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace MDMS.Tests.Controllers;

public sealed class ControllerGuardsTests
{
    [Fact]
    public async Task GetEnterpriseDashboard_WhenZoneAdmin_ReturnsForbidden()
    {
        var controller = new DashboardController(new StubDashboardReadService());
        AttachPrincipal(controller, Guid.NewGuid(), UserRole.ZoneAdmin, Guid.NewGuid(), requireAuthForReads: true);

        var result = await controller.GetEnterpriseDashboard();

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, objectResult.StatusCode);
    }

    [Fact]
    public async Task GetZones_WhenUnauthenticatedAndRequireAuthForReads_ReturnsUnauthorized()
    {
        var controller = new ZonesController(
            new StubZoneReadService(),
            new StubZoneService(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<ZonesController>.Instance);
        AttachAnonymous(controller, requireAuthForReads: true);

        var result = await controller.GetZones();

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status401Unauthorized, objectResult.StatusCode);
    }

    [Fact]
    public async Task GetZones_WhenUnauthenticatedAndReadsOpen_AllowsPhase1Compat()
    {
        var controller = new ZonesController(
            new StubZoneReadService(),
            new StubZoneService(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<ZonesController>.Instance);
        AttachAnonymous(controller, requireAuthForReads: false);

        var result = await controller.GetZones();

        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public async Task GetZoneDashboard_WhenZoneAdminRequestsOtherZone_ReturnsForbidden()
    {
        var ownZoneId = Guid.NewGuid();
        var otherZoneId = Guid.NewGuid();
        var controller = new DashboardController(new StubDashboardReadService());
        AttachPrincipal(controller, Guid.NewGuid(), UserRole.ZoneAdmin, ownZoneId, requireAuthForReads: true);

        var result = await controller.GetZoneDashboard(otherZoneId);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, objectResult.StatusCode);
    }

    [Fact]
    public async Task GetMeters_WhenZoneAdminOmitsZoneId_ForcesAssignedZoneId()
    {
        var ownZoneId = Guid.NewGuid();
        var meterService = new CapturingMeterReadService();
        var controller = new MetersController(
            meterService,
            new StubMeterService(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<MetersController>.Instance);
        AttachPrincipal(controller, Guid.NewGuid(), UserRole.ZoneAdmin, ownZoneId, requireAuthForReads: true);

        var result = await controller.GetMeters(zoneId: null);

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal(ownZoneId, meterService.LastQuery?.ZoneId);
    }

    [Fact]
    public async Task GetAuditLogs_WhenZoneAdmin_ReturnsForbidden()
    {
        var accessor = new HttpContextAccessor();
        var controller = new AuditLogsController(new StubAuditLogReadService(), new HttpContextCurrentUser(accessor));
        AttachPrincipal(controller, Guid.NewGuid(), UserRole.ZoneAdmin, Guid.NewGuid(), requireAuthForReads: true);
        accessor.HttpContext = controller.HttpContext;

        var result = await controller.GetAuditLogs();

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, objectResult.StatusCode);
    }

    private static void AttachPrincipal(
        ControllerBase controller,
        Guid userId,
        UserRole role,
        Guid? zoneId,
        bool requireAuthForReads)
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

        var identity = new ClaimsIdentity(claims, "TestBearer");
        SetHttpContext(controller, new ClaimsPrincipal(identity), requireAuthForReads);
    }

    private static void AttachAnonymous(ControllerBase controller, bool requireAuthForReads) =>
        SetHttpContext(controller, new ClaimsPrincipal(new ClaimsIdentity()), requireAuthForReads);

    private static void SetHttpContext(
        ControllerBase controller,
        ClaimsPrincipal user,
        bool requireAuthForReads)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddControllers();
        services.AddSingleton(Options.Create(new SecurityOptions { RequireAuthForReads = requireAuthForReads }));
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

    private sealed class StubZoneReadService : IZoneReadService
    {
        public Task<PagedResult<ZoneDto>> GetZonesAsync(ZoneQueryParams query, CancellationToken cancellationToken = default) =>
            Task.FromResult(new PagedResult<ZoneDto>([], 0, query.Page, query.PageSize));

        public Task<ZoneDetailsDto?> GetZoneByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<ZoneDetailsDto?>(null);
    }

    private sealed class CapturingMeterReadService : IMeterReadService
    {
        public MeterQueryParams? LastQuery { get; private set; }

        public Task<PagedResult<MeterDto>> GetMetersAsync(MeterQueryParams query, CancellationToken cancellationToken = default)
        {
            LastQuery = query;
            return Task.FromResult(new PagedResult<MeterDto>([], 0, query.Page, query.PageSize));
        }

        public Task<IReadOnlyList<MeterDto>> GetMetersForExportAsync(MeterQueryParams query, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MeterDto>>([]);

        public Task<MeterDetailsDto?> GetMeterByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<MeterDetailsDto?>(null);

        public Task<PagedResult<MeterReadingDto>> GetMeterReadingsAsync(Guid meterId, MeterReadingQueryParams query, CancellationToken cancellationToken = default) =>
            Task.FromResult(new PagedResult<MeterReadingDto>([], 0, query.Page, query.PageSize));

        public Task<bool> MeterExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
    }

    private sealed class StubDashboardReadService : IDashboardReadService
    {
        public Task<EndUserDashboardDto?> GetEndUserDashboardAsync(Guid userId, ChartTimeRange range, CancellationToken cancellationToken = default) =>
            Task.FromResult<EndUserDashboardDto?>(null);

        public Task<ZoneDashboardDto?> GetZoneDashboardAsync(Guid zoneId, ChartTimeRange range, CancellationToken cancellationToken = default) =>
            Task.FromResult<ZoneDashboardDto?>(null);

        public Task<EnterpriseDashboardDto> GetEnterpriseDashboardAsync(int? year = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(new EnterpriseDashboardDto(0, 0, 0, 0, [], [], new UserStatusBreakdownDto(2026, 0, 0)));

        public Task<EnterpriseDashboardDto> GetEnterpriseDashboardAsync(int? year, ChartTimeRange range, CancellationToken cancellationToken = default) =>
            Task.FromResult(new EnterpriseDashboardDto(0, 0, 0, 0, [], [], new UserStatusBreakdownDto(2026, 0, 0)));
    }

    private sealed class StubAuditLogReadService : IAuditLogReadService
    {
        public Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(AuditLogQueryParams query, CancellationToken cancellationToken = default) =>
            Task.FromResult(new PagedResult<AuditLogDto>([], 0, query.Page, query.PageSize));
    }

    private sealed class StubMeterService : IMeterService
    {
        public Task<MeterDto> CreateMeterAsync(CreateMeterRequest request, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<MeterDto> UpdateMeterAsync(Guid id, UpdateMeterRequest request, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<MeterDto> SetMeterStatusAsync(Guid id, SetMeterStatusRequest request, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<BulkOperationResultDto> BulkDeactivateAsync(BulkDeactivateMetersRequest request, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<CsvImportValidationResult> ValidateImportAsync(CsvImportValidationRequest<MeterCsvRow> request, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<CsvImportResult> ImportCsvAsync(CsvImportValidationRequest<MeterCsvRow> request, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<BatchImportResultDto<MeterDto>> ImportMetersAsync(BatchImportMetersRequest request, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();
    }

    private sealed class StubZoneService : IZoneService
    {
        public Task<ZoneDto> CreateZoneAsync(CreateZoneRequest request, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<ZoneDto> UpdateZoneAsync(Guid id, UpdateZoneRequest request, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<ZoneDto> SetZoneStatusAsync(Guid id, SetZoneStatusRequest request, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<ZoneImpactDto> GetDeactivationImpactAsync(Guid id, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();
    }
}
