using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using MDMS.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/settings")]
public sealed class SettingsController : ApiControllerBase
{
    private readonly ISettingsReadService _service;
    private readonly ISettingsService _settingsService;

    public SettingsController(ISettingsReadService service, ISettingsService settingsService)
    {
        _service = service;
        _settingsService = settingsService;
    }

    [Authorize]
    [HttpGet("me/preferences")]
    [ProducesResponseType(typeof(UserPreferencesDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyPreferences(CancellationToken cancellationToken = default) =>
        Ok(await _settingsService.GetMyPreferencesAsync(cancellationToken));

    [Authorize]
    [HttpPatch("me/preferences")]
    [ProducesResponseType(typeof(UserPreferencesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateMyPreferences(
        [FromBody] UpdateUserPreferencesRequest request,
        CancellationToken cancellationToken = default) =>
        Ok(await _settingsService.UpdateMyPreferencesAsync(request, cancellationToken));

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
        var settings = await _service.GetZoneSettingsAsync(zoneId, cancellationToken);
        return settings is null ? NotFoundProblem($"Settings for zone '{zoneId}' were not found.") : Ok(settings);
    }

    [Authorize(Policy = "EnterpriseOnly")]
    [HttpGet("enterprise")]
    [ProducesResponseType(typeof(EnterpriseSettingsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetEnterpriseSettings(CancellationToken cancellationToken = default)
    {
        var roleError = RequireRole(UserRole.EnterpriseAdmin);
        if (roleError is not null) return roleError;

        var settings = await _service.GetEnterpriseSettingsAsync(cancellationToken);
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
        var profile = await _service.GetUserProfileAsync(userId, cancellationToken);
        return profile is null ? NotFoundProblem($"User '{userId}' was not found.") : Ok(profile);
    }

    [Authorize(Policy = "ZoneOrEnterprise")]
    [HttpPut("zones/{zoneId:guid}")]
    [ProducesResponseType(typeof(ZoneSettingsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateZoneSettings(
        Guid zoneId,
        [FromBody] UpdateZoneSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        if (zoneId == Guid.Empty) return BadRequestProblem("Route parameter 'zoneId' must be a non-empty GUID.");
        return Ok(await _settingsService.UpdateZoneSettingsAsync(zoneId, request, cancellationToken));
    }

    [Authorize(Policy = "EnterpriseOnly")]
    [HttpPut("enterprise")]
    [ProducesResponseType(typeof(EnterpriseSettingsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateEnterpriseSettings(
        [FromBody] UpdateEnterpriseSettingsRequest request,
        CancellationToken cancellationToken = default) =>
        Ok(await _settingsService.UpdateEnterpriseSettingsAsync(request, cancellationToken));

    [Authorize]
    [HttpPut("users/{userId:guid}/profile")]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateUserProfile(
        Guid userId,
        [FromBody] UpdateUserProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty) return BadRequestProblem("Route parameter 'userId' must be a non-empty GUID.");
        return Ok(await _settingsService.UpdateUserProfileAsync(userId, request, cancellationToken));
    }

    [Authorize]
    [HttpPut("users/{userId:guid}/notification-preferences")]
    [ProducesResponseType(typeof(UserNotificationPreferenceDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateNotificationPreferences(
        Guid userId,
        [FromBody] UpdateNotificationPreferencesRequest request,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty) return BadRequestProblem("Route parameter 'userId' must be a non-empty GUID.");
        return Ok(await _settingsService.UpdateNotificationPreferencesAsync(userId, request, cancellationToken));
    }
}
