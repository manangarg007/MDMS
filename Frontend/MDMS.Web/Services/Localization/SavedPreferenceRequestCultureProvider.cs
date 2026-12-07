using MDMS.Web.Services.ApiClient;
using Microsoft.AspNetCore.Localization;

namespace MDMS.Web.Services.Localization;

public sealed class SavedPreferenceRequestCultureProvider(IUserPreferencesApiClient preferencesApiClient)
    : RequestCultureProvider
{
    public const string PreferenceItemKey = "MDMS.SavedLanguage";
    public const string DefaultLanguage = "en";
    private static readonly HashSet<string> SupportedLanguages = new(StringComparer.OrdinalIgnoreCase) { "en", "hi" };

    public override async Task<ProviderCultureResult?> DetermineProviderCultureResult(HttpContext httpContext)
    {
        var language = DefaultLanguage;
        if (Path.HasExtension(httpContext.Request.Path))
        {
            httpContext.Items[PreferenceItemKey] = language;
            return CreateCultureResult(language);
        }

        if (httpContext.User.Identity?.IsAuthenticated == true)
        {
            try
            {
                var result = await preferencesApiClient.GetMyPreferencesAsync(httpContext.RequestAborted);
                if (result.Success && result.Value?.Language is { } savedLanguage &&
                    SupportedLanguages.Contains(savedLanguage.Trim()))
                {
                    language = savedLanguage.Trim().ToLowerInvariant();
                    httpContext.Response.Cookies.Append(
                        CookieRequestCultureProvider.DefaultCookieName,
                        CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(DisplayCulture(language), language)),
                        new CookieOptions
                        {
                            Path = "/",
                            Expires = DateTimeOffset.UtcNow.AddYears(1),
                            IsEssential = true,
                            HttpOnly = true,
                            SameSite = SameSiteMode.Lax,
                            Secure = httpContext.Request.IsHttps
                        });
                }
            }
            catch (Exception) when (!httpContext.RequestAborted.IsCancellationRequested)
            {
                // Use the default language while the preferences service is unavailable.
            }
        }

        httpContext.Items[PreferenceItemKey] = language;
        return CreateCultureResult(language);
    }

    private static ProviderCultureResult CreateCultureResult(string language) =>
        new(DisplayCulture(language), language);

    private static string DisplayCulture(string language) => language == "hi" ? "hi-IN" : "en-IN";
}
