using System.Security.Claims;
using MDMS.Web.Configuration;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.Services.Authentication;
using MDMS.Web.Resources;
using MDMS.Web.ViewModels.Account;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace MDMS.Web.Controllers;

[Authorize]
public sealed class AccountController : Controller
{
    private readonly IAuthApiClient _authApiClient;
    private readonly ILogger<AccountController> _logger;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public AccountController(IAuthApiClient authApiClient, ILogger<AccountController> logger,
        IStringLocalizer<SharedResource> localizer)
    {
        _authApiClient = authApiClient;
        _logger = logger;
        _localizer = localizer;
    }

    [HttpGet("/login")]
    [AllowAnonymous]
    public IActionResult Login([FromQuery] string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToRoleHome();
        }

        return View("~/Views/Account/Login.cshtml", new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost("/login")]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View("~/Views/Account/Login.cshtml", model);
        }

        try
        {
            var response = await _authApiClient.LoginAsync(
                new AuthLoginRequest(model.Email.Trim(), model.Password, model.RememberMe),
                cancellationToken);

            var role = RoleMenuConfiguration.ParseRole(response.User.Role);
            if (!role.HasValue || response.ExpiresAtUtc <= DateTimeOffset.UtcNow ||
                string.IsNullOrWhiteSpace(response.RefreshToken) || response.RefreshExpiresAtUtc is null)
            {
                _logger.LogWarning("Authentication API returned an invalid role or expired token for a login attempt.");
                ModelState.AddModelError(string.Empty, _localizer["The account could not be signed in. Please contact support."]);
                return View("~/Views/Account/Login.cshtml", model);
            }

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, response.User.Id.ToString()),
                new(ClaimTypes.Name, response.User.Name),
                new(ClaimTypes.Email, response.User.Email),
                new(ClaimTypes.Role, role.Value.ToString()),
                new("userCode", response.User.Code),
                new("accountStatus", response.User.Status),
                new(AuthSessionClaims.AccessToken, response.AccessToken),
                new(AuthSessionClaims.RefreshToken, response.RefreshToken!)
            };

            if (response.User.ZoneId.HasValue)
            {
                claims.Add(new Claim("zoneId", response.User.ZoneId.Value.ToString()));
            }

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);
            var properties = new AuthenticationProperties
            {
                IsPersistent = model.RememberMe,
                ExpiresUtc = response.RefreshExpiresAtUtc,
                AllowRefresh = false
            };

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                properties);

            return RedirectReplacingHistory(GetPostLoginDestination(model.ReturnUrl, role.Value));
        }
        catch (AuthApiException exception)
        {
            if (exception.StatusCode is 401 or 403)
            {
                ModelState.AddModelError(string.Empty,
                    exception.StatusCode == 403
                        ? _localizer["This account is deactivated. Contact your administrator."]
                        : _localizer["The email address or password is incorrect."]);
            }
            else
            {
                ModelState.AddModelError(string.Empty, exception.Message);
            }

            return View("~/Views/Account/Login.cshtml", model);
        }
        catch (HttpRequestException exception)
        {
            _logger.LogWarning("Authentication API could not be reached during login ({ExceptionType}).", exception.GetType().Name);
            ModelState.AddModelError(string.Empty, _localizer["The sign-in service is unavailable. Please try again."]);
            return View("~/Views/Account/Login.cshtml", model);
        }
    }

    [HttpGet("/forgot-password")]
    [AllowAnonymous]
    public IActionResult ForgotPassword() =>
        View("~/Views/Account/ForgotPassword.cshtml", new ForgotPasswordViewModel());

    [HttpPost("/forgot-password")]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(
        ForgotPasswordViewModel model,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View("~/Views/Account/ForgotPassword.cshtml", model);
        }

        try
        {
            await _authApiClient.RequestPasswordResetAsync(model.Email.Trim(), cancellationToken);
            TempData["CheckEmailMessage"] = _localizer["If an account with that email exists, a password reset link has been sent."].Value;
            return RedirectToAction(nameof(CheckEmail));
        }
        catch (AuthApiException exception)
        {
            AddFieldErrors(exception.FieldErrors);
            ModelState.AddModelError(string.Empty, exception.Message);
            return View("~/Views/Account/ForgotPassword.cshtml", model);
        }
        catch (HttpRequestException exception)
        {
            _logger.LogWarning("Authentication API could not be reached during password reset request ({ExceptionType}).", exception.GetType().Name);
            ModelState.AddModelError(string.Empty, _localizer["The password reset service is unavailable. Please try again."]);
            return View("~/Views/Account/ForgotPassword.cshtml", model);
        }
    }

    [HttpGet("/check-email")]
    [AllowAnonymous]
    public IActionResult CheckEmail() => View("~/Views/Account/CheckEmail.cshtml");

    [HttpGet("/setup-password")]
    [AllowAnonymous]
    public IActionResult SetupPassword() =>
        View("~/Views/Account/SetupPassword.cshtml", new ResetPasswordViewModel());

    [HttpPost("/setup-password")]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetupPassword(
        ResetPasswordViewModel model,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(model.Token))
        {
            model.TokenIsValid = false;
            model.TokenErrorMessage = "This setup link is invalid. Request a new link.";
            return View("~/Views/Account/SetupPassword.cshtml", model);
        }

        if (!ModelState.IsValid)
        {
            return View("~/Views/Account/SetupPassword.cshtml", model);
        }

        try
        {
            await _authApiClient.SetupPasswordAsync(model.Token, model.NewPassword, cancellationToken);
            return RedirectToAction(nameof(PasswordUpdated), new { setup = true });
        }
        catch (AuthApiException exception)
        {
            if (exception.StatusCode == StatusCodes.Status400BadRequest &&
                exception.Message.StartsWith("This setup link is invalid, expired, or already used.", StringComparison.Ordinal))
            {
                model.TokenIsValid = false;
                model.TokenErrorMessage = exception.Message;
            }
            else
            {
                AddFieldErrors(exception.FieldErrors);
                ModelState.AddModelError(string.Empty, exception.Message);
            }

            return View("~/Views/Account/SetupPassword.cshtml", model);
        }
        catch (HttpRequestException exception)
        {
            _logger.LogWarning("Authentication API could not be reached while setting up an account ({ExceptionType}).", exception.GetType().Name);
            ModelState.AddModelError(string.Empty, _localizer["The account setup service is unavailable. Please try again."]);
            return View("~/Views/Account/SetupPassword.cshtml", model);
        }
    }

    [HttpGet("/reset-password/{token}")]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword(string token, CancellationToken cancellationToken)
    {
        var model = new ResetPasswordViewModel { Token = token };
        try
        {
            var validation = await _authApiClient.ValidateResetTokenAsync(token, cancellationToken);
            model.TokenIsValid = validation.Valid;
            model.TokenErrorMessage = validation.Valid ? null : GetResetTokenMessage(validation.Reason);
        }
        catch (AuthApiException exception)
        {
            model.TokenIsValid = false;
            model.TokenErrorMessage = exception.Message;
        }
        catch (HttpRequestException exception)
        {
            _logger.LogWarning("Authentication API could not be reached while validating a reset token ({ExceptionType}).", exception.GetType().Name);
            model.TokenIsValid = false;
            model.TokenErrorMessage = _localizer["The password reset service is unavailable. Please try again later."];
        }

        return View("~/Views/Account/ResetPassword.cshtml", model);
    }

    [HttpPost("/reset-password/{token}")]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(
        string token,
        ResetPasswordViewModel model,
        CancellationToken cancellationToken)
    {
        model.Token = token;
        if (!ModelState.IsValid)
        {
            return View("~/Views/Account/ResetPassword.cshtml", model);
        }

        try
        {
            await _authApiClient.ResetPasswordAsync(token, model.NewPassword, cancellationToken);
            return RedirectToAction(nameof(PasswordUpdated));
        }
        catch (AuthApiException exception)
        {
            AddFieldErrors(exception.FieldErrors);
            model.TokenIsValid = exception.StatusCode != 403;
            model.TokenErrorMessage = exception.StatusCode == 403
                ? GetResetTokenMessage("expired")
                : exception.Message;
            return View("~/Views/Account/ResetPassword.cshtml", model);
        }
        catch (HttpRequestException exception)
        {
            _logger.LogWarning("Authentication API could not be reached while resetting a password ({ExceptionType}).", exception.GetType().Name);
            ModelState.AddModelError(string.Empty, _localizer["The password reset service is unavailable. Please try again."]);
            return View("~/Views/Account/ResetPassword.cshtml", model);
        }
    }

    [HttpGet("/password-updated")]
    [AllowAnonymous]
    public IActionResult PasswordUpdated([FromQuery] bool setup = false)
    {
        ViewData["IsAccountSetup"] = setup;
        return View("~/Views/Account/PasswordUpdated.cshtml");
    }

    [HttpPost("/logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        var refreshToken = User.FindFirst(AuthSessionClaims.RefreshToken)?.Value;
        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            try
            {
                await _authApiClient.RevokeRefreshTokenAsync(refreshToken, HttpContext.RequestAborted);
            }
            catch (Exception exception) when (exception is AuthApiException or HttpRequestException)
            {
                _logger.LogWarning("The API refresh session could not be revoked during logout ({ExceptionType}).", exception.GetType().Name);
            }
        }
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Redirect("/login");
    }

    private IActionResult RedirectToRoleHome()
    {
        var roleValue = User.FindFirst(ClaimTypes.Role)?.Value;
        var role = RoleMenuConfiguration.ParseRole(roleValue);
        return role.HasValue
            ? RedirectReplacingHistory(RoleMenuConfiguration.GetDashboardPath(role.Value))
            : RedirectReplacingHistory("/login");
    }

    private string GetPostLoginDestination(string? returnUrl, AppRole role)
    {
        var dashboardPath = RoleMenuConfiguration.GetDashboardPath(role);
        if (string.IsNullOrWhiteSpace(returnUrl) || !Url.IsLocalUrl(returnUrl) || returnUrl == "/")
        {
            return dashboardPath;
        }

        var path = returnUrl.Split('?', '#')[0];
        if (path.Equals("/profile", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/profile/", StringComparison.OrdinalIgnoreCase))
        {
            return returnUrl;
        }

        var roleRoot = dashboardPath[..dashboardPath.IndexOf('/', 1)];
        return path.Equals(roleRoot, StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith(roleRoot + "/", StringComparison.OrdinalIgnoreCase)
            ? returnUrl
            : dashboardPath;
    }

    private IActionResult RedirectReplacingHistory(string localUrl) =>
        View("~/Views/Account/ReplaceRedirect.cshtml", Url.IsLocalUrl(localUrl) ? localUrl : "/login");

    private void AddFieldErrors(IReadOnlyDictionary<string, string[]> errors)
    {
        foreach (var (field, messages) in errors)
        {
            foreach (var message in messages)
            {
                ModelState.AddModelError(field, message);
            }
        }
    }

    private string GetResetTokenMessage(string? reason) => reason?.ToLowerInvariant() switch
    {
        "used" => _localizer["This password reset link has already been used."],
        "expired" => _localizer["This password reset link has expired. Request a new link."],
        _ => _localizer["This password reset link is invalid. Request a new link."]
    };
}
