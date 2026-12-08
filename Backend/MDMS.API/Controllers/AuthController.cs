using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/auth")]
public sealed class AuthController : ApiControllerBase
{
    private readonly IAuthService _authService;
    private readonly IAccountSetupService _accountSetup;

    public AuthController(IAuthService authService, IAccountSetupService accountSetup)
    {
        _authService = authService;
        _accountSetup = accountSetup;
    }

    [AllowAnonymous]
    [HttpPost("setup-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SetupPassword(SetupPasswordRequest request, CancellationToken cancellationToken)
    {
        var completed = await _accountSetup.CompleteAsync(request.Token, request.NewPassword, cancellationToken);
        return completed ? NoContent() : BadRequestProblem("This setup link is invalid, expired, or already used.");
    }

    [AllowAnonymous]
    [HttpPost("login")]
    [ProducesResponseType(typeof(LoginResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await _authService.LoginAsync(request, cancellationToken);
        if (UsesRefreshCookie)
        {
            WriteRefreshCookie(result.RefreshToken!, result.RefreshExpiresAtUtc!.Value, result.IsPersistent);
            return Ok(result with { RefreshToken = null });
        }
        return Ok(result);
    }

    [AllowAnonymous]
    [HttpPost("refresh")]
    [ProducesResponseType(typeof(RefreshTokenResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Refresh(
        [FromBody] RefreshTokenRequest request, CancellationToken cancellationToken = default)
    {
        var rawToken = UsesRefreshCookie ? Request.Cookies[RefreshCookieName] : request.RefreshToken;
        var result = await _authService.RefreshAsync(rawToken ?? string.Empty, cancellationToken);
        if (UsesRefreshCookie)
        {
            WriteRefreshCookie(result.RefreshToken!, result.RefreshExpiresAtUtc, result.IsPersistent);
            return Ok(result with { RefreshToken = null });
        }
        return Ok(result);
    }

    [AllowAnonymous]
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(
        [FromBody] RefreshTokenRequest request, CancellationToken cancellationToken = default)
    {
        var rawToken = UsesRefreshCookie ? Request.Cookies[RefreshCookieName] : request.RefreshToken;
        await _authService.RevokeRefreshTokenAsync(rawToken ?? string.Empty, cancellationToken);
        Response.Cookies.Delete(RefreshCookieName, RefreshCookieOptions());
        return NoContent();
    }

    [AllowAnonymous]
    [HttpPost("forgot-password")]
    [ProducesResponseType(typeof(ForgotPasswordResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ForgotPassword(
        [FromBody] ForgotPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await _authService.ForgotPasswordAsync(request, cancellationToken);
        return Ok(result);
    }

    [AllowAnonymous]
    [HttpGet("reset-password/{token}/validate")]
    [ProducesResponseType(typeof(ValidateResetTokenResponseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ValidateResetToken(
        string token,
        CancellationToken cancellationToken = default)
    {
        var result = await _authService.ValidateResetTokenAsync(token, cancellationToken);
        return Ok(result);
    }

    [AllowAnonymous]
    [HttpPost("reset-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        await _authService.ResetPasswordAsync(request, cancellationToken);
        return NoContent();
    }

    [Authorize]
    [HttpPost("change-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequest request,
        CancellationToken cancellationToken = default)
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
    [ProducesResponseType(typeof(AuthUserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCurrentUser(CancellationToken cancellationToken = default)
    {
        if (!CurrentUserId.HasValue)
        {
            return UnauthorizedProblem("Invalid user session.");
        }

        var user = await _authService.GetCurrentUserAsync(CurrentUserId.Value, cancellationToken);
        return user is null ? NotFoundProblem("User account was not found.") : Ok(user);
    }

    private const string RefreshCookieName = "mdms.refresh";
    private bool IsRazorClient => string.Equals(
        Request.Headers["X-MDMS-Frontend"], "Razor", StringComparison.OrdinalIgnoreCase);
    private bool UsesRefreshCookie => !IsRazorClient;

    private void WriteRefreshCookie(string token, DateTimeOffset expiresAtUtc, bool isPersistent)
    {
        var options = RefreshCookieOptions();
        if (isPersistent) options.Expires = expiresAtUtc;
        Response.Cookies.Append(RefreshCookieName, token, options);
    }

    private CookieOptions RefreshCookieOptions() => new()
    {
        HttpOnly = true,
        Secure = Request.IsHttps || !HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>().IsDevelopment(),
        SameSite = SameSiteMode.Lax,
        Path = "/api/auth",
        IsEssential = true
    };
}
