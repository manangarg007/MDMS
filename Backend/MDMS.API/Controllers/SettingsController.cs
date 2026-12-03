using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using MDMS.Domain.Common;
using MDMS.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/settings")]
public sealed class SettingsController : ApiControllerBase
{
    private readonly ISettingsReadService _readService;
    private readonly IZoneSettingsWriteService _writeService;

    public SettingsController(ISettingsReadService readService, IZoneSettingsWriteService writeService)
    {
        _readService = readService;
        _writeService = writeService;
    }

    [HttpGet("zones/{zoneId:guid}")]
    [ProducesResponseType(typeof(ZoneSettingsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetZoneSettings(Guid zoneId, CancellationToken cancellationToken = default)
    {
        var roleError = RequireRole(UserRole.ZoneAdmin, UserRole.EnterpriseAdmin);
        if (roleError is not null) return roleError;
        if (IsAuthenticated && CurrentUserRole == UserRole.ZoneAdmin && CurrentUserZoneId != zoneId)
            return ForbiddenProblem("Zone administrators can only view settings for their assigned zone.");

        if (zoneId == Guid.Empty) return BadRequestProblem("Route parameter 'zoneId' must be a non-empty GUID.");
        var settings = await _readService.GetZoneSettingsAsync(zoneId, cancellationToken);
        return settings is null ? NotFoundProblem($"Settings for zone '{zoneId}' were not found.") : Ok(settings);
    }

    [HttpPut("zones/{zoneId:guid}")]
    [ProducesResponseType(typeof(ZoneSettingsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateZoneSettings(Guid zoneId, [FromBody] UpdateZoneSettingsDto dto, CancellationToken cancellationToken = default)
    {
        if (zoneId == Guid.Empty) return BadRequestProblem("Route parameter 'zoneId' must be a non-empty GUID.");
        try
        {
            var updated = await _writeService.UpdateAsync(zoneId, dto, cancellationToken);
            return Ok(updated);
        }
        catch (DomainValidationException ex) { return BadRequestProblem(ex.Message); }
        catch (EntityNotFoundException ex) { return NotFoundProblem(ex.Message); }
        catch (ForbiddenDomainException) { return Forbid(); }
    }

    [HttpGet("enterprise")]
    [ProducesResponseType(typeof(EnterpriseSettingsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetEnterpriseSettings(CancellationToken cancellationToken = default)
    {
        var authError = EnsureReadAuthorized();
        if (authError is not null) return authError;

        var settings = await _readService.GetEnterpriseSettingsAsync(cancellationToken);
        return settings is null ? NotFoundProblem("Enterprise settings were not found.") : Ok(settings);
    }

    [HttpGet("users/{userId:guid}/profile")]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUserProfile(Guid userId, CancellationToken cancellationToken = default)
    {
        var authError = EnsureReadAuthorized();
        if (authError is not null) return authError;
        if (IsAuthenticated && CurrentUserRole != UserRole.EnterpriseAdmin && CurrentUserId != userId)
            return ForbiddenProblem("You can only view your own profile.");

        if (userId == Guid.Empty) return BadRequestProblem("Route parameter 'userId' must be a non-empty GUID.");
        var profile = await _readService.GetUserProfileAsync(userId, cancellationToken);
        return profile is null ? NotFoundProblem($"User '{userId}' was not found.") : Ok(profile);
    }
}
