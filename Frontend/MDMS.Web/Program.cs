using System.Net.Http.Headers;
using MDMS.Web.Services.Authentication;
using MDMS.Web.Services.Localization;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.Resources;
using System.Globalization;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Caching.Memory;

var builder = WebApplication.CreateBuilder(args);
MDMS.Documents.PdfReport.ConfigureLicense(builder.Configuration["QuestPDF:License"]);

builder.Services.AddLocalization();
builder.Services.AddControllersWithViews()
    .AddViewLocalization()
    .AddDataAnnotationsLocalization(options =>
        options.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(SharedResource)));
builder.Services.AddHttpContextAccessor();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<ITicketStore, DistributedCacheTicketStore>();
builder.Services.AddTransient<BearerTokenHandler>();

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "mdms.web.auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.LoginPath = "/login";
        options.AccessDeniedPath = "/access-denied";
        options.ExpireTimeSpan = TimeSpan.FromMinutes(60);
        options.SlidingExpiration = false;
        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
            var returnUrl = context.Request.PathBase + context.Request.Path + context.Request.QueryString;
            context.Response.Redirect($"/login?returnUrl={Uri.EscapeDataString(returnUrl)}");
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = async context =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            context.Response.Redirect("/login");
        };
    });
builder.Services
    .AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
    .Configure<ITicketStore>((options, ticketStore) => options.SessionStore = ticketStore);
builder.Services.AddAuthorization();

var apiBaseUrl = builder.Configuration["ApiSettings:BaseUrl"];
if (string.IsNullOrWhiteSpace(apiBaseUrl) ||
    !Uri.TryCreate(apiBaseUrl.TrimEnd('/') + "/", UriKind.Absolute, out var parsedApiBaseUri))
{
    throw new InvalidOperationException(
        "Missing or invalid configuration 'ApiSettings:BaseUrl'. Set a valid absolute URL in " +
        "appsettings.Development.json or through the ApiSettings__BaseUrl environment variable.");
}

void ConfigureMdmsApiClient(HttpClient client)
{
    client.BaseAddress = parsedApiBaseUri;
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    client.DefaultRequestHeaders.TryAddWithoutValidation("X-MDMS-Frontend", "Razor");
}

builder.Services.AddHttpClient<IAuthApiClient, AuthApiClient>(ConfigureMdmsApiClient);

// Share the authenticated handler pool across API clients so calls can reuse
// connections instead of opening a separate pool for every typed client.
builder.Services.AddHttpClient("MDMS.API", ConfigureMdmsApiClient)
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddHttpClient<IMdmsApiClient, MdmsApiClient>("MDMS.API");
builder.Services.AddHttpClient<IDashboardApiClient, DashboardApiClient>("MDMS.API");
builder.Services.AddHttpClient<IBillsApiClient, BillsApiClient>("MDMS.API");
builder.Services.AddHttpClient<IMeterDataApiClient, MeterDataApiClient>("MDMS.API");
builder.Services.AddHttpClient<INotificationsApiClient, NotificationsApiClient>("MDMS.API");
builder.Services.AddHttpClient<IUserProfileApiClient, UserProfileApiClient>("MDMS.API");
builder.Services.AddHttpClient<IUserPreferencesApiClient, UserPreferencesApiClient>("MDMS.API");
builder.Services.AddHttpClient<IZonesApiClient, ZonesApiClient>("MDMS.API");
builder.Services.AddHttpClient<ICustomersApiClient, CustomersApiClient>("MDMS.API");
builder.Services.AddHttpClient<IMetersApiClient, MetersApiClient>("MDMS.API");
builder.Services.AddHttpClient<IMeterCommandsApiClient, MeterCommandsApiClient>("MDMS.API");
builder.Services.AddHttpClient<IZoneOperationsApiClient, ZoneOperationsApiClient>("MDMS.API");
builder.Services.AddHttpClient<IEnterpriseOperationsApiClient, EnterpriseOperationsApiClient>("MDMS.API");

var app = builder.Build();

var supportedCultures = new[] { new CultureInfo("en"), new CultureInfo("hi") };
var localizationOptions = new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture("en"),
    SupportedCultures = supportedCultures,
    SupportedUICultures = supportedCultures,
    FallBackToParentCultures = false,
    FallBackToParentUICultures = false
};
// The user's local choice must win over an old culture query parameter. The
// account preference and browser language are fallbacks when no culture cookie exists.
localizationOptions.RequestCultureProviders.Clear();
localizationOptions.RequestCultureProviders.Add(new CookieRequestCultureProvider());
localizationOptions.RequestCultureProviders.Add(new QueryStringRequestCultureProvider());
localizationOptions.RequestCultureProviders.Add(
    new SavedPreferenceRequestCultureProvider(
        app.Services.GetRequiredService<IUserPreferencesApiClient>(),
        app.Services.GetRequiredService<IMemoryCache>()));
localizationOptions.RequestCultureProviders.Add(new AcceptLanguageHeaderRequestCultureProvider());

app.UseExceptionHandler("/utility/server-error");

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStatusCodePagesWithReExecute("/utility/not-found");
app.UseRouting();

app.UseAuthentication();
app.UseRequestLocalization(localizationOptions);
app.UseAuthorization();
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true || context.Request.Path.Equals("/login", StringComparison.OrdinalIgnoreCase))
        context.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
    await next();
});

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
