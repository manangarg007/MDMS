using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/auth")]
public sealed class AuthController : ApiControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService) => _authService = authService;

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken = default)
    {
        var result = await _authService.LoginAsync(request, cancellationToken);
        return Ok(result);
    }

    [AllowAnonymous]
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request, CancellationToken cancellationToken = default)
    {
        var result = await _authService.ForgotPasswordAsync(request, cancellationToken);
        return Ok(result);
    }

    [AllowAnonymous]
    [HttpGet("reset-password/{token}/validate")]
    public async Task<IActionResult> ValidateResetToken(string token, CancellationToken cancellationToken = default)
    {
        var result = await _authService.ValidateResetTokenAsync(token, cancellationToken);
        return Ok(result);
    }

    [AllowAnonymous]
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request, CancellationToken cancellationToken = default)
    {
        await _authService.ResetPasswordAsync(request, cancellationToken);
        return NoContent();
    }

    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken cancellationToken = default)
    {
        if (!CurrentUserId.HasValue)
        {
            return UnauthorizedProblem("Invalid user session.");
        }

        await _authService.ChangePasswordAsync(CurrentUserId.Value, request, cancellationToken);
        return NoContent();
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> GetCurrentUser(CancellationToken cancellationToken = default)
    {
        if (!CurrentUserId.HasValue)
        {
            return UnauthorizedProblem("Invalid user session.");
        }

        var user = await _authService.GetCurrentUserAsync(CurrentUserId.Value, cancellationToken);
        return user is null ? NotFoundProblem("User account was not found.") : Ok(user);
    }
}

public record LoginResponse(string AccessToken, string ExpiresAt, AuthUserDto User);

public record ForgotPasswordResponse(bool EmailExists);

public record ValidateResetTokenResponse(bool Valid, string? Reason);

public record AuthUser(Guid Id, string Email, string Role, string? ZoneName);