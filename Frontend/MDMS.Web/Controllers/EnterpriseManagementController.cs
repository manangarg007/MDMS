using MDMS.Web.Models.Api;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels.Enterprise;
using MDMS.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace MDMS.Web.Controllers;

public sealed partial class EnterpriseController
{
    private const string MeterListUrl = "/enterprise/meters";
    private const string UserListUrl = "/enterprise/user-role-management";

    [HttpGet("meters/{id:guid}/edit")]
    public async Task<IActionResult> EditMeter(Guid id, CancellationToken cancellationToken)
    {
        var result = await _enterpriseApiClient.GetMeterAsync(id, cancellationToken);
        if (result.Value is not { } meter)
            return View("~/Views/Enterprise/MeterEdit.cshtml", new EnterpriseMeterEditPageViewModel(
                id, new(), [], [], Error(result.Message ?? "The meter could not be loaded.", Request.Path)));

        return await MeterEditViewAsync(id, new()
        {
            MeterNumber = meter.MeterNumber,
            OwnerId = meter.OwnerId,
            ZoneId = meter.ZoneId,
            Address = meter.Address,
            InstalledDate = meter.InstalledDate,
            TariffCategory = meter.TariffCategory,
            LastReading = meter.LastReading,
            ConcurrencyToken = meter.ConcurrencyToken
        }, cancellationToken);
    }

    [HttpPost("meters/{id:guid}/edit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditMeter(Guid id, [Bind(Prefix = "Form")] EnterpriseMeterEditInput form,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return await MeterEditViewAsync(id, form, cancellationToken);

        var result = await _enterpriseApiClient.UpdateMeterAsync(id, new(
            form.MeterNumber, form.OwnerId!.Value, form.ZoneId, form.Address,
            form.InstalledDate!.Value, form.TariffCategory, form.LastReading!.Value, form.ConcurrencyToken), cancellationToken);
        if (!result.Success)
        {
            AddManagementErrors<EnterpriseMeterEditInput>(result.Problem, result.Message);
            return await MeterEditViewAsync(id, form, cancellationToken);
        }

        TempData["MeterNotice"] = _localizer["Meter updated."].Value;
        return Redirect(MeterListUrl);
    }

    [HttpGet("meters/{id:guid}/status")]
    public async Task<IActionResult> ConfirmMeterStatus(Guid id, [FromQuery] string? status, CancellationToken cancellationToken)
    {
        if (!IsManagementStatus(status)) return BadRequest();
        var result = await _enterpriseApiClient.GetMeterAsync(id, cancellationToken);
        return ManagementStatusView("meter", result.Value?.MeterNumber, status!,
            $"/enterprise/meters/{id:D}/status", MeterListUrl, result.Message, result.Value?.ConcurrencyToken ?? Guid.Empty);
    }

    [HttpPost("meters/{id:guid}/status")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeMeterStatus(Guid id, [FromForm] string? status, [FromForm] Guid concurrencyToken, CancellationToken cancellationToken)
    {
        if (!IsManagementStatus(status)) return BadRequest();
        var result = await _enterpriseApiClient.SetMeterStatusAsync(id, new(status!, concurrencyToken), cancellationToken);
        if (!result.Success)
        {
            var meter = await _enterpriseApiClient.GetMeterAsync(id, cancellationToken);
            return ManagementStatusView("meter", meter.Value?.MeterNumber, status!,
                $"/enterprise/meters/{id:D}/status", MeterListUrl, result.Message, concurrencyToken);
        }

        TempData["MeterNotice"] = status == "Active" ? "Meter activated." : "Meter deactivated.";
        return Redirect(MeterListUrl);
    }

    [HttpGet("user-role-management/{id:guid}/edit")]
    public async Task<IActionResult> EditManagedUser(Guid id, [FromQuery] string? code, CancellationToken cancellationToken)
    {
        var result = await FindManagedUserAsync(id, code, cancellationToken);
        if (result.Value is not { } user) return UserEditError(id, result.Message);

        return await UserEditViewAsync(user, new()
        {
            Name = user.Name,
            Email = user.Email,
            Phone = user.Phone,
            ZoneId = user.ZoneId,
            ConcurrencyToken = user.ConcurrencyToken
        }, cancellationToken);
    }

    [HttpPost("user-role-management/{id:guid}/edit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditManagedUser(Guid id, [FromQuery] string? code,
        [Bind(Prefix = "Form")] EnterpriseUserEditInput form, CancellationToken cancellationToken)
    {
        var existing = await FindManagedUserAsync(id, code, cancellationToken);
        if (existing.Value is not { } user) return UserEditError(id, existing.Message);
        if (!ModelState.IsValid)
            return await UserEditViewAsync(user, form, cancellationToken);

        var result = await _enterpriseApiClient.UpdateUserAsync(id,
            new(form.Name, form.Email, form.Phone, form.ZoneId, form.ConcurrencyToken), cancellationToken);
        if (!result.Success)
        {
            AddManagementErrors<EnterpriseUserEditInput>(result.Problem, result.Message);
            return await UserEditViewAsync(user, form, cancellationToken);
        }

        TempData["UserNotice"] = _localizer["User updated."].Value;
        return Redirect(UserListFor(user.Role));
    }

    [HttpGet("user-role-management/{id:guid}/status")]
    public async Task<IActionResult> ConfirmManagedUserStatus(Guid id, [FromQuery] string? status, [FromQuery] string? code,
        CancellationToken cancellationToken)
    {
        if (!IsManagementStatus(status)) return BadRequest();
        var result = await FindManagedUserAsync(id, code, cancellationToken);
        return UserStatusView(id, result.Value, status!, result.Message);
    }

    [HttpPost("user-role-management/{id:guid}/status")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeManagedUserStatus(Guid id, [FromForm] string? status, [FromForm] Guid concurrencyToken, [FromQuery] string? code,
        CancellationToken cancellationToken)
    {
        if (!IsManagementStatus(status)) return BadRequest();
        var existing = await FindManagedUserAsync(id, code, cancellationToken);
        if (existing.Value is not { } user)
            return UserStatusView(id, null, status!, existing.Message);

        var result = await _enterpriseApiClient.SetUserStatusAsync(id, new(status!, concurrencyToken), cancellationToken);
        if (!result.Success)
            return UserStatusView(id, user, status!, result.Message);

        TempData["UserNotice"] = status == "Active" ? "User activated." : "User deactivated.";
        return Redirect(UserListFor(user.Role));
    }

    private async Task<ApiResult<EnterpriseUserApiDto>> FindManagedUserAsync(
        Guid id, string? code, CancellationToken cancellationToken)
    {
        for (var page = 1; ; page++)
        {
            var result = await _enterpriseApiClient.GetUsersAsync(page, EnterprisePageSizeLimit,
                code, null, null, "code", "asc", cancellationToken);
            if (result.Value is not { } users)
                return ApiResult<EnterpriseUserApiDto>.FromError(result.Message ?? "The user could not be loaded.");

            var user = users.Items.FirstOrDefault(item => item.Id == id && item.Role is ("ZoneAdmin" or "EndUser"));
            if (user is not null) return ApiResult<EnterpriseUserApiDto>.FromSuccess(user);
            if (users.Items.Count == 0 || (long)page * users.PageSize >= users.TotalCount)
                return ApiResult<EnterpriseUserApiDto>.FromNotFound("The user could not be found.");
        }
    }

    private async Task<IActionResult> MeterEditViewAsync(Guid id, EnterpriseMeterEditInput form, CancellationToken cancellationToken)
    {
        var zonesTask = LoadAllZonesAsync(cancellationToken);
        var ownersTask = LoadAllUsersAsync("EndUser", cancellationToken);
        await Task.WhenAll(zonesTask, ownersTask);
        var zones = await zonesTask;
        var owners = await ownersTask;
        if (zones.Value is null || owners.Value is null)
            return View("~/Views/Enterprise/MeterEdit.cshtml", new EnterpriseMeterEditPageViewModel(
                id, form, [], [], Error(zones.Message ?? owners.Message ?? "The meter options could not be loaded.", Request.Path)));

        return View("~/Views/Enterprise/MeterEdit.cshtml", new EnterpriseMeterEditPageViewModel(
            id, form, ZoneOptions(zones.Value), owners.Value.Select(owner => new SelectOptionViewModel(
                owner.Id.ToString("D"), $"{owner.Name} ({owner.Code}, {owner.ZoneName ?? "Unassigned"})")).ToArray()));
    }

    private async Task<IActionResult> UserEditViewAsync(EnterpriseUserApiDto user, EnterpriseUserEditInput form,
        CancellationToken cancellationToken)
    {
        var zones = await LoadAllZonesAsync(cancellationToken);
        if (zones.Value is null)
            return UserEditError(user.Id, zones.Message);

        return View("~/Views/Enterprise/UserEdit.cshtml", new EnterpriseUserEditPageViewModel(
            user.Id, user.Code, user.Role, form, ZoneOptions(zones.Value)));
    }

    private IActionResult UserEditError(Guid id, string? message) =>
        View("~/Views/Enterprise/UserEdit.cshtml", new EnterpriseUserEditPageViewModel(
            id, string.Empty, string.Empty, new(), [],
            Error(message ?? "The user could not be loaded.", Request.Path + Request.QueryString)));

    private static IReadOnlyList<SelectOptionViewModel> ZoneOptions(IEnumerable<ZoneDto> zones) =>
        zones.Select(zone => new SelectOptionViewModel(zone.Id.ToString("D"), $"{zone.Name} ({zone.Code})")).ToArray();

    private static bool IsManagementStatus(string? status) => status is "Active" or "Deactivated";

    private static IReadOnlyList<DataTableActionViewModel> ManagementActions(string url, string status, string? code = null)
    {
        string WithCode(string actionUrl) => code is null ? actionUrl : QueryHelpers.AddQueryString(actionUrl, "code", code);

        var actions = new List<DataTableActionViewModel>
        {
            new("Edit", WithCode($"{url}/edit"), "btn btn-sm btn-outline-secondary")
        };
        if (status != "Active")
            actions.Add(new("Activate", WithCode($"{url}/status?status=Active"), "btn btn-sm btn-outline-secondary"));
        if (status != "Deactivated")
            actions.Add(new("Deactivate", WithCode($"{url}/status?status=Deactivated"), "btn btn-sm btn-outline-secondary"));
        return actions;
    }

    private static string UserListFor(string role) => QueryHelpers.AddQueryString(UserListUrl, "role", role);

    private IActionResult UserStatusView(Guid id, EnterpriseUserApiDto? user, string status, string? message) =>
        ManagementStatusView("user", user?.Name, status,
            QueryHelpers.AddQueryString($"{UserListUrl}/{id:D}/status", "code", user?.Code ?? string.Empty),
            user is null ? UserListUrl : UserListFor(user.Role), message, user?.ConcurrencyToken ?? Guid.Empty);

    private IActionResult ManagementStatusView(string resource, string? name, string status, string actionUrl,
        string listUrl, string? message, Guid concurrencyToken = default) =>
        View("~/Views/Enterprise/ManagementStatus.cshtml",
            new EnterpriseManagementStatusPageViewModel(resource, name, status, actionUrl, listUrl, message, concurrencyToken));

    private void AddManagementErrors<TInput>(ProblemDetails? problem, string? message)
    {
        if (problem is not ValidationProblemDetails { Errors.Count: > 0 } validation)
        {
            ModelState.AddModelError(string.Empty, message ?? "The changes could not be saved.");
            return;
        }

        var properties = typeof(TInput).GetProperties().ToDictionary(
            property => property.Name, property => $"Form.{property.Name}", StringComparer.OrdinalIgnoreCase);
        foreach (var (field, errors) in validation.Errors)
        {
            var key = properties.GetValueOrDefault(field, string.Empty);
            foreach (var error in errors)
                ModelState.AddModelError(key, error);
        }
    }
}
