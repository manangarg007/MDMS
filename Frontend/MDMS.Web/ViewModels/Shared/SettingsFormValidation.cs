using MDMS.Web.Services.ApiClient;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace MDMS.Web.ViewModels.Shared;

internal static class SettingsFormValidation
{
    public static void AddSettingsErrors<TForm, TResponse>(this ModelStateDictionary modelState, ApiResult<TResponse> result)
    {
        if (result.Problem is not ValidationProblemDetails { Errors.Count: > 0 } validation)
        {
            modelState.AddModelError(string.Empty, result.Message ?? "Settings could not be saved.");
            return;
        }

        var fields = typeof(TForm).GetProperties().ToDictionary(
            property => property.Name, property => $"Form.{property.Name}", StringComparer.OrdinalIgnoreCase);
        foreach (var (field, messages) in validation.Errors)
        {
            foreach (var message in messages)
                modelState.AddModelError(fields.GetValueOrDefault(field, string.Empty), message);
        }
    }
}
