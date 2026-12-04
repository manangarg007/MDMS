using MDMS.Web.Services.ApiClient;
using MDMS.Web.Services.DevContext;
using MDMS.Web.ViewModels.EndUser;
using MDMS.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace MDMS.Web.Controllers;

[Authorize]
public sealed class ProfileController : Controller
{
    private readonly IUserProfileApiClient _userProfileApiClient;
    private readonly IDevContext _devContext;
    private readonly ILogger<ProfileController> _logger;

    public ProfileController(
        IUserProfileApiClient userProfileApiClient,
        IDevContext devContext,
        ILogger<ProfileController> logger)
    {
        _userProfileApiClient = userProfileApiClient;
        _devContext = devContext;
        _logger = logger;
    }

    [HttpGet("/profile")]
    public async Task<IActionResult> Index(
        [FromQuery] string? tab = "profile",
        [FromQuery] string? message = null,
        CancellationToken cancellationToken = default)
    {
        var profile = await LoadProfileAsync(cancellationToken);
        if (!profile.Success || profile.Value is null)
        {
            return View("~/Views/Profile/Index.cshtml", new ProfilePageViewModel(
                SelectedTab: NormalizeTab(tab),
                Error: CreateError(profile.Message ?? "Profile could not be loaded.")));
        }

        return View("~/Views/Profile/Index.cshtml", new ProfilePageViewModel(
            profile.Value,
            NormalizeTab(tab),
            ToDetailsInput(profile.Value),
            new ProfileSecurityInput(),
            profile.Value.NotificationPreferences.EmailEnabled,
            profile.Value.NotificationPreferences.SmsEnabled,
            message == "not-saved" ? "Changes are not saved in Phase 1." : null));
    }

    [HttpPost("/profile")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProfile(
        [Bind(Prefix = "Details")] ProfileDetailsInput details,
        CancellationToken cancellationToken = default)
    {
        var profile = await LoadProfileAsync(cancellationToken);
        if (!profile.Success || profile.Value is null)
        {
            return View("~/Views/Profile/Index.cshtml", new ProfilePageViewModel(
                SelectedTab: "profile",
                Details: details,
                Error: CreateError(profile.Message ?? "Profile could not be loaded.")));
        }

        var message = ModelState.IsValid
            ? "Validation passed. Profile changes are not saved in Phase 1."
            : null;

        return View("~/Views/Profile/Index.cshtml", new ProfilePageViewModel(
            profile.Value,
            "profile",
            details,
            new ProfileSecurityInput(),
            profile.Value.NotificationPreferences.EmailEnabled,
            profile.Value.NotificationPreferences.SmsEnabled,
            message));
    }

    [HttpGet("/settings")]
    public IActionResult Settings() => Redirect("/profile?tab=notifications");

    [HttpPost("/profile/security")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Security(
        [Bind(Prefix = "Security")] ProfileSecurityInput security,
        CancellationToken cancellationToken = default)
    {
        var profile = await LoadProfileAsync(cancellationToken);
        if (!profile.Success || profile.Value is null)
        {
            return View("~/Views/Profile/Index.cshtml", new ProfilePageViewModel(
                SelectedTab: "security",
                Security: security,
                Error: CreateError(profile.Message ?? "Profile could not be loaded.")));
        }

        var message = ModelState.IsValid
            ? "Validation passed. Password changes are not saved in Phase 1."
            : null;

        return View("~/Views/Profile/Index.cshtml", new ProfilePageViewModel(
            profile.Value,
            "security",
            ToDetailsInput(profile.Value),
            security,
            profile.Value.NotificationPreferences.EmailEnabled,
            profile.Value.NotificationPreferences.SmsEnabled,
            message));
    }

    [HttpPost("/profile/notifications")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Notifications(
        [FromForm] bool emailEnabled,
        [FromForm] bool smsEnabled,
        CancellationToken cancellationToken = default)
    {
        var profile = await LoadProfileAsync(cancellationToken);
        if (!profile.Success || profile.Value is null)
        {
            return View("~/Views/Profile/Index.cshtml", new ProfilePageViewModel(
                SelectedTab: "notifications",
                EmailEnabled: emailEnabled,
                SmsEnabled: smsEnabled,
                Error: CreateError(profile.Message ?? "Profile could not be loaded.")));
        }

        return View("~/Views/Profile/Index.cshtml", new ProfilePageViewModel(
            profile.Value,
            "notifications",
            ToDetailsInput(profile.Value),
            new ProfileSecurityInput(),
            emailEnabled,
            smsEnabled,
            "Preferences are not saved in Phase 1."));
    }

    private static ProfileDetailsInput ToDetailsInput(Models.Api.UserProfileApiDto profile) =>
        new()
        {
            Name = profile.Name,
            Email = profile.Email,
            Phone = profile.Phone
        };

    private async Task<ApiResult<Models.Api.UserProfileApiDto>> LoadProfileAsync(
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(_devContext.DevelopmentCustomerId, out var userId) || userId == Guid.Empty)
        {
            _logger.LogError("Profile cannot load because Development:CustomerId is missing or invalid.");
            return ApiResult<Models.Api.UserProfileApiDto>.FromError(
                "The development customer ID is not configured. Set Development:CustomerId to a seeded user's GUID.");
        }

        return await _userProfileApiClient.GetUserProfileAsync(userId, cancellationToken);
    }

    private static string NormalizeTab(string? tab) =>
        tab?.Trim().ToLowerInvariant() is "security" or "notifications"
            ? tab.Trim().ToLowerInvariant()
            : "profile";

    private static ErrorStateViewModel CreateError(string message) =>
        new(message, "Unable to load profile", [
            new("Retry", "/profile", "btn-outline-primary")
        ]);
}
