using System.Security.Claims;
using System.Text.Json;
using System.Globalization;
using MDMS.Web.Models.Api;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.Services.Localization;
using MDMS.Web.Resources;
using MDMS.Web.ViewModels.EndUser;
using MDMS.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace MDMS.Web.Controllers;

[Authorize]
public sealed class ProfileController(
    IUserProfileApiClient userProfileApiClient,
    IUserPreferencesApiClient userPreferencesApiClient,
    IStringLocalizer<SharedResource> T,
    ILogger<ProfileController> logger) : Controller
{
    private static readonly HashSet<string> PasswordPolicyMessages = new(StringComparer.Ordinal)
    {
        "Password must be at least 8 characters long.",
        "Password must include at least one uppercase letter.",
        "Password must include at least one lowercase letter.",
        "Password must include at least one number.",
        "Password must include at least one special character."
    };

    [HttpGet("/profile")]
    public Task<IActionResult> Index(
        [FromQuery] string? tab = "profile",
        [FromQuery] string? message = null,
        CancellationToken cancellationToken = default) =>
        RenderProfileAsync(NormalizeTab(tab), cancellationToken, message: TempData["ProfileNotice"] as string);

    [HttpPost("/profile")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProfile(
        [Bind(Prefix = "Details")] ProfileDetailsInput details,
        CancellationToken cancellationToken = default)
    {
        if (ModelState.IsValid && TryGetUserId(out var userId))
        {
            var result = await userProfileApiClient.UpdateUserProfileAsync(userId,
                new(details.Name, details.Email, details.Phone), cancellationToken);
            if (result.Success)
                return Saved("profile", T["Profile saved."].Value);

            AddProfileErrors(result);
        }

        return await RenderProfileAsync("profile", cancellationToken, details: details);
    }

    [HttpGet("/settings")]
    public IActionResult Settings() => Redirect("/profile?tab=notifications");

    [HttpPost("/profile/language")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateLanguage(
        [FromForm] string language,
        [FromForm] string? returnUrl,
        CancellationToken cancellationToken = default)
    {
        var normalized = language.Trim().ToLowerInvariant();
        if (normalized is not ("en" or "hi"))
        {
            ModelState.AddModelError("Language", T["Choose a supported language."]);
            return await RenderProfileAsync("profile", cancellationToken);
        }

        var preferenceSaved = false;
        using (var persistenceTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
        {
            persistenceTimeout.CancelAfter(TimeSpan.FromSeconds(3));
            try
            {
                var result = await userPreferencesApiClient.UpdateMyPreferencesAsync(
                    new(normalized), persistenceTimeout.Token);
                preferenceSaved = result.Success;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning("The language preference update timed out; keeping the local language selection.");
            }
            catch (HttpRequestException exception)
            {
                logger.LogWarning("The language preference could not be saved to the API ({ExceptionType}); keeping the local selection.", exception.GetType().Name);
            }
        }

        // Set the local culture after the API request so any cookie written by
        // request-culture fallback cannot overwrite the user's latest choice.
        Response.Cookies.Append(
            CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(normalized)),
            new CookieOptions
            {
                Path = "/",
                Expires = DateTimeOffset.UtcNow.AddYears(1),
                IsEssential = true,
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Secure = Request.IsHttps
            });
        HttpContext.Items[SavedPreferenceRequestCultureProvider.PreferenceItemKey] = normalized;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(normalized);
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(normalized);
        var safeReturnUrl = !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? returnUrl
            : null;
        if (safeReturnUrl is null || safeReturnUrl.Equals("/profile", StringComparison.OrdinalIgnoreCase) ||
            safeReturnUrl.StartsWith("/profile?", StringComparison.OrdinalIgnoreCase))
        {
            TempData["ProfileNotice"] = preferenceSaved
                ? T["Language preference saved."].Value
                : T["Language changed on this device, but the account preference could not be saved."].Value;
        }

        return safeReturnUrl is not null
            ? LocalRedirect(safeReturnUrl)
            : RedirectToAction(nameof(Index), new { tab = "profile" });
    }

    [HttpPost("/profile/security")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Security(
        [Bind(Prefix = "Security")] ProfileSecurityInput security,
        CancellationToken cancellationToken = default)
    {
        var valid = ModelState.IsValid;
        RemovePasswordValues();
        if (valid && TryGetUserId(out _))
        {
            var result = await userProfileApiClient.ChangePasswordAsync(
                new(security.CurrentPassword, security.NewPassword), cancellationToken);
            if (result.Success)
                return Saved("security", T["Password changed."].Value);

            AddPasswordError(result.Problem);
        }

        return await RenderProfileAsync("security", cancellationToken);
    }

    [HttpPost("/profile/notifications")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Notifications(
        [FromForm] bool emailEnabled,
        [FromForm] bool smsEnabled,
        CancellationToken cancellationToken = default)
    {
        if (ModelState.IsValid && TryGetUserId(out var userId))
        {
            var result = await userProfileApiClient.UpdateNotificationPreferencesAsync(userId,
                new(emailEnabled, smsEnabled), cancellationToken);
            if (result.Success)
                return Saved("notifications", T["Notification preferences saved."].Value);

            ModelState.AddModelError(string.Empty, result.Message ?? T["Notification preferences could not be saved."].Value);
        }

        return await RenderProfileAsync("notifications", cancellationToken, emailEnabled: emailEnabled, smsEnabled: smsEnabled);
    }

    private IActionResult Saved(string tab, string message)
    {
        TempData["ProfileNotice"] = message;
        return RedirectToAction(nameof(Index), new { tab });
    }

    private async Task<IActionResult> RenderProfileAsync(string tab, CancellationToken cancellationToken,
        ProfileDetailsInput? details = null, bool? emailEnabled = null, bool? smsEnabled = null, string? message = null)
    {
        var selectedLanguage = HttpContext.Items[SavedPreferenceRequestCultureProvider.PreferenceItemKey] as string ?? "en";
        if (!TryGetUserId(out var userId))
            return View("~/Views/Profile/Index.cshtml", new ProfilePageViewModel(SelectedTab: tab,
                Error: CreateError(T["Your authenticated account could not be identified. Please sign in again."].Value, tab),
                SelectedLanguage: selectedLanguage));

        var result = await userProfileApiClient.GetUserProfileAsync(userId, cancellationToken);
        if (result.Value is not { } profile)
            return View("~/Views/Profile/Index.cshtml", new ProfilePageViewModel(SelectedTab: tab,
                Error: CreateError(result.Message ?? T["Profile could not be loaded."].Value, tab),
                SelectedLanguage: selectedLanguage));

        return View("~/Views/Profile/Index.cshtml", new ProfilePageViewModel(
            profile, tab,
            details ?? new ProfileDetailsInput { Name = profile.Name, Email = profile.Email, Phone = profile.Phone },
            new ProfileSecurityInput(),
            emailEnabled ?? profile.NotificationPreferences.EmailEnabled,
            smsEnabled ?? profile.NotificationPreferences.SmsEnabled,
            message,
            SelectedLanguage: HttpContext.Items[SavedPreferenceRequestCultureProvider.PreferenceItemKey] as string ?? "en"));
    }

    private bool TryGetUserId(out Guid userId)
    {
        if (Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId) && userId != Guid.Empty)
            return true;

        logger.LogError("Profile cannot load because the authenticated user ID claim is missing or invalid.");
        return false;
    }

    private void AddProfileErrors(ApiResult<UserProfileApiDto> result)
    {
        if (result.Problem is not ValidationProblemDetails { Errors.Count: > 0 } validation)
        {
            ModelState.AddModelError(string.Empty, result.Message ?? "Profile could not be saved.");
            return;
        }

        foreach (var (field, errors) in validation.Errors)
        {
            var key = field.ToLowerInvariant() switch
            {
                "name" => "Details.Name",
                "email" => "Details.Email",
                "phone" => "Details.Phone",
                _ => string.Empty
            };
            foreach (var error in errors)
                ModelState.AddModelError(key, error);
        }
    }

    private void AddPasswordError(ProblemDetails? problem)
    {
        if (problem?.Extensions.TryGetValue("code", out var code) == true &&
            code is JsonElement { ValueKind: JsonValueKind.String } value && value.GetString() == "invalid-current-password")
        {
            ModelState.AddModelError("Security.CurrentPassword", T["Current password is incorrect."]);
            return;
        }

        // Only render the API's known policy messages. Arbitrary error text could contain submitted input.
        if (problem?.Detail is { } detail && PasswordPolicyMessages.Contains(detail))
        {
            ModelState.AddModelError("Security.NewPassword", T[detail]);
            return;
        }

        ModelState.AddModelError(string.Empty, T["Password could not be changed. Try again."]);
    }

    private void RemovePasswordValues()
    {
        foreach (var key in new[] { "Security.CurrentPassword", "Security.NewPassword", "Security.ConfirmPassword" })
        {
            var errors = ModelState.TryGetValue(key, out var entry)
                ? entry.Errors.Select(error => error.ErrorMessage).ToArray()
                : [];
            ModelState.Remove(key);
            foreach (var error in errors)
                ModelState.AddModelError(key, string.IsNullOrEmpty(error) ? T["Check this password field."].Value : error);
        }
    }

    private static string NormalizeTab(string? tab) =>
        tab?.Trim().ToLowerInvariant() is "security" or "notifications" ? tab.Trim().ToLowerInvariant() : "profile";

    private static ErrorStateViewModel CreateError(string message, string tab) =>
        new(message, "Unable to load profile", [new("Retry", $"/profile?tab={tab}", "btn-outline-primary")]);
}
