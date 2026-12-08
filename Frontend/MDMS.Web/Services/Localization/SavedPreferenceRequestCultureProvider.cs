using System.Security.Claims;
using MDMS.Web.Services.ApiClient;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Caching.Memory;

namespace MDMS.Web.Services.Localization;

public sealed class SavedPreferenceRequestCultureProvider(
    IUserPreferencesApiClient preferencesApiClient,
    IMemoryCache memoryCache)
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
            return new ProviderCultureResult(language, language);
        }

        if (httpContext.User.Identity?.IsAuthenticated == true &&
            Guid.TryParse(httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
        {
            var backoffKey = $"MDMS.SavedLanguageLookupFailed.{userId:D}";
            if (!memoryCache.TryGetValue(backoffKey, out _))
            {
                using var preferenceTimeout = CancellationTokenSource.CreateLinkedTokenSource(httpContext.RequestAborted);
                preferenceTimeout.CancelAfter(TimeSpan.FromSeconds(2));
                try
                {
                    var result = await preferencesApiClient.GetMyPreferencesAsync(preferenceTimeout.Token);
                    if (result.Success && result.Value?.Language is { } savedLanguage &&
                        SupportedLanguages.Contains(savedLanguage.Trim()))
                    {
                        language = savedLanguage.Trim().ToLowerInvariant();
                        httpContext.Response.Cookies.Append(
                            CookieRequestCultureProvider.DefaultCookieName,
                            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(language)),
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
                    else
                    {
                        memoryCache.Set(backoffKey, true, TimeSpan.FromSeconds(15));
                    }
                }
                catch (Exception) when (!httpContext.RequestAborted.IsCancellationRequested)
                {
                    memoryCache.Set(backoffKey, true, TimeSpan.FromSeconds(15));
                    // Use the default language while the preferences service is unavailable.
                }
            }
        }

        httpContext.Items[PreferenceItemKey] = language;
        return new ProviderCultureResult(language, language);
    }
}
